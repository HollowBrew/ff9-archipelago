using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Assets.Scripts.Common;
using UnityEngine;

namespace Memoria.Archipelago
{
    public static partial class APEngineTracer
    {
        #region Automated Field Auditor (Batch Stress-Tester)

        private const int MaxAuditFramesPerMap = 30;
        private const int MinSettleFramesAfterLoad = 3;

        private static bool _isFieldAuditRunning = false;
        private static bool _cancelFieldAuditRequested = false;
        private static int _currentAuditMapId = -1;
        private static int _currentMapErrorCount = 0;
        private static string _currentMapLastError = null;

        public static bool IsFieldAuditRunning => _isFieldAuditRunning;

        public static void RequestCancelFieldAudit()
        {
            if (_isFieldAuditRunning)
            {
                _cancelFieldAuditRequested = true;
                APBootstrap.Log("[FieldAuditor] Cancellation requested by user.");
            }
        }

        /// <summary>
        /// Blacklisted pure FMV / pre-rendered cinematic / ending cutscene maps that have no interactive field geometry or chests.
        /// </summary>
        private static readonly HashSet<int> _blacklistedFmvMapIds = new HashSet<int>
        {
            70,   // Opening-For FMV
            209,  // Prima Vista/Event (FMV)
            1660, // Brahne's Fleet/Event (FMV)
            1661, // Brahne's Fleet/Event (FMV)
            1662, // Brahne's Fleet/Event (FMV)
            2929, // last/cw mbg a (Ending FMV)
            2930, // last/cw mbg 0 (Ending FMV)
            2933, // last/cw mbg 1 (Ending FMV)
            2934, // last/cw mbg 2 (Ending FMV)
            3000, 3001, 3002, 3003, 3004, 3005, 3006, 3007, 3008, 3009, 3010, 3011, 3012 // Ending cutscene/FMV sequence
        };

        /// <summary>
        /// Returns true if the given map ID is a blacklisted pure FMV/cinematic map.
        /// </summary>
        public static bool IsBlacklistedFmvMap(int mapId)
        {
            return _blacklistedFmvMapIds.Contains(mapId);
        }

