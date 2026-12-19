using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Accepted FF9StateGlobal.btl_result outcome modes for boss checks,
    /// verified directly from FF9's evt_battle_*.eb battle scripts.
    /// </summary>
    public enum BossResultMode
    {
        /// <summary>True victory only: BTL_RESULT_VICTORY (1) or BTL_RESULT_VICTORY_NO_POSE (2).</summary>
        Victory = 0,
        /// <summary>Victory (1/2) or scripted story interruption: BTL_RESULT_INTERRUPTION (5).</summary>
        Interruption = 1,
        /// <summary>Victory (1/2) or scripted boss retreat: BTL_RESULT_ENEMY_FLEE (7).</summary>
        EnemyFlee = 2
    }

    /// <summary>
    /// Definition of a single Archipelago boss check mapped to one or more FF9 battle scene IDs.
    /// </summary>
    public sealed class BossCheckDefinition
    {
        public readonly int PrimaryBattleId;
        public readonly int[] BattleIds;
        public readonly string LocationName;
        public readonly string RegionName;
        public readonly BossResultMode ResultMode;
        public readonly bool IsSuperboss;

        public long LocationId => APBossManager.GetBossLocationId(PrimaryBattleId);

        public BossCheckDefinition(
            int primaryBattleId,
            int[] battleIds,
            string locationName,
            string regionName,
            BossResultMode resultMode,
            bool isSuperboss)
        {
            PrimaryBattleId = primaryBattleId;
            BattleIds = (battleIds != null && battleIds.Length > 0) ? battleIds : new[] { primaryBattleId };
            LocationName = locationName;
            RegionName = regionName;
            ResultMode = resultMode;
            IsSuperboss = isSuperboss;
        }
    }

    /// <summary>
    /// Tracks Story Boss Checks (<c>boss_sanity</c>) and Optional/Superboss Checks (<c>superboss_checks</c>),
    /// hooked into <c>FF9.btl_sys.ManageBattleEnd</c> to dispatch checks cleanly without misfiring on
    /// retries, escapes, or Game Overs.
    /// </summary>
    public static class APBossManager
    {
        public const long BossLocationBaseId = APLocationMapper.BaseLocationId + 60000000L;

        public const byte BtlResultInitial = 0;
        public const byte BtlResultVictory = 1;
        public const byte BtlResultVictoryNoPose = 2;
        public const byte BtlResultDefeat = 3;
        public const byte BtlResultEscape = 4;
        public const byte BtlResultInterruption = 5;
        public const byte BtlResultGameOver = 6;
        public const byte BtlResultEnemyFlee = 7;

        private static readonly object _syncLock = new object();

        public static bool BossSanityEnabled { get; set; } = false;
        public static bool SuperbossChecksEnabled { get; set; } = false;

        private static int _lastHandledBattleNo = -1;
        private static int _lastHandledBattleId = -1;
        private static byte _lastHandledBattleResult = BtlResultInitial;

        // Story Boss Checks (41) — must stay in 1:1 parity with world/locations.py STORY_BOSS_CHECKS.
        // Excludes unreachable Open-World encounter: Masked Man (336).
        public static readonly BossCheckDefinition[] StoryBosses = new BossCheckDefinition[]
        {
            // Disc 1 (11)
            new BossCheckDefinition(338, new[] { 338 }, "Alexandria (Disc 1) - Boss: King Leo", "Alexandria (Disc 1)", BossResultMode.Victory, false),
            new BossCheckDefinition(335, new[] { 335 }, "Alexandria (Disc 1) - Boss: Steiner & Pluto Knights", "Alexandria (Disc 1)", BossResultMode.EnemyFlee, false),
            new BossCheckDefinition(334, new[] { 334 }, "Alexandria (Disc 1) - Boss: Bomb", "Alexandria (Disc 1)", BossResultMode.Victory, false),
            new BossCheckDefinition(301, new[] { 301 }, "Evil Forest - Boss: Prison Cage", "Evil Forest", BossResultMode.Victory, false),
            new BossCheckDefinition(295, new[] { 295 }, "Evil Forest - Boss: Baku", "Evil Forest", BossResultMode.Victory, false),
            new BossCheckDefinition(303, new[] { 303 }, "Evil Forest - Boss: Plant Brain", "Evil Forest", BossResultMode.Victory, false),
            new BossCheckDefinition(21, new[] { 21 }, "Ice Cavern - Boss: Black Waltz No. 1 & Sealion", "Ice Cavern", BossResultMode.Victory, false),
            new BossCheckDefinition(294, new[] { 294 }, "Dali (Disc 1) - Boss: Black Waltz No. 2", "Dali (Disc 1)", BossResultMode.Victory, false),
            new BossCheckDefinition(296, new[] { 296 }, "Dali (Disc 1) - Boss: Black Waltz No. 3", "Dali (Disc 1)", BossResultMode.Interruption, false),
            new BossCheckDefinition(326, new[] { 326 }, "Gizamaluke Grotto - Boss: Gizamaluke", "Gizamaluke Grotto", BossResultMode.Victory, false),
            new BossCheckDefinition(4, new[] { 4 }, "Burmecia - Boss: Beatrix (Round 1)", "Burmecia", BossResultMode.Interruption, false),
            // Disc 2 (11)
            new BossCheckDefinition(52, new[] { 52 }, "South Gate - Boss: Black Waltz No. 3 (Rematch)", "Bohden Heights", BossResultMode.Victory, false),
            new BossCheckDefinition(76, new[] { 76 }, "Treno (Disc 2) - Boss: Ralvurahva", "Treno (Disc 2)", BossResultMode.EnemyFlee, false),
            new BossCheckDefinition(300, new[] { 300 }, "Cleyra - Boss: Antlion", "Cleyra", BossResultMode.Victory, false),
            new BossCheckDefinition(299, new[] { 299 }, "Cleyra - Boss: Beatrix (Round 2)", "Cleyra", BossResultMode.Interruption, false),
            new BossCheckDefinition(74, new[] { 74 }, "Alexandria (Disc 2) - Boss: Zorn & Thorn", "Alexandria (Disc 2)", BossResultMode.EnemyFlee, false),
            new BossCheckDefinition(73, new[] { 73 }, "Alexandria (Disc 2) - Boss: Beatrix (Round 3)", "Alexandria (Disc 2)", BossResultMode.Interruption, false),
            new BossCheckDefinition(75, new[] { 75 }, "Alexandria (Disc 2) - Boss: Ralvuimago", "Alexandria (Disc 2)", BossResultMode.Victory, false),
            new BossCheckDefinition(83, new[] { 83 }, "Fossil Roo - Boss: Lani", "Fossil Roo", BossResultMode.Victory, false),
            new BossCheckDefinition(107, new[] { 107 }, "Conde Petie - Boss: Hilgigars", "Conde Petie", BossResultMode.Victory, false),
            new BossCheckDefinition(116, new[] { 116 }, "Iifa Tree - Boss: Soulcage", "Iifa Tree", BossResultMode.Victory, false),
            new BossCheckDefinition(132, new[] { 132 }, "Madain Sari - Boss: Scarlet Hair", "Madain Sari", BossResultMode.Victory, false),
            // Disc 3 (12)
            new BossCheckDefinition(0, new[] { 0 }, "Oeilvert - Boss: Ark", "Oeilvert", BossResultMode.Victory, false),
            new BossCheckDefinition(525, new[] { 525 }, "Desert Palace - Boss: Valia Pira", "Desert Palace", BossResultMode.Victory, false),
            new BossCheckDefinition(167, new[] { 167, 194, 195 }, "Mount Gulug - Boss: Red Dragon x2", "Mount Gulug", BossResultMode.Victory, false),
            new BossCheckDefinition(200, new[] { 200 }, "Mount Gulug - Boss: Meltigemini", "Mount Gulug", BossResultMode.Victory, false),
            new BossCheckDefinition(871, new[] { 871 }, "Ipsen Castle - Boss: Taharka", "Ipsen Castle", BossResultMode.Victory, false),
            new BossCheckDefinition(2, new[] { 2 }, "Earth Shrine - Boss: Earth Guardian", "Triquai Plains", BossResultMode.Victory, false),
            new BossCheckDefinition(155, new[] { 155 }, "Terra - Boss: Amdusias", "Terra", BossResultMode.Victory, false),
            new BossCheckDefinition(160, new[] { 160 }, "Terra - Boss: Abadon", "Terra", BossResultMode.Victory, false),
            new BossCheckDefinition(163, new[] { 163 }, "Terra - Boss: Shell Dragon", "Terra", BossResultMode.Victory, false),
            new BossCheckDefinition(889, new[] { 889 }, "Terra - Boss: Silver Dragon", "Terra", BossResultMode.Victory, false),
            new BossCheckDefinition(890, new[] { 890 }, "Terra - Boss: Garland", "Terra", BossResultMode.Victory, false),
            new BossCheckDefinition(891, new[] { 891 }, "Terra - Boss: Kuja", "Terra", BossResultMode.Interruption, false),
            // Disc 4 (7; Necron 938 remains the Crystal World goal event)
            new BossCheckDefinition(931, new[] { 931 }, "Memoria - Boss: Nova Dragon", "Memoria", BossResultMode.Victory, false),
            new BossCheckDefinition(932, new[] { 932 }, "Memoria - Boss: Maliris", "Memoria", BossResultMode.Victory, false),
            new BossCheckDefinition(933, new[] { 933 }, "Memoria - Boss: Tiamat", "Memoria", BossResultMode.Victory, false),
            new BossCheckDefinition(934, new[] { 934 }, "Memoria - Boss: Kraken", "Memoria", BossResultMode.Victory, false),
            new BossCheckDefinition(935, new[] { 935 }, "Memoria - Boss: Lich", "Memoria", BossResultMode.Victory, false),
            new BossCheckDefinition(936, new[] { 936 }, "Crystal World - Boss: Deathguise", "Crystal World", BossResultMode.Victory, false),
            new BossCheckDefinition(937, new[] { 937 }, "Crystal World - Boss: Trance Kuja", "Crystal World", BossResultMode.Interruption, false),
        };

        // Optional & Superboss Checks (9) — must stay in 1:1 parity with world/locations.py SUPERBOSS_CHECKS.
        public static readonly BossCheckDefinition[] Superbosses = new BossCheckDefinition[]
        {
            new BossCheckDefinition(14, new[] { 14 }, "Lindblum (Disc 1) - Superboss: Zaghnol", "Lindblum (Disc 1)", BossResultMode.Victory, true),
            new BossCheckDefinition(930, new[] { 930 }, "Alexandria (Disc 2) - Superboss: Tantarian", "Alexandria (Disc 2)", BossResultMode.Victory, true),
            new BossCheckDefinition(191, new[] { 191 }, "Memoria - Superboss: Hades", "Memoria", BossResultMode.Victory, true),
            new BossCheckDefinition(211, new[] { 211, 57 }, "Chocobo's Air Garden - Superboss: Ozma", "Airship Travel", BossResultMode.Victory, true),
            new BossCheckDefinition(330, new[] { 330 }, "Qu's Marsh - Superboss: Quale", "Lachenta Wetlands", BossResultMode.Victory, true),
            new BossCheckDefinition(342, new[] { 342 }, "Treno (Disc 2) - Superboss: Griffin", "Treno (Disc 2)", BossResultMode.Victory, true),
            new BossCheckDefinition(340, new[] { 340 }, "Treno (Disc 3) - Superboss: Catoblepas", "Treno (Disc 3)", BossResultMode.Victory, true),
            new BossCheckDefinition(341, new[] { 341 }, "Treno (Disc 3) - Superboss: Amdusias", "Treno (Disc 3)", BossResultMode.Victory, true),
            new BossCheckDefinition(339, new[] { 339 }, "Treno (Disc 3) - Superboss: Behemoth", "Treno (Disc 3)", BossResultMode.Victory, true),
        };

        private static readonly Dictionary<int, BossCheckDefinition> _byBattleId = new Dictionary<int, BossCheckDefinition>();
        private static readonly Dictionary<long, BossCheckDefinition> _byLocationId = new Dictionary<long, BossCheckDefinition>();

        static APBossManager()
        {
            RegisterDefinitions(StoryBosses);
            RegisterDefinitions(Superbosses);
        }

        private static void RegisterDefinitions(BossCheckDefinition[] defs)
        {
            foreach (BossCheckDefinition def in defs)
            {
                _byLocationId[def.LocationId] = def;
                foreach (int bid in def.BattleIds)
                {
                    _byBattleId[bid] = def;
                }
            }
        }

        public static long GetBossLocationId(int primaryBattleId)
        {
            return BossLocationBaseId + primaryBattleId;
        }

        public static bool TryGetBossLocationName(long locationId, out string name)
        {
            BossCheckDefinition def;
            if (_byLocationId.TryGetValue(locationId, out def))
            {
                name = def.LocationName;
                return true;
            }
            name = null;
            return false;
        }

        public static bool TryGetBossDefinitionByBattleId(int battleId, out BossCheckDefinition definition)
        {
            return _byBattleId.TryGetValue(battleId, out definition);
        }

        public static long[] GetStoryBossLocationIds()
        {
            long[] ids = new long[StoryBosses.Length];
            for (int i = 0; i < StoryBosses.Length; i++)
                ids[i] = StoryBosses[i].LocationId;
            return ids;
        }

        public static long[] GetSuperbossLocationIds()
        {
            long[] ids = new long[Superbosses.Length];
            for (int i = 0; i < Superbosses.Length; i++)
                ids[i] = Superbosses[i].LocationId;
            return ids;
        }

        /// <summary>
        /// Resets cached boss option flags and per-battle deduplication state (used on New Game or unit tests).
        /// </summary>
        public static void Reset()
        {
            lock (_syncLock)
            {
                BossSanityEnabled = false;
                SuperbossChecksEnabled = false;
                _lastHandledBattleNo = -1;
                _lastHandledBattleId = -1;
                _lastHandledBattleResult = BtlResultInitial;
            }
        }

        /// <summary>
        /// Clears only per-battle deduplication state (used when loading a save or starting a new game
        /// so a boss retry with the same <c>party.battle_no</c> after a wipe is never skipped).
        /// </summary>
        public static void ClearLastHandledBattle()
        {
            lock (_syncLock)
            {
                _lastHandledBattleNo = -1;
                _lastHandledBattleId = -1;
                _lastHandledBattleResult = BtlResultInitial;
            }
        }

        /// <summary>
        /// Deduplicates repeated calls to <c>ManageBattleEnd</c> for the exact same
        /// (<paramref name="battleNo"/>, <paramref name="battleId"/>, <paramref name="btlResult"/>) outcome.
        /// Including <paramref name="btlResult"/> ensures a retry win with the same <c>battleNo</c>
        /// is not suppressed after an earlier Game Over/Defeat.
        /// </summary>
        public static bool TryClaimBattleEnd(int battleNo, int battleId, byte btlResult)
        {
            lock (_syncLock)
            {
                if (battleNo >= 0 &&
                    battleNo == _lastHandledBattleNo &&
                    battleId == _lastHandledBattleId &&
                    btlResult == _lastHandledBattleResult)
                {
                    return false;
                }

                _lastHandledBattleNo = battleNo;
                _lastHandledBattleId = battleId;
                _lastHandledBattleResult = btlResult;
                return true;
            }
        }

        /// <summary>
        /// Parses <c>boss_sanity</c> and <c>superboss_checks</c> from connected Archipelago slot_data.
        /// </summary>
        public static void SyncFromSlotData(Dictionary<string, object> slotData)
        {
            if (slotData == null)
                return;

            lock (_syncLock)
            {
                int rawBoss;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "boss_sanity", out rawBoss))
                    BossSanityEnabled = rawBoss != 0;

                int rawSuper;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "superboss_checks", out rawSuper))
                    SuperbossChecksEnabled = rawSuper != 0;

                APBootstrap.Log($"[APBossManager] Synced slot_data: BossSanity={BossSanityEnabled}, SuperbossChecks={SuperbossChecksEnabled}.");
            }
        }

        /// <summary>
        /// Evaluates whether <paramref name="btlResult"/> counts as a valid completion for <paramref name="mode"/>.
        /// Never accepts Defeat (3), Escape (4), Game Over (6), or Initial (0).
        /// </summary>
        public static bool IsAcceptedBattleResult(BossResultMode mode, byte btlResult)
        {
            if (btlResult == BtlResultVictory || btlResult == BtlResultVictoryNoPose)
                return true;

            if (mode == BossResultMode.Interruption && btlResult == BtlResultInterruption)
                return true;

            if (mode == BossResultMode.EnemyFlee && btlResult == BtlResultEnemyFlee)
                return true;

            return false;
        }

        /// <summary>
        /// Resolves a completed battle against registered boss pools, toggle flags, and accepted result modes.
        /// </summary>
        public static bool TryResolveBossCheck(
            int battleId,
            byte btlResult,
            bool bossSanityEnabled,
            bool superbossChecksEnabled,
            out BossCheckDefinition definition)
        {
            if (!_byBattleId.TryGetValue(battleId, out definition))
                return false;

            if (definition.IsSuperboss && !superbossChecksEnabled)
                return false;

            if (!definition.IsSuperboss && !bossSanityEnabled)
                return false;

            return IsAcceptedBattleResult(definition.ResultMode, btlResult);
        }

        /// <summary>
        /// Evaluates a battle outcome and dispatches the Archipelago check via <see cref="APLocationInterceptor.TriggerExplicitCheck"/>
        /// when enabled and not already checked. Returns true if a new boss check was triggered.
        /// </summary>
        public static bool EvaluateAndDispatchBossBattle(int battleId, byte btlResult, int currentFldMapNo = 0)
        {
            if (APEngineTracer.IsBattleAuditRunning)
                return false;

            if (battleId == 931 && IsAcceptedBattleResult(BossResultMode.Victory, btlResult))
            {
                APEntranceManager.MarkNovaDragonCleared();
            }

            if (battleId == 83 && IsAcceptedBattleResult(BossResultMode.Victory, btlResult))
            {
                APEntranceManager.MarkFossilRooLaniCleared();
            }

            if (battleId == 200 && IsAcceptedBattleResult(BossResultMode.Victory, btlResult))
            {
                APEntranceManager.MarkMountGulugCleared();
            }

            if (battleId == APGoalManager.NecronBattleId || APGoalManager.IsOzmaBattleId(battleId))
            {
                APGoalManager.CheckBattleEnd(battleId, btlResult);
            }

            if (battleId == 342 && IsAcceptedBattleResult(BossResultMode.Victory, btlResult))
            {
                // In Treno (Disc 2), Map 910 Main_12 skips AddItem(557, 1) (Tonberry Card) when GetCardAmount >= 100.
                // Dispatch 19910000 explicitly if randomize_cards is active so maxed card inventories still credit the check.
                const long griffinCardLocationId = 19910000L;
                if (APLocationInterceptor.IsLocationEnabled(griffinCardLocationId) && !APLocationInterceptor.IsLocationChecked(griffinCardLocationId))
                {
                    APLocationInterceptor.TriggerExplicitCheck(griffinCardLocationId, currentFldMapNo, playSfx: false);
                }
            }

            bool bossEnabled;
            bool superEnabled;
            lock (_syncLock)
            {
                bossEnabled = BossSanityEnabled;
                superEnabled = SuperbossChecksEnabled;
            }

            BossCheckDefinition def;
            if (!TryResolveBossCheck(battleId, btlResult, bossEnabled, superEnabled, out def))
            {
                BossCheckDefinition knownDef;
                if (_byBattleId.TryGetValue(battleId, out knownDef))
                {
                    APBootstrap.Log(
                        $"[APBossManager] Battle {battleId} ('{knownDef.LocationName}') ended with btl_result={btlResult} " +
                        $"(mode={knownDef.ResultMode}, bossSanity={bossEnabled}, superboss={superEnabled}) -> check not triggered.");
                }
                return false;
            }

            if (APLocationInterceptor.IsLocationChecked(def.LocationId))
            {
                APBootstrap.Log($"[APBossManager] Boss check '{def.LocationName}' (ID={def.LocationId}, Battle={battleId}) already checked; skipping duplicate.");
                return false;
            }

            APBootstrap.Log(
                $"[APBossManager] Triggering boss check '{def.LocationName}' (ID={def.LocationId}, Battle={battleId}, btl_result={btlResult}).");
            APLocationInterceptor.TriggerExplicitCheck(def.LocationId, currentFldMapNo, playSfx: true);
            return true;
        }

        /// <summary>
        /// Postfix hook injected at the end of <c>FF9.btl_sys.ManageBattleEnd(FF9StateBattleSystem)</c>.
        /// Wrapped in try/catch + NoInlining so unit tests outside Unity never fail to JIT.
        /// </summary>
        public static void OnBattleEnd(FF9StateBattleSystem btlsys)
        {
            try
            {
                OnBattleEndInternal(btlsys);
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APBossManager] OnBattleEnd note: {ex.Message}");
            }
        }

        /// <summary>
        /// Resolves the canonical battle ID from FF9StateSystem.Battle.battleMapIndex and FF9StateGlobal.btlMapNo,
        /// preferring whichever matches a registered boss or superboss check.
        /// </summary>
        public static int ResolveBattleId(int battleMapIndex, int btlMapNo)
        {
            if (battleMapIndex >= 0 && _byBattleId.ContainsKey(battleMapIndex))
                return battleMapIndex;
            if (btlMapNo >= 0 && _byBattleId.ContainsKey(btlMapNo))
                return btlMapNo;
            return battleMapIndex >= 0 ? battleMapIndex : btlMapNo;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void OnBattleEndInternal(FF9StateBattleSystem btlsys)
        {
            if (APEngineTracer.IsBattleAuditRunning || btlsys == null)
                return;

            int battleMapIndex = FF9StateSystem.Battle != null
                ? FF9StateSystem.Battle.battleMapIndex
                : -1;
            int btlMapNo = FF9StateSystem.Common?.FF9 != null
                ? (int)FF9StateSystem.Common.FF9.btlMapNo
                : -1;
            int battleId = ResolveBattleId(battleMapIndex, btlMapNo);
            int battleNo = FF9StateSystem.Common?.FF9?.party?.battle_no ?? -1;
            byte btlResult = FF9StateSystem.Common?.FF9 != null
                ? FF9StateSystem.Common.FF9.btl_result
                : BtlResultInitial;

            if (!TryClaimBattleEnd(battleNo, battleId, btlResult))
                return;

            int fldMapNo = FF9StateSystem.Common?.FF9 != null
                ? (int)FF9StateSystem.Common.FF9.fldMapNo
                : 0;

            if (fldMapNo == 910 || fldMapNo == 1910 || fldMapNo == 1916 || fldMapNo == 1917)
            {
                APBootstrap.Log(
                    $"[APBossManager] Treno weapon shop battle ended: battleId={battleId} " +
                    $"(battleMapIndex={battleMapIndex}, btlMapNo={btlMapNo}), battleNo={battleNo}, " +
                    $"btl_result={btlResult}, fldMapNo={fldMapNo}.");
            }

            APEnemyScalingManager.ApplyBattleRewardMultipliersIfNeeded(btlResult);
            EvaluateAndDispatchBossBattle(battleId, btlResult, fldMapNo);
        }
    }
}
