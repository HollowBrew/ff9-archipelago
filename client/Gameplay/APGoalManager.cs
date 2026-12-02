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
        /// <summary>Collect all four elemental mirrors (Earth, Fire, Water, Wind).</summary>
        FourMirrors = 1
    }

    /// <summary>
    /// Tracks Archipelago victory conditions (Defeat Necron or Four Elemental Mirrors)
    /// and dispatches goal completion to the connected server / bridge.
    /// </summary>
    public static class APGoalManager
    {
        public const int NecronBattleId = 938;

        /// <summary>True once the active victory condition has been met in the current session.</summary>
        public static bool GoalAchieved { get; private set; }
        /// <summary>True once goal completion has been transmitted to the AP server or Launcher bridge.</summary>
        public static bool GoalSent { get; private set; }

        /// <summary>
        /// Resets victory tracking state (called on New Game or test reset).
        /// </summary>
        public static void Reset()
        {
            GoalAchieved = false;
            GoalSent = false;
        }

        /// <summary>
        /// Reads the active goal type from connected slot_data, defaulting to <see cref="APGoalType.DefeatNecron"/>.
        /// </summary>
        public static APGoalType GetActiveGoal()
        {
            try
            {
                Dictionary<string, object> slotData = APClientManager.Instance?.SlotData;
                if (slotData != null && slotData.TryGetValue("goal", out object rawGoal) && rawGoal != null)
                {
                    if (int.TryParse(rawGoal.ToString(), out int goalVal) && goalVal == (int)APGoalType.FourMirrors)
                    {
                        return APGoalType.FourMirrors;
                    }
                }
            }
            catch
            {
            }
            return APGoalType.DefeatNecron;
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
        /// Returns true when the player has collected all four elemental mirrors (without gate-bypass).
        /// </summary>
        public static bool HasFourMirrors()
        {
            return APEntranceManager.HasItem("Earth Mirror", allowBypass: false)
                && APEntranceManager.HasItem("Fire Mirror", allowBypass: false)
                && APEntranceManager.HasItem("Water Mirror", allowBypass: false)
                && APEntranceManager.HasItem("Wind Mirror", allowBypass: false);
        }

        /// <summary>
        /// Evaluates a field transition for Defeat Necron victory completion.
        /// </summary>
        public static void CheckFieldTransition(int currentFldMap, int targetMapNo)
        {
            if (GoalAchieved)
                return;

            if (GetActiveGoal() == APGoalType.DefeatNecron && IsNecronVictoryTransition(currentFldMap, targetMapNo))
            {
                TriggerGoalAchieved("Defeated Necron in Crystal World!");
            }
        }

        /// <summary>
        /// Evaluates a completed battle for Defeat Necron victory completion.
        /// Accepts Victory (1), VictoryNoPose (2), and Necron's scripted Interruption (5),
        /// while rejecting Defeat (3), Escape (4), Game Over (6), and Initial (0).
        /// </summary>
        public static bool CheckBattleEnd(int battleId, byte btlResult)
        {
            if (GoalAchieved || battleId != NecronBattleId)
                return false;

            if (GetActiveGoal() != APGoalType.DefeatNecron)
                return false;

            if (!APBossManager.IsAcceptedBattleResult(BossResultMode.Interruption, btlResult))
                return false;

            TriggerGoalAchieved("Defeated Necron in Crystal World!");
            return true;
        }

        /// <summary>
        /// Per-frame update; checks Four Mirrors / ending map state and retries sending goal if newly connected.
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
            if (!GoalAchieved)
            {
                APGoalType goal = GetActiveGoal();
                if (goal == APGoalType.FourMirrors)
                {
                    if (HasFourMirrors())
                    {
                        TriggerGoalAchieved("Collected all Four Elemental Mirrors!");
                    }
                }
                else
                {
                    EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                    byte sysMode = FF9StateSystem.Instance != null ? FF9StateSystem.Instance.mode : (byte)0;
                    byte eeMode = ee != null ? (byte)ee.gMode : (byte)0;
                    if (!APBootstrap.IsActiveBattleMode(sysMode, eeMode))
                    {
                        int currentFldMap = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;
                        if (IsEndingCutsceneMap(currentFldMap))
                        {
                            TriggerGoalAchieved("Defeated Necron in Crystal World!");
                        }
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
