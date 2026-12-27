using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Memoria.Archipelago;
using Memoria.Data;

namespace Memoria.Archipelago.Tests.Suites
{
    [TestSuite(8, "Enemy & Shop Scaling")]
    public static class ScalingAndShopTests
    {
        // Test 48: Enemy difficulty scaling, active-party average level, World Map bosses & region lookup
        [TestCase(1, "[TEST 48] Enemy scaling math, active-party average level, World Map bosses & region lookup")]
        public static void Test48_EnemyScalingMathAndRegionLookup()
        {

            var prevOverride = APPartyManager.TestStateOverride;
            int prevStartingLevel = APSpawnManager.StartingLevel;
            try
            {
                // 1. Active party average ignores lower-level benched reserves
                var mockFF9 = new FF9StateGlobal();
                var zidane = new PLAYER { info = new PLAYER_INFO(CharacterId.Zidane, CharacterSerialNumber.ZIDANE_DAGGER, 0, 0, 0, CharacterPresetId.Zidane), level = 30 };
                var vivi = new PLAYER { info = new PLAYER_INFO(CharacterId.Vivi, CharacterSerialNumber.VIVI, 0, 0, 0, CharacterPresetId.Vivi), level = 30 };
                var steiner = new PLAYER { info = new PLAYER_INFO(CharacterId.Steiner, CharacterSerialNumber.STEINER_OUTDOOR, 0, 0, 0, CharacterPresetId.Steiner), level = 5 };
                var freya = new PLAYER { info = new PLAYER_INFO(CharacterId.Freya, CharacterSerialNumber.FREIJA, 0, 0, 0, CharacterPresetId.Freya), level = 5 };
                zidane.info.party = 1;
                vivi.info.party = 1;
                steiner.info.party = 1;
                freya.info.party = 1;
                mockFF9.player[CharacterId.Zidane] = zidane;
                mockFF9.player[CharacterId.Vivi] = vivi;
                mockFF9.player[CharacterId.Steiner] = steiner;
                mockFF9.player[CharacterId.Freya] = freya;
                mockFF9.party.member[0] = zidane;
                mockFF9.party.member[1] = vivi;
                APPartyManager.TestStateOverride = mockFF9;

                int avgActive = APReceiver.GetAveragePartyLevel(CharacterId.NONE);
                if (avgActive != 30)
                    throw new Exception($"Expected active-only average level 30 (ignoring Lv 5 reserves), got {avgActive}");
                int avgForNewRecruit = APReceiver.GetAveragePartyLevel(CharacterId.Eiko);
                if (avgForNewRecruit != 30)
                    throw new Exception($"Expected recruit average level 30, got {avgForNewRecruit}");

                // 2. SyncFromSlotData parses both native dictionary and JSON-stringified bridge payloads
                APEnemyScalingManager.Reset();
                var dictSlotData = new Dictionary<string, object>
                {
                    { "scale_enemies", 1 },
                    { "all_passes", 0 },
                    { "dungeon_scaling_enabled", 1 },
                    { "world_map_boss_scaling", 1 },
                    { "region_target_levels", new Dictionary<string, int> { { "Ice Cavern", 45 }, { "Alexandria (Disc 1)", 12 }, { "Alexandria (Disc 4)", 48 }, { "Crystal World", 55 } } },
                    { "region_tiers", new Dictionary<string, double> { { "Ice Cavern", 0.78 }, { "Crystal World", 0.98 } } },
                };
                APEnemyScalingManager.SyncFromSlotData(dictSlotData);
                if (!APEnemyScalingManager.ScaleEnemiesEnabled || !APEnemyScalingManager.DungeonScalingEnabled)
                    throw new Exception("Expected scaling and dungeon scaling enabled from dictionary slot_data.");
                if (!APEnemyScalingManager.TryGetRegionTargetLevel("Ice Cavern", out int iceLvl) || iceLvl != 45)
                    throw new Exception($"Expected Ice Cavern target level 45, got {iceLvl}");

                var bridgeJsonSlotData = new Dictionary<string, object>
                {
                    { "scale_enemies", "1" },
                    { "all_passes", "0" },
                    { "dungeon_scaling_enabled", "1" },
                    { "world_map_boss_scaling", "1" },
                    { "region_target_levels", "{\"Ice Cavern\": 45, \"Evil Forest\": 14, \"Desert Palace\": 34, \"Mount Gulug\": 42, \"Memoria\": 50, \"Crystal World\": 55}" },
                    { "region_tiers", "{\"Ice Cavern\": 0.78, \"Crystal World\": 0.98}" },
                };
                APEnemyScalingManager.SyncFromSlotData(bridgeJsonSlotData);
                if (!APEnemyScalingManager.TryGetRegionTargetLevel("Desert Palace", out int dpLvl) || dpLvl != 34)
                    throw new Exception($"Expected Desert Palace target level 34 from JSON string, got {dpLvl}");

                // 3. Field map to canonical region resolution
                if (APEnemyScalingManager.ResolveRegionForFieldMap(100) != "Alexandria (Disc 1)")
                    throw new Exception("Map 100 should resolve to Alexandria (Disc 1).");
                if (APEnemyScalingManager.ResolveRegionForFieldMap(1202) != "Alexandria (Disc 2)")
                    throw new Exception("Map 1202 should resolve to Alexandria (Disc 2).");
                if (APEnemyScalingManager.ResolveRegionForFieldMap(1850) != "Alexandria (Disc 3)")
                    throw new Exception("Map 1850 should resolve to Alexandria (Disc 3).");
                if (APEnemyScalingManager.ResolveRegionForFieldMap(1808) != "Alexandria (Disc 3)" ||
                    APEnemyScalingManager.ResolveRegionForFieldMap(2000) != "Alexandria (Disc 3)")
                    throw new Exception("Maps 1808 and 2000 should resolve to Alexandria (Disc 3).");
                if (APLocationMapper.GetZoneForMapId(1216) != "Alexandria" ||
                    APLocationMapper.GetZoneForMapId(1222) != "Alexandria" ||
                    APLocationMapper.GetZoneForMapId(2000) != "Alexandria")
                    throw new Exception("Maps 1216, 1222, and 2000 should map to Alexandria zone.");
                if (APEnemyScalingManager.ResolveRegionForFieldMap(2450) != "Alexandria (Disc 4)")
                    throw new Exception("Map 2450 should resolve to Alexandria (Disc 4).");
                if (APEnemyScalingManager.ResolveRegionForFieldMap(201) != "Evil Forest")
                    throw new Exception("Map 201 should resolve to Evil Forest.");
                if (APEnemyScalingManager.ResolveRegionForFieldMap(303) != "Ice Cavern")
                    throw new Exception("Map 303 should resolve to Ice Cavern.");
                if (APEnemyScalingManager.ResolveRegionForFieldMap(2203) != "Desert Palace")
                    throw new Exception("Map 2203 should resolve to Desert Palace.");
                if (APEnemyScalingManager.ResolveRegionForFieldMap(2350) != "Mount Gulug")
                    throw new Exception("Map 2350 should resolve to Mount Gulug.");
                if (APEnemyScalingManager.ResolveRegionForFieldMap(2901) != "Memoria")
                    throw new Exception("Map 2901 should resolve to Memoria.");
                if (APEnemyScalingManager.ResolveRegionForFieldMap(2925) != "Crystal World")
                    throw new Exception("Map 2925 should resolve to Crystal World.");

                // 4. Excluded special encounters & World Map bosses
                if (!APEnemyScalingManager.IsExcludedSpecialEncounter(188, "Nymph") ||
                    !APEnemyScalingManager.IsExcludedSpecialEncounter(627, "Ragtime Mouse") ||
                    !APEnemyScalingManager.IsExcludedSpecialEncounter(920, "Yan"))
                    throw new Exception("Friendly Monsters and Ragtime Mouse must be excluded from scaling.");
                if (APEnemyScalingManager.IsExcludedSpecialEncounter(783, "Yan") ||
                    APEnemyScalingManager.IsExcludedSpecialEncounter(57, "Ozma"))
                    throw new Exception("Hostile Yan (783) and Ozma (57) must NOT be excluded.");

                if (!APEnemyScalingManager.IsWorldMapBossEncounter(262, "Grand Dragon", out bool isYan1) || isYan1)
                    throw new Exception("Battle 262 Grand Dragon must classify as non-Yan World Map boss.");
                if (!APEnemyScalingManager.IsWorldMapBossEncounter(783, "Yan", out bool isYan2) || !isYan2)
                    throw new Exception("Battle 783 Yan must classify as Yan World Map boss.");
                if (APEnemyScalingManager.IsWorldMapBossEncounter(920, "Yan", out _))
                    throw new Exception("Friendly Yan (920) must NOT classify as hostile World Map boss.");

                // 5. Target level resolution across World Map, bosses, excluded, and dungeons (with all_passes toggle)
                if (APEnemyScalingManager.ResolveBattleTargetLevel(true, 0, 188, "Nymph", 20, 5) != 0)
                    throw new Exception("Excluded Friendly Monster must resolve target level 0.");
                if (APEnemyScalingManager.ResolveBattleTargetLevel(true, 0, 10, "Ogre", 5, 5) != 5)
                    throw new Exception("World map at starting level 5 should target Lv 5.");
                if (APEnemyScalingManager.ResolveBattleTargetLevel(true, 0, 256, "Blazer Beetle", 7, 5) != 7)
                    throw new Exception("World map at avg Lv 7 should target Lv 7 directly.");
                if (APEnemyScalingManager.ResolveBattleTargetLevel(true, 0, 10, "Ogre", 20, 5) != 20)
                    throw new Exception("World map at avg Lv 20 should target Lv 20 directly.");

                APEnemyScalingManager.WorldMapBossScalingMode = APEnemyScalingManager.BossModeVanilla;
                if (APEnemyScalingManager.ResolveBattleTargetLevel(true, 0, 262, "Grand Dragon", 5, 5) != 0)
                    throw new Exception("BossModeVanilla must return 0 for Grand Dragon.");
                APEnemyScalingManager.WorldMapBossScalingMode = APEnemyScalingManager.BossModePartyPlusOffset;
                if (APEnemyScalingManager.ResolveBattleTargetLevel(true, 0, 262, "Grand Dragon", 5, 5) != 35)
                    throw new Exception("Grand Dragon PartyPlusOffset at Lv 5 must clamp to 35.");
                if (APEnemyScalingManager.ResolveBattleTargetLevel(true, 0, 783, "Yan", 40, 5) != 65)
                    throw new Exception("Yan PartyPlusOffset at Lv 40 must resolve to 65.");
                APEnemyScalingManager.WorldMapBossScalingMode = APEnemyScalingManager.BossModeScaleLikeNormal;
                if (APEnemyScalingManager.ResolveBattleTargetLevel(true, 0, 262, "Grand Dragon", 20, 5) != 20)
                    throw new Exception("BossModeScaleLikeNormal should scale Grand Dragon directly to party avg level.");

                if (APEnemyScalingManager.ResolveBattleTargetLevel(false, 303, 22, "Flan", 5, 5) != 45)
                    throw new Exception("Ice Cavern battle should resolve to sphere target level 45.");

                // all_passes=1 disables dungeon scaling while preserving World Map scaling
                APEnemyScalingManager.SyncFromSlotData(new Dictionary<string, object>
                {
                    { "scale_enemies", 1 },
                    { "all_passes", 1 },
                    { "region_target_levels", new Dictionary<string, int> { { "Ice Cavern", 45 } } },
                });
                if (APEnemyScalingManager.ResolveBattleTargetLevel(false, 303, 22, "Flan", 5, 5) != 0)
                    throw new Exception("all_passes=1 must keep dungeon scaling vanilla (0).");
                if (APEnemyScalingManager.ResolveBattleTargetLevel(true, 0, 10, "Ogre", 5, 5) != 5)
                    throw new Exception("all_passes=1 must keep World Map scaling active.");

                // 6. Stat math verification
                // 6a. World Map downscale: Lv 36 Ogre -> Lv 5 safe for solo Zidane
                var ogre = new EnemyStatSnapshot
                {
                    Level = 36, MaxHp = 2800, Strength = 45, Magic = 28,
                    PhysicalDefence = 18, MagicalDefence = 16, Speed = 24, Spirit = 14,
                    Exp = 1400, Gil = 420
                };
                var ogreScaled = APEnemyScalingManager.ComputeScaledStats(ogre, 5, isWorldMap: true);
                if (ogreScaled.Level != 5 || ogreScaled.MaxHp >= 500 || ogreScaled.MaxHp < 200 ||
                    ogreScaled.Strength > 16 || ogreScaled.Magic > 16 || ogreScaled.Exp >= ogre.Exp)
                {
                    throw new Exception($"Unexpected Lv 36->5 World Map downscale result: HP={ogreScaled.MaxHp}, STR={ogreScaled.Strength}, EXP={ogreScaled.Exp}");
                }

                // 6b. Dungeon upscale: Lv 3 Goblin -> Lv 45 late-sphere dungeon
                var goblin = new EnemyStatSnapshot
                {
                    Level = 3, MaxHp = 60, Strength = 10, Magic = 6,
                    PhysicalDefence = 4, MagicalDefence = 4, Speed = 16, Spirit = 10,
                    Exp = 12, Gil = 18
                };
                var goblinScaled = APEnemyScalingManager.ComputeScaledStats(goblin, 45, isWorldMap: false);
                if (goblinScaled.Level != 45 || goblinScaled.MaxHp < 900 || goblinScaled.PhysicalDefence > 15 || goblinScaled.Exp < 400)
                {
                    throw new Exception($"Unexpected Lv 3->45 Dungeon upscale result: HP={goblinScaled.MaxHp}, DEF={goblinScaled.PhysicalDefence}, EXP={goblinScaled.Exp}");
                }

                // 6c. +10,000 HP buffer boss preservation (Battle 303 Plant Brain)
                var plantBrain = new EnemyStatSnapshot
                {
                    Level = 7, MaxHp = 10916, Strength = 22, Magic = 16,
                    PhysicalDefence = 10, MagicalDefence = 10, Speed = 20, Spirit = 12,
                    Exp = 480, Gil = 490
                };
                var plantBrainDown = APEnemyScalingManager.ComputeScaledStats(plantBrain, 3, isWorldMap: false, battleId: 303);
                if (plantBrainDown.MaxHp <= 10000 || plantBrainDown.MaxHp >= 10916)
                    throw new Exception($"+10,000 HP buffer not preserved on downscale: got {plantBrainDown.MaxHp}");
                var plantBrainUp = APEnemyScalingManager.ComputeScaledStats(plantBrain, 35, isWorldMap: false, battleId: 303);
                if (plantBrainUp.MaxHp < 14000 || plantBrainUp.MaxHp > 20000)
                    throw new Exception($"+10,000 HP buffer inflated improperly on upscale: got {plantBrainUp.MaxHp}");

                // 6d. 65,535 inverted-HP script cap (Battle 326 Gizamaluke)
                var gizamaluke = new EnemyStatSnapshot
                {
                    Level = 16, MaxHp = 3175, Strength = 30, Magic = 24,
                    PhysicalDefence = 12, MagicalDefence = 12, Speed = 22, Spirit = 14,
                    Exp = 1200, Gil = 800
                };
                var gizamalukeExtreme = APEnemyScalingManager.ComputeScaledStats(gizamaluke, 99, isWorldMap: false, battleId: 326);
                if (gizamalukeExtreme.MaxHp > 55000)
                    throw new Exception($"Inverted 65k HP script battle exceeded 55000 cap: got {gizamalukeExtreme.MaxHp}");
            }
            finally
            {
                APEnemyScalingManager.Reset();
                APPartyManager.TestStateOverride = prevOverride;
                APSpawnManager.StartingLevel = prevStartingLevel;
            }

        }