        /// <summary>
        /// Automated batch stress-tester that cycles through all 800+ FF9 field scenes under 2 minutes.
        /// Must be started on a MonoBehaviour host via APBootstrap.Instance.StartCoroutine(APEngineTracer.RunAutomatedFieldAudit()).
        /// </summary>
        public static IEnumerator RunAutomatedFieldAudit()
        {
            if (_isFieldAuditRunning)
            {
                APBootstrap.Log("[FieldAuditor] Audit is already running.");
                yield break;
            }

            _isFieldAuditRunning = true;
            _cancelFieldAuditRequested = false;

            APBootstrap.Log("[FieldAuditor] Starting automated Gaia field audit...");
            List<int> registeredMaps = APLocationMapper.GetAllUniqueMapIds();

            bool prevMusicMute = false;
            bool prevSfxMute = false;
            bool prevBypassGates = APEntranceManager.BypassGates;
            bool prevFastForward = false;
            bool hookedLog = false;
            short prevWldMapNo = 9003;
            int prevScenarioCounter = 0;
            bool hasSavedOverworldState = false;

            int testedCount = 0;
            int skippedFmvCount = 0;
            int cleanCount = 0;
            int warningCount = 0;
            int criticalCount = 0;
            float startTime = Time.realtimeSinceStartup;

            try
            {
                CapturePreAuditOverworldState(out prevWldMapNo, out prevScenarioCounter, out hasSavedOverworldState);

                // Safeguard 2: Disable Music & Sound Loading to prevent memory bloat and audio buffer under-runs
                MuteAudioForAudit(out prevMusicMute, out prevSfxMute);

                // Bypass AP entrance gates during audit so every field map loads directly
                APEntranceManager.BypassGates = true;

                // Enable fast-forward mode so scene transitions and EventEngine settle well under 2 minutes
                prevFastForward = EnableFastForwardForAudit();

                // Listen for Unity NullReferenceExceptions / Errors during scene loads
                Application.logMessageReceived += OnAuditLogMessageReceived;
                hookedLog = true;

                foreach (int mapId in registeredMaps)
                {
                    if (_cancelFieldAuditRequested)
                    {
                        APBootstrap.Log("[FieldAuditor] Audit aborted early by user.");
                        break;
                    }

                    // Safeguard 3: Blacklist pure FMV maps
                    if (IsBlacklistedFmvMap(mapId))
                    {
                        skippedFmvCount++;
                        continue;
                    }

                    testedCount++;
                    _currentAuditMapId = mapId;
                    _currentMapErrorCount = 0;
                    _currentMapLastError = null;

                    APBootstrap.Log($"[FieldAuditor] Testing Field Map {mapId} ({testedCount}/{registeredMaps.Count - skippedFmvCount})...");

                    // Keep audio buffers clear between rapid transitions
                    SilenceActiveAudio();

                    // 1. Force map transition (needFade: false avoids ~0.6s fade overhead per scene)
                    ForceTransitionToFieldMap(mapId);

                    // 2. Wait up to 30 frames (30-Frame Timeout Guard + Infinite Dialog Failsafe)
                    int settleFrames = 0;
                    bool timedOut = false;
                    bool sceneLoaded = false;

                    for (int frame = 0; frame < MaxAuditFramesPerMap; frame++)
                    {
                        yield return null;

                        if (_cancelFieldAuditRequested)
                        {
                            break;
                        }

                        if (IsFieldSceneReadyAndSettled(mapId, out bool hasBlockingDialog, out bool isCameraOrControlLocked))
                        {
                            sceneLoaded = true;
                            if (!hasBlockingDialog)
                            {
                                settleFrames++;
                                if (settleFrames >= MinSettleFramesAfterLoad)
                                {
                                    break;
                                }
                            }
                            else
                            {
                                // Proactively clear automatic text boxes so dialog-heavy rooms settle quickly
                                ForceClearDialogsAndInput();
                            }
                        }

                        if (frame == MaxAuditFramesPerMap - 1)
                        {
                            timedOut = true;
                        }
                    }

                    if (_cancelFieldAuditRequested)
                    {
                        break;
                    }

                    // 3. Inspect health of EventEngine, actors, camera, and logged exceptions
                    bool mapHasCritical = false;
                    bool mapHasWarning = false;
                    string offsetInfo = GetCurrentScriptOffsetSummary();

                    if (_currentMapErrorCount > 0)
                    {
                        mapHasCritical = true;
                        APBootstrap.Log($"[FieldAuditor] CRITICAL: Map {mapId} threw {_currentMapErrorCount} Unity error(s)/NullRef(s) | Last='{_currentMapLastError}' | {offsetInfo}");
                    }

                    InspectFieldSceneHealth(mapId, timedOut, sceneLoaded, offsetInfo, ref mapHasCritical, ref mapHasWarning);

                    if (timedOut)
                    {
                        mapHasWarning = true;
                        APBootstrap.Log($"[FieldAuditor] WARNING: Map {mapId} hit {MaxAuditFramesPerMap}-frame timeout guard (unskippable dialog/cutscene/transition lock) | {offsetInfo}. Forcing advance...");
                        ForceClearDialogsAndInput();
                        ForceAdvanceNextScene();
                    }

                    if (mapHasCritical)
                    {
                        criticalCount++;
                    }
                    else if (mapHasWarning)
                    {
                        warningCount++;
                    }
                    else
                    {
                        cleanCount++;
                    }
                }
            }
            finally
            {
                _currentAuditMapId = -1;
                if (hookedLog)
                {
                    try { Application.logMessageReceived -= OnAuditLogMessageReceived; } catch { }
                }

                RestoreFastForwardAfterAudit(prevFastForward);
                APEntranceManager.BypassGates = prevBypassGates;
                RestoreAudioAfterAudit(prevMusicMute, prevSfxMute);

                // Safe Return to Overworld: teleport back to the Gaia World Map instead of remaining on map 3100
                ReturnToOverworldAfterAudit(prevWldMapNo, prevScenarioCounter, hasSavedOverworldState);

                _isFieldAuditRunning = false;
                _cancelFieldAuditRequested = false;

                float elapsed = Time.realtimeSinceStartup - startTime;
                APBootstrap.Log($"[FieldAuditor] Audit complete in {elapsed:F1}s! Tested={testedCount}, SkippedFMV={skippedFmvCount}, Clean={cleanCount}, Warnings={warningCount}, Critical={criticalCount}. Check Archipelago.log for broken field maps.");
            }
        }

