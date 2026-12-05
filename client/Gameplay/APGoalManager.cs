using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Victory condition modes supported by the FF9 Archipelago world options.
    /// </summary>
    public enum APGoalType
    {
        /// <summary>Defeat Necron at the end of Crystal World.</summary>
        DefeatNecron = 0,
        /// <summary>Defeat Ozma in Chocobo's Air Garden to unlock Crystal World, then defeat Necron.</summary>
        DefeatOzmaAndNecron = 1
    }

    /// <summary>
    /// Tracks Archipelago victory condition (Defeat Necron or Defeat Ozma and Necron)
    /// and dispatches goal completion to the connected server / bridge.
    /// </summary>
    public static class APGoalManager
    {
        public const int NecronBattleId = 938;
        public const int OzmaStandardBattleId = 211;
        public const int OzmaWeakenedBattleId = 57;
        /// <summary>VARL_GenBool_1081 (byte 135, bit 1 / 0x02), set by Map 2952 after defeating Ozma.</summary>
        public const int OzmaDefeatedBoolIdx = 1081;

        private static readonly object _lock = new object();
        private static APGoalType _activeGoal = APGoalType.DefeatNecron;
        private static bool _ozmaDefeated = false;

        /// <summary>True once the active victory condition has been met in the current session.</summary>
        public static bool GoalAchieved { get; private set; }
        /// <summary>True once goal completion has been transmitted to the AP server or Launcher bridge.</summary>
        public static bool GoalSent { get; private set; }

        /// <summary>
        /// Clears per-save victory and Ozma defeat flags while preserving the connected session's active goal.
        /// </summary>
        public static void ResetSessionState()
        {
            lock (_lock)
            {
                _ozmaDefeated = false;
            }
            GoalAchieved = false;
            GoalSent = false;
        }

        /// <summary>
        /// Full reset of victory tracking state and active goal (called on test reset or disconnect).
        /// </summary>
        public static void Reset()
        {
            lock (_lock)
            {
                _activeGoal = APGoalType.DefeatNecron;
                _ozmaDefeated = false;
            }
            GoalAchieved = false;
            GoalSent = false;
        }

        /// <summary>
        /// Returns the active goal type configured for the current session.
        /// </summary>
        public static APGoalType GetActiveGoal()
        {
            lock (_lock)
            {
                return _activeGoal;
            }
        }

        /// <summary>
        /// True when the active goal requires defeating Ozma before entering Crystal World.
        /// </summary>
        public static bool RequiresOzmaForCrystalWorld => GetActiveGoal() == APGoalType.DefeatOzmaAndNecron;

        /// <summary>
        /// Returns true if <paramref name="battleId"/> is either Ozma encounter (211 standard, 57 Friendly Monsters).
        /// </summary>
        public static bool IsOzmaBattleId(int battleId)
        {
            return battleId == OzmaStandardBattleId || battleId == OzmaWeakenedBattleId;
        }

        /// <summary>
        /// Pure check for FF9's native Ozma defeated flag (VARL_GenBool_1081: gEventGlobal[135] &amp; 0x02).
        /// </summary>
        public static bool HasNativeOzmaDefeatedFlag(byte[] gEventGlobal)
        {
            int byteIdx = OzmaDefeatedBoolIdx >> 3;
            int mask = 1 << (OzmaDefeatedBoolIdx & 7);
            return gEventGlobal != null && gEventGlobal.Length > byteIdx && (gEventGlobal[byteIdx] & mask) != 0;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool CheckNativeOzmaDefeatedSafe()
        {
            return HasNativeOzmaDefeatedFlag(FF9StateSystem.EventState?.gEventGlobal);
        }

        /// <summary>
        /// Returns true when Ozma has been defeated in the current save (via tracked battle win or native FF9 flag).
        /// </summary>
        public static bool IsOzmaDefeated()
        {
            lock (_lock)
            {
                if (_ozmaDefeated)
                    return true;
            }

            try
            {
                if (CheckNativeOzmaDefeatedSafe())
                {
                    lock (_lock)
                    {
                        _ozmaDefeated = true;
                    }
                    return true;
                }
            }
            catch
            {
            }

            return false;
        }

        /// <summary>
        /// Marks Ozma as defeated for the current save and notifies the player if required by the active goal.
        /// </summary>
        public static void MarkOzmaDefeated(string source = "battle")
        {
            bool newlyMarked;
            lock (_lock)
            {
                newlyMarked = !_ozmaDefeated;
                _ozmaDefeated = true;
            }

            if (!newlyMarked)
                return;

            APBootstrap.Log($"[APGoalManager] Ozma marked defeated ({source}).");

            if (RequiresOzmaForCrystalWorld)
            {
                try
                {
                    if (APReceiver.Instance != null)
                    {
                        APReceiver.Instance.AddNotification("Ozma defeated! Crystal World requirement satisfied.", Color.green);
                    }
                }
                catch
                {
                }
            }
        }

        /// <summary>
        /// Restores the Ozma defeated state when loading a save sidecar.
        /// </summary>
        public static void RestoreOzmaDefeated(bool defeated)
        {
            lock (_lock)
            {
                _ozmaDefeated = defeated;
            }
        }

        /// <summary>
        /// Parses <c>goal</c> from connected Archipelago slot_data.
        /// </summary>
        public static void SyncFromSlotData(Dictionary<string, object> slotData)
        {
            if (slotData == null)
                return;

            APGoalType parsedGoal = APGoalType.DefeatNecron;
            bool recognized = false;

            if (SlotDataParser.TryGetBoolOrInt(slotData, "goal", out int rawGoal))
            {
                if (rawGoal == (int)APGoalType.DefeatOzmaAndNecron)
                {
                    parsedGoal = APGoalType.DefeatOzmaAndNecron;
                    recognized = true;
                }
                else if (rawGoal == (int)APGoalType.DefeatNecron)
                {
                    parsedGoal = APGoalType.DefeatNecron;
                    recognized = true;
                }
            }
            else if (slotData.TryGetValue("goal", out object rawObj) && rawObj != null)
            {
                string s = rawObj.ToString().Trim().ToLowerInvariant();
                if (s == "defeat_ozma_and_necron" || s == "defeat ozma and necron")
                {
                    parsedGoal = APGoalType.DefeatOzmaAndNecron;
                    recognized = true;
                }
                else if (s == "defeat_necron" || s == "defeat necron")
                {
                    parsedGoal = APGoalType.DefeatNecron;
                    recognized = true;
                }
            }

            if (recognized)
            {
                lock (_lock)
                {
                    _activeGoal = parsedGoal;
                }
                APBootstrap.Log($"[APGoalManager] Synced slot_data: Goal={parsedGoal}.");
            }
        }

        private static bool IsNecronVictoryGoalSupported(APGoalType goal)
        {
            return goal == APGoalType.DefeatNecron || goal == APGoalType.DefeatOzmaAndNecron;
        }

        private static string GetNecronVictoryReason()
        {
            return RequiresOzmaForCrystalWorld
                ? "Defeated Ozma and Necron in Crystal World!"
                : "Defeated Necron in Crystal World!";
        }

        /// <summary>
        /// Returns true if <paramref name="mapNo"/> is within the Crystal World field range (2920–2928).
        /// </summary>
        public static bool IsCrystalWorldMap(int mapNo)
        {
            return mapNo >= 2920 && mapNo <= 2928;
        }

        /// <summary>
        /// Returns true if <paramref name="mapNo"/> is one of the post-Necron ending cutscene maps.
        /// </summary>
        public static bool IsEndingCutsceneMap(int mapNo)
        {
            return mapNo >= 2929 && mapNo <= 2934;
        }

        /// <summary>
        /// Determines whether a field transition represents defeating Necron
        /// (entering an ending cutscene map, or transitioning from Crystal World into ending FMVs 3000–3012).
        /// </summary>
        public static bool IsNecronVictoryTransition(int currentFldMap, int targetMapNo)
        {
            if (IsEndingCutsceneMap(targetMapNo))
                return true;

            if (IsCrystalWorldMap(currentFldMap) && targetMapNo >= 3000 && targetMapNo <= 3012)
                return true;

            return false;
        }

        /// <summary>
        /// Evaluates a field transition for victory completion.
        /// </summary>
        public static void CheckFieldTransition(int currentFldMap, int targetMapNo)
        {
            if (GoalAchieved)
                return;

            APGoalType goal = GetActiveGoal();
            if (!IsNecronVictoryGoalSupported(goal) || !IsNecronVictoryTransition(currentFldMap, targetMapNo))
                return;

            if (RequiresOzmaForCrystalWorld && !IsOzmaDefeated())
            {
                APBootstrap.Log("[APGoalManager] Ignoring Crystal World ending transition because Ozma has not been defeated yet.");
                return;
            }

            TriggerGoalAchieved(GetNecronVictoryReason());
        }

        /// <summary>
        /// Evaluates a completed battle for Ozma defeat tracking and final victory completion.
        /// Accepts Victory (1), VictoryNoPose (2), and Necron's scripted Interruption (5),
        /// while rejecting Defeat (3), Escape (4), Game Over (6), and Initial (0).
        /// </summary>
        public static bool CheckBattleEnd(int battleId, byte btlResult)
        {
            if (IsOzmaBattleId(battleId))
            {
                if (APBossManager.IsAcceptedBattleResult(BossResultMode.Victory, btlResult))
                {
                    MarkOzmaDefeated($"battle {battleId}");
                }
                return false;
            }

            if (GoalAchieved || battleId != NecronBattleId)
                return false;

            if (!IsNecronVictoryGoalSupported(GetActiveGoal()))
                return false;

            if (!APBossManager.IsAcceptedBattleResult(BossResultMode.Interruption, btlResult))
                return false;

            if (RequiresOzmaForCrystalWorld && !IsOzmaDefeated())
            {
                APBootstrap.Log("[APGoalManager] Necron battle completed, but Ozma has not been defeated yet for DefeatOzmaAndNecron goal.");
                return false;
            }

            TriggerGoalAchieved(GetNecronVictoryReason());
            return true;
        }

        /// <summary>
        /// Per-frame update; checks ending map state and retries sending goal if newly connected.
        /// Wrapped in try/catch + NoInlining so unit tests outside Unity never fail to JIT.
        /// </summary>
        public static void Update()
        {
            try
            {
                UpdateInternal();
            }
            catch
            {
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void UpdateInternal()
        {
            if (!GoalAchieved && IsNecronVictoryGoalSupported(GetActiveGoal()))
            {
                EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                byte sysMode = FF9StateSystem.Instance != null ? FF9StateSystem.Instance.mode : (byte)0;
                byte eeMode = ee != null ? (byte)ee.gMode : (byte)0;
                if (!APBootstrap.IsActiveBattleMode(sysMode, eeMode))
                {
                    int currentFldMap = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;
                    if (IsEndingCutsceneMap(currentFldMap) && (!RequiresOzmaForCrystalWorld || IsOzmaDefeated()))
                    {
                        TriggerGoalAchieved(GetNecronVictoryReason());
                    }
                }
            }

            if (GoalAchieved && !GoalSent && APClientManager.Instance != null && APClientManager.Instance.IsConnected)
            {
                APClientManager.Instance.SendGoalCompletion();
                GoalSent = true;
            }
        }

        private static void TriggerGoalAchieved(string reason)
        {
            if (GoalAchieved)
                return;

            GoalAchieved = true;
            APBootstrap.Log($"[APGoalManager] Victory condition achieved: {reason}");

            try
            {
                if (APReceiver.Instance != null)
                {
                    APReceiver.Instance.AddNotification($"VICTORY! {reason}", Color.green);
                }
            }
            catch
            {
            }

            if (APClientManager.Instance != null && APClientManager.Instance.IsConnected)
            {
                APClientManager.Instance.SendGoalCompletion();
                GoalSent = true;
            }
        }
    }
}
