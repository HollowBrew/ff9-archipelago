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
        #region Automated Battle Auditor (Batch Formation & AI Stress-Tester)

        private const int MaxBattleAuditId = 964;
        private const int MaxBattleAuditFrames = 60;
        private const int MinBattleSettleFrames = 15;
        private const int MaxBounceFrames = 15;
        private const short BattleBounceFieldMapNo = 50;

        private static bool _cancelBattleAuditRequested = false;
        private static int _currentBattleAuditId = -1;
        private static int _currentBattleErrorCount = 0;
        private static string _currentBattleLastError = null;

        public static bool IsBattleAuditRunning { get; private set; }

        public static void RequestCancelBattleAudit()
        {
            if (IsBattleAuditRunning)
            {
                _cancelBattleAuditRequested = true;
                APBootstrap.Log("[BattleAuditor] Cancellation requested by user.");
            }
        }

        private sealed class BattleAuditSaveSnapshot
        {
            public bool Captured;
            public uint Gil;
            public Dictionary<Memoria.Data.CharacterId, uint> Exp = new Dictionary<Memoria.Data.CharacterId, uint>();
            public Dictionary<Memoria.Data.CharacterId, byte> Level = new Dictionary<Memoria.Data.CharacterId, byte>();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static BattleAuditSaveSnapshot CaptureBattleAuditSaveState()
        {
            var snap = new BattleAuditSaveSnapshot();
            try
            {
                FF9StateGlobal ff9 = FF9StateSystem.Common?.FF9;
                if (ff9 == null) return snap;
                snap.Gil = ff9.party.gil;
                if (ff9.player != null)
                {
                    foreach (var kv in ff9.player)
                    {
                        if (kv.Value == null) continue;
                        snap.Exp[kv.Key] = kv.Value.exp;
                        snap.Level[kv.Key] = kv.Value.level;
                    }
                }
                snap.Captured = true;
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[BattleAuditor] Save snapshot note: {ex.Message}");
            }
            return snap;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RestoreBattleAuditSaveState(BattleAuditSaveSnapshot snap)
        {
            if (snap == null || !snap.Captured) return;
            try
            {
                FF9StateGlobal ff9 = FF9StateSystem.Common?.FF9;
                if (ff9 == null) return;
                ff9.party.gil = snap.Gil;
                if (ff9.player != null)
                {
                    foreach (var kv in ff9.player)
                    {
                        if (kv.Value == null) continue;
                        uint exp;
                        byte level;
                        if (snap.Exp.TryGetValue(kv.Key, out exp)) kv.Value.exp = exp;
                        if (snap.Level.TryGetValue(kv.Key, out level)) kv.Value.level = level;
                    }
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[BattleAuditor] Save restore note: {ex.Message}");
            }
        }

        /// <summary>
        /// Reads FF9BattleDB.SceneData (scene name -> battle id) via reflection and returns entries sorted by battle id.
        /// Falls back to 0..964 with generic names if the table is unavailable.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static List<KeyValuePair<int, string>> GetAllCanonicalBattleScenes()
        {
            var result = new List<KeyValuePair<int, string>>();
            try
            {
                Type dbType = Type.GetType("FF9BattleDB, Assembly-CSharp");
                object table = dbType?.GetField("SceneData", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                var seen = new HashSet<int>();

                IEnumerable entries = table as IDictionary;
                if (entries == null) entries = table as IEnumerable;
                if (entries != null)
                {
                    foreach (object entry in entries)
                    {
                        object k, v;
                        if (entry is DictionaryEntry)
                        {
                            k = ((DictionaryEntry)entry).Key;
                            v = ((DictionaryEntry)entry).Value;
                        }
                        else
                        {
                            Type et = entry.GetType();
                            k = et.GetProperty("Key")?.GetValue(entry, null);
                            v = et.GetProperty("Value")?.GetValue(entry, null);
                        }

                        int id;
                        string name;
                        if (k is int && v is string) { id = (int)k; name = (string)v; }
                        else if (k is string && v is int) { id = (int)v; name = (string)k; }
                        else continue;

                        if (id >= 0 && id <= MaxBattleAuditId && seen.Add(id))
                            result.Add(new KeyValuePair<int, string>(id, name));
                    }
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[BattleAuditor] SceneData read note: {ex.Message}");
                result.Clear();
            }

            if (result.Count == 0)
            {
                APBootstrap.Log("[BattleAuditor] FF9BattleDB.SceneData unavailable; falling back to iterating 0..964 without skipping.");
                for (int i = 0; i <= MaxBattleAuditId; i++)
                    result.Add(new KeyValuePair<int, string>(i, "Unknown"));
                return result;
            }

            result.Sort((a, b) => a.Key.CompareTo(b.Key));
            return result;
        }

        private static void OnBattleAuditLogMessageReceived(string condition, string stackTrace, LogType type)
        {
            if (_currentBattleAuditId < 0) return;
            bool isNullRef = !string.IsNullOrEmpty(condition) && condition.IndexOf("NullReferenceException", StringComparison.OrdinalIgnoreCase) >= 0;
            if (type == LogType.Exception || type == LogType.Error || isNullRef)
            {
                _currentBattleErrorCount++;
                if (string.IsNullOrEmpty(_currentBattleLastError))
                {
                    string firstStackLine = null;
                    if (!string.IsNullOrEmpty(stackTrace))
                    {
                        foreach (string line in stackTrace.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            if (!string.IsNullOrEmpty(line.Trim())) { firstStackLine = line.Trim(); break; }
                        }
                    }
                    string baseMsg = condition ?? type.ToString();
                    _currentBattleLastError = firstStackLine != null ? baseMsg + " @ " + firstStackLine : baseMsg;
                }
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool IsBattleSceneActive()
        {
            try
            {
                SceneDirector sd = PersistenSingleton<SceneDirector>.Instance;
                if (!IsActiveSceneNamed("BattleMap")) return false;
                if (sd != null && sd.IsFading) return false;
                FF9StateBattleSystem btl = FF9StateSystem.Battle?.FF9Battle;
                if (btl == null || btl.btl_data == null) return false;
                if (btl.btl_phase >= 3) return true;
                for (int i = 0; i < 4 && i < btl.btl_data.Length; i++)
                {
                    BTL_DATA b = btl.btl_data[i];
                    if (b != null && b.bi != null && b.bi.player != 0 && b.gameObject != null) return true;
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void InspectBattleHealth(int battleId, string sceneName, bool sceneLoaded, ref bool hasCritical, ref bool hasWarning)
        {
            try
            {
                if (!sceneLoaded)
                {
                    hasCritical = true;
                    APBootstrap.Log($"[BattleAuditor] CRITICAL: Battle {battleId} ({sceneName}) never produced an active FF9Battle within {MaxBattleAuditFrames} frames.");
                    return;
                }

                BTL_DATA[] btls = FF9StateSystem.Battle.FF9Battle.btl_data;
                int logicalPlayers = 0, spawnedPlayers = 0, enemies = 0;
                for (int i = 0; i < 8 && i < btls.Length; i++)
                {
                    BTL_DATA b = btls[i];
                    bool spawned = b != null && b.bi != null && b.gameObject != null;
                    if (i < 4)
                    {
                        if (b != null && b.bi != null && b.bi.player != 0)
                        {
                            logicalPlayers++;
                            if (b.gameObject != null) spawnedPlayers++;
                        }
                    }
                    else if (spawned)
                    {
                        enemies++;
                    }
                }

                if (logicalPlayers < 1)
                {
                    hasCritical = true;
                    APBootstrap.Log($"[BattleAuditor] CRITICAL: Battle {battleId} ({sceneName}) spawned no player slots (0..3).");
                }
                else if (spawnedPlayers < 1)
                {
                    hasWarning = true;
                    APBootstrap.Log($"[BattleAuditor] WARNING: Battle {battleId} ({sceneName}) player model still instantiating after {MaxBattleAuditFrames} frames (LogicalPlayers={logicalPlayers}).");
                }
                if (enemies < 1)
                {
                    hasCritical = true;
                    APBootstrap.Log($"[BattleAuditor] CRITICAL: Battle {battleId} ({sceneName}) spawned no enemy slots (4..7).");
                }
                if (!hasCritical && !hasWarning)
                    APBootstrap.Log($"[BattleAuditor] Battle {battleId} ({sceneName}) initialized cleanly. Players={logicalPlayers} (Spawned={spawnedPlayers}), Enemies={enemies}");
            }
            catch (Exception ex)
            {
                hasCritical = true;
                APBootstrap.Log($"[BattleAuditor] CRITICAL: Battle {battleId} ({sceneName}) health inspection threw {ex.GetType().Name}: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool IsBattleSceneLoaded()
        {
            try { return Application.loadedLevelName == "BattleMap"; }
            catch { return false; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool IsActiveSceneNamed(string name)
        {
            try { return Application.loadedLevelName == name; }
            catch { return false; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool IsSceneDirectorFading()
        {
            try
            {
                SceneDirector sd = PersistenSingleton<SceneDirector>.Instance;
                return sd != null && sd.IsFading;
            }
            catch { return false; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void BeginFieldBounceBeforeBattle(int battleId, string sceneName)
        {
            try
            {
                ForceClearDialogsAndInput();
                if (FF9StateSystem.Battle?.FF9Battle != null)
                {
                    FF9StateSystem.Battle.FF9Battle.btl_phase = 0;
                    FF9StateSystem.Battle.FF9Battle.btl_seq = 0;
                }
                FF9StateSystem.Common.FF9.btlMapNo = -1;
                if (FF9StateSystem.Battle != null)
                    FF9StateSystem.Battle.battleMapIndex = 0;
                FF9StateSystem.Common.FF9.fldMapNo = BattleBounceFieldMapNo;
                SceneDirector.ReplaceNow("FieldMap");
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[BattleAuditor] WARNING: Battle {battleId} ({sceneName}) field bounce threw: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ForceTransitionToBattle(int battleId, string sceneName)
        {
            try
            {
                FF9StateSystem.Common.FF9.btlMapNo = (short)battleId;
                if (FF9StateSystem.Battle != null)
                    FF9StateSystem.Battle.battleMapIndex = battleId;
                SceneDirector.ReplaceNow("BattleMap");
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[BattleAuditor] CRITICAL: Battle {battleId} ({sceneName}) threw exception during SceneDirector transition: {ex.Message}");
            }
        }

        /// <summary>
        /// Automated batch battle formation and AI stress-tester over btlMapNo 0..964.
        /// Start via APBootstrap.Instance.StartCoroutine(APEngineTracer.RunAutomatedBattleAudit()); cancel with RequestCancelBattleAudit().
        /// </summary>
        public static IEnumerator RunAutomatedBattleAudit()
        {
            if (IsBattleAuditRunning)
            {
                APBootstrap.Log("[BattleAuditor] Audit is already running.");
                yield break;
            }

            IsBattleAuditRunning = true;
            _cancelBattleAuditRequested = false;
            APBootstrap.Log("[BattleAuditor] Starting automated battle audit...");

            bool prevMusicMute = false, prevSfxMute = false, prevFastForward = false, hookedLog = false;
            int skipped = 0;
            List<KeyValuePair<int, string>> validBattles = GetAllCanonicalBattleScenes();
            skipped = Math.Max(0, (MaxBattleAuditId + 1) - validBattles.Count);
            int tested = 0, clean = 0, warnings = 0, critical = 0;
            float startTime = Time.realtimeSinceStartup;
            BattleAuditSaveSnapshot snapshot = CaptureBattleAuditSaveState();

            try
            {
                MuteAudioForAudit(out prevMusicMute, out prevSfxMute);
                prevFastForward = EnableFastForwardForAudit();
                Application.logMessageReceived += OnBattleAuditLogMessageReceived;
                hookedLog = true;

                for (int index = 0; index < validBattles.Count; index++)
                {
                    if (_cancelBattleAuditRequested)
                    {
                        APBootstrap.Log("[BattleAuditor] Audit aborted early by user.");
                        break;
                    }

                    int battleId = validBattles[index].Key;
                    string sceneName = validBattles[index].Value;

                    tested++;
                    _currentBattleAuditId = -1; // teardown of the previous battle must not be attributed to this one

                    APBootstrap.Log($"[BattleAuditor] Testing Battle {battleId} ({sceneName}) ({index + 1}/{validBattles.Count})...");
                    SilenceActiveAudio();
                    // SceneDirector.Replace is ignored when BattleMap is already active: bounce through a minimal field scene first
                    if (IsBattleSceneLoaded())
                    {
                        BeginFieldBounceBeforeBattle(battleId, sceneName);
                        for (int bounceFrame = 0; bounceFrame < MaxBounceFrames; bounceFrame++)
                        {
                            yield return null;
                            if (_cancelBattleAuditRequested) break;
                            if (!IsSceneDirectorFading() && IsActiveSceneNamed("FieldMap")) break;
                        }
                        // Let BattleMap finish unloading
                        yield return null;
                        yield return null;
                        if (_cancelBattleAuditRequested) break;
                    }

                    APPartyManager.EnsureBattlePartyReady();
                    _currentBattleErrorCount = 0;
                    _currentBattleLastError = null;
                    _currentBattleAuditId = battleId;
                    ForceTransitionToBattle(battleId, sceneName);

                    int settle = 0;
                    bool loaded = false;
                    for (int frame = 0; frame < MaxBattleAuditFrames; frame++)
                    {
                        yield return null;
                        if (_cancelBattleAuditRequested) break;

                        if (IsBattleSceneActive())
                        {
                            loaded = true;
                            ForceClearDialogsAndInput();
                            if (++settle >= MinBattleSettleFrames) break;
                        }
                    }

                    if (_cancelBattleAuditRequested) break;

                    bool mapCritical = false, mapWarning = false;
                    if (_currentBattleErrorCount > 0)
                    {
                        mapCritical = true;
                        APBootstrap.Log($"[BattleAuditor] CRITICAL: Battle {battleId} ({sceneName}) threw {_currentBattleErrorCount} Unity error(s) | Last='{_currentBattleLastError}'");
                    }
                    InspectBattleHealth(battleId, sceneName, loaded, ref mapCritical, ref mapWarning);

                    // Never let battle rewards leak into the real save
                    RestoreBattleAuditSaveState(snapshot);

                    if (mapCritical) critical++;
                    else if (mapWarning) warnings++;
                    else clean++;
                }
            }
            finally
            {
                _currentBattleAuditId = -1;
                if (hookedLog)
                {
                    try { Application.logMessageReceived -= OnBattleAuditLogMessageReceived; } catch { }
                }

                try
                {
                    FF9StateSystem.Common.FF9.btlMapNo = 0;
                    if (FF9StateSystem.Battle != null) FF9StateSystem.Battle.battleMapIndex = 0;
                }
                catch { }
                RestoreBattleAuditSaveState(snapshot);
                RestoreFastForwardAfterAudit(prevFastForward);
                RestoreAudioAfterAudit(prevMusicMute, prevSfxMute);

                try
                {
                    SceneDirector.ClearFadeColor();
                    SceneDirector.Replace("WorldMap", SceneTransition.FadeOutToBlack_FadeIn, true);
                }
                catch (Exception ex)
                {
                    APBootstrap.Log($"[BattleAuditor] Return to WorldMap note: {ex.Message}");
                }

                IsBattleAuditRunning = false;
                _cancelBattleAuditRequested = false;

                float elapsed = Time.realtimeSinceStartup - startTime;
                APBootstrap.Log($"[BattleAuditor] Audit complete in {elapsed:F1}s! Tested={tested}, SkippedDummy={skipped}, Clean={clean}, Warnings={warnings}, Critical={critical}.");
            }
        }

        #endregion
    }
}
