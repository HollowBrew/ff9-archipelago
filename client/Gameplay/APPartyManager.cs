using System;
using System.Collections.Generic;
using Assets.Scripts.Common;
using Memoria.Data;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Protects the Archipelago party lineup against story script hijacking via
    /// Mono.Cecil IL detours on ff9play party mutation methods and field-settle enforcement.
    /// </summary>
    public static partial class APPartyManager
    {
        public static CharacterId[] SavedParty { get; private set; } = new CharacterId[4]
        {
            CharacterId.Zidane,
            CharacterId.NONE,
            CharacterId.NONE,
            CharacterId.NONE
        };

        public static bool IsPartyRestorationSuspended { get; set; } = false;

        /// <summary>
        /// Optional FF9StateGlobal override for offline unit testing without Unity runtime.
        /// </summary>
        public static FF9StateGlobal TestStateOverride { get; set; } = null;

        /// <summary>
        /// Optional user-control override for offline unit testing without Unity runtime.
        /// </summary>
        public static bool? TestUserControlOverride { get; set; } = null;

        /// <summary>
        /// Optional field/battle/scenario overrides for offline unit testing of scripted story sequences.
        /// </summary>
        public static int? TestFieldMapOverride { get; set; } = null;
        public static int? TestScenarioCounterOverride { get; set; } = null;
        public static int? TestBattleMapOverride { get; set; } = null;
        public static bool? TestInPartyMenuOverride { get; set; } = null;
        public static byte[] TestEventGlobalOverride { get; set; } = null;

        private static int GetCurrentFieldMapNo(FF9StateGlobal ff9)
        {
            if (TestFieldMapOverride.HasValue)
                return TestFieldMapOverride.Value;

            try { return ff9?.fldMapNo ?? 0; } catch { return 0; }
        }

        private static int GetCurrentBattleMapNo(FF9StateGlobal ff9)
        {
            if (TestBattleMapOverride.HasValue)
                return TestBattleMapOverride.Value;

            try { return ff9?.btlMapNo ?? 0; } catch { return 0; }
        }

        private static int GetCurrentScenarioCounter()
        {
            if (TestScenarioCounterOverride.HasValue)
                return TestScenarioCounterOverride.Value;

            try { return FF9StateSystem.EventState?.ScenarioCounter ?? 0; } catch { return 0; }
        }

        internal static FF9StateGlobal GetFF9State()
        {
            if (TestStateOverride != null)
                return TestStateOverride;

            try
            {
                return FF9StateSystem.Common?.FF9;
            }
            catch
            {
                return null;
            }
        }

        internal static bool HasUserControl()
        {
            if (TestUserControlOverride.HasValue)
                return TestUserControlOverride.Value;

            if (TestStateOverride != null)
                return TestStateOverride.btlMapNo == 0;

            try
            {
                FF9StateGlobal ff9 = FF9StateSystem.Common?.FF9;
                if (ff9 != null && ff9.btlMapNo != 0)
                    return false;

                EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                if (ee == null || ee.gMode == EventEngine.modeBattle)
                    return false;

                return ee.GetUserControl();
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Snapshots the current active party slots into SavedParty,
        /// only when the player has control (not during a cutscene script).
        /// </summary>
        public static void RecordPlayerParty()
        {
            RecordPlayerParty(false);
        }

        /// <summary>
        /// Snapshots the current active party slots into SavedParty.
        /// When force is false, only captures if the player has control (not during a cutscene).
        /// </summary>
        public static void RecordPlayerParty(bool force)
        {
            // Only capture the intended party if we are NOT in a cutscene!
            if (!force && !HasUserControl()) return;

            PLAYER[] members = GetFF9State()?.party?.member;
            if (members == null) return;

            for (int i = 0; i < 4 && i < members.Length; i++)
            {
                SavedParty[i] = (members[i]?.info != null) ? members[i].info.slot_no : CharacterId.NONE;
            }
        }

        /// <summary>
        /// Returns true if any active party slot (0..3) currently holds a non-null PLAYER.
        /// </summary>
        public static bool HasAnyActivePartyMember(PLAYER[] members)
        {
            if (members == null) return false;
            for (int i = 0; i < 4 && i < members.Length; i++)
            {
                if (members[i] != null)
                    return true;
            }
            return false;
        }

        private static CharacterId GetFallbackLeaderId()
        {
            if (SavedParty != null && SavedParty.Length > 0 && SavedParty[0] != CharacterId.NONE)
            {
                if (APReceiver.Instance == null || APReceiver.Instance.IsCharacterRecruited(SavedParty[0]))
                    return SavedParty[0];
            }
            return CharacterId.Zidane;
        }

        private static bool AssignFallbackLeader(FF9StateGlobal ff9)
        {
            PLAYER[] members = ff9?.party?.member;
            if (members == null || members.Length == 0) return false;

            CharacterId leaderId = GetFallbackLeaderId();
            PLAYER leader = ff9.GetPlayer(leaderId);
            if (leader == null && leaderId != CharacterId.Zidane)
            {
                leaderId = CharacterId.Zidane;
                leader = ff9.GetPlayer(leaderId);
            }
            if (leader == null) return false;

            if (leader.info != null)
            {
                leader.info.party = 1;
            }

            for (int i = 1; i < 4 && i < members.Length; i++)
            {
                if (members[i]?.info != null && members[i].info.slot_no == leaderId)
                {
                    members[i] = null;
                }
            }

            members[0] = leader;
            APBootstrap.Log($"[APPartyManager] Assigned fallback leader {leaderId} to party slot 0 to prevent empty party.");
            return true;
        }

        /// <summary>
        /// Temporarily bypasses the cutscene/battle script lock for authoritative mod calls
        /// (New Game setup, AP character recruitment, EnforceCleanPartyState).
        /// </summary>
        public static bool AllowAuthoritativePartyChange { get; set; } = false;

        internal static bool IsInPartyMenu()
        {
            if (TestInPartyMenuOverride.HasValue)
                return TestInPartyMenuOverride.Value;

            if (TestStateOverride != null)
                return false;

            try
            {
                return UIManager.Instance != null && UIManager.Instance.State == UIManager.UIState.PartySetting;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Authoritatively assigns a party slot, bypassing cutscene/battle script locks.
        /// </summary>
        public static void SetPartyAuthoritative(int slot, CharacterId charId)
        {
            bool prev = AllowAuthoritativePartyChange;
            AllowAuthoritativePartyChange = true;
            try
            {
                Detour_FF9Play_SetParty(slot, charId);
            }
            finally
            {
                AllowAuthoritativePartyChange = prev;
            }
        }

        /// <summary>
        /// Cecil detour for ff9play.FF9Play_SetParty(int slot, CharacterId charId).
        /// Replaces the vanilla method body.
        /// </summary>
        public static void Detour_FF9Play_SetParty(int slot, CharacterId charId)
        {
            if (slot < 0 || slot >= 4) return;

            FF9StateGlobal ff9 = GetFF9State();
            bool inYouAreNotAlone = IsYouAreNotAloneActive(ff9);
            bool inPartyMenu = IsInPartyMenu();
            bool isAuthorized = AllowAuthoritativePartyChange || HasUserControl() || inPartyMenu;

            if (charId != CharacterId.NONE)
            {
                if (APReceiver.Instance != null && !APReceiver.Instance.IsCharacterRecruited(charId))
                {
                    APBootstrap.Log($"[APPartyManager] Suppressed unrecruited character {charId} from being forced into party slot {slot}.");
                    if (ff9?.party?.member != null && !HasAnyActivePartyMember(ff9.party.member))
                    {
                        AssignFallbackLeader(ff9);
                    }
                    return;
                }
            }

            if (ff9?.party?.member == null) return;

            if (!isAuthorized)
            {
                PLAYER existing = ff9.party.member[slot];
                if (existing?.info != null)
                {
                    CharacterId existingId = existing.info.slot_no;
                    bool existingRecruited = (APReceiver.Instance == null || APReceiver.Instance.IsCharacterRecruited(existingId));
                    if (existingRecruited && (charId == CharacterId.NONE || existingId != charId))
                    {
                        APBootstrap.Log($"[APPartyManager] Suppressed script party change in slot {slot} ({existingId} -> {charId}) without user control.");
                        return;
                    }
                }
                else if (charId != CharacterId.NONE && (inYouAreNotAlone || HasAnySavedPartyMember()) && !IsInSavedParty(charId))
                {
                    APBootstrap.Log($"[APPartyManager] Suppressed script injection of {charId} into empty slot {slot} without user control.");
                    return;
                }
            }

            if (charId == CharacterId.NONE)
            {
                ff9.party.member[slot] = null;
                if (inPartyMenu && SavedParty != null && slot < SavedParty.Length)
                {
                    SavedParty[slot] = CharacterId.NONE;
                }
                if (!HasAnyActivePartyMember(ff9.party.member))
                {
                    if (AssignFallbackLeader(ff9) && inPartyMenu && SavedParty != null && SavedParty.Length > 0)
                    {
                        SavedParty[0] = (ff9.party.member[0]?.info != null) ? ff9.party.member[0].info.slot_no : CharacterId.NONE;
                    }
                }
                return;
            }

            for (int i = 0; i < 4 && i < ff9.party.member.Length; i++)
            {
                if (i != slot && ff9.party.member[i]?.info != null && ff9.party.member[i].info.slot_no == charId)
                {
                    APBootstrap.Log($"[APPartyManager] Clearing duplicate {charId} from slot {i} before assigning slot {slot}.");
                    ff9.party.member[i] = null;
                    if (inPartyMenu && SavedParty != null && i < SavedParty.Length)
                    {
                        SavedParty[i] = CharacterId.NONE;
                    }
                }
            }

            PLAYER player = ff9.GetPlayer(charId);
            if (player != null)
            {
                Detour_FF9Play_Add(player);
            }
            ff9.party.member[slot] = player;
            if (inPartyMenu && SavedParty != null && slot < SavedParty.Length)
            {
                SavedParty[slot] = (player?.info != null) ? player.info.slot_no : CharacterId.NONE;
            }

            if (!HasAnyActivePartyMember(ff9.party.member))
            {
                if (AssignFallbackLeader(ff9) && inPartyMenu && SavedParty != null && SavedParty.Length > 0)
                {
                    SavedParty[0] = (ff9.party.member[0]?.info != null) ? ff9.party.member[0].info.slot_no : CharacterId.NONE;
                }
            }
        }

        /// <summary>
        /// Cecil detour for ff9play.FF9Play_Add(PLAYER player).
        /// Replaces the vanilla method body.
        /// </summary>
        public static void Detour_FF9Play_Add(PLAYER player)
        {
            if (player == null) return;

            if (player.info != null)
            {
                CharacterId charId = player.info.slot_no;
                if (APReceiver.Instance != null && !APReceiver.Instance.IsCharacterRecruited(charId))
                {
                    APBootstrap.Log($"[APPartyManager] Suppressed unrecruited character {charId} from FF9Play_Add.");
                    return;
                }

                FF9StateGlobal ff9 = GetFF9State();
                if (IsYouAreNotAloneActive(ff9)
                    && !AllowAuthoritativePartyChange
                    && !HasUserControl()
                    && !IsInPartyMenu()
                    && !IsInSavedParty(charId))
                {
                    APBootstrap.Log($"[APPartyManager] Suppressed Pandemonium script FF9Play_Add for {charId} to preserve player's active party.");
                    return;
                }

                player.info.party = 1;
            }
        }

        /// <summary>
        /// Cecil detour for ff9play.FF9Play_Delete(PLAYER player).
        /// Prevents story scripts (e.g. Evil Forest map 206) from deleting recruited characters
        /// from either the active party or the reserve roster.
        /// </summary>
        public static void Detour_FF9Play_Delete(PLAYER player)
        {
            if (player == null) return;

            if (player.info != null)
            {
                CharacterId charId = player.info.slot_no;
                if (APReceiver.Instance == null || APReceiver.Instance.IsCharacterRecruited(charId))
                {
                    player.info.party = 1;
                    APBootstrap.Log($"[APPartyManager] Suppressed FF9Play_Delete for recruited character {charId}.");
                    return;
                }

                player.info.party = 0;
            }

            FF9StateGlobal ff9 = GetFF9State();
            if (ff9?.party?.member != null)
            {
                for (int i = 0; i < 4 && i < ff9.party.member.Length; i++)
                {
                    if (ff9.party.member[i] == player)
                    {
                        ff9.party.member[i] = null;
                    }
                }

                if (!HasAnyActivePartyMember(ff9.party.member))
                {
                    AssignFallbackLeader(ff9);
                }
            }
        }

        /// <summary>
        /// Cecil prefix filter for ff9play.FF9Play_Change(PLAYER play, bool update_lv, EquipmentSetId equipSetId).
        /// Suppresses story-script SetCharacterData equipment resets (all 33 vanilla recruitment-room calls where
        /// equipSetId != NONE) so field scripts never overwrite equipped gear or trigger FF9Item_Add unequip side effects.
        /// </summary>
        public static EquipmentSetId FilterFF9PlayChangeEquipSet(PLAYER play, EquipmentSetId equipSetId)
        {
            if (equipSetId == EquipmentSetId.NONE || AllowAuthoritativePartyChange)
                return equipSetId;

            CharacterId charId = play?.info != null ? play.info.slot_no : CharacterId.NONE;
            APBootstrap.Log($"[APPartyManager] Suppressed FF9Play_Change equipment reset ({equipSetId}) for {charId}.");
            return EquipmentSetId.NONE;
        }

        private static bool HasAnySavedPartyMember()
        {
            if (SavedParty == null)
                return false;

            for (int i = 0; i < SavedParty.Length; i++)
            {
                if (SavedParty[i] != CharacterId.NONE)
                    return true;
            }
            return false;
        }

        private static bool IsInSavedParty(CharacterId charId)
        {
            if (charId == CharacterId.NONE || SavedParty == null)
                return false;

            for (int i = 0; i < SavedParty.Length; i++)
            {
                if (SavedParty[i] == charId)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Guarantees at least one valid, recruited party leader exists in slot 0 before battle initialization,
        /// and keeps Pandemonium gauntlet units visible when the player brings their custom recruited party.
        /// </summary>
        public static void EnsureBattlePartyReady()
        {
            try
            {
                EnforceCleanPartyState();
                RestoreStagePlayCharacterPresets(force: false);
                ClearGarnetStoryDebuffFlags();

                FF9StateGlobal ff9 = GetFF9State();
                PLAYER[] members = ff9?.party?.member;
                if (members == null || members.Length == 0) return;

                bool slot0Valid = members[0]?.info != null &&
                    (APReceiver.Instance == null || APReceiver.Instance.IsCharacterRecruited(members[0].info.slot_no));

                if (!slot0Valid)
                {
                    AssignFallbackLeader(ff9);
                }
                else if (members[0].info.party == 0)
                {
                    members[0].info.party = 1;
                }

                if (IsYouAreNotAloneActive(ff9))
                {
                    EnsureYouAreNotAloneBattleUnitsVisible(ff9);
                }

                APEnemyScalingManager.ApplyBattleScalingIfNeeded();
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APPartyManager] EnsureBattlePartyReady note: {ex.Message}");
            }
        }

        /// <summary>
        /// Restores player party integrity and strips unrecruited characters after cutscenes settle.
        /// </summary>
        public static void EnforceCleanPartyState()
        {
            if (IsPartyRestorationSuspended || IsInPartyMenu()) return;

            FF9StateGlobal ff9 = GetFF9State();
            PLAYER[] members = ff9?.party?.member;
            if (members == null) return;

            bool modified = false;

            // 1. Purge unrecruited characters and duplicate clones across active party slots (0..3)
            var seenCharacters = new HashSet<CharacterId>();
            for (int i = 0; i < 4 && i < members.Length; i++)
            {
                if (members[i]?.info != null)
                {
                    CharacterId cid = members[i].info.slot_no;
                    if (APReceiver.Instance != null && !APReceiver.Instance.IsCharacterRecruited(cid))
                    {
                        APBootstrap.Log($"[APPartyManager] Purging unrecruited character {cid} from slot {i}.");
                        members[i].info.party = 0;
                        SetPartyAuthoritative(i, CharacterId.NONE);
                        modified = true;
                    }
                    else if (!seenCharacters.Add(cid))
                    {
                        APBootstrap.Log($"[APPartyManager] Purging duplicate character clone {cid} from slot {i}.");
                        members[i] = null;
                        modified = true;
                    }
                }
            }

            // Strip unrecruited reserve characters and restore recruited reserve characters (info.party = 1)
            if (ff9.player != null && APReceiver.Instance != null)
            {
                foreach (PLAYER p in ff9.player.Values)
                {
                    if (p?.info == null) continue;

                    bool isRecruited = APReceiver.Instance.IsCharacterRecruited(p.info.slot_no);
                    if (!isRecruited && p.info.party != 0)
                    {
                        APBootstrap.Log($"[APPartyManager] Stripping unrecruited reserve character {p.info.slot_no}.");
                        p.info.party = 0;
                        modified = true;
                    }
                    else if (isRecruited && p.info.party == 0)
                    {
                        APBootstrap.Log($"[APPartyManager] Restoring recruited reserve character {p.info.slot_no} (info.party = 1).");
                        p.info.party = 1;
                        modified = true;
                    }
                }
            }

            // 2. Force-restore all 4 active party slots from SavedParty if they differ and the character is recruited
            // (including during Pandemonium's "You're Not Alone!" sequence so the player's active recruited party is preserved)
            bool hasSavedParty = HasAnySavedPartyMember();
            for (int i = 0; i < 4 && i < members.Length; i++)
            {
                CharacterId targetId = (SavedParty != null && i < SavedParty.Length) ? SavedParty[i] : CharacterId.NONE;
                if (targetId == CharacterId.NONE)
                {
                    if (hasSavedParty && members[i] != null)
                    {
                        APBootstrap.Log($"[APPartyManager] Clearing unrequested slot {i} ({members[i].info?.slot_no}) to match SavedParty.");
                        members[i] = null;
                        modified = true;
                    }
                    continue;
                }

                if (APReceiver.Instance != null && !APReceiver.Instance.IsCharacterRecruited(targetId))
                    continue;

                CharacterId currentId = (members[i]?.info != null) ? members[i].info.slot_no : CharacterId.NONE;
                if (currentId != targetId)
                {
                    if (ff9.GetPlayer(targetId) != null)
                    {
                        APBootstrap.Log($"[APPartyManager] Restoring recruited character {targetId} to party slot {i} from SavedParty.");
                        SetPartyAuthoritative(i, targetId);
                        modified = true;
                    }
                }
            }

            // 3. Ensure slot 0 has at least one valid leader
            if (members[0] == null)
            {
                if (AssignFallbackLeader(ff9))
                {
                    modified = true;
                }
            }

            RestoreStagePlayCharacterPresets(force: false);
            ClearGarnetStoryDebuffFlags();

            if (modified)
            {
                RecordPlayerParty();
                RefreshEnginePartyUID();
            }
        }

        private static readonly System.Reflection.FieldInfo EventEngineContextField =
            typeof(EventEngine).GetField("_context", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        private static readonly System.Reflection.FieldInfo EventEngineLastIPField =
            typeof(EventEngine).GetField("_lastIP", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        private static object _emptyPartySlotLookupObj = null;
        private static int _emptyPartySlotLookupIP = -1;
        private static int _emptyPartySlotLookupUid = -1;
        private static int _lastLoggedEmptyPartySlotMap = -1;
        private static int _lastLoggedEmptyPartySlotIP = -1;
        private static int _lastLoggedEmptyPartySlotUid = -1;

        /// <summary>
        /// Returns true when <paramref name="uid"/> targets a party slot (251..254) whose resolved
        /// <paramref name="partyUID"/> entry is unassigned (&lt; 0).
        /// </summary>
        public static bool IsEmptyPartySlotUid(int uid, int[] partyUID)
        {
            if (uid < 251 || uid > 254 || partyUID == null)
                return false;

            int slotIndex = uid - 251;
            return slotIndex < partyUID.Length && partyUID[slotIndex] < 0;
        }

        /// <summary>
        /// Clears the pending empty party-slot lookup state recorded by <see cref="OnBeforeGetObjByUID"/>.
        /// </summary>
        public static void ResetEmptyPartySlotLookup()
        {
            _emptyPartySlotLookupObj = null;
            _emptyPartySlotLookupIP = -1;
            _emptyPartySlotLookupUid = -1;
        }

        /// <summary>
        /// Records a field-script lookup targeting an empty party slot (251..254) at the current
        /// <paramref name="execObj"/> and bytecode <paramref name="lastIP"/>, or clears any prior lookup.
        /// </summary>
        public static void RecordPartySlotLookup(object execObj, int lastIP, int uid, int[] partyUID)
        {
            if (execObj != null && IsEmptyPartySlotUid(uid, partyUID))
            {
                _emptyPartySlotLookupObj = execObj;
                _emptyPartySlotLookupIP = lastIP;
                _emptyPartySlotLookupUid = uid;
                return;
            }

            ResetEmptyPartySlotLookup();
        }

        /// <summary>
        /// Consumes and clears the recorded empty party-slot lookup, returning true when
        /// <paramref name="targetObj"/> is null for the exact same <paramref name="execObj"/> and <paramref name="lastIP"/>.
        /// </summary>
        public static bool ConsumeEmptyPartySlotBypass(object execObj, int lastIP, object targetObj, out int bypassedUid)
        {
            bool matched = targetObj == null
                && execObj != null
                && ReferenceEquals(execObj, _emptyPartySlotLookupObj)
                && lastIP == _emptyPartySlotLookupIP;

            bypassedUid = matched ? _emptyPartySlotLookupUid : -1;
            ResetEmptyPartySlotLookup();
            return matched;
        }

        /// <summary>
        /// Prefix hook for EventEngine.GetObjByUID(int uid, int modIndex) that tracks when an opcode
        /// resolves an unassigned party slot (251..254) so REQSW/REQEW do not spin forever in stay().
        /// </summary>
        public static void OnBeforeGetObjByUID(EventEngine ee, int uid)
        {
            if (uid < 251 || uid > 254 || ee == null)
            {
                ResetEmptyPartySlotLookup();
                return;
            }

            try
            {
                EventContext ctx = EventEngineContextField != null ? EventEngineContextField.GetValue(ee) as EventContext : null;
                int lastIP = EventEngineLastIPField != null ? (int)EventEngineLastIPField.GetValue(ee) : -1;
                RecordPartySlotLookup(ee.gExec, lastIP, uid, ctx != null ? ctx.partyUID : null);
            }
            catch
            {
                ResetEmptyPartySlotLookup();
            }
        }

        /// <summary>
        /// Prefix hook for EventEngine.requestAcceptable(Obj p, int lv).
        /// Returns true when p is null specifically because the current instruction looked up an
        /// unassigned party slot (251..254), letting EventEngine.Request(null, ...) return false and advance.
        /// </summary>
        public static bool ShouldBypassEmptyPartySlotRequest(EventEngine ee, Obj p)
        {
            if (p != null || _emptyPartySlotLookupObj == null || ee == null)
            {
                ResetEmptyPartySlotLookup();
                return false;
            }

            try
            {
                int lastIP = EventEngineLastIPField != null ? (int)EventEngineLastIPField.GetValue(ee) : -1;
                int bypassedUid;
                if (!ConsumeEmptyPartySlotBypass(ee.gExec, lastIP, p, out bypassedUid))
                    return false;

                int fldMapNo = 0;
                try { fldMapNo = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0; } catch { }

                if (_lastLoggedEmptyPartySlotMap != fldMapNo
                    || _lastLoggedEmptyPartySlotIP != lastIP
                    || _lastLoggedEmptyPartySlotUid != bypassedUid)
                {
                    _lastLoggedEmptyPartySlotMap = fldMapNo;
                    _lastLoggedEmptyPartySlotIP = lastIP;
                    _lastLoggedEmptyPartySlotUid = bypassedUid;
                    APBootstrap.Log($"[APPartyManager] Bypassed empty party-slot wait on Map {fldMapNo} (uid={bypassedUid}, ip={lastIP}).");
                }

                return true;
            }
            catch
            {
                ResetEmptyPartySlotLookup();
                return false;
            }
        }

        /// <summary>
        /// Postfix hook for EventEngine.SetupPartyUID().
        /// In Desert Palace, SetupPartyUID's hardcoded [Zidane, Eiko, Steiner, Vivi, Freya, ...] priority
        /// would assign Zidane to Team Character 1 (251) even when another leader is in slot 0.
        /// Swapping partyUID[0] with a candle-capable leader lets Zidane stay in the active party
        /// without breaking Desert Palace candles.
        /// </summary>
        public static void OnPostSetupPartyUID(EventEngine ee)
        {
            if (ee == null || EventEngineContextField == null)
                return;

            try
            {
                int fldMapNo = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;
                if (!APEntranceManager.IsDesertPalaceFieldMap(fldMapNo))
                    return;

                EventContext ctx = EventEngineContextField.GetValue(ee) as EventContext;
                if (ctx?.partyUID == null || ctx.eventPartyMember == null)
                    return;

                if (ctx.eventPartyMember.Length < 4 || ctx.partyUID.Length < 4)
                    return;

                if (ctx.eventPartyMember[0] != CharacterId.Zidane)
                    return;

                for (int i = 1; i < 4; i++)
                {
                    if (IsDesertPalaceCandleLeader(ctx.eventPartyMember[i]))
                    {
                        int tmpUid = ctx.partyUID[0];
                        ctx.partyUID[0] = ctx.partyUID[i];
                        ctx.partyUID[i] = tmpUid;

                        CharacterId tmpChar = ctx.eventPartyMember[0];
                        ctx.eventPartyMember[0] = ctx.eventPartyMember[i];
                        ctx.eventPartyMember[i] = tmpChar;
                        return;
                    }
                }
            }
            catch { }
        }

        /// <summary>
        /// Refreshes EventEngine's party UID mapping (Team Character 1..4 / object 251..254)
        /// and BattleAchievement party state after programmatic party slot changes.
        /// </summary>
        public static void RefreshEnginePartyUID()
        {
            try
            {
                BattleAchievement.UpdateParty();
                EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                if (ee != null)
                {
                    var mi = typeof(EventEngine).GetMethod("SetupPartyUID", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    if (mi != null)
                        mi.Invoke(ee, null);
                }
            }
            catch { }
        }

    }
}
