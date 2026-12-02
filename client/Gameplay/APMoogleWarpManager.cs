using System;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Memoria.Archipelago
{
    public enum MoogleWarpMenuKind
    {
        None = 0,
        FieldMoogle = 1,
        MemoriaSaveSphere = 2,
        WorldMapMoguo = 3
    }

    public enum MoogleWarpAction
    {
        None = 0,
        ExitFieldToWorld = 1,
        ResetWorldSpawn = 2
    }

    /// <summary>
    /// Augments FF9's native Save Moogle, Memoria Save Sphere, and World Map Moguo menus
    /// with an unstuck/warp option matching the F8 hotkey, without modifying .eb field scripts.
    /// </summary>
    public static class APMoogleWarpManager
    {
        public const string FieldWarpLabel = "Exit to World Map";
        public const string WorldWarpLabel = "Return to Start";

        private const int FieldMoogleBaseMask = 0x47;
        private const int FieldMoogleDebugBit = 0x20;
        private const int FieldMoogleBaseMaskCheck = 0x67;
        private const double WorldSpawnResetFallbackSeconds = 2.5;

        private static readonly object _lock = new object();
        private static MoogleWarpMenuKind _activeKind = MoogleWarpMenuKind.None;
        private static int _warpChoiceIndex = -1;
        private static int _shiftedCancelIndex = -1;
        private static int _originalCancelIndex = -1;
        private static bool _pendingWorldMoogleGoodbye;
        private static DateTime _worldMoogleGoodbyeTimestamp;
        private static bool _pendingWorldSpawnReset;
        private static DateTime _worldSpawnResetRequestedUtc;

        // Test clock hook used by offline unit tests
        public static Func<DateTime> UtcNow = () => DateTime.UtcNow;

        private static readonly Regex ChoiceTagRegex = new Regex(@"\[CHOO\]|\{Choice\}", RegexOptions.IgnoreCase);
        private static readonly Regex PreChooseMaskTagRegex = new Regex(@"\[PCHM=|\{PreChooseMask\b", RegexOptions.IgnoreCase);
        private static readonly Regex TrailingControlTagRegex = new Regex(@"(?:\r?\n)?(?:\[ENDN\]|\{End\}|\[TIME=[^\]]*\]|\{Time[^\}]*\})\s*$", RegexOptions.IgnoreCase);
        private static readonly Regex LeadingTagsAndSpaceRegex = new Regex(@"^((?:\[[^\]]+\]|\{[^\}]+\}|[ \t])*)");
        private static readonly Regex ColorTagRegex = new Regex(
            @"\[[0-9A-Fa-f]{6}(?:[0-9A-Fa-f]{2})?\]|\[(?:PINK|WHITE|CYAN|BROWN|YELLOW|GREEN|GREY|GRAY)\]|\{(?:Pink|White|Cyan|Brown|Yellow|Green|Grey|Gray|TextRGBA[^}]*)\}",
            RegexOptions.IgnoreCase);
        private static readonly Regex PchcBracketRegex = new Regex(@"\[PCHC=(\d+)(?:,(-?\d+))?\]", RegexOptions.IgnoreCase);
        private static readonly Regex PchcBraceRegex = new Regex(@"\{PreChoose\s+(\d+)(?:\s*,\s*(-?\d+))?\}", RegexOptions.IgnoreCase);
        private static readonly Regex StrtBracketRegex = new Regex(@"\[STRT=(\d+),(\d+)\]", RegexOptions.IgnoreCase);
        private static readonly Regex StrtBraceRegex = new Regex(@"\{DialogSize\s+(\d+)\s*,\s*(\d+)\}", RegexOptions.IgnoreCase);

        public static bool HasPendingWorldSpawnReset
        {
            get
            {
                lock (_lock)
                    return _pendingWorldSpawnReset;
            }
        }

        /// <summary>
        /// Clears any pending menu augmentation, deferred World Map spawn reset, or goodbye rewrite state.
        /// </summary>
        public static void Clear()
        {
            lock (_lock)
            {
                _activeKind = MoogleWarpMenuKind.None;
                _warpChoiceIndex = -1;
                _shiftedCancelIndex = -1;
                _originalCancelIndex = -1;
                _pendingWorldMoogleGoodbye = false;
                _pendingWorldSpawnReset = false;
            }
        }

        /// <summary>
        /// Polled every frame from <c>APBootstrap.OnGameLoopUpdate()</c> to execute a deferred
        /// World Map Moguo spawn reset once Moguo finishes walking away and restores user control.
        /// </summary>
        public static void Update()
        {
            if (!HasPendingWorldSpawnReset)
                return;

            try
            {
                UpdateInternal();
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APMoogleWarpManager] Update note: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void UpdateInternal()
        {
            int mode = FF9StateSystem.Instance != null ? FF9StateSystem.Instance.mode : 0;
            EventEngine ee = PersistenSingleton<EventEngine>.Instance;
            bool userHasControl = ee != null && ee.GetUserControl();

            if (ShouldExecuteDeferredWorldSpawnReset(mode, userHasControl))
            {
                APBootstrap.Log("[APMoogleWarpManager] World Map Moguo dismissed -> Resetting player & vehicle to starting_zone spawn...");
                APSpawnManager.ResetWorldSpawnAndVehiclePositions();
            }
        }

        public static void ScheduleDeferredWorldSpawnReset()
        {
            lock (_lock)
            {
                _pendingWorldSpawnReset = true;
                _worldSpawnResetRequestedUtc = UtcNow();
            }
        }

        public static bool ShouldExecuteDeferredWorldSpawnReset(int mode, bool userHasControl)
        {
            lock (_lock)
            {
                if (!_pendingWorldSpawnReset)
                    return false;

                if (mode != 3)
                {
                    _pendingWorldSpawnReset = false;
                    return false;
                }

                if (userHasControl || (UtcNow() - _worldSpawnResetRequestedUtc).TotalSeconds >= WorldSpawnResetFallbackSeconds)
                {
                    _pendingWorldSpawnReset = false;
                    return true;
                }

                return false;
            }
        }

        /// <summary>
        /// Returns true when <paramref name="fldMapNo"/> is inside Memoria / Crystal World (Maps 2900..2934),
        /// excluding Chocobo's Forest / Lagoon / Air Garden / Paradise (2950..2955).
        /// </summary>
        public static bool IsMemoriaSaveSphereMap(int fldMapNo)
        {
            return fldMapNo >= 2900 && fldMapNo <= 2934;
        }

        /// <summary>
        /// Returns true for South Gate Bohden Gate (Map 801) TicketA_SpeakBTN's "Received a Gate Pass!"
        /// dialog (WindowSync(0, 0, 414/415/416)), which in vanilla FF9 never invokes AddItem(272, 1).
        /// Requiring dialogId == 0 excludes NPC chat bubbles on Map 801 that reuse TextId 414..416 (Id 3 &amp; 7).
        /// </summary>
        public static bool IsSouthGatePassPickupDialog(int mode, int fldMapNo, int dialogId, int textId)
        {
            return mode == 1
                && fldMapNo == 801
                && dialogId == 0
                && (textId == 414 || textId == 415 || textId == 416);
        }

        /// <summary>
        /// Cecil hook target injected into <c>Dialog.set_Phrase</c>.
        /// Detects Save Moogles, Memoria Save Spheres, and World Map Moguo menus,
        /// enabling/inserting the warp option and handling World Map Moguo's goodbye message.
        /// </summary>
        public static string OnDialogSetPhrase(Dialog dialog, string originalPhrase)
        {
            try
            {
                return OnDialogSetPhraseInternal(dialog, originalPhrase);
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APMoogleWarpManager] OnDialogSetPhrase note: {ex.Message}");
                return originalPhrase;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string OnDialogSetPhraseInternal(Dialog dialog, string originalPhrase)
        {
            if (dialog == null || string.IsNullOrEmpty(originalPhrase) || !dialog.IsETbDialog)
                return originalPhrase;

            if (APEngineTracer.IsBattleAuditRunning || APEngineTracer.IsFieldAuditRunning)
                return originalPhrase;

            int mode = FF9StateSystem.Instance != null ? FF9StateSystem.Instance.mode : 0;
            int fldMapNo = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;

            if (IsSouthGatePassPickupDialog(mode, fldMapNo, dialog.Id, dialog.TextId))
            {
                try
                {
                    byte[] evGlob = FF9StateSystem.EventState?.gEventGlobal;
                    if (evGlob != null && evGlob.Length > 261)
                        evGlob[261] |= 0x01; // VARL_GenBool_2088 = 1 so TicketA stays collected on revisit
                }
                catch { }

                APLocationInterceptor.HandleFieldItemIntercept(272, 1, 801);
                return APDialogHook.RewriteDialogPhraseIfPending(originalPhrase);
            }

            if (mode == 3 && dialog.Id == 5 && dialog.TextId >= 49 && dialog.TextId <= 52)
            {
                return TryConsumeWorldMoogleGoodbyePhrase(originalPhrase);
            }

            MoogleWarpMenuKind kind = MoogleWarpMenuKind.None;
            if (mode == 1
                && dialog.CapType == Dialog.CaptionType.Mognet
                && dialog.Id == 2
                && (dialog.TextId == 3 || dialog.TextId == 4))
            {
                kind = MoogleWarpMenuKind.FieldMoogle;
            }
            else if (mode == 1
                && dialog.Id == 7
                && (dialog.TextId == 454 || dialog.TextId == 455)
                && IsMemoriaSaveSphereMap(fldMapNo))
            {
                kind = MoogleWarpMenuKind.MemoriaSaveSphere;
            }
            else if (mode == 3 && dialog.Id == 5 && dialog.TextId == 42)
            {
                kind = MoogleWarpMenuKind.WorldMapMoguo;
            }
            else
            {
                if (ChoiceTagRegex.IsMatch(originalPhrase))
                {
                    lock (_lock)
                    {
                        _activeKind = MoogleWarpMenuKind.None;
                        _warpChoiceIndex = -1;
                        _shiftedCancelIndex = -1;
                        _originalCancelIndex = -1;
                    }
                }
                return originalPhrase;
            }

            string rewritten = TryAugmentChoicePhrase(kind, originalPhrase, ETb.sChooseMask, out int updatedMask, out bool augmented);
            if (augmented)
            {
                if (updatedMask != ETb.sChooseMask)
                {
                    ETb.sChooseMask = updatedMask;
                }
                APBootstrap.Log($"[APMoogleWarpManager] Augmented {kind} menu (TextId={dialog.TextId}, Mask={updatedMask}).");
            }
            return rewritten;
        }

        /// <summary>
        /// Cecil postfix hook target injected before all returns in <c>ETb.GetChoose()</c>.
        /// Triggers the warp when the injected option is selected and remaps the choice index
        /// returned to the FF9 script so it cleanly exits its dialog loop.
        /// </summary>
        public static int OnAfterGetChoose(int rawChoice)
        {
            try
            {
                return OnAfterGetChooseInternal(rawChoice);
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APMoogleWarpManager] OnAfterGetChoose note: {ex.Message}");
                return rawChoice;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int OnAfterGetChooseInternal(int rawChoice)
        {
            int resolved = ResolveChoiceSelection(rawChoice, out MoogleWarpAction action, out bool shouldOverride);
            if (shouldOverride)
            {
                DialogManager.SelectChoice = resolved;
                ETb.sChoose = resolved;
            }

            if (action == MoogleWarpAction.ExitFieldToWorld)
            {
                try { ETb.SndOK(); } catch { }
                try { ETb.YWindow_CloseAll(false); } catch { }
                APBootstrap.Log("[APMoogleWarpManager] Moogle/Save menu -> Exiting field map to World Map...");
                APEntranceManager.TriggerExitFieldToWorld();
            }
            else if (action == MoogleWarpAction.ResetWorldSpawn)
            {
                try { ETb.SndOK(); } catch { }
                APBootstrap.Log("[APMoogleWarpManager] World Map Moguo -> Deferring spawn reset until Moguo dismisses...");
                ScheduleDeferredWorldSpawnReset();
            }

            return resolved;
        }

        /// <summary>
        /// Pure string/bitmask helper (safe for offline tests without Unity) that augments a Save Moogle,
        /// Memoria Save Sphere, or World Map Moguo choice phrase and records active menu state.
        /// </summary>
        public static string TryAugmentChoicePhrase(
            MoogleWarpMenuKind kind,
            string originalPhrase,
            int currentChooseMask,
            out int updatedChooseMask,
            out bool augmented)
        {
            updatedChooseMask = currentChooseMask;
            augmented = false;

            if (kind == MoogleWarpMenuKind.None || string.IsNullOrEmpty(originalPhrase))
                return originalPhrase;

            Match choiceMatch = ChoiceTagRegex.Match(originalPhrase);
            if (!choiceMatch.Success)
                return originalPhrase;

            int choiceStart = choiceMatch.Index + choiceMatch.Length;
            string prefix = originalPhrase.Substring(0, choiceStart);
            string remainder = originalPhrase.Substring(choiceStart);

            // Split trailing control tags ([TIME=...], [ENDN], {End}) so choiceLines only holds actual options.
            int bodyEnd = remainder.Length;
            while (bodyEnd > 0)
            {
                Match tailMatch = TrailingControlTagRegex.Match(remainder, 0, bodyEnd);
                if (!tailMatch.Success)
                    break;
                bodyEnd = tailMatch.Index;
            }

            string choiceBody = remainder.Substring(0, bodyEnd);
            string suffix = remainder.Substring(bodyEnd);
            string[] choiceLines = choiceBody.Split(new[] { '\n' }, StringSplitOptions.None);

            if (kind == MoogleWarpMenuKind.FieldMoogle)
            {
                if ((currentChooseMask & FieldMoogleBaseMaskCheck) != FieldMoogleBaseMask)
                    return originalPhrase;

                if (choiceLines.Length != 7 || !PreChooseMaskTagRegex.IsMatch(originalPhrase))
                    return originalPhrase;

                string line5 = choiceLines[5].TrimEnd('\r');
                string leading5 = LeadingTagsAndSpaceRegex.Match(line5).Value;
                string cleanLeading5 = ColorTagRegex.Replace(leading5, "");
                choiceLines[5] = cleanLeading5 + FieldWarpLabel + (choiceLines[5].EndsWith("\r") ? "\r" : "");

                updatedChooseMask = currentChooseMask | FieldMoogleDebugBit;
                lock (_lock)
                {
                    _activeKind = MoogleWarpMenuKind.FieldMoogle;
                    _warpChoiceIndex = 5;
                    _shiftedCancelIndex = -1;
                    _originalCancelIndex = 6;
                }

                augmented = true;
                return prefix + string.Join("\n", choiceLines) + suffix;
            }

            if (kind == MoogleWarpMenuKind.MemoriaSaveSphere || kind == MoogleWarpMenuKind.WorldMapMoguo)
            {
                if (choiceLines.Length < 3)
                    return originalPhrase;

                int origCancelIndex = choiceLines.Length - 1;
                string cancelLine = choiceLines[origCancelIndex].TrimEnd('\r');
                string cancelLeading = ColorTagRegex.Replace(LeadingTagsAndSpaceRegex.Match(cancelLine).Value, "");
                string label = kind == MoogleWarpMenuKind.WorldMapMoguo ? WorldWarpLabel : FieldWarpLabel;
                string insertedLine = cancelLeading + label + (choiceLines[origCancelIndex].EndsWith("\r") ? "\r" : "");

                string[] expandedLines = new string[choiceLines.Length + 1];
                for (int i = 0; i < origCancelIndex; i++)
                    expandedLines[i] = choiceLines[i];
                expandedLines[origCancelIndex] = insertedLine;
                expandedLines[origCancelIndex + 1] = choiceLines[origCancelIndex];

                string updatedPrefix = IncrementDialogHeaderTags(prefix, label.Length + 4);
                string updatedChoiceBody = IncrementPreChooseTags(string.Join("\n", expandedLines));

                lock (_lock)
                {
                    _activeKind = kind;
                    _warpChoiceIndex = origCancelIndex;
                    _shiftedCancelIndex = origCancelIndex + 1;
                    _originalCancelIndex = origCancelIndex;
                }

                augmented = true;
                return updatedPrefix + updatedChoiceBody + suffix;
            }

            return originalPhrase;
        }

        /// <summary>
        /// Resolves a raw <c>ETb.GetChoose()</c> index against the active augmented menu state,
        /// returning the index that the FF9 script expects and outputting any warp action to execute.
        /// </summary>
        public static int ResolveChoiceSelection(
            int rawChoice,
            out MoogleWarpAction actionToTrigger,
            out bool shouldOverrideEngineChoice)
        {
            actionToTrigger = MoogleWarpAction.None;
            shouldOverrideEngineChoice = false;

            MoogleWarpMenuKind kind;
            int warpIdx;
            int shiftedCancelIdx;
            int origCancelIdx;

            lock (_lock)
            {
                if (_activeKind == MoogleWarpMenuKind.None)
                    return rawChoice;

                kind = _activeKind;
                warpIdx = _warpChoiceIndex;
                shiftedCancelIdx = _shiftedCancelIndex;
                origCancelIdx = _originalCancelIndex;
                _activeKind = MoogleWarpMenuKind.None;
                _warpChoiceIndex = -1;
                _shiftedCancelIndex = -1;
                _originalCancelIndex = -1;

                if (rawChoice == warpIdx)
                {
                    actionToTrigger = kind == MoogleWarpMenuKind.WorldMapMoguo
                        ? MoogleWarpAction.ResetWorldSpawn
                        : MoogleWarpAction.ExitFieldToWorld;
                    if (kind == MoogleWarpMenuKind.WorldMapMoguo)
                    {
                        _pendingWorldMoogleGoodbye = true;
                        _worldMoogleGoodbyeTimestamp = UtcNow();
                    }
                    shouldOverrideEngineChoice = true;
                    return origCancelIdx;
                }
            }

            if (shiftedCancelIdx >= 0 && rawChoice == shiftedCancelIdx)
            {
                shouldOverrideEngineChoice = true;
                return origCancelIdx;
            }

            return rawChoice;
        }

        /// <summary>
        /// Replaces World Map Moguo's annoyed goodbye message (textIds 49..52) once after the player
        /// selects "Return to Start", preserving the original [TIME=...] / [ENDN] tail tags.
        /// </summary>
        public static string TryConsumeWorldMoogleGoodbyePhrase(string originalPhrase)
        {
            lock (_lock)
            {
                if (!_pendingWorldMoogleGoodbye)
                    return originalPhrase;

                if ((UtcNow() - _worldMoogleGoodbyeTimestamp).TotalSeconds > 5.0)
                {
                    _pendingWorldMoogleGoodbye = false;
                    return originalPhrase;
                }

                _pendingWorldMoogleGoodbye = false;
            }

            string suffix = "[TIME=40][ENDN]";
            if (!string.IsNullOrEmpty(originalPhrase))
            {
                int timeIdx = originalPhrase.IndexOf("[TIME=", StringComparison.OrdinalIgnoreCase);
                if (timeIdx >= 0)
                {
                    suffix = originalPhrase.Substring(timeIdx);
                }
                else
                {
                    int braceTimeIdx = originalPhrase.IndexOf("{Time", StringComparison.OrdinalIgnoreCase);
                    if (braceTimeIdx >= 0)
                        suffix = originalPhrase.Substring(braceTimeIdx);
                }
            }

            return "[STRT=0,1]Returning to start, kupo!" + suffix;
        }

        private static string IncrementDialogHeaderTags(string text, int minWidth)
        {
            string result = IncrementPreChooseTags(text);

            result = StrtBracketRegex.Replace(result, m =>
            {
                if (!int.TryParse(m.Groups[1].Value, out int w) || !int.TryParse(m.Groups[2].Value, out int h))
                    return m.Value;

                int nextW = w > 0 ? Math.Max(w, minWidth) : w;
                int nextH = h > 1 ? h + 1 : h;
                return $"[STRT={nextW},{nextH}]";
            });

            result = StrtBraceRegex.Replace(result, m =>
            {
                if (!int.TryParse(m.Groups[1].Value, out int w) || !int.TryParse(m.Groups[2].Value, out int h))
                    return m.Value;

                int nextW = w > 0 ? Math.Max(w, minWidth) : w;
                int nextH = h > 1 ? h + 1 : h;
                return $"{{DialogSize {nextW},{nextH}}}";
            });

            return result;
        }

        private static string IncrementPreChooseTags(string text)
        {
            string result = PchcBracketRegex.Replace(text, m =>
            {
                if (!int.TryParse(m.Groups[1].Value, out int n))
                    return m.Value;

                if (m.Groups[2].Success && int.TryParse(m.Groups[2].Value, out int c))
                {
                    int nextC = c >= 0 ? c + 1 : c;
                    return $"[PCHC={n + 1},{nextC}]";
                }
                return $"[PCHC={n + 1}]";
            });

            result = PchcBraceRegex.Replace(result, m =>
            {
                if (!int.TryParse(m.Groups[1].Value, out int n))
                    return m.Value;

                if (m.Groups[2].Success && int.TryParse(m.Groups[2].Value, out int c))
                {
                    int nextC = c >= 0 ? c + 1 : c;
                    return $"{{PreChoose {n + 1},{nextC}}}";
                }
                return $"{{PreChoose {n + 1}}}";
            });

            return result;
        }
    }
}