        // Test 49: Progressive multi-era towns, sphere-weighted Shop & Synthesis pools, and ShopUI hook
        [TestCase(2, "[TEST 49] Progressive town passes, sphere-weighted Shop/Synthesis scaling & ShopUI hook")]
        public static void Test49_ProgressiveTownsAndShopScaling()
        {

            APEntranceManager.Reset();
            APEntranceManager.BypassGates = false;
            APEnemyScalingManager.Reset();
            APShopScalingManager.Reset();

            // 1. Progressive unlocking across Lindblum (3), Dali (2), Treno (2), Black Mage Village (2)
            string town, req;
            TownEraOption[] opts;

            APEntranceManager.TryGetMultiEraTownConfig(550, out town, out opts, out req);
            if (town != "Lindblum" || req != "Progressive Lindblum Pass" || opts == null || opts.Length != 0)
                throw new Exception("Lindblum should have 0 era options before receiving Progressive Lindblum Pass.");

            APEntranceManager.UnlockItem("Progressive Lindblum Pass");
            APEntranceManager.TryGetMultiEraTownConfig(550, out town, out opts, out req);
            if (opts.Length != 1 || opts[0].EntryMapNo != 550 || opts[0].ScenarioCounter != 3110)
                throw new Exception("Lindblum Pass x1 should unlock only Disc 1 (Map 550, SC=3110).");

            APEntranceManager.UnlockItem("Progressive Lindblum Pass");
            APEntranceManager.TryGetMultiEraTownConfig(550, out town, out opts, out req);
            if (opts.Length != 2 || opts[1].EntryMapNo != 1300)
                throw new Exception("Lindblum Pass x2 should unlock Disc 1 and Disc 2.");

            APEntranceManager.UnlockItem("Progressive Lindblum Pass");
            APEntranceManager.TryGetMultiEraTownConfig(550, out town, out opts, out req);
            if (opts.Length != 3
                || opts[2].EntryMapNo != 2100 || opts[2].ScenarioCounter != 9320)
                throw new Exception("Lindblum Pass x3 should unlock all 3 Lindblum era options (Disc 1, Disc 2, Disc 3 Potion Quest SC=9320).");

            APEntranceManager.UnlockItem("Progressive Dali Pass");
            APEntranceManager.TryGetMultiEraTownConfig(359, out town, out opts, out req);
            if (req != "Progressive Dali Pass" || opts.Length != 1 || opts[0].EntryMapNo != 359)
                throw new Exception("Dali Pass x1 should unlock only Disc 1 (Map 359).");
            APEntranceManager.UnlockItem("Progressive Dali Pass");
            APEntranceManager.TryGetMultiEraTownConfig(359, out town, out opts, out req);
            if (opts.Length != 2 || opts[1].EntryMapNo != 350)
                throw new Exception("Dali Pass x2 should unlock Disc 1 and Disc 4.");

            APEntranceManager.UnlockItem("Progressive Treno Crest");
            APEntranceManager.TryGetMultiEraTownConfig(900, out town, out opts, out req);
            if (req != "Progressive Treno Crest" || opts.Length != 1 || opts[0].EntryMapNo != 900)
                throw new Exception("Treno Crest x1 should unlock only Disc 2 (Map 900).");
            APEntranceManager.UnlockItem("Progressive Treno Crest");
            APEntranceManager.TryGetMultiEraTownConfig(900, out town, out opts, out req);
            if (opts.Length != 2 || opts[1].EntryMapNo != 1900)
                throw new Exception("Treno Crest x2 should unlock Disc 2 and Disc 3/4.");

            APEntranceManager.UnlockItem("Progressive Black Mage Pass");
            APEntranceManager.TryGetMultiEraTownConfig(1450, out town, out opts, out req);
            if (req != "Progressive Black Mage Pass" || opts.Length != 1 || opts[0].EntryMapNo != 1450 || opts[0].ScenarioCounter != 6212)
                throw new Exception("Black Mage Pass x1 should unlock only Disc 2 Populated Village (Map 1450, SC=6212).");
            if (!APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Black Mage Village", 6212)
                || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Black Mage Village", 5900))
                throw new Exception("Black Mage Village should preserve populated SC=6212 across room transitions while allowing pre-6212 intro progression.");
            APEntranceManager.UnlockItem("Progressive Black Mage Pass");
            APEntranceManager.TryGetMultiEraTownConfig(1450, out town, out opts, out req);
            if (opts.Length != 2 || opts[1].EntryMapNo != 3050)
                throw new Exception("Black Mage Pass x2 should unlock Disc 2 and Disc 4.");

            APEntranceManager.LockItem("Progressive Dali Pass");
            APEntranceManager.TryGetMultiEraTownConfig(359, out town, out opts, out req);
            if (opts.Length != 0)
                throw new Exception("LockItem('Progressive Dali Pass') should revoke Dali era options.");

            // 2. Field-map era resolution for split towns
            if (APEnemyScalingManager.ResolveRegionForFieldMap(561, 3110) != "Lindblum (Disc 1)")
                throw new Exception("Map 561 should resolve to Lindblum (Disc 1).");
            if (APEnemyScalingManager.ResolveRegionForFieldMap(1305, 5200) != "Lindblum (Disc 2)")
                throw new Exception("Map 1305 should resolve to Lindblum (Disc 2).");
            if (APEnemyScalingManager.ResolveRegionForFieldMap(2105, 11090) != "Lindblum (Disc 4)")
                throw new Exception("Map 2105 should resolve to Lindblum (Disc 4).");
            if (APEnemyScalingManager.ResolveRegionForFieldMap(350, 2500) != "Dali (Disc 1)")
                throw new Exception("Map 350 at SC=2500 should resolve to Dali (Disc 1).");
            if (APEnemyScalingManager.ResolveRegionForFieldMap(350, 11090) != "Dali (Disc 4)")
                throw new Exception("Map 350 at SC=11090 should resolve to Dali (Disc 4).");
            if (APEnemyScalingManager.ResolveRegionForFieldMap(451, 2800) != "Dali (Disc 1)")
                throw new Exception("Map 451 at SC=2800 should resolve to Dali (Disc 1).");
            if (APEnemyScalingManager.ResolveRegionForFieldMap(450, 11090) != "Dali (Disc 4)")
                throw new Exception("Map 450 at SC=11090 should resolve to Dali (Disc 4).");
            if (APEnemyScalingManager.ResolveRegionForFieldMap(501, 2900) != "Dali (Disc 1)")
                throw new Exception("Map 501 at SC=2900 should resolve to Dali (Disc 1).");
            if (APEnemyScalingManager.ResolveRegionForFieldMap(856, 11090) != "Gunitas Basin")
                throw new Exception("Map 856 should resolve to Gunitas Basin.");
            if (APEnemyScalingManager.ResolveRegionForFieldMap(904, 4455) != "Treno (Disc 2)")
                throw new Exception("Map 904 should resolve to Treno (Disc 2).");
            if (APEnemyScalingManager.ResolveRegionForFieldMap(1904, 7200) != "Treno (Disc 3)")
                throw new Exception("Map 1904 should resolve to Treno (Disc 3).");
            if (APEnemyScalingManager.ResolveRegionForFieldMap(1460, 6212) != "Black Mage Village (Disc 2)")
                throw new Exception("Map 1460 should resolve to Black Mage Village (Disc 2).");
            if (APEnemyScalingManager.ResolveRegionForFieldMap(3059, 11090) != "Black Mage Village (Disc 4)")
                throw new Exception("Map 3059 should resolve to Black Mage Village (Disc 4).");

            // 3. SlotData sync for scale_shops / all_passes / shop_scaling_enabled & region_tiers
            var shopSlotData = new Dictionary<string, object>
            {
                { "scale_enemies", 1 },
                { "scale_shops", 1 },
                { "all_passes", 0 },
                { "shop_scaling_enabled", 1 },
                { "region_target_levels", new Dictionary<string, object> {
                    { "Lindblum (Disc 1)", 8 },
                    { "Lindblum (Disc 4)", 52 },
                    { "Ipsen Castle", 46 },
                    { "Memoria", 60 }
                }},
                { "region_tiers", new Dictionary<string, object> {
                    { "Lindblum (Disc 1)", 0.05 },
                    { "Lindblum (Disc 4)", 0.90 },
                    { "Ipsen Castle", 0.85 },
                    { "Memoria", 0.96 }
                }}
            };
            APEnemyScalingManager.SyncFromSlotData(shopSlotData);
            APShopScalingManager.SyncFromSlotData(shopSlotData);
            if (!APShopScalingManager.ScaleShopsEnabled || !APShopScalingManager.ShopScalingEnabled)
                throw new Exception("Expected ShopScalingEnabled=true when scale_shops=1 and all_passes=0.");

            string resolvedReg;
            double resolvedTier;
            if (!APShopScalingManager.ResolveShopRegionAndTier(1, 561, 3110, out resolvedReg, out resolvedTier)
                || resolvedReg != "Lindblum (Disc 1)" || Math.Abs(resolvedTier - 0.05) > 0.001)
                throw new Exception("Shop region resolution mismatch for Lindblum (Disc 1).");

            // Early sphere shop vs Endgame sphere shop inventory
            var earlyEquip = APShopScalingManager.BuildTieredShopInventory(1, "Lindblum (Disc 1)", 0.05);
            if (!earlyEquip.Contains(1) || !earlyEquip.Contains(88) || earlyEquip.Contains(13) || earlyEquip.Contains(191))
                throw new Exception("Early tier equipment shop mismatch.");

            var lateMogshop = APShopScalingManager.BuildTieredShopInventory(13, "Lindblum (Disc 4)", 0.90);
            if (!lateMogshop.Contains(13) || !lateMogshop.Contains(191) || !lateMogshop.Contains(209))
                throw new Exception("Late tier Mogshop missing expected endgame gear.");
            if (!lateMogshop.Contains(254) || !lateMogshop.Contains(5) || !lateMogshop.Contains(6))
                throw new Exception("Late tier Mogshop missing buyable synthesis ingredients.");
            if (lateMogshop.Contains(26) || lateMogshop.Contains(109) || lateMogshop.Contains(189) || lateMogshop.Contains(221) || lateMogshop.Contains(239) || lateMogshop.Contains(250))
                throw new Exception("Shop inventory must never include <= 20 Gil collectibles / Elixirs / Genji / Dark Matter.");

            // Ipsen's Castle basic low-ATK weapons preservation even at high tier
            var ipsenShop = APShopScalingManager.BuildTieredShopInventory(16, "Ipsen Castle", 0.85);
            foreach (int starterWep in new[] { 1, 16, 31, 41, 51, 57, 64, 70, 79 })
            {
                if (!ipsenShop.Contains(starterWep))
                    throw new Exception($"Ipsen Castle (Shop 16) missing starter weapon {starterWep}.");
            }

            // Synthesis cumulative tiers + Hades secret recipe preservation
            var earlySynth = APShopScalingManager.BuildTieredSynthesisRecipeIds(32, "Lindblum (Disc 1)", 0.05);
            if (!earlySynth.Contains(0) || earlySynth.Contains(6) || earlySynth.Contains(24))
                throw new Exception("Early synthesis tier mismatch.");
            var lateSynth = APShopScalingManager.BuildTieredSynthesisRecipeIds(38, "Lindblum (Disc 4)", 0.90);
            if (!lateSynth.Contains(0) || !lateSynth.Contains(6) || !lateSynth.Contains(25) || lateSynth.Contains(24) || lateSynth.Contains(60))
                throw new Exception("Regular endgame synthesis shop should include Tier 6 recipes without Hades secrets.");
            var hadesSynth = APShopScalingManager.BuildTieredSynthesisRecipeIds(39, "Memoria", 0.96);
            if (!hadesSynth.Contains(23) || !hadesSynth.Contains(24) || !hadesSynth.Contains(50) || !hadesSynth.Contains(51) || !hadesSynth.Contains(60))
                throw new Exception("Hades Synthesis (Shop 39) must preserve all secret recipes.");

            // Capped shop inventory matches vanilla count, is deterministic, and preserves Ipsen starter weapons
            var estoGazaVanilla = new List<int> { 3, 4, 32, 91, 117, 154, 180, 194, 236, 237, 240, 253 }; // 8 equip + 4 consumables = 12
            var estoCapped1 = APShopScalingManager.BuildCappedShopInventory(15, "Esto Gaza", 0.425, estoGazaVanilla);
            var estoCapped2 = APShopScalingManager.BuildCappedShopInventory(15, "Esto Gaza", 0.425, estoGazaVanilla);
            if (estoCapped1.Count != estoGazaVanilla.Count)
                throw new Exception($"Esto Gaza capped shop count mismatch: expected {estoGazaVanilla.Count}, got {estoCapped1.Count}.");
            int estoEquip = 0, estoCons = 0;
            foreach (int id in estoCapped1)
            {
                if (id == 0 || id == 26 || id == 239 || id == 250 || id == 221)
                    throw new Exception($"Excluded rare item {id} must never appear in capped shop.");
                if (id >= 236 && id <= 254) estoCons++; else estoEquip++;
            }
            if (estoEquip != 8 || estoCons != 4)
                throw new Exception($"Esto Gaza mix mismatch: expected 8 equip + 4 cons, got {estoEquip} equip + {estoCons} cons.");
            if (estoCapped1.Count != estoCapped2.Count)
                throw new Exception("Deterministic capped shop count changed across calls.");
            for (int i = 0; i < estoCapped1.Count; i++)
            {
                if (estoCapped1[i] != estoCapped2[i])
                    throw new Exception("Deterministic capped shop inventory changed order/items across calls.");
            }

            var ipsenVanilla = new List<int> { 1, 16, 31, 41, 51, 57, 64, 70, 79, 236, 240, 253 }; // 12 items
            var ipsenCapped = APShopScalingManager.BuildCappedShopInventory(16, "Ipsen Castle", 0.85, ipsenVanilla);
            if (ipsenCapped.Count != ipsenVanilla.Count)
                throw new Exception($"Ipsen capped shop count mismatch: expected {ipsenVanilla.Count}, got {ipsenCapped.Count}.");
            foreach (int starterWep in new[] { 1, 16, 31, 41, 51, 57, 64, 70, 79 })
            {
                if (!ipsenCapped.Contains(starterWep))
                    throw new Exception($"Ipsen Castle (Shop 16) capped shop missing starter weapon {starterWep}.");
            }

            // all_passes=1 disables shop scaling
            APShopScalingManager.SyncFromSlotData(new Dictionary<string, object>
            {
                { "scale_shops", 1 },
                { "all_passes", 1 }
            });
            if (!APShopScalingManager.ScaleShopsEnabled || APShopScalingManager.ShopScalingEnabled)
                throw new Exception("all_passes=1 must disable ShopScalingEnabled.");

            // 4. Cecil Patcher injects OnBeforeShopInitializeData into ShopUI.InitializeData idempotently
            string managedDll = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assembly-CSharp.dll");
            if (System.IO.File.Exists(managedDll))
            {
                using (var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(managedDll))
                {
                    var apRef = new Mono.Cecil.AssemblyNameReference("Memoria.Archipelago", new Version(1, 0, 0, 0));
                    APCecilPatcher.ApplyAllPatches(asm, apRef);
                    var shopUiType = asm.MainModule.GetType("ShopUI");
                    Mono.Cecil.MethodDefinition initMethod = null;
                    foreach (var m in shopUiType.Methods)
                    {
                        if (m.Name == "InitializeData" && m.Parameters.Count == 0)
                        {
                            initMethod = m;
                            break;
                        }
                    }
                    if (initMethod == null)
                        throw new Exception("ShopUI.InitializeData() not found in Assembly-CSharp.dll.");

                    int callCount = 0;
                    foreach (var ins in initMethod.Body.Instructions)
                    {
                        if (ins.OpCode == Mono.Cecil.Cil.OpCodes.Call &&
                            ins.Operand is Mono.Cecil.MethodReference mr &&
                            mr.DeclaringType.FullName == "Memoria.Archipelago.APShopScalingManager" &&
                            mr.Name == "OnBeforeShopInitializeData")
                        {
                            callCount++;
                        }
                    }
                    if (callCount != 1)
                        throw new Exception($"APCecilPatcher failed to inject OnBeforeShopInitializeData into ShopUI.InitializeData (count={callCount}).");

                    // Second pass must remain idempotent
                    APCecilPatcher.ApplyAllPatches(asm, apRef);
                    int callCount2 = 0;
                    foreach (var ins in initMethod.Body.Instructions)
                    {
                        if (ins.OpCode == Mono.Cecil.Cil.OpCodes.Call &&
                            ins.Operand is Mono.Cecil.MethodReference mr &&
                            mr.DeclaringType.FullName == "Memoria.Archipelago.APShopScalingManager" &&
                            mr.Name == "OnBeforeShopInitializeData")
                        {
                            callCount2++;
                        }
                    }
                    if (callCount2 != 1)
                        throw new Exception($"ShopUI.InitializeData hook was not idempotent (count={callCount2}).");
                }
            }

            APEntranceManager.Reset();
            APEnemyScalingManager.Reset();
            APShopScalingManager.Reset();

        }

        // Test 51: StartingGil, ShopSanity Hybrid Pricing, IsUseful Scout Cache & ShopUI Cecil Hooks
        [TestCase(3, "[TEST 51] StartingGil, ShopSanity hybrid pricing & ShopUI Cecil hooks")]
        public static void Test51_StartingGilShopSanityAndShopUICecilHooks()
        {

            // 1. StartingGil default (1500), clamping (0..50000), and slot_data sync
            if (APSpawnManager.StartingGil != 1500)
                throw new Exception($"Expected default StartingGil 1500, got {APSpawnManager.StartingGil}");
            APSpawnManager.StartingGil = -100;
            if (APSpawnManager.StartingGil != 0)
                throw new Exception($"Expected StartingGil clamped to 0, got {APSpawnManager.StartingGil}");
            APSpawnManager.StartingGil = 999999;
            if (APSpawnManager.StartingGil != 50000)
                throw new Exception($"Expected StartingGil clamped to 50000, got {APSpawnManager.StartingGil}");
            APSpawnManager.SyncStartingGilFromSlotData(new System.Collections.Generic.Dictionary<string, object>
            {
                { "starting_gil", 2750L }
            });
            if (APSpawnManager.StartingGil != 2750)
                throw new Exception($"Expected StartingGil 2750 from slot_data, got {APSpawnManager.StartingGil}");
            APSpawnManager.StartingGil = 1500;

            // 2. Hybrid pricing formula bounds & rounding to 50
            if (APShopScalingManager.ComputeHybridShopPrice(0.0, false, false) != 100u ||
                APShopScalingManager.ComputeHybridShopPrice(0.5, false, false) != 300u ||
                APShopScalingManager.ComputeHybridShopPrice(1.0, false, false) != 500u)
                throw new Exception("Filler hybrid pricing mismatch.");

            if (APShopScalingManager.ComputeHybridShopPrice(0.0, false, true) != 500u ||
                APShopScalingManager.ComputeHybridShopPrice(0.5, false, true) != 2250u ||
                APShopScalingManager.ComputeHybridShopPrice(1.0, false, true) != 4000u)
                throw new Exception("Useful hybrid pricing mismatch.");

            if (APShopScalingManager.ComputeHybridShopPrice(0.0, true, false) != 1500u ||
                APShopScalingManager.ComputeHybridShopPrice(0.5, true, false) != 5750u ||
                APShopScalingManager.ComputeHybridShopPrice(1.0, true, false) != 10000u ||
                APShopScalingManager.ComputeHybridShopPrice(2.0, true, false) != 10000u)
                throw new Exception("Progression hybrid pricing mismatch.");

            // 3. ShopSanity shop definitions, slot counts, and consumable/Disc3 exclusions
            if (APLocationMapper.ShopSanityShops.Length != 22)
                throw new Exception($"Expected 22 ShopSanity shops, got {APLocationMapper.ShopSanityShops.Length}");
            long[] shopIds = APLocationMapper.GetAllShopLocationIds();
            if (shopIds.Length != 537)
                throw new Exception($"Expected 537 ShopSanity location IDs, got {shopIds.Length}");

            if (!APShopScalingManager.IsShopSanityShop(0) ||
                !APShopScalingManager.IsShopSanityShop(15) ||
                !APShopScalingManager.IsShopSanityShop(17) ||
                !APShopScalingManager.IsShopSanityShop(19) ||
                !APShopScalingManager.IsShopSanityShop(22) ||
                APShopScalingManager.GetCanonicalShopSanityId(17) != 19 ||
                APShopScalingManager.IsShopSanityShop(21) ||
                APShopScalingManager.IsShopSanityShop(25) ||
                APShopScalingManager.IsShopSanityShop(31) ||
                APShopScalingManager.IsShopSanityShop(32))
                throw new Exception("IsShopSanityShop classification mismatch.");

            long estoSlot0 = APLocationMapper.GetShopLocationId(15, 0);
            long estoSlot1 = APLocationMapper.GetShopLocationId(15, 1);
            if (estoSlot0 != 69001500L)
                throw new Exception($"Expected Shop 15 Slot 0 ID 69001500, got {estoSlot0}");
            if (APLocationMapper.GetLocationName(estoSlot0) != "Esto Gaza Shop (Shop 15) - Slot 1")
                throw new Exception($"Unexpected shop location name: {APLocationMapper.GetLocationName(estoSlot0)}");

            // 4. Scout cache with IsUseful, multiworld display name, and sold-out help text
            APClientManager.ClearScoutCache();
            APClientManager.InjectScoutedLocation(estoSlot0, "Hookshot", "Alice", isLocal: false, isProgression: true, isUseful: false, flags: 1);
            APClientManager.InjectScoutedLocation(estoSlot1, "Elixir", "Player", isLocal: true, isProgression: false, isUseful: true, flags: 2);

            if (APShopScalingManager.GetShopSlotPrice(15, 0, 0.0) != 1500u)
                throw new Exception("Expected Progression slot at tier 0.0 to cost 1500 Gil.");
            if (APShopScalingManager.GetShopSlotPrice(15, 1, 0.5) != 2250u)
                throw new Exception("Expected Useful slot at tier 0.5 to cost 2250 Gil.");
            if (APShopScalingManager.FormatShopSlotDisplayName(estoSlot0, 0) != "Hookshot (Alice)")
                throw new Exception($"Unexpected foreign display name: {APShopScalingManager.FormatShopSlotDisplayName(estoSlot0, 0)}");
            if (APShopScalingManager.FormatShopSlotDisplayName(estoSlot1, 1) != "Elixir")
                throw new Exception($"Unexpected local display name: {APShopScalingManager.FormatShopSlotDisplayName(estoSlot1, 1)}");
            if (!APShopScalingManager.FormatShopSlotHelpText(estoSlot0, 1500u, true).Contains("Sold Out"))
                throw new Exception("Expected Sold Out help text for checked shop slot.");
            string remoteHelpText = APShopScalingManager.FormatShopSlotHelpText(estoSlot0, 1500u, false);
            if (remoteHelpText != "Hookshot for Alice (1500 Gil).")
                throw new Exception($"Unexpected remote shop help text: {remoteHelpText}");
            string localHelpText = APShopScalingManager.FormatShopSlotHelpText(estoSlot1, 2250u, false);
            if (localHelpText != "Elixir (2250 Gil).")
                throw new Exception($"Unexpected local shop help text: {localHelpText}");

            APShopScalingManager.SyncFromSlotData(new System.Collections.Generic.Dictionary<string, object>
            {
                { "shop_sanity", 1 }
            });
            if (!APShopScalingManager.ShopSanityEnabled)
                throw new Exception("Expected ShopSanityEnabled=true after slot_data sync.");
            APShopScalingManager.Reset();
            APClientManager.ClearScoutCache();

            // 5. APCecilPatcher injects all 7 ShopUI hooks cleanly & idempotently into Assembly-CSharp.dll
            string managedAsm = TestPaths.GetManagedAssemblyPath();
            if (File.Exists(managedAsm))
            {
                var resolver = new Mono.Cecil.DefaultAssemblyResolver();
                resolver.AddSearchDirectory(Path.GetDirectoryName(managedAsm));
                var readerParams = new Mono.Cecil.ReaderParameters { AssemblyResolver = resolver };
                using (var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(managedAsm, readerParams))
                {
                    var apRef = new Mono.Cecil.AssemblyNameReference("Memoria.Archipelago", new Version(0, 6, 0, 0));
                    APCecilPatcher.ApplyAllPatches(asm, apRef);
                    APCecilPatcher.ApplyAllPatches(asm, apRef); // verify idempotency

                    var shopUiType = asm.MainModule.GetType("ShopUI");
                    var expectedHooks = new (string MethodName, int ParamCount, string HookName)[]
                    {
                        ("InitializeData", 0, "OnBeforeShopInitializeData"),
                        ("DisplayItem", 0, "OnAfterShopDisplayList"),
                        ("DisplayWeapon", 0, "OnAfterShopDisplayList"),
                        ("DisplayItemDetail", 4, "OnAfterShopDisplayItemDetail"),
                        ("DisplayWeaponDetail", 4, "OnAfterShopDisplayItemDetail"),
                        ("StartCountItem", 0, "OnAfterShopStartCountItem"),
                        ("DisplayConfirmDialog", 1, "OnAfterShopDisplayConfirmDialog"),
                        ("OnKeyConfirm", 1, "OnBeforeShopKeyConfirm"),
                        ("DisplayCharacterInfo", 0, "OnBeforeShopDisplayCharacterInfo"),
                    };

                    foreach (var eh in expectedHooks)
                    {
                        Mono.Cecil.MethodDefinition targetMethod = null;
                        foreach (var m in shopUiType.Methods)
                        {
                            if (m.Name == eh.MethodName && m.Parameters.Count == eh.ParamCount)
                            {
                                targetMethod = m;
                                break;
                            }
                        }
                        if (targetMethod == null)
                            throw new Exception($"ShopUI.{eh.MethodName}({eh.ParamCount}) not found.");

                        int calls = 0;
                        foreach (var ins in targetMethod.Body.Instructions)
                        {
                            if (ins.OpCode == Mono.Cecil.Cil.OpCodes.Call &&
                                ins.Operand is Mono.Cecil.MethodReference mr &&
                                mr.DeclaringType.FullName == "Memoria.Archipelago.APShopScalingManager" &&
                                mr.Name == eh.HookName)
                            {
                                calls++;
                            }
                        }

                        int expectedMinCalls = (eh.MethodName == "DisplayItem" || eh.MethodName == "DisplayWeapon") ? 3 : 1;
                        if (calls != expectedMinCalls)
                            throw new Exception($"ShopUI.{eh.MethodName} expected {expectedMinCalls} calls to {eh.HookName}, got {calls}.");
                    }

                    // Verify Mono.Cecil can serialize the patched assembly cleanly without branch/IL errors
                    using (var ms = new MemoryStream())
                    {
                        asm.Write(ms);
                        if (ms.Length < 100000)
                            throw new Exception("Patched Assembly-CSharp.dll serialization unexpectedly small.");
                    }
                }
            }

        }

        // Test: Enemy target HELP formatting and BattleHUD Cecil patching
        [TestCase(4, "[TEST] Enemy target HELP formatting & BattleHUD Cecil hooks")]
        public static void Test57_EnemyTargetHelpFormattingAndBattleHudHooks()
        {

            string normal = APEnemyScalingManager.FormatEnemyHelpText("Goblin", 12, 340, 340, 40, 40);
            if (normal != "Goblin  Lv.12\nHP: 340 / 340\nMP: 40 / 40")
                throw new Exception($"Unexpected normal enemy help text: {normal}");

            // Battle 4 (Black Waltz No. 1) has +10,000 HP buffer
            string bw1 = APEnemyScalingManager.FormatEnemyHelpText("Black Waltz No. 1", 8, 10229, 10229, 120, 120, battleId: 4);
            if (bw1 != "Black Waltz No. 1  Lv.8\nHP: 229 / 229\nMP: 120 / 120")
                throw new Exception($"Unexpected 10k-buffer BW1 help text: {bw1}");

            // Battle 57 (Ozma) has +10,000 HP buffer
            string ozma = APEnemyScalingManager.FormatEnemyHelpText("Ozma", 99, 65535, 65535, 9999, 9999, battleId: 57);
            if (ozma != "Ozma  Lv.99\nHP: 55535 / 55535\nMP: 9999 / 9999")
                throw new Exception($"Unexpected Ozma help text: {ozma}");

            // enemyFlags & 4 also triggers 10k buffer stripping and clamps currentHp <= 10000 to 0
            string clamped = APEnemyScalingManager.FormatEnemyHelpText("FlagBoss", 30, 8500, 15000, 10, 50, battleId: 0, enemyFlags: 4);
            if (clamped != "FlagBoss  Lv.30\nHP: 0 / 5000\nMP: 10 / 50")
                throw new Exception($"Unexpected clamped 10k-buffer help text: {clamped}");

            string fallback = APEnemyScalingManager.FormatEnemyHelpText("   ", 1, 10, 10, 0, 0);
            if (fallback != "Enemy  Lv.1\nHP: 10 / 10\nMP: 0 / 0")
                throw new Exception($"Unexpected fallback enemy name help text: {fallback}");

            // Pandemonium 10k HP buffer active only when cutscene party members are present
            if (APEnemyScalingManager.IsTenThousandHpBufferActiveForParty(163, hasZidane: true, hasGarnet: false, hasFreya: true, hasAmarant: false)
                || !APEnemyScalingManager.IsTenThousandHpBufferActiveForParty(163, hasZidane: true, hasGarnet: true, hasFreya: false, hasAmarant: false)
                || APEnemyScalingManager.IsTenThousandHpBufferActiveForParty(155, hasZidane: true, hasGarnet: false, hasFreya: true, hasAmarant: false)
                || !APEnemyScalingManager.IsTenThousandHpBufferActiveForParty(155, hasZidane: true, hasGarnet: false, hasFreya: true, hasAmarant: true)
                || !APEnemyScalingManager.IsTenThousandHpBufferActiveForParty(160, hasZidane: true, hasGarnet: false, hasFreya: false, hasAmarant: false)
                || APEnemyScalingManager.IsTenThousandHpBufferActiveForParty(160, hasZidane: false, hasGarnet: false, hasFreya: false, hasAmarant: false))
            {
                throw new Exception("IsTenThousandHpBufferActiveForParty returned unexpected result for Pandemonium gauntlet battles.");
            }

            var shellDragonOrig = new EnemyStatSnapshot { Level = 54, MaxHp = 20921, Strength = 40, Magic = 40 };
            var shellDragonNoGarnet = APEnemyScalingManager.ComputeScaledStats(shellDragonOrig, 37, isWorldMap: false, battleId: 163, enemyFlags: 4, effectivePartySize: 4, has10kBufferOverride: false);
            var shellDragonWithGarnet = APEnemyScalingManager.ComputeScaledStats(shellDragonOrig, 37, isWorldMap: false, battleId: 163, enemyFlags: 4, effectivePartySize: 4, has10kBufferOverride: true);
            if (shellDragonNoGarnet.MaxHp >= 10000u || shellDragonWithGarnet.MaxHp != shellDragonNoGarnet.MaxHp + 10000u)
                throw new Exception($"Expected Shell Dragon stripped HP without Garnet ({shellDragonNoGarnet.MaxHp}) + 10000 == with Garnet ({shellDragonWithGarnet.MaxHp}).");

            string shellHelpNoGarnet = APEnemyScalingManager.FormatEnemyHelpText("Shell Dragon", 37, shellDragonNoGarnet.MaxHp, shellDragonNoGarnet.MaxHp, 1000, 1000, battleId: 163, enemyFlags: 4, has10kBufferOverride: false);
            if (shellHelpNoGarnet != $"Shell Dragon  Lv.37\nHP: {shellDragonNoGarnet.MaxHp} / {shellDragonNoGarnet.MaxHp}\nMP: 1000 / 1000")
                throw new Exception($"Unexpected Shell Dragon help text without Garnet: {shellHelpNoGarnet}");

            string asmPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assembly-CSharp.dll");
            if (!File.Exists(asmPath))
                asmPath = TestPaths.GetManagedAssemblyPath();
            if (File.Exists(asmPath))
            {
                var resolver = new Mono.Cecil.DefaultAssemblyResolver();
                resolver.AddSearchDirectory(Path.GetDirectoryName(asmPath));
                var readerParams = new Mono.Cecil.ReaderParameters { AssemblyResolver = resolver };
                using (var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(asmPath, readerParams))
                {
                    var apRef = new Mono.Cecil.AssemblyNameReference("Memoria.Archipelago", new Version(0, 6, 0, 0));
                    APCecilPatcher.ApplyAllPatches(asm, apRef);
                    if (APCecilPatcher.ApplyAllPatches(asm, apRef))
                        throw new Exception("APCecilPatcher.ApplyAllPatches must be idempotent on second call.");

                    var battleHudType = asm.MainModule.GetType("BattleHUD");
                    if (battleHudType == null)
                        throw new Exception("BattleHUD type missing from Assembly-CSharp.dll.");

                    var setTargetHelp = System.Linq.Enumerable.FirstOrDefault(
                        battleHudType.Methods,
                        m => m.Name == "SetTargetHelp" && m.Parameters.Count == 0);
                    if (setTargetHelp == null)
                        throw new Exception("BattleHUD.SetTargetHelp() not found.");

                    Mono.Cecil.Cil.Instruction setHelpLdarg0 = null;
                    int setHelpCalls = 0;
                    foreach (var ins in setTargetHelp.Body.Instructions)
                    {
                        if (ins.OpCode == Mono.Cecil.Cil.OpCodes.Call &&
                            ins.Operand is Mono.Cecil.MethodReference mr &&
                            mr.DeclaringType.FullName == "Memoria.Archipelago.APEnemyScalingManager" &&
                            mr.Name == "OnAfterSetTargetHelp")
                        {
                            setHelpCalls++;
                            setHelpLdarg0 = ins.Previous;
                        }
                    }
                    if (setHelpCalls != 1 || setHelpLdarg0 == null || setHelpLdarg0.OpCode != Mono.Cecil.Cil.OpCodes.Ldarg_0)
                        throw new Exception($"Expected 1 OnAfterSetTargetHelp call preceded by ldarg.0 in SetTargetHelp, got {setHelpCalls}.");

                    if (setTargetHelp.Body.ExceptionHandlers.Count == 0)
                        throw new Exception("Expected Finally exception handler on BattleHUD.SetTargetHelp.");

                    foreach (var eh in setTargetHelp.Body.ExceptionHandlers)
                    {
                        if (!object.ReferenceEquals(eh.HandlerEnd, setHelpLdarg0))
                            throw new Exception("SetTargetHelp exception handler HandlerEnd was not redirected to injected ldarg.0.");
                    }

                    var updateTargetStates = System.Linq.Enumerable.FirstOrDefault(
                        battleHudType.Methods,
                        m => m.Name == "UpdateTargetStates" && m.Parameters.Count == 0);
                    if (updateTargetStates == null)
                        throw new Exception("BattleHUD.UpdateTargetStates() not found.");

                    int updateCalls = 0;
                    foreach (var ins in updateTargetStates.Body.Instructions)
                    {
                        if (ins.OpCode == Mono.Cecil.Cil.OpCodes.Call &&
                            ins.Operand is Mono.Cecil.MethodReference mr &&
                            mr.DeclaringType.FullName == "Memoria.Archipelago.APEnemyScalingManager" &&
                            mr.Name == "OnAfterUpdateTargetStates")
                        {
                            updateCalls++;
                        }
                    }
                    if (updateCalls < 1)
                        throw new Exception("Expected at least 1 OnAfterUpdateTargetStates call in UpdateTargetStates.");

                    using (var ms = new MemoryStream())
                    {
                        asm.Write(ms);
                        if (ms.Length < 100000)
                            throw new Exception("Patched Assembly-CSharp.dll serialization unexpectedly small.");
                    }
                }
            }

        }

        // Test 68: YAML EXP, AP & Gil multipliers (default 3x, slot_data sync, clamping, reward math & battle result gating)
        [TestCase(21, "[TEST 68] EXP, AP & Gil multiplier slot_data sync, clamping & battle reward scaling")]
        public static void Test68_ExpAndApMultipliers()
        {
            try
            {
                APEnemyScalingManager.Reset();
                if (APEnemyScalingManager.ExpMultiplier != 3 || APEnemyScalingManager.ApMultiplier != 3 || APEnemyScalingManager.GilMultiplier != 3)
                    throw new Exception($"Expected default multipliers 3x/3x/3x, got {APEnemyScalingManager.ExpMultiplier}x/{APEnemyScalingManager.ApMultiplier}x/{APEnemyScalingManager.GilMultiplier}x.");

                APEnemyScalingManager.SyncFromSlotData(new Dictionary<string, object>
                {
                    { "exp_multiplier", 5 },
                    { "ap_multiplier", 1 },
                    { "gil_multiplier", 4 },
                });
                if (APEnemyScalingManager.ExpMultiplier != 5 || APEnemyScalingManager.ApMultiplier != 1 || APEnemyScalingManager.GilMultiplier != 4)
                    throw new Exception($"Expected native int multipliers 5x/1x/4x, got {APEnemyScalingManager.ExpMultiplier}x/{APEnemyScalingManager.ApMultiplier}x/{APEnemyScalingManager.GilMultiplier}x.");

                APEnemyScalingManager.SyncFromSlotData(new Dictionary<string, object>
                {
                    { "exp_multiplier", "4" },
                    { "ap_multiplier", "10" },
                    { "gil_multiplier", "6" },
                });
                if (APEnemyScalingManager.ExpMultiplier != 4 || APEnemyScalingManager.ApMultiplier != 10 || APEnemyScalingManager.GilMultiplier != 6)
                    throw new Exception($"Expected stringified multipliers 4x/10x/6x, got {APEnemyScalingManager.ExpMultiplier}x/{APEnemyScalingManager.ApMultiplier}x/{APEnemyScalingManager.GilMultiplier}x.");

                APEnemyScalingManager.SyncFromSlotData(new Dictionary<string, object>
                {
                    { "exp_multiplier", 0 },
                    { "ap_multiplier", 50 },
                    { "gil_multiplier", 99 },
                });
                if (APEnemyScalingManager.ExpMultiplier != 1 || APEnemyScalingManager.ApMultiplier != 20 || APEnemyScalingManager.GilMultiplier != 20)
                    throw new Exception($"Expected clamped multipliers 1x/20x/20x, got {APEnemyScalingManager.ExpMultiplier}x/{APEnemyScalingManager.ApMultiplier}x/{APEnemyScalingManager.GilMultiplier}x.");

                APEnemyScalingManager.SyncFromSlotData(new Dictionary<string, object>());
                if (APEnemyScalingManager.ExpMultiplier != 3 || APEnemyScalingManager.ApMultiplier != 3 || APEnemyScalingManager.GilMultiplier != 3)
                    throw new Exception("Omitted multiplier keys should default back to 3x/3x/3x.");

                if (APEnemyScalingManager.ScaleBattleBonusExp(0u, 3) != 0u
                    || APEnemyScalingManager.ScaleBattleBonusExp(100u, 3) != 300u
                    || APEnemyScalingManager.ScaleBattleBonusExp(5000000u, 3) != APEnemyScalingManager.MaxBattleBonusExp)
                {
                    throw new Exception("ScaleBattleBonusExp math/clamping mismatch.");
                }

                if (APEnemyScalingManager.ScaleBattleBonusAp(0, 3) != 0
                    || APEnemyScalingManager.ScaleBattleBonusAp(4, 3) != 12
                    || APEnemyScalingManager.ScaleBattleBonusAp(3000, 10) != APEnemyScalingManager.MaxBattleBonusAp)
                {
                    throw new Exception("ScaleBattleBonusAp math/clamping mismatch.");
                }

                if (APEnemyScalingManager.ScaleBattleBonusGil(0, 3) != 0
                    || APEnemyScalingManager.ScaleBattleBonusGil(250, 3) != 750
                    || APEnemyScalingManager.ScaleBattleBonusGil(5000000, 3) != APEnemyScalingManager.MaxBattleBonusGil)
                {
                    throw new Exception("ScaleBattleBonusGil math/clamping mismatch.");
                }

                if (!APEnemyScalingManager.ShouldApplyBattleRewardMultipliers(APBossManager.BtlResultVictory)
                    || !APEnemyScalingManager.ShouldApplyBattleRewardMultipliers(APBossManager.BtlResultVictoryNoPose)
                    || !APEnemyScalingManager.ShouldApplyBattleRewardMultipliers(APBossManager.BtlResultEnemyFlee)
                    || APEnemyScalingManager.ShouldApplyBattleRewardMultipliers(APBossManager.BtlResultDefeat)
                    || APEnemyScalingManager.ShouldApplyBattleRewardMultipliers(APBossManager.BtlResultEscape)
                    || APEnemyScalingManager.ShouldApplyBattleRewardMultipliers(APBossManager.BtlResultGameOver)
                    || APEnemyScalingManager.ShouldApplyBattleRewardMultipliers(APBossManager.BtlResultInterruption))
                {
                    throw new Exception("ShouldApplyBattleRewardMultipliers result-mode filter mismatch.");
                }
            }
            finally
            {
                APEnemyScalingManager.Reset();
            }
        }

        // Test 75: BUG-062 Vaccine (246) guaranteed in GetTieredConsumables and ConsumableOnly item shops across all tiers
        [TestCase(22, "[TEST 75] BUG-062 Vaccine guaranteed in ConsumableOnly shops across tiers")]
        public static void Test75_VaccineGuaranteedInItemShops()
        {
            try
            {
                APShopScalingManager.Reset();

                foreach (double tier in new[] { 0.0, 0.25, 0.5, 0.9 })
                {
                    List<int> consumables = APShopScalingManager.GetTieredConsumables(tier);
                    if (!consumables.Contains(246))
                        throw new Exception($"Expected GetTieredConsumables(tier={tier}) to include Vaccine (246).");
                }

                var mockVanilla = new List<int> { 236, 237, 240, 243, 244, 247, 253 };
                for (int shopId = 25; shopId <= 31; shopId++)
                {
                    foreach (double tier in new[] { 0.05, 0.30, 0.80 })
                    {
                        List<int> stocked = APShopScalingManager.BuildCappedShopInventory(shopId, "Test Region", tier, mockVanilla);
                        if (!stocked.Contains(236) || !stocked.Contains(240) || !stocked.Contains(246))
                        {
                            throw new Exception($"ConsumableOnly Shop {shopId} (tier={tier}) missing essential Potion/PhoenixDown/Vaccine: [{string.Join(", ", stocked)}].");
                        }
                    }
                }
            }
            finally
            {
                APShopScalingManager.Reset();
            }
        }

        [TestCase(23, "[TEST 88] Gargan Roo region scaling (BUG-070) & optional superboss level floors (BUG-071)")]
        public static void Test88_GarganRooAndSuperbossScaling()
        {
            try
            {
                APEnemyScalingManager.Reset();

                if (APEnemyScalingManager.ResolveRegionForFieldMap(954, 4455) != "Treno (Disc 2)")
                    throw new Exception("Map 954 (Gargan Roo Ralvurahva) should resolve to Treno (Disc 2).");
                if (APEnemyScalingManager.ResolveRegionForFieldMap(955, 5100) != "Alexandria (Disc 2)"
                    || APEnemyScalingManager.ResolveRegionForFieldMap(956, 5100) != "Alexandria (Disc 2)"
                    || APEnemyScalingManager.ResolveRegionForFieldMap(957, 5100) != "Alexandria (Disc 2)")
                    throw new Exception("Maps 955..957 (Gargan Roo Ralvuimago & escape) should resolve to Alexandria (Disc 2).");
                if (APEnemyScalingManager.ResolveRegionForFieldMap(1400, 6000) != "Fossil Roo")
                    throw new Exception("Map 1400 should still resolve to Fossil Roo.");

                APEnemyScalingManager.SyncFromSlotData(new Dictionary<string, object>
                {
                    { "scale_enemies", 1 },
                    { "all_passes", 0 },
                    { "dungeon_scaling_enabled", 1 },
                    {
                        "region_target_levels",
                        new Dictionary<string, int>
                        {
                            { "Lachenta Wetlands", 5 },
                            { "Alexandria (Disc 2)", 17 },
                            { "Treno (Disc 2)", 17 },
                            { "Treno (Disc 3)", 20 },
                            { "Fossil Roo", 32 },
                            { "Memoria", 45 },
                            { "Airship Travel", 30 },
                        }
                    },
                });

                if (APEnemyScalingManager.ResolveBattleTargetLevel(false, 954, 76, "Ralvurahva", 20, 5) != 17)
                    throw new Exception("Ralvurahva (Map 954, Battle 76) should scale to Treno (Disc 2) Lv 17.");
                if (APEnemyScalingManager.ResolveBattleTargetLevel(false, 955, 75, "Ralvuimago", 20, 5) != 17)
                    throw new Exception("Ralvuimago (Map 955, Battle 75) should scale to Alexandria (Disc 2) Lv 17.");
                if (APEnemyScalingManager.ResolveBattleTargetLevel(false, 1408, 83, "Lani", 20, 5) != 32)
                    throw new Exception("Lani (Map 1408, Battle 83) should still scale to Fossil Roo Lv 32.");

                if (APEnemyScalingManager.ResolveBattleTargetLevel(false, 656, 330, "Quale", 30, 5) != 55)
                    throw new Exception("Quale (Battle 330) at party Lv 30 should use minimum floor Lv 55 instead of Lachenta Wetlands Lv 5.");
                if (APEnemyScalingManager.ResolveBattleTargetLevel(false, 656, 330, "Quale", 60, 5) != 70)
                    throw new Exception("Quale (Battle 330) at party Lv 60 should scale to avg+10 (Lv 70).");

                if (APEnemyScalingManager.ResolveBattleTargetLevel(false, 1216, 930, "Tantarian", 20, 5) != 35)
                    throw new Exception("Tantarian (Battle 930) at party Lv 20 should use minimum floor Lv 35.");
                if (APEnemyScalingManager.ResolveBattleTargetLevel(false, 1216, 930, "Tantarian", 40, 5) != 45)
                    throw new Exception("Tantarian (Battle 930) at party Lv 40 should scale to avg+5 (Lv 45).");

                if (APEnemyScalingManager.ResolveBattleTargetLevel(false, 1917, 339, "Behemoth", 30, 5) != 45)
                    throw new Exception("Behemoth (Battle 339) at party Lv 30 should use minimum floor Lv 45.");

                if (APEnemyScalingManager.ResolveBattleTargetLevel(false, 2911, 191, "Hades", 45, 5) != 65)
                    throw new Exception("Hades (Battle 191) at party Lv 45 should use minimum floor Lv 65.");
                if (APEnemyScalingManager.ResolveBattleTargetLevel(false, 2911, 191, "Hades", 60, 5) != 75)
                    throw new Exception("Hades (Battle 191) at party Lv 60 should scale to avg+15 (Lv 75).");

                if (APEnemyScalingManager.ResolveBattleTargetLevel(false, 2952, 211, "Ozma", 45, 5) != 70)
                    throw new Exception("Ozma (Battle 211) at party Lv 45 should use minimum floor Lv 70.");
                if (APEnemyScalingManager.ResolveBattleTargetLevel(false, 2952, 57, "Ozma", 65, 5) != 85)
                    throw new Exception("Weakened Ozma (Battle 57) at party Lv 65 should scale to avg+20 (Lv 85).");

                APEnemyScalingManager.SyncFromSlotData(new Dictionary<string, object>
                {
                    { "scale_enemies", 1 },
                    { "all_passes", 1 },
                    { "region_target_levels", new Dictionary<string, int> { { "Lachenta Wetlands", 5 }, { "Airship Travel", 30 } } },
                });
                if (APEnemyScalingManager.ResolveBattleTargetLevel(false, 656, 330, "Quale", 30, 5) != 0
                    || APEnemyScalingManager.ResolveBattleTargetLevel(false, 2952, 211, "Ozma", 45, 5) != 0)
                    throw new Exception("all_passes=1 must still leave dungeon superbosses vanilla (0).");
            }
            finally
            {
                APEnemyScalingManager.Reset();
            }
        }

        [TestCase(24, "[TEST 89] Phase 1 enemy ability Power scaling, ScriptId filtering & MaxMP scaling")]
        public static void Test89_EnemyAbilityPowerAndMaxMpScaling()
        {
            try
            {
                APEnemyScalingManager.Reset();
                if (!APEnemyScalingManager.ScaleAbilityPowerEnabled)
                    throw new Exception("Expected ScaleAbilityPowerEnabled to default to true after Reset().");

                // 1. ScriptId classification
                foreach (int id in new[] { 8, 9, 16, 21, 23, 85, 98, 100, 102, 107 })
                {
                    if (APEnemyScalingManager.ClassifyAbilityPowerScript(id) != AbilityPowerScalingKind.DefenseSubtractedDamage)
                        throw new Exception($"Expected ScriptId {id} to classify as DefenseSubtractedDamage.");
                }
                if (APEnemyScalingManager.ClassifyAbilityPowerScript(10) != AbilityPowerScalingKind.DirectRecovery)
                    throw new Exception("Expected ScriptId 10 (MagicRecoveryScript) to classify as DirectRecovery.");
                if (APEnemyScalingManager.ClassifyAbilityPowerScript(18) != AbilityPowerScalingKind.DirectDamageNoDefense)
                    throw new Exception("Expected ScriptId 18 (MeteoriteScript) to classify as DirectDamageNoDefense.");
                foreach (int id in new[] { 11, 13, 14, 15, 17, 19, 20, 22, 25, 26, 27, 28, 30, 86, 91, 99, 103, 105, 109 })
                {
                    if (APEnemyScalingManager.ClassifyAbilityPowerScript(id) != AbilityPowerScalingKind.None)
                        throw new Exception($"Expected ScriptId {id} to classify as None (excluded).");
                }

                // 2. Sealion (Lv 4 -> Lv 40) upscale
                int sealionFire = APEnemyScalingManager.ComputeScaledAbilityPower(14, 9, 4, 40);
                int sealionTsunami = APEnemyScalingManager.ComputeScaledAbilityPower(18, 100, 4, 40);
                int sealionBlizzara = APEnemyScalingManager.ComputeScaledAbilityPower(29, 9, 4, 40);
                int sealionHit = APEnemyScalingManager.ComputeScaledAbilityPower(11, 8, 4, 40);
                if (sealionFire < 40 || sealionFire > 55)
                    throw new Exception($"Expected Sealion Fire/Blizzard (14, Lv 4->40) in [40, 55], got {sealionFire}.");
                if (sealionTsunami < 48 || sealionTsunami > 65 || sealionTsunami <= sealionFire)
                    throw new Exception($"Expected Sealion Tsunami (18, Lv 4->40) > Fire ({sealionFire}) and in [48, 65], got {sealionTsunami}.");
                if (sealionBlizzara < 65 || sealionBlizzara > 85)
                    throw new Exception($"Expected Sealion Blizzara (29, Lv 4->40) in [65, 85], got {sealionBlizzara}.");
                if (sealionHit < 36 || sealionHit > 48)
                    throw new Exception($"Expected Sealion Hit (11, Lv 4->40) in [36, 48], got {sealionHit}.");

                // 3. Earth Guardian (Lv 54 -> Lv 18) early-sphere downscale
                int egFiraga = APEnemyScalingManager.ComputeScaledAbilityPower(72, 9, 54, 18);
                int egEarthShake = APEnemyScalingManager.ComputeScaledAbilityPower(75, 9, 54, 18);
                if (egFiraga < 30 || egFiraga > 44)
                    throw new Exception($"Expected Earth Guardian Firaga (72, Lv 54->18) in [30, 44], got {egFiraga}.");
                if (egEarthShake < 32 || egEarthShake > 46)
                    throw new Exception($"Expected Earth Guardian Earth Shake (75, Lv 54->18) in [32, 46], got {egEarthShake}.");

                // 4. Exact vanilla passthrough when origLevel == targetLevel and party size == 4
                if (APEnemyScalingManager.ComputeScaledAbilityPower(29, 9, 25, 25, 4) != 29
                    || APEnemyScalingManager.ComputeScaledAbilityPower(16, 10, 17, 17, 4) != 16
                    || APEnemyScalingManager.ComputeScaledAbilityPower(55, 18, 46, 46, 4) != 55)
                {
                    throw new Exception("Expected exact vanilla Power passthrough when origLevel == targetLevel and party == 4.");
                }

                // 5. Excluded scripts and non-positive power remain untouched
                if (APEnemyScalingManager.ComputeScaledAbilityPower(30, 17, 4, 40) != 30
                    || APEnemyScalingManager.ComputeScaledAbilityPower(10, 26, 4, 40) != 10
                    || APEnemyScalingManager.ComputeScaledAbilityPower(35, 99, 4, 40) != 35
                    || APEnemyScalingManager.ComputeScaledAbilityPower(0, 9, 4, 40) != 0
                    || APEnemyScalingManager.ComputeScaledAbilityPower(20, 9, 4, 0) != 20)
                {
                    throw new Exception("Expected excluded scripts, zero power, or zero targetLevel to remain unchanged.");
                }

                // 6. DirectRecovery (ScriptId 10) and DirectDamageNoDefense (ScriptId 18)
                int beatrixCure = APEnemyScalingManager.ComputeScaledAbilityPower(16, 10, 17, 45);
                if (beatrixCure < 20 || beatrixCure > 35)
                    throw new Exception($"Expected Beatrix Cure (16, Lv 17->45) in [20, 35], got {beatrixCure}.");
                int earlyTwister = APEnemyScalingManager.ComputeScaledAbilityPower(55, 18, 46, 18);
                if (earlyTwister < 30 || earlyTwister > 48)
                    throw new Exception($"Expected Twister (55, Lv 46->18) in [30, 48], got {earlyTwister}.");

                // 7. Solo party produces slightly lower Power than 4-person party while staying positive
                int soloFire = APEnemyScalingManager.ComputeScaledAbilityPower(14, 9, 4, 40, effectivePartySize: 1);
                if (soloFire <= 0 || soloFire >= sealionFire)
                    throw new Exception($"Expected solo Fire ({soloFire}) to be positive and lower than 4-player Fire ({sealionFire}).");

                // 8. ComputeScaledStats MaxMp scaling
                var sealion = new EnemyStatSnapshot
                {
                    Level = 4, MaxHp = 472, MaxMp = 150, Strength = 12, Magic = 10,
                    PhysicalDefence = 6, MagicalDefence = 6, Speed = 18, Spirit = 12,
                    Exp = 120, Gil = 200
                };
                var sealionScaled = APEnemyScalingManager.ComputeScaledStats(sealion, 40, isWorldMap: false, battleId: 21);
                if (sealionScaled.MaxMp <= 800 || sealionScaled.MaxMp > 9999)
                    throw new Exception($"Expected Sealion MaxMp (150, Lv 4->40) in (800, 9999], got {sealionScaled.MaxMp}.");

                var zeroMp = new EnemyStatSnapshot
                {
                    Level = 10, MaxHp = 300, MaxMp = 0, Strength = 15, Magic = 10,
                    PhysicalDefence = 6, MagicalDefence = 6, Speed = 18, Spirit = 10,
                    Exp = 50, Gil = 50
                };
                var zeroMpScaled = APEnemyScalingManager.ComputeScaledStats(zeroMp, 40, isWorldMap: false);
                if (zeroMpScaled.MaxMp != 0u)
                    throw new Exception($"Expected MaxMp=0 to remain 0, got {zeroMpScaled.MaxMp}.");

                var earthGuardian = new EnemyStatSnapshot
                {
                    Level = 54, MaxHp = 20756, MaxMp = 2000, Strength = 42, Magic = 40,
                    PhysicalDefence = 18, MagicalDefence = 20, Speed = 24, Spirit = 18,
                    Exp = 0, Gil = 5500
                };
                var egScaled = APEnemyScalingManager.ComputeScaledStats(earthGuardian, 18, isWorldMap: false, battleId: 2);
                if (egScaled.MaxMp < 900 || egScaled.MaxMp > 1500)
                    throw new Exception($"Expected Earth Guardian MaxMp (2000, Lv 54->18) in [900, 1500], got {egScaled.MaxMp}.");

                // 9. Reset restores ScaleAbilityPowerEnabled
                APEnemyScalingManager.ScaleAbilityPowerEnabled = false;
                APEnemyScalingManager.Reset();
                if (!APEnemyScalingManager.ScaleAbilityPowerEnabled)
                    throw new Exception("Reset() must restore ScaleAbilityPowerEnabled to true.");
            }
            finally
            {
                APEnemyScalingManager.Reset();
            }
        }

        [TestCase(25, "[TEST 94] Phase 2 spell tier promotion/demotion, tag formatting & SFX token mapping")]
        public static void Test94_EnemySpellTierScaling()
        {
            try
            {
                APEnemyScalingManager.Reset();
                if (!APEnemyScalingManager.ScaleSpellTiersEnabled)
                    throw new Exception("Expected ScaleSpellTiersEnabled to default to true after Reset().");

                // 1. Tier cutoffs: Lv 1-19 -> 1, Lv 20-30 -> 2, Lv 31+ -> 3
                foreach (int lv in new[] { 1, 15, 19 })
                {
                    if (APEnemyScalingManager.ResolveSpellTier(lv) != 1)
                        throw new Exception($"Expected Lv {lv} to resolve to Tier 1.");
                }
                foreach (int lv in new[] { 20, 25, 30 })
                {
                    if (APEnemyScalingManager.ResolveSpellTier(lv) != 2)
                        throw new Exception($"Expected Lv {lv} to resolve to Tier 2.");
                }
                foreach (int lv in new[] { 31, 40, 99 })
                {
                    if (APEnemyScalingManager.ResolveSpellTier(lv) != 3)
                        throw new Exception($"Expected Lv {lv} to resolve to Tier 3.");
                }

                // 2. Tag stripping & re-wrapping
                if (APEnemyScalingManager.StripBattleNameTags("[STRT=47,1]Blizzard[ENDN]") != "Blizzard")
                    throw new Exception("StripBattleNameTags failed on tagged Blizzard.");
                if (APEnemyScalingManager.StripBattleNameTags("Fire") != "Fire")
                    throw new Exception("StripBattleNameTags failed on plain Fire.");
                if (APEnemyScalingManager.FormatBattleAbilityName("[STRT=47,1]Blizzard[ENDN]", "Blizzaga", 48) != "[STRT=48,1]Blizzaga[ENDN]")
                    throw new Exception("FormatBattleAbilityName should preserve [STRT=...,1]...[ENDN] wrapper tags.");
                if (APEnemyScalingManager.FormatBattleAbilityName("Fire", "Firaga", 37) != "Firaga")
                    throw new Exception("FormatBattleAbilityName should leave untagged names plain.");

                // 3. Upscale promotions across all 6 families
                SpellTierUpgrade up;
                if (!APEnemyScalingManager.TryResolveSpellTierUpgrade("[STRT=23,1]Fire[ENDN]", 9, 31, out up)
                    || up.TargetCleanName != "Firaga" || up.TargetFormattedName != "[STRT=37,1]Firaga[ENDN]"
                    || up.SingleSfxName != "Firaga__Single" || up.MultiSfxName != "Firaga__Multi")
                    throw new Exception("Sealion Fire Lv 31 should promote to Firaga.");

                if (!APEnemyScalingManager.TryResolveSpellTierUpgrade("[STRT=47,1]Blizzard[ENDN]", 9, 31, out up)
                    || up.TargetCleanName != "Blizzaga" || up.TargetFormattedName != "[STRT=48,1]Blizzaga[ENDN]"
                    || up.SingleVfxId != 151 || up.MultiVfxId != 152)
                    throw new Exception("Sealion Blizzard Lv 31 should promote to Blizzaga.");

                if (!APEnemyScalingManager.TryResolveSpellTierUpgrade("[STRT=47,1]Blizzara[ENDN]", 9, 31, out up)
                    || up.TargetCleanName != "Blizzaga")
                    throw new Exception("Blizzara Lv 31 should promote to Blizzaga.");

                if (!APEnemyScalingManager.TryResolveSpellTierUpgrade("Fire", 9, 20, out up) || up.TargetCleanName != "Fira")
                    throw new Exception("Fire Lv 20 should promote to Fira.");
                if (!APEnemyScalingManager.TryResolveSpellTierUpgrade("Blizzard", 9, 20, out up) || up.TargetCleanName != "Blizzara")
                    throw new Exception("Blizzard Lv 20 should promote to Blizzara.");
                if (!APEnemyScalingManager.TryResolveSpellTierUpgrade("Thunder", 9, 20, out up)
                    || up.TargetCleanName != "Thundara"
                    || up.SingleSfxName != "Thundera__Single" || up.MultiSfxName != "Thundara__Multi"
                    || up.SingleVfxId != 5 || up.MultiVfxId != 73)
                    throw new Exception("Thunder Lv 20 should promote to Thundara with Thundera__Single (5) / Thundara__Multi (73).");

                if (!APEnemyScalingManager.TryResolveSpellTierUpgrade("Cure", 10, 20, out up)
                    || up.TargetCleanName != "Cura" || up.SingleVfxId != 141 || up.MultiVfxId != 162)
                    throw new Exception("Cure Lv 20 should promote to Cura.");
                if (!APEnemyScalingManager.TryResolveSpellTierUpgrade("Cure", 10, 31, out up)
                    || up.TargetCleanName != "Curaga" || up.SingleVfxId != 142 || up.MultiVfxId != 144)
                    throw new Exception("Cure Lv 31 should promote to Curaga.");

                if (APEnemyScalingManager.TryResolveSpellTierUpgrade("Water", 9, 25, out up))
                    throw new Exception("Water at Lv 25 (Tier 2) should remain Water (no upgrade).");
                if (!APEnemyScalingManager.TryResolveSpellTierUpgrade("Water", 9, 31, out up)
                    || up.TargetCleanName != "Waterga" || up.SingleSfxName != "Waterga" || up.SingleVfxId != 427)
                    throw new Exception("Water Lv 31 should promote to Waterga (427).");

                if (!APEnemyScalingManager.TryResolveSpellTierUpgrade("Aero", 9, 20, out up)
                    || up.TargetCleanName != "Aera" || up.SingleSfxName != "Aera_1" || up.SingleVfxId != 502)
                    throw new Exception("Aero Lv 20 should promote to Aera (Aera_1 / 502).");

                // 4. Bidirectional demotions
                if (!APEnemyScalingManager.TryResolveSpellTierUpgrade("[STRT=37,1]Firaga[ENDN]", 9, 19, out up)
                    || up.TargetCleanName != "Fire" || up.TargetFormattedName != "[STRT=23,1]Fire[ENDN]")
                    throw new Exception("Firaga Lv 19 should demote to Fire.");
                if (!APEnemyScalingManager.TryResolveSpellTierUpgrade("[STRT=37,1]Firaga[ENDN]", 9, 25, out up)
                    || up.TargetCleanName != "Fira" || up.TargetFormattedName != "[STRT=23,1]Fira[ENDN]")
                    throw new Exception("Firaga Lv 25 should demote to Fira.");
                if (APEnemyScalingManager.TryResolveSpellTierUpgrade("[STRT=37,1]Firaga[ENDN]", 9, 31, out up))
                    throw new Exception("Firaga Lv 31 should remain Firaga.");

                string remappedSfx;
                short remappedId;
                if (!APEnemyScalingManager.TryResolveSpellTierUpgrade("[STRT=47,1]Waterga[ENDN]", 9, 19, out up)
                    || up.TargetCleanName != "Water")
                    throw new Exception("Waterga Lv 19 should demote to Water.");
                if (!APEnemyScalingManager.TryRemapSpellSfxToken("Waterga", up, defaultIsMulti: false, out remappedSfx, out remappedId)
                    || remappedSfx != "Water__Single" || remappedId != 22)
                    throw new Exception("Waterga demotion (single) should map to Water__Single (22).");
                if (!APEnemyScalingManager.TryRemapSpellSfxToken("Waterga", up, defaultIsMulti: true, out remappedSfx, out remappedId)
                    || remappedSfx != "Water__Multi" || remappedId != 95)
                    throw new Exception("Waterga demotion (multi) should map to Water__Multi (95).");

                if (!APEnemyScalingManager.TryResolveSpellTierUpgrade("[STRT=27,1]Aera[ENDN]", 9, 19, out up)
                    || up.TargetCleanName != "Aero")
                    throw new Exception("Aera Lv 19 should demote to Aero.");
                if (!APEnemyScalingManager.TryRemapSpellSfxToken("Aera_1", up, defaultIsMulti: false, out remappedSfx, out remappedId)
                    || remappedSfx != "Aero" || remappedId != 180)
                    throw new Exception("Aera_1 should demote to Aero (180).");
                if (!APEnemyScalingManager.TryRemapSpellSfxToken("Aera_2", up, defaultIsMulti: true, out remappedSfx, out remappedId)
                    || remappedSfx != "Aero" || remappedId != 180)
                    throw new Exception("Aera_2 should demote to Aero (180).");

                // 5. Single/Multi preservation, numeric ID mapping & cross-family rejection
                APEnemyScalingManager.TryResolveSpellTierUpgrade("Blizzard", 9, 31, out SpellTierUpgrade iceUp);
                if (!APEnemyScalingManager.TryRemapSpellSfxToken("Blizzard__Single", iceUp, defaultIsMulti: true, out remappedSfx, out remappedId)
                    || remappedSfx != "Blizzaga__Single" || remappedId != 151)
                    throw new Exception("Blizzard__Single must always map to Blizzaga__Single (151), never Multi.");
                if (!APEnemyScalingManager.TryRemapSpellSfxToken("Blizzard__Multi", iceUp, defaultIsMulti: false, out remappedSfx, out remappedId)
                    || remappedSfx != "Blizzaga__Multi" || remappedId != 152)
                    throw new Exception("Blizzard__Multi must always map to Blizzaga__Multi (152), never Single.");
                if (!APEnemyScalingManager.TryRemapSpellSfxToken("6", iceUp, defaultIsMulti: true, out remappedSfx, out remappedId)
                    || remappedSfx != "Blizzaga__Single" || remappedId != 151)
                    throw new Exception("Numeric SFX '6' (Blizzard__Single) must map to Blizzaga__Single (151).");
                if (APEnemyScalingManager.TryRemapSpellSfxToken("Tsunami", iceUp, defaultIsMulti: false, out remappedSfx, out remappedId)
                    || APEnemyScalingManager.TryRemapSpellSfxToken("Fire__Single", iceUp, defaultIsMulti: false, out remappedSfx, out remappedId)
                    || APEnemyScalingManager.TryRemapSpellSfxToken("Earthquake", iceUp, defaultIsMulti: false, out remappedSfx, out remappedId))
                    throw new Exception("Unrelated or cross-family SFX tokens must never be remapped.");

                APEnemyScalingManager.TryResolveSpellTierUpgrade("Thundara", 9, 31, out SpellTierUpgrade thunderUp);
                if (!APEnemyScalingManager.TryRemapSpellSfxToken("5", thunderUp, defaultIsMulti: true, out remappedSfx, out remappedId)
                    || remappedSfx != "Thundaga__Single" || remappedId != 24)
                    throw new Exception("Numeric SFX '5' (Thundera__Single) must map to Thundaga__Single (24).");
                if (!APEnemyScalingManager.TryRemapSpellSfxToken("73", thunderUp, defaultIsMulti: false, out remappedSfx, out remappedId)
                    || remappedSfx != "Thundaga__Multi" || remappedId != 133)
                    throw new Exception("Numeric SFX '73' (Thundara__Multi) must map to Thundaga__Multi (133).");

                // 6. Non-spell and mismatched ScriptId exclusions
                if (APEnemyScalingManager.TryResolveSpellTierUpgrade("Tsunami", 9, 31, out up)
                    || APEnemyScalingManager.TryResolveSpellTierUpgrade("Hit", 8, 31, out up)
                    || APEnemyScalingManager.TryResolveSpellTierUpgrade("Poison", 11, 31, out up)
                    || APEnemyScalingManager.TryResolveSpellTierUpgrade("Bio", 9, 31, out up)
                    || APEnemyScalingManager.TryResolveSpellTierUpgrade("Twister", 18, 31, out up)
                    || APEnemyScalingManager.TryResolveSpellTierUpgrade("Flare", 9, 19, out up)
                    || APEnemyScalingManager.TryResolveSpellTierUpgrade("Holy", 9, 19, out up)
                    || APEnemyScalingManager.TryResolveSpellTierUpgrade("Fire", 11, 31, out up))
                {
                    throw new Exception("Excluded abilities or mismatched ScriptIds must not be promoted/demoted.");
                }

                // 7. enemy_ability_scaling slot_data sync & MaxMP opt-out
                APEnemyScalingManager.SyncFromSlotData(new Dictionary<string, object>
                {
                    { "scale_enemies", 1 },
                    { "enemy_ability_scaling", 0 },
                });
                if (APEnemyScalingManager.EnemyAbilityScalingMode != APEnemyScalingManager.AbilityScalingVanilla
                    || APEnemyScalingManager.ScaleAbilityPowerEnabled
                    || APEnemyScalingManager.ScaleSpellTiersEnabled)
                {
                    throw new Exception("enemy_ability_scaling=0 (vanilla) must disable ability power and spell tier scaling.");
                }

                var snap = new EnemyStatSnapshot
                {
                    Level = 4, MaxHp = 472, MaxMp = 150, Strength = 12, Magic = 10,
                    PhysicalDefence = 6, MagicalDefence = 6, Speed = 18, Spirit = 12,
                    Exp = 120, Gil = 200
                };
                if (APEnemyScalingManager.ComputeScaledStats(snap, 40, isWorldMap: false, battleId: 21, scaleMaxMp: false).MaxMp != snap.MaxMp)
                    throw new Exception("ComputeScaledStats with scaleMaxMp=false must preserve original MaxMp.");

                APEnemyScalingManager.SyncFromSlotData(new Dictionary<string, object>
                {
                    { "scale_enemies", 1 },
                    { "enemy_ability_scaling", 1 },
                });
                if (APEnemyScalingManager.EnemyAbilityScalingMode != APEnemyScalingManager.AbilityScalingScaled
                    || !APEnemyScalingManager.ScaleAbilityPowerEnabled
                    || !APEnemyScalingManager.ScaleSpellTiersEnabled)
                {
                    throw new Exception("enemy_ability_scaling=1 (scaled) must enable ability power and spell tier scaling.");
                }

                APEnemyScalingManager.SyncFromSlotData(new Dictionary<string, object>
                {
                    { "scale_enemies", 1 },
                });
                if (APEnemyScalingManager.EnemyAbilityScalingMode != APEnemyScalingManager.AbilityScalingScaled
                    || !APEnemyScalingManager.ScaleAbilityPowerEnabled
                    || !APEnemyScalingManager.ScaleSpellTiersEnabled)
                {
                    throw new Exception("Omitting enemy_ability_scaling in slot_data must default to scaled (backward compatibility).");
                }

                // 8. Reset restores EnemyAbilityScalingMode and ScaleSpellTiersEnabled
                APEnemyScalingManager.EnemyAbilityScalingMode = APEnemyScalingManager.AbilityScalingVanilla;
                APEnemyScalingManager.ScaleSpellTiersEnabled = false;
                APEnemyScalingManager.Reset();
                if (APEnemyScalingManager.EnemyAbilityScalingMode != APEnemyScalingManager.AbilityScalingScaled
                    || !APEnemyScalingManager.ScaleSpellTiersEnabled)
                    throw new Exception("Reset() must restore EnemyAbilityScalingMode to scaled and ScaleSpellTiersEnabled to true.");
            }
            finally
            {
                APEnemyScalingManager.Reset();
            }
        }

    }
}