        private static void OnAuditLogMessageReceived(string condition, string stackTrace, LogType type)
        {
            if (_currentAuditMapId < 0) return;
            bool isNullRef = !string.IsNullOrEmpty(condition) && condition.IndexOf("NullReferenceException", StringComparison.OrdinalIgnoreCase) >= 0;
            if (type == LogType.Exception || type == LogType.Error || isNullRef)
            {
                _currentMapErrorCount++;
                if (string.IsNullOrEmpty(_currentMapLastError))
                {
                    _currentMapLastError = condition ?? type.ToString();
                }
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CapturePreAuditOverworldState(out short prevWldMapNo, out int prevScenarioCounter, out bool captured)
        {
            prevWldMapNo = 9003;
            prevScenarioCounter = 0;
            captured = false;
            try
            {
                if (FF9StateSystem.Common?.FF9 != null && FF9StateSystem.Common.FF9.wldMapNo >= 9000)
                {
                    prevWldMapNo = FF9StateSystem.Common.FF9.wldMapNo;
                    captured = true;
                }
                if (FF9StateSystem.EventState != null)
                {
                    prevScenarioCounter = FF9StateSystem.EventState.ScenarioCounter;
                }
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ReturnToOverworldAfterAudit(short prevWldMapNo, int prevScenarioCounter, bool hasSavedState)
        {
            try
            {
                ForceClearDialogsAndInput();
                SceneDirector.ClearFadeColor();

                short targetWorldMap = prevWldMapNo >= 9000 ? prevWldMapNo : (short)9003;
                if (FF9StateSystem.Common?.FF9 != null)
                {
                    FF9StateSystem.Common.FF9.fldMapNo = 0;
                    FF9StateSystem.Common.FF9.wldMapNo = targetWorldMap;
                }
                if (hasSavedState && FF9StateSystem.EventState != null)
                {
                    FF9StateSystem.EventState.ScenarioCounter = prevScenarioCounter;
                }

                SceneDirector sd = PersistenSingleton<SceneDirector>.Instance;
                if (sd != null && sd.IsFading)
                {
                    SceneDirector.ReplaceNow("WorldMap");
                }
                else
                {
                    SceneDirector.Replace("WorldMap", SceneTransition.FadeOutToBlack_FadeIn, true);
                }

                APBootstrap.Log($"[FieldAuditor] Returning safely to Gaia World Map {targetWorldMap}.");
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[FieldAuditor] ReturnToOverworld note: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void MuteAudioForAudit(out bool prevMusicMute, out bool prevSfxMute)
        {
            prevMusicMute = false;
            prevSfxMute = false;
            try
            {
                prevMusicMute = SoundLib.MusicIsMute;
                prevSfxMute = SoundLib.SoundEffectIsMute;
                SoundLib.StopAllSounds(true);
                SoundLib.ClearSuspendedSounds();
                SoundLib.DisableMusic();
                SoundLib.DisableSoundEffect();
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[FieldAuditor] Audio mute note: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SilenceActiveAudio()
        {
            try
            {
                SoundLib.StopAllSounds(true);
                SoundLib.ClearSuspendedSounds();
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RestoreAudioAfterAudit(bool prevMusicMute, bool prevSfxMute)
        {
            try
            {
                SoundLib.StopAllSounds(true);
                if (!prevMusicMute) SoundLib.EnableMusic();
                if (!prevSfxMute) SoundLib.EnableSoundEffect();
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool EnableFastForwardForAudit()
        {
            try
            {
                HonoBehaviorSystem hbs = HonoBehaviorSystem.Instance;
                if (hbs != null)
                {
                    bool wasFast = hbs.IsFastForwardModeActive();
                    if (!wasFast)
                    {
                        hbs.StartFastForwardMode();
                    }
                    return wasFast;
                }
            }
            catch { }
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RestoreFastForwardAfterAudit(bool wasFastForward)
        {
            try
            {
                HonoBehaviorSystem hbs = HonoBehaviorSystem.Instance;
                if (hbs != null && !wasFastForward && hbs.IsFastForwardModeActive())
                {
                    hbs.StopFastForwardMode();
                }
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ForceTransitionToFieldMap(int mapId)
        {
            try
            {
                if (FF9StateSystem.Common?.FF9 != null)
                {
                    FF9StateSystem.Common.FF9.fldMapNo = (short)mapId;
                }

                SceneDirector sd = PersistenSingleton<SceneDirector>.Instance;
                if (sd != null && sd.IsFading)
                {
                    SceneDirector.ReplaceNow("FieldMap");
                }
                else
                {
                    SceneDirector.Replace("FieldMap", SceneTransition.FadeOutToBlack_FadeIn, false);
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[FieldAuditor] CRITICAL: Map {mapId} threw exception during SceneDirector transition: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ForceAdvanceNextScene()
        {
            try
            {
                SceneDirector.ClearFadeColor();
                SceneDirector sd = PersistenSingleton<SceneDirector>.Instance;
                if (sd != null && sd.IsFading)
                {
                    SceneDirector.ReplaceNow("FieldMap");
                }
                else
                {
                    SceneDirector.Replace("FieldMap", SceneTransition.FadeOutToBlack_FadeIn, false);
                }
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool IsFieldSceneReadyAndSettled(int expectedMapId, out bool hasBlockingDialog, out bool isCameraOrControlLocked)
        {
            hasBlockingDialog = false;
            isCameraOrControlLocked = false;
            try
            {
                SceneDirector sd = PersistenSingleton<SceneDirector>.Instance;
                if (sd != null && sd.IsFading)
                {
                    return false;
                }

                if (FF9StateSystem.Common?.FF9 == null || FF9StateSystem.Common.FF9.fldMapNo != expectedMapId)
                {
                    return false;
                }

                EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                if (ee == null || ee.gCur == null)
                {
                    return false;
                }

                DialogManager dm = Singleton<DialogManager>.Instance;
                if (dm != null)
                {
                    if (dm.IsDialogNeedControl() || dm.GetChoiceDialog() != null || dm.GetOverlayDialog() != null)
                    {
                        hasBlockingDialog = true;
                    }
                }

                EventContext ctx = GetEventContext(ee);
                if (ctx != null && ctx.usercontrol == 0)
                {
                    isCameraOrControlLocked = true;
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ForceClearDialogsAndInput()
        {
            try
            {
                DialogManager dm = Singleton<DialogManager>.Instance;
                if (dm != null)
                {
                    dm.CloseAll(false);
                }
            }
            catch { }

            try
            {
                ETb.YWindow_CloseAll(false);
            }
            catch { }

            try
            {
                EventInput.ClearPadMask();
            }
            catch { }

            try
            {
                if (!MBG.IsNull && Singleton<MBG>.Instance != null)
                {
                    Singleton<MBG>.Instance.Stop();
                }
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string GetCurrentScriptOffsetSummary()
        {
            try
            {
                EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                if (ee == null) return "ee=null";

                Obj obj = ee.gCur ?? ee.gExec;
                if (obj == null) return "gCur=null, gExec=null";

                return $"SID={obj.sid}, UID={obj.uid}, IP=0x{obj.ip:X4} ({obj.ip}), State={obj.state}";
            }
            catch
            {
                return "offset=unavailable";
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void InspectFieldSceneHealth(int mapId, bool timedOut, bool sceneLoaded, string offsetInfo, ref bool hasCritical, ref bool hasWarning)
        {
            try
            {
                EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                if (ee == null || ee.gCur == null)
                {
                    hasWarning = true;
                    APBootstrap.Log($"[FieldAuditor] WARNING: Map {mapId} failed to initialize actors/EventEngine | {offsetInfo}");
                    return;
                }

                if (!sceneLoaded)
                {
                    hasWarning = true;
                    int actualMap = FF9StateSystem.Common?.FF9?.fldMapNo ?? -1;
                    APBootstrap.Log($"[FieldAuditor] WARNING: Map {mapId} did not settle on expected map (current fldMapNo={actualMap}) | {offsetInfo}");
                }

                // Count active objects via ObjList traversal (EventEngine.GetActiveObjList())
                int actorCount = 0;
                int dormantStoryActors = 0;
                ObjList listNode = ee.GetActiveObjList();
                int guard = 0;
                while (listNode != null && guard < 256)
                {
                    guard++;
                    Obj obj = listNode.obj;
                    if (obj != null)
                    {
                        actorCount++;
                        if (obj is Actor actor && actor.model != ushort.MaxValue && actor.go == null && actor.state != EventEngine.stateNew)
                        {
                            dormantStoryActors++;
                            APBootstrap.Log($"[FieldAuditor] INFO: Map {mapId} has dormant/uninitialized story actor (SID={actor.sid}, UID={actor.uid}, Model={actor.model}, State={actor.state}) | ScriptOffset=({offsetInfo})");
                        }
                    }
                    listNode = listNode.next;
                }

                // Inspect FieldMap and Camera state
                FieldMap fm = ee.fieldmap;
                if (fm == null)
                {
                    hasWarning = true;
                    APBootstrap.Log($"[FieldAuditor] WARNING: Map {mapId} EventEngine.fieldmap is null | {offsetInfo}");
                }
                else
                {
                    if (fm.mainCamera == null)
                    {
                        hasWarning = true;
                        APBootstrap.Log($"[FieldAuditor] WARNING: Map {mapId} mainCamera is null (camera failed to initialize) | {offsetInfo}");
                    }

                    EventContext ctx = GetEventContext(ee);
                    if (timedOut && ctx != null && ctx.usercontrol == 0)
                    {
                        hasWarning = true;
                        APBootstrap.Log($"[FieldAuditor] WARNING: Map {mapId} camera/control locked (usercontrol=0, camIdx={fm.camIdx}, flags={fm.flags}) | {offsetInfo}");
                    }
                }

                if (!hasCritical && !hasWarning && !timedOut)
                {
                    APBootstrap.Log($"[FieldAuditor] Map {mapId} initialized cleanly. Actors={actorCount}, Dormant={dormantStoryActors} | {offsetInfo}");
                }
            }
            catch (Exception ex)
            {
                hasCritical = true;
                APBootstrap.Log($"[FieldAuditor] CRITICAL: Map {mapId} health inspection threw {ex.GetType().Name}: {ex.Message} | {offsetInfo}");
            }
        }

        #endregion

    }
}
