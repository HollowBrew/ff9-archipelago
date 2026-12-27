using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Memoria.Data;
using Newtonsoft.Json.Linq;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Snapshot of an enemy unit's baseline or scaled stats and rewards.
    /// </summary>
    public struct EnemyStatSnapshot
    {
        public byte Level;
        public uint MaxHp;
        public uint MaxMp;
        public byte Strength;
        public byte Magic;
        public int PhysicalDefence;
        public int MagicalDefence;
        public byte Speed;
        public byte Spirit;
        public uint Exp;
        public uint Gil;
    }

    /// <summary>
    /// Manages two-tiered enemy difficulty scaling:
    /// 1. World Map encounters scale dynamically to the active party's average level.
    /// 2. Dungeon & city encounters scale to generation-time sphere accessibility exported in slot_data.
    /// Excludes Friendly Monsters & Ragtime Mouse, and applies configurable World Map "boss" scaling
    /// for Grand Dragon and hostile Yan.
    /// </summary>
    public static partial class APEnemyScalingManager
    {
        public const int BossModeVanilla = 0;
        public const int BossModePartyPlusOffset = 1;
        public const int BossModeScaleLikeNormal = 2;

        public const int AbilityScalingVanilla = 0;
        public const int AbilityScalingScaled = 1;

        public const int MinRewardMultiplier = 1;
        public const int MaxRewardMultiplier = 20;
        public const int DefaultExpMultiplier = 3;
        public const int DefaultApMultiplier = 3;
        public const int DefaultGilMultiplier = 3;
        public const uint MaxBattleBonusExp = 9999999u;
        public const ushort MaxBattleBonusAp = 9999;
        public const int MaxBattleBonusGil = 9999999;

        private static readonly object _syncLock = new object();

        public static bool ScaleEnemiesEnabled { get; set; } = true;
        public static int EnemyAbilityScalingMode { get; set; } = AbilityScalingScaled;
        public static bool ScaleAbilityPowerEnabled { get; set; } = true;
        public static bool ScaleSpellTiersEnabled { get; set; } = true;
        public static bool DungeonScalingEnabled { get; set; } = true;
        public static int WorldMapBossScalingMode { get; set; } = BossModePartyPlusOffset;
        public static int ExpMultiplier { get; set; } = DefaultExpMultiplier;
        public static int ApMultiplier { get; set; } = DefaultApMultiplier;
        public static int GilMultiplier { get; set; } = DefaultGilMultiplier;

        private static readonly Dictionary<string, int> _regionTargetLevels =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, double> _regionTiers =
            new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        public static byte LastNonBattleMode { get; private set; } = 0;
        public static short LastFieldMapNo { get; private set; } = 0;
        public static short LastWorldMapNo { get; private set; } = 0;

        private static BTL_SCENE _lastScaledScene = null;
        private static readonly HashSet<uint> _scaledUnitIds = new HashSet<uint>();
        private static bool _abilitiesScaledForCurrentScene = false;
        private static string _lastEnemyHelpSignature = null;

        private static readonly HashSet<int> ExcludedSpecialBattleIds = new HashSet<int>
        {
            // Friendly Monsters (Nymph, Ghost, Yeti, Ladybug, Mu, Jabberwock, Feather Circle, Garuda, Friendly Yan)
            188, 189, 268, 636, 637, 641, 647,
            192, 193, 196, 197, 199,
            216, 217, 652, 664, 668, 670, 751,
            235, 239, 270, 682, 686, 687, 689, 841,
            251, 252, 363, 364, 838,
            365, 367, 368, 595, 605, 606,
            631, 632,
            723,
            920, 921,
            // Ragtime Mouse quizzes
            627, 634, 753, 755, 941, 942, 943, 944,
        };

        private static readonly HashSet<int> GrandDragonBattleIds = new HashSet<int>
        {
            262, 277, 278, 280, 617, 620, 621, 622, 624, 625, 763,
        };

        private static readonly HashSet<int> HostileYanBattleIds = new HashSet<int>
        {
            783, 784, 785, 786,
        };

        private static readonly HashSet<int> TenThousandHpBufferBattles = new HashSet<int>
        {
            4, 14, 57, 73, 76, 83, 84, 132, 144, 147, 155, 160, 163, 191, 211,
            294, 295, 296, 299, 300, 301, 302, 303, 334, 335, 336, 337, 338,
            525, 889, 890, 891, 931, 936, 937, 938,
        };

        private static readonly HashSet<int> Inverted65kHpScriptBattles = new HashSet<int>
        {
            74, 316, 317, 318, 326, 865, 866, 867, 872, 873, 874, 892, 893, 934,
        };

        /// <summary>
        /// Resets cached scaling metadata and per-battle guards back to default state.
        /// </summary>
        public static void Reset()
        {
            lock (_syncLock)
            {
                ScaleEnemiesEnabled = true;
                EnemyAbilityScalingMode = AbilityScalingScaled;
                ScaleAbilityPowerEnabled = true;
                ScaleSpellTiersEnabled = true;
                DungeonScalingEnabled = true;
                WorldMapBossScalingMode = BossModePartyPlusOffset;
                ExpMultiplier = DefaultExpMultiplier;
                ApMultiplier = DefaultApMultiplier;
                GilMultiplier = DefaultGilMultiplier;
                _regionTargetLevels.Clear();
                _regionTiers.Clear();
                LastNonBattleMode = 0;
                LastFieldMapNo = 0;
                LastWorldMapNo = 0;
                _lastScaledScene = null;
                _scaledUnitIds.Clear();
                _abilitiesScaledForCurrentScene = false;
                _lastEnemyHelpSignature = null;
            }
        }

        /// <summary>
        /// Tracks the most recent non-battle mode and map numbers from the main loop so battle
        /// initialization reliably distinguishes World Map encounters from Field Map battles.
        /// </summary>
        public static void RecordNonBattleContext(byte mode, short fldMapNo, short wldMapNo)
        {
            if (mode == 1 || mode == 3)
            {
                LastNonBattleMode = mode;
                LastFieldMapNo = fldMapNo;
                LastWorldMapNo = wldMapNo;
            }
        }

        /// <summary>
        /// Parses scaling options and region accessibility data from Archipelago slot_data.
        /// Supports native dictionaries and JSON-stringified objects from the Launcher Bridge.
        /// </summary>
        public static void SyncFromSlotData(Dictionary<string, object> slotData)
        {
            if (slotData == null)
                return;

            lock (_syncLock)
            {
                bool scaleEnabled = true;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "scale_enemies", out int rawScale))
                    scaleEnabled = rawScale != 0;
                ScaleEnemiesEnabled = scaleEnabled;

                bool allPasses = false;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "all_passes", out int rawAllPasses))
                    allPasses = rawAllPasses != 0;

                if (SlotDataParser.TryGetBoolOrInt(slotData, "dungeon_scaling_enabled", out int rawDungeonScale))
                    DungeonScalingEnabled = scaleEnabled && rawDungeonScale != 0;
                else
                    DungeonScalingEnabled = scaleEnabled && !allPasses;

                if (SlotDataParser.TryGetBoolOrInt(slotData, "world_map_boss_scaling", out int rawBossMode))
                    WorldMapBossScalingMode = Math.Max(BossModeVanilla, Math.Min(BossModeScaleLikeNormal, rawBossMode));

                int abilityMode = AbilityScalingScaled;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "enemy_ability_scaling", out int rawAbilityMode))
                    abilityMode = Math.Max(AbilityScalingVanilla, Math.Min(AbilityScalingScaled, rawAbilityMode));
                EnemyAbilityScalingMode = abilityMode;
                ScaleAbilityPowerEnabled = scaleEnabled && abilityMode >= AbilityScalingScaled;
                ScaleSpellTiersEnabled = scaleEnabled && abilityMode >= AbilityScalingScaled;

                if (SlotDataParser.TryGetBoolOrInt(slotData, "exp_multiplier", out int rawExpMult))
                    ExpMultiplier = ClampRewardMultiplier(rawExpMult);
                else
                    ExpMultiplier = DefaultExpMultiplier;

                if (SlotDataParser.TryGetBoolOrInt(slotData, "ap_multiplier", out int rawApMult))
                    ApMultiplier = ClampRewardMultiplier(rawApMult);
                else
                    ApMultiplier = DefaultApMultiplier;

                if (SlotDataParser.TryGetBoolOrInt(slotData, "gil_multiplier", out int rawGilMult))
                    GilMultiplier = ClampRewardMultiplier(rawGilMult);
                else
                    GilMultiplier = DefaultGilMultiplier;

                if (slotData.TryGetValue("region_target_levels", out object rawLevels) && rawLevels != null)
                {
                    _regionTargetLevels.Clear();
                    SlotDataParser.ParseIntMap(rawLevels, _regionTargetLevels, "APEnemyScalingManager");
                }

                if (slotData.TryGetValue("region_tiers", out object rawTiers) && rawTiers != null)
                {
                    _regionTiers.Clear();
                    SlotDataParser.ParseDoubleMap(rawTiers, _regionTiers, "APEnemyScalingManager");
                }

                APBootstrap.Log($"[APEnemyScalingManager] Synced slot_data: Scale={ScaleEnemiesEnabled}, DungeonScale={DungeonScalingEnabled}, BossMode={WorldMapBossScalingMode}, AbilityScale={EnemyAbilityScalingMode}, ExpMult=x{ExpMultiplier}, ApMult=x{ApMultiplier}, GilMult=x{GilMultiplier}, Regions={_regionTargetLevels.Count}.");
            }
        }

        private static string GetLegacyBaseRegionFallback(string regionName)
        {
            if (regionName.StartsWith("Lindblum (Disc ", StringComparison.Ordinal)) return "Lindblum";
            if (regionName.StartsWith("Dali (Disc ", StringComparison.Ordinal)) return "Dali";
            if (regionName.StartsWith("Treno (Disc ", StringComparison.Ordinal)) return "Treno";
            if (regionName.StartsWith("Black Mage Village (Disc ", StringComparison.Ordinal)) return "Black Mage Village";
            if (regionName.StartsWith("Alexandria (Disc ", StringComparison.Ordinal)) return "Alexandria";
            return null;
        }

        public static bool TryGetRegionTargetLevel(string regionName, out int targetLevel)
        {
            if (string.IsNullOrEmpty(regionName))
            {
                targetLevel = 0;
                return false;
            }

            lock (_syncLock)
            {
                if (_regionTargetLevels.TryGetValue(regionName, out targetLevel))
                    return true;

                string fallback = GetLegacyBaseRegionFallback(regionName);
                return !string.IsNullOrEmpty(fallback) && _regionTargetLevels.TryGetValue(fallback, out targetLevel);
            }
        }

        public static bool TryGetRegionTier(string regionName, out double tier)
        {
            if (string.IsNullOrEmpty(regionName))
            {
                tier = 0.0;
                return false;
            }

            lock (_syncLock)
            {
                if (_regionTiers.TryGetValue(regionName, out tier))
                    return true;

                string fallback = GetLegacyBaseRegionFallback(regionName);
                return !string.IsNullOrEmpty(fallback) && _regionTiers.TryGetValue(fallback, out tier);
            }
        }

        public static bool IsExcludedSpecialEncounter(int battleId, string enemyName = null)
        {
            if (ExcludedSpecialBattleIds.Contains(battleId))
                return true;

            if (!string.IsNullOrEmpty(enemyName))
            {
                if (enemyName.IndexOf("Ragtime", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                if (string.Equals(enemyName.Trim(), "True", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(enemyName.Trim(), "False", StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        public static bool IsWorldMapBossEncounter(int battleId, string enemyName, out bool isYan)
        {
            isYan = false;
            if (IsExcludedSpecialEncounter(battleId, enemyName))
                return false;

            if (HostileYanBattleIds.Contains(battleId))
            {
                isYan = true;
                return true;
            }

            if (GrandDragonBattleIds.Contains(battleId))
                return true;

            if (!string.IsNullOrEmpty(enemyName))
            {
                if (enemyName.IndexOf("Grand Dragon", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                if (string.Equals(enemyName.Trim(), "Yan", StringComparison.OrdinalIgnoreCase))
                {
                    isYan = true;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Returns the minimum scaling floor and party-level offset for optional endgame/midgame
        /// superbosses that live inside early-sphere regions (e.g., Quale in Qu's Marsh, Tantarian
        /// in Alexandria Disc 2, Behemoth in Treno Disc 3, Hades in Memoria, Ozma in Air Garden).
        /// </summary>
        public static bool TryGetSuperbossScalingFloor(int battleId, out int minLevel, out int partyOffset)
        {
            switch (battleId)
            {
                case 930: // Tantarian (vanilla Lv 41, Alexandria Disc 2)
                    minLevel = 35; partyOffset = 5; return true;
                case 339: // Behemoth (vanilla Lv 58, Treno Disc 3/4)
                    minLevel = 45; partyOffset = 5; return true;
                case 330: // Quale (vanilla Lv 76, Qu's Marsh / Lachenta Wetlands)
                    minLevel = 55; partyOffset = 10; return true;
                case 191: // Hades (vanilla Lv 92, Memoria)
                    minLevel = 65; partyOffset = 15; return true;
                case 211: // Ozma (vanilla Lv 99, Chocobo's Air Garden)
                case 57:  // Ozma (weakened after Friendly Monsters)
                    minLevel = 70; partyOffset = 20; return true;
                default:
                    minLevel = 0; partyOffset = 0; return false;
            }
        }

        public static bool IsTenThousandHpBufferBattle(int battleId)
        {
            return TenThousandHpBufferBattles.Contains(battleId);
        }

        /// <summary>
        /// Returns true when the +10,000 HP cutscene buffer on a Pandemonium gauntlet boss
        /// (155 Amdusias, 160 Abadon, 163 Shell Dragon) will actually be removed by its script
        /// given which story characters are in the active party.
        /// </summary>
        public static bool IsTenThousandHpBufferActiveForParty(int battleId, bool hasZidane, bool hasGarnet, bool hasFreya, bool hasAmarant)
        {
            switch (battleId)
            {
                case 155:
                    return hasZidane && hasFreya && hasAmarant;
                case 160:
                    return hasZidane;
                case 163:
                    return hasZidane && hasGarnet;
                default:
                    return true;
            }
        }

        /// <summary>
        /// Checks the live active party (slots 0..3) to determine whether a battle's +10,000 HP
        /// cutscene buffer will be cleared by its battle script.
        /// </summary>
        public static bool IsTenThousandHpBufferActiveForCurrentParty(int battleId)
        {
            if (battleId != 155 && battleId != 160 && battleId != 163)
                return true;

            try
            {
                PLAYER[] members = APPartyManager.GetFF9State()?.party?.member;
                if (members == null)
                    return true;

                bool hasZidane = false;
                bool hasGarnet = false;
                bool hasFreya = false;
                bool hasAmarant = false;
                for (int i = 0; i < 4 && i < members.Length; i++)
                {
                    CharacterId? cid = members[i]?.info?.slot_no;
                    if (cid == CharacterId.Zidane) hasZidane = true;
                    else if (cid == CharacterId.Garnet) hasGarnet = true;
                    else if (cid == CharacterId.Freya) hasFreya = true;
                    else if (cid == CharacterId.Amarant) hasAmarant = true;
                }
                return IsTenThousandHpBufferActiveForParty(battleId, hasZidane, hasGarnet, hasFreya, hasAmarant);
            }
            catch
            {
                return true;
            }
        }

        public static bool IsInverted65kHpScriptBattle(int battleId)
        {
            return Inverted65kHpScriptBattles.Contains(battleId);
        }

        /// <summary>
        /// Resolves a canonical FF9 field map ID to the matching APWorld region name in world/regions.py.
        /// </summary>
        public static string ResolveRegionForFieldMap(int fldMapNo)
        {
            int scenarioCounter = APEntranceManager.ActiveEraScenarioCounter;
            if (scenarioCounter <= 0)
            {
                try
                {
                    if (FF9StateSystem.EventState != null)
                        scenarioCounter = FF9StateSystem.EventState.ScenarioCounter;
                }
                catch { }
            }
            return ResolveRegionForFieldMap(fldMapNo, scenarioCounter);
        }

        public static string ResolveRegionForFieldMap(int fldMapNo, int scenarioCounter)
        {
            return FF9RegionMap.ResolveRegionForFieldMap(fldMapNo, scenarioCounter);
        }

        /// <summary>
        /// Resolves the target scaling level for an enemy in the current battle context.
        /// Returns 0 when scaling should not be applied (vanilla behavior).
        /// </summary>
        public static int ResolveBattleTargetLevel(
            bool isWorldMap,
            int fldMapNo,
            int battleId,
            string enemyName,
            int activePartyAvgLevel,
            int startingLevel)
        {
            if (!ScaleEnemiesEnabled)
                return 0;

            if (IsExcludedSpecialEncounter(battleId, enemyName))
                return 0;

            bool isYan;
            if (IsWorldMapBossEncounter(battleId, enemyName, out isYan))
            {
                if (WorldMapBossScalingMode == BossModeVanilla)
                    return 0;

                if (WorldMapBossScalingMode == BossModePartyPlusOffset)
                {
                    int avgParty = Math.Max(1, activePartyAvgLevel);
                    return isYan
                        ? Math.Min(99, Math.Max(avgParty + 25, 50))
                        : Math.Min(99, Math.Max(avgParty + 15, 35));
                }
            }

            if (isWorldMap)
            {
                int avg = Math.Max(1, activePartyAvgLevel);
                return Math.Max(1, Math.Min(95, avg));
            }

            if (!DungeonScalingEnabled)
                return 0;

            string region = ResolveRegionForFieldMap(fldMapNo);
            int regionLevel = 0;
            if (!string.IsNullOrEmpty(region))
                TryGetRegionTargetLevel(region, out regionLevel);

            if (TryGetSuperbossScalingFloor(battleId, out int superbossFloor, out int partyOffset))
            {
                int avgParty = Math.Max(1, activePartyAvgLevel);
                int floored = Math.Max(regionLevel, Math.Max(avgParty + partyOffset, superbossFloor));
                return Math.Max(1, Math.Min(99, floored));
            }

            if (regionLevel > 0)
                return Math.Max(1, Math.Min(99, regionLevel));

            return 0;
        }

        public static double GetPartySizeHpMultiplier(int effectivePartySize)
        {
            switch (Math.Max(1, Math.Min(4, effectivePartySize)))
            {
                case 1: return 0.60;
                case 2: return 0.75;
                case 3: return 0.90;
                default: return 1.00;
            }
        }

        public static double GetPartySizeAtkMultiplier(int effectivePartySize)
        {
            switch (Math.Max(1, Math.Min(4, effectivePartySize)))
            {
                case 1: return 0.85;
                case 2: return 0.92;
                case 3: return 0.96;
                default: return 1.00;
            }
        }

        /// <summary>
        /// Resolves the effective party size (1..4) for enemy stat scaling.
        /// Uses recruited roster count (capped at 4) so benching members cannot cheese bosses,
        /// with an automatic fallback to activeBattlePartyCount if a battle script hides members below SavedParty.
        /// </summary>
        public static int ResolveEffectivePartySizeForScaling(int activeBattlePartyCount, int savedPartyCount, int recruitedCount)
        {
            int clampedRecruited = Math.Max(1, Math.Min(4, recruitedCount > 0 ? recruitedCount : 4));
            if (activeBattlePartyCount > 0 && savedPartyCount > 0 && activeBattlePartyCount < savedPartyCount)
                return Math.Max(1, Math.Min(4, activeBattlePartyCount));
            return clampedRecruited;
        }

        /// <summary>
        /// Computes damped power-law scaled stats and rewards for an enemy from its baseline parameters.
        /// Preserves +10,000 boss death-threshold HP buffers, caps 65,535 inverted-HP script battles,
        /// and scales enemy HP/ATK by effective recruited party size (1..4).
        /// </summary>
        public static EnemyStatSnapshot ComputeScaledStats(
            EnemyStatSnapshot orig,
            int targetLevel,
            bool isWorldMap,
            int battleId = 0,
            uint enemyFlags = 0,
            int effectivePartySize = 4,
            bool? has10kBufferOverride = null,
            bool scaleMaxMp = true)
        {
            if (targetLevel <= 0)
                return orig;

            double r = (double)targetLevel / Math.Max((int)orig.Level, 1);
            r = Math.Max(0.08, Math.Min(20.0, r));

            double partyHpMult = GetPartySizeHpMultiplier(effectivePartySize);
            double partyAtkMult = GetPartySizeAtkMultiplier(effectivePartySize);

            bool bufferAllowed = has10kBufferOverride ?? true;
            bool has10kBuffer = orig.MaxHp > 10000u && (IsTenThousandHpBufferBattle(battleId) || (enemyFlags & 4u) != 0);
            bool has65kInverted = IsInverted65kHpScriptBattle(battleId);

            uint maxHp;
            if (has10kBuffer)
            {
                uint logical = orig.MaxHp - 10000u;
                uint scaledLogical = (uint)Math.Max(1.0, Math.Round(logical * Math.Pow(r, 1.05) * partyHpMult));
                maxHp = bufferAllowed
                    ? Math.Min(999999u, 10000u + scaledLogical)
                    : Math.Min(999999u, scaledLogical);
            }
            else if (orig.MaxHp > 0)
            {
                maxHp = (uint)Math.Max(10.0, Math.Round(orig.MaxHp * Math.Pow(r, 1.05) * partyHpMult));
                maxHp = Math.Min(maxHp, has65kInverted ? 55000u : 999999u);
            }
            else
            {
                maxHp = 0u;
            }

            double atkExp = (isWorldMap && r < 1.0) ? 0.75 : 0.55;
            int str = (int)Math.Round(orig.Strength * Math.Pow(r, atkExp) * partyAtkMult);
            int mgc = (int)Math.Round(orig.Magic * Math.Pow(r, atkExp) * partyAtkMult);
            if (isWorldMap && r < 1.0 && targetLevel <= 12)
            {
                int earlyAtkCap = Math.Max(6, targetLevel * 2 + 6);
                str = Math.Min(str, earlyAtkCap);
                mgc = Math.Min(mgc, earlyAtkCap);
            }
            str = Math.Max(1, Math.Min(255, str));
            mgc = Math.Max(1, Math.Min(255, mgc));

            int pdef = orig.PhysicalDefence > 0
                ? Math.Max(1, (int)Math.Round(orig.PhysicalDefence * Math.Pow(r, 0.30)))
                : 0;
            int mdef = orig.MagicalDefence > 0
                ? Math.Max(1, (int)Math.Round(orig.MagicalDefence * Math.Pow(r, 0.30)))
                : 0;
            if (r < 1.0 && targetLevel <= 12)
            {
                int earlyDefCap = Math.Max(2, targetLevel + 6);
                pdef = Math.Min(pdef, earlyDefCap);
                mdef = Math.Min(mdef, earlyDefCap);
            }
            pdef = Math.Max(0, Math.Min(250, pdef));
            mdef = Math.Max(0, Math.Min(250, mdef));

            int spd = (int)Math.Round(orig.Speed * Math.Pow(r, 0.15));
            int spdMin = Math.Min((int)orig.Speed, 10);
            int spdMax = Math.Max((int)orig.Speed, 45);
            spd = Math.Max(spdMin, Math.Min(spdMax, spd));
            spd = Math.Max(1, Math.Min(60, spd));

            int spr = Math.Max(1, Math.Min(60, (int)Math.Round(orig.Spirit * Math.Pow(r, 0.25))));

            double xpExp = isWorldMap ? 1.60 : 1.35;
            uint exp = orig.Exp > 0
                ? (uint)Math.Max(1.0, Math.Min(9999999.0, Math.Round(orig.Exp * Math.Pow(r, xpExp))))
                : 0u;
            uint gil = orig.Gil > 0
                ? (uint)Math.Max(1.0, Math.Min(9999999.0, Math.Round(orig.Gil * Math.Pow(r, 1.10))))
                : 0u;

            uint maxMp = scaleMaxMp ? ComputeScaledMaxMp(orig.MaxMp, r) : orig.MaxMp;

            return new EnemyStatSnapshot
            {
                Level = (byte)Math.Max(1, Math.Min(99, targetLevel)),
                MaxHp = maxHp,
                MaxMp = maxMp,
                Strength = (byte)str,
                Magic = (byte)mgc,
                PhysicalDefence = pdef,
                MagicalDefence = mdef,
                Speed = (byte)spd,
                Spirit = (byte)spr,
                Exp = exp,
                Gil = gil,
            };
        }

        /// <summary>
        /// Applies difficulty scaling once per enemy unit during battle initialization.
        /// Safe to call repeatedly across InitBattle/InitPlayerData/Update hooks.
        /// </summary>
        public static void ApplyBattleScalingIfNeeded()
        {
            if (!ScaleEnemiesEnabled || APPartyManager.TestStateOverride != null)
                return;

            try
            {
                ApplyBattleScalingIfNeededInternal();
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APEnemyScalingManager] ApplyBattleScalingIfNeeded note: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ApplyBattleScalingIfNeededInternal()
        {
            FF9StateBattleSystem btlsys = FF9StateSystem.Battle?.FF9Battle;
            if (btlsys == null || btlsys.btl_data == null || btlsys.enemy == null)
                return;

            // Wait until the new battle has entered BTL_PHASE_LOAD..BTL_PHASE_MENU_ON (2..4)
            // and btl_init.InitEnemyData has set ff9btl_load_status_enemy (8).
            // This prevents scaling stale enemy data at IL_0000 of battle.InitBattle() before
            // FF9.btl_sys.InitBattleSystem() resets btl_load_status and btl_phase.
            if ((btlsys.btl_load_status & 8) == 0 || btlsys.btl_phase < 2 || btlsys.btl_phase > 4)
                return;

            lock (_syncLock)
            {
                if (!object.ReferenceEquals(btlsys.btl_scene, _lastScaledScene))
                {
                    _lastScaledScene = btlsys.btl_scene;
                    _scaledUnitIds.Clear();
                    _abilitiesScaledForCurrentScene = false;
                }
            }

            int battleId = FF9StateSystem.Battle != null
                ? FF9StateSystem.Battle.battleMapIndex
                : (FF9StateSystem.Common?.FF9?.btlMapNo ?? 0);

            bool isWorldMap = IsCurrentBattleOnWorldMap();
            short liveFldMapNo = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;
            int fldMapNo = liveFldMapNo > 0 ? liveFldMapNo : LastFieldMapNo;
            int avgPartyLevel = APReceiver.GetAveragePartyLevel(CharacterId.NONE);
            int startingLevel = APSpawnManager.StartingLevel;

            int activeBattlePartyCount = 0;
            for (int pIdx = 0; pIdx < 4 && pIdx < btlsys.btl_data.Length; pIdx++)
            {
                BTL_DATA pBtl = btlsys.btl_data[pIdx];
                if (pBtl != null && pBtl.bi != null && pBtl.bi.player != 0 && pBtl.btl_id != 0)
                    activeBattlePartyCount++;
            }
            if (activeBattlePartyCount == 0 && FF9StateSystem.Common?.FF9?.party?.member != null)
            {
                PLAYER[] members = FF9StateSystem.Common.FF9.party.member;
                for (int pIdx = 0; pIdx < 4 && pIdx < members.Length; pIdx++)
                {
                    if (members[pIdx] != null)
                        activeBattlePartyCount++;
                }
            }

            int savedPartyCount = 0;
            if (APPartyManager.SavedParty != null)
            {
                for (int sIdx = 0; sIdx < 4 && sIdx < APPartyManager.SavedParty.Length; sIdx++)
                {
                    if (APPartyManager.SavedParty[sIdx] != CharacterId.NONE)
                        savedPartyCount++;
                }
            }

            int recruitedCount = APReceiver.Instance != null
                ? APReceiver.Instance.GetRecruitedCharacters().Count
                : activeBattlePartyCount;
            int effectivePartySize = ResolveEffectivePartySizeForScaling(activeBattlePartyCount, savedPartyCount, recruitedCount);

            int scaledOrigLevelSum = 0;
            int scaledEnemyCount = 0;
            int sceneTargetLevel = 0;

            for (int i = 0; i < btlsys.enemy.Length && (4 + i) < btlsys.btl_data.Length; i++)
            {
                BTL_DATA btl = btlsys.btl_data[4 + i];
                ENEMY enemy = btlsys.enemy[i];
                if (btl == null || btl.bi == null || btl.bi.player != 0 || btl.btl_id == 0 || enemy == null || enemy.et == null)
                    continue;

                lock (_syncLock)
                {
                    if (!_scaledUnitIds.Add(btl.btl_id))
                        continue;
                }

                int targetLevel = ResolveBattleTargetLevel(
                    isWorldMap,
                    fldMapNo,
                    battleId,
                    enemy.et.name,
                    avgPartyLevel,
                    startingLevel);

                bool bufferActive = IsTenThousandHpBufferActiveForCurrentParty(battleId);
                if (targetLevel <= 0)
                {
                    if (!bufferActive && IsTenThousandHpBufferBattle(battleId) && btl.max != null && btl.max.hp > 10000u)
                    {
                        uint strippedHp = btl.max.hp - 10000u;
                        btl.max.hp = strippedHp;
                        if (btl.cur != null && btl.cur.hp > 10000u)
                            btl.cur.hp -= 10000u;
                        if (enemy.et.max != null && enemy.et.max.hp > 10000u)
                            enemy.et.max.hp -= 10000u;
                        if (enemy.info != null && (enemy.info.flags & 4) != 0)
                            enemy.info.flags = (ushort)(enemy.info.flags & ~4);
                    }
                    continue;
                }

                EnemyStatSnapshot orig = ReadOriginalSnapshot(btlsys, i, btl, enemy);
                uint enemyFlags = enemy.info != null ? (uint)enemy.info.flags : 0u;
                EnemyStatSnapshot scaled = ComputeScaledStats(orig, targetLevel, isWorldMap, battleId, enemyFlags, effectivePartySize, bufferActive, scaleMaxMp: ScaleAbilityPowerEnabled);

                if (!bufferActive && enemy.info != null && (enemy.info.flags & 4) != 0)
                    enemy.info.flags = (ushort)(enemy.info.flags & ~4);

                btl.level = scaled.Level;
                enemy.et.level = scaled.Level;

                if (btl.max != null)
                    btl.max.hp = scaled.MaxHp;
                if (btl.cur != null)
                    btl.cur.hp = scaled.MaxHp;
                if (enemy.et.max != null)
                    enemy.et.max.hp = scaled.MaxHp;

                if (ScaleAbilityPowerEnabled && orig.MaxMp > 0u)
                {
                    if (btl.max != null)
                        btl.max.mp = scaled.MaxMp;
                    if (btl.cur != null)
                        btl.cur.mp = scaled.MaxMp;
                    if (enemy.et.max != null)
                        enemy.et.max.mp = scaled.MaxMp;
                }

                if (btl.elem != null)
                {
                    btl.elem.str = scaled.Strength;
                    btl.elem.mgc = scaled.Magic;
                    btl.elem.dex = scaled.Speed;
                    btl.elem.wpr = scaled.Spirit;
                }

                if (btl.defence != null)
                {
                    btl.defence.PhysicalDefence = scaled.PhysicalDefence;
                    btl.defence.MagicalDefence = scaled.MagicalDefence;
                }

                enemy.bonus_exp = scaled.Exp;
                enemy.bonus_gil = scaled.Gil;

                if (btl.bi.slave == 0 && btl.max != null)
                {
                    btl.max.at = btl_para.GetMaxATB(new Memoria.BattleUnit(btl));
                    btl_para.SetupATBCoef(btl, btl_para.GetATBCoef());
                    if (btl.cur != null && btl.cur.at >= btl.max.at && btl.max.at > 0)
                        btl.cur.at = (short)(btl.max.at - 1);
                }

                scaledOrigLevelSum += Math.Max((int)orig.Level, 1);
                scaledEnemyCount++;
                if (targetLevel > sceneTargetLevel)
                    sceneTargetLevel = targetLevel;

                string mpLog = (ScaleAbilityPowerEnabled && orig.MaxMp > 0u) ? $", MP {orig.MaxMp}->{scaled.MaxMp}" : string.Empty;
                APBootstrap.Log(
                    $"[APEnemyScalingManager] Scaled '{enemy.et.name}' (Battle {battleId}, {(isWorldMap ? "WorldMap" : $"Map {fldMapNo}")}, Party={effectivePartySize}) " +
                    $"Lv {orig.Level}->{scaled.Level}, HP {orig.MaxHp}->{scaled.MaxHp}{mpLog}, XP {orig.Exp}->{scaled.Exp}.");
            }

            if ((ScaleAbilityPowerEnabled || ScaleSpellTiersEnabled) && scaledEnemyCount > 0 && sceneTargetLevel > 0)
            {
                bool shouldScaleAbilities = false;
                lock (_syncLock)
                {
                    if (!_abilitiesScaledForCurrentScene)
                    {
                        _abilitiesScaledForCurrentScene = true;
                        shouldScaleAbilities = true;
                    }
                }

                if (shouldScaleAbilities)
                {
                    int avgOrigLevel = Math.Max(1, (int)Math.Round(scaledOrigLevelSum / (double)scaledEnemyCount, MidpointRounding.AwayFromZero));
                    ScaleBattleAbilitiesInternal(btlsys, avgOrigLevel, sceneTargetLevel, effectivePartySize, battleId);
                }
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool IsCurrentBattleOnWorldMap()
        {
            if (LastNonBattleMode == 3)
                return true;
            if (LastNonBattleMode == 1)
                return false;

            FF9StateSystem sys = FF9StateSystem.Instance;
            if (sys != null && sys.prevMode == 3)
                return true;

            FF9StateGlobal ff9 = FF9StateSystem.Common?.FF9;
            return ff9 != null && ff9.fldMapNo <= 0 && ff9.wldMapNo >= 9000;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static EnemyStatSnapshot ReadOriginalSnapshot(FF9StateBattleSystem btlsys, int enemyIdx, BTL_DATA btl, ENEMY enemy)
        {
            try
            {
                BTL_SCENE scene = btlsys.btl_scene;
                if (scene?.MonAddr != null)
                {
                    int resolvedTypeNo = -1;
                    if (btlsys.enemy_type != null && enemy?.et != null)
                    {
                        resolvedTypeNo = btlsys.enemy_type.IndexOf(enemy.et);
                    }

                    if (resolvedTypeNo < 0 && scene.PatAddr != null && scene.PatNum < scene.PatAddr.Length)
                    {
                        SB2_PATTERN pat = scene.PatAddr[scene.PatNum];
                        if (pat?.Monster != null && enemyIdx < pat.Monster.Length && pat.Monster[enemyIdx] != null)
                        {
                            resolvedTypeNo = pat.Monster[enemyIdx].TypeNo;
                        }
                    }

                    if (resolvedTypeNo >= 0 && resolvedTypeNo < scene.MonAddr.Length && scene.MonAddr[resolvedTypeNo] != null)
                    {
                        SB2_MON_PARM mon = scene.MonAddr[resolvedTypeNo];
                        return new EnemyStatSnapshot
                        {
                            Level = mon.Level,
                            MaxHp = mon.MaxHP,
                            MaxMp = mon.MaxMP,
                            Strength = mon.Element != null ? mon.Element.Strength : (byte)1,
                            Magic = mon.Element != null ? mon.Element.Magic : (byte)1,
                            PhysicalDefence = mon.PhysicalDefence,
                            MagicalDefence = mon.MagicalDefence,
                            Speed = mon.Element != null ? mon.Element.Speed : (byte)20,
                            Spirit = mon.Element != null ? mon.Element.Spirit : (byte)10,
                            Exp = mon.WinExp,
                            Gil = mon.WinGil,
                        };
                    }
                }
            }
            catch
            {
            }

            return new EnemyStatSnapshot
            {
                Level = btl.level > 0 ? btl.level : enemy.et.level,
                MaxHp = btl.max != null ? btl.max.hp : 0u,
                MaxMp = btl.max != null ? btl.max.mp : 0u,
                Strength = btl.elem != null ? btl.elem.str : (byte)1,
                Magic = btl.elem != null ? btl.elem.mgc : (byte)1,
                PhysicalDefence = btl.defence != null ? btl.defence.PhysicalDefence : 0,
                MagicalDefence = btl.defence != null ? btl.defence.MagicalDefence : 0,
                Speed = btl.elem != null ? btl.elem.dex : (byte)20,
                Spirit = btl.elem != null ? btl.elem.wpr : (byte)10,
                Exp = enemy.bonus_exp,
                Gil = enemy.bonus_gil,
            };
        }

        public static int ClampRewardMultiplier(int value)
        {
            return Math.Max(MinRewardMultiplier, Math.Min(MaxRewardMultiplier, value));
        }

        public static uint ScaleBattleBonusExp(uint baseExp, int multiplier)
        {
            if (baseExp == 0u)
                return 0u;
            ulong scaled = (ulong)baseExp * (ulong)ClampRewardMultiplier(multiplier);
            return scaled >= MaxBattleBonusExp ? MaxBattleBonusExp : (uint)scaled;
        }

        public static ushort ScaleBattleBonusAp(ushort baseAp, int multiplier)
        {
            if (baseAp == 0)
                return 0;
            ulong scaled = (ulong)baseAp * (ulong)ClampRewardMultiplier(multiplier);
            return scaled >= MaxBattleBonusAp ? MaxBattleBonusAp : (ushort)scaled;
        }

        public static int ScaleBattleBonusGil(int baseGil, int multiplier)
        {
            if (baseGil <= 0)
                return baseGil;
            long scaled = (long)baseGil * (long)ClampRewardMultiplier(multiplier);
            return scaled >= MaxBattleBonusGil ? MaxBattleBonusGil : (int)scaled;
        }

        public static bool ShouldApplyBattleRewardMultipliers(byte btlResult)
        {
            return btlResult == APBossManager.BtlResultVictory
                || btlResult == APBossManager.BtlResultVictoryNoPose
                || btlResult == APBossManager.BtlResultEnemyFlee;
        }

        /// <summary>
        /// Applies configured <c>exp_multiplier</c>, <c>ap_multiplier</c>, and <c>gil_multiplier</c>
        /// to <c>battle.btl_bonus</c> once at the end of a victorious battle before <c>BattleResultUI</c>
        /// distributes rewards.
        /// </summary>
        public static void ApplyBattleRewardMultipliersIfNeeded(byte btlResult)
        {
            if (APEngineTracer.IsBattleAuditRunning || !ShouldApplyBattleRewardMultipliers(btlResult))
                return;

            int expMult;
            int apMult;
            int gilMult;
            lock (_syncLock)
            {
                expMult = ClampRewardMultiplier(ExpMultiplier);
                apMult = ClampRewardMultiplier(ApMultiplier);
                gilMult = ClampRewardMultiplier(GilMultiplier);
            }

            if (expMult == 1 && apMult == 1 && gilMult == 1)
                return;

            try
            {
                ApplyBattleRewardMultipliersInternal(expMult, apMult, gilMult);
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APEnemyScalingManager] ApplyBattleRewardMultipliersIfNeeded note: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ApplyBattleRewardMultipliersInternal(int expMult, int apMult, int gilMult)
        {
            BONUS bonus = battle.btl_bonus;
            if (bonus == null)
                return;

            uint origExp = bonus.exp;
            ushort origAp = bonus.ap;
            int origGil = bonus.gil;
            uint newExp = ScaleBattleBonusExp(origExp, expMult);
            ushort newAp = ScaleBattleBonusAp(origAp, apMult);
            int newGil = ScaleBattleBonusGil(origGil, gilMult);

            if (newExp != origExp || newAp != origAp || newGil != origGil)
            {
                bonus.exp = newExp;
                bonus.ap = newAp;
                bonus.gil = newGil;
                APBootstrap.Log($"[APEnemyScalingManager] Applied battle reward multipliers (EXP x{expMult}: {origExp}->{newExp}, AP x{apMult}: {origAp}->{newAp}, Gil x{gilMult}: {origGil}->{newGil}).");
            }
        }
    }
}
