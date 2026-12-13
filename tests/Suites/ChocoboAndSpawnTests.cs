using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Memoria.Archipelago;
using Memoria.Data;

namespace Memoria.Archipelago.Tests.Suites
{
    [TestSuite(4, "Chocobo & Spawn")]
    public static class ChocoboAndSpawnTests
    {
        // Test 10: APSpawnManager Initial State & Disc 4 Configuration
        [TestCase(1, "[TEST 10] APSpawnManager Disc 4 initial state & safety")]
        public static void Test10_SpawnManagerDisc4InitialState()
        {
            APSpawnManager.IsSpawnRequested = false;
            APSpawnManager.HasSpawnedOnWorldMap = false;

            if (APSpawnManager.IsSpawnRequested || APSpawnManager.HasSpawnedOnWorldMap)
                throw new Exception("APSpawnManager initial state is invalid.");

            // Test safe invocation of SetupDisc4State in mock/offline test harness
            APSpawnManager.SetupDisc4State();

            APSpawnManager.IsSpawnRequested = true;
            APSpawnManager.Update(); // Safe update check

        }

        // Test 17: Progressive Chocobo Tier Progression & Bounds Checking
        [TestCase(2, "[TEST 17] Progressive Chocobo tier progression & bounds")]
        public static void Test17_ProgressiveChocoboTierProgression()
        {
            APChocoboManager.Reset();

            if (APChocoboManager.ChocoboTier != 0)
                throw new Exception($"Expected initial tier 0, got {APChocoboManager.ChocoboTier}");
            if (APChocoboManager.GetTierName(0) != "None")
                throw new Exception($"Expected tier name 'None', got '{APChocoboManager.GetTierName(0)}'");

            // Upgrade 1: Field / Yellow
            int t1 = APChocoboManager.Upgrade();
            if (t1 != 1 || APChocoboManager.ChocoboTier != 1)
                throw new Exception($"Expected tier 1, got {t1}");
            if (!APChocoboManager.GetTierName(t1).Contains("Field"))
                throw new Exception($"Expected 'Field' in tier name, got '{APChocoboManager.GetTierName(t1)}'");

            // Upgrade 2: Reef / Light Blue
            int t2 = APChocoboManager.Upgrade();
            if (t2 != 2 || !APChocoboManager.GetTierName(t2).Contains("Reef"))
                throw new Exception($"Expected Reef tier, got {t2}");

            // Upgrade 3: Mountain / Red
            int t3 = APChocoboManager.Upgrade();
            if (t3 != 3 || !APChocoboManager.GetTierName(t3).Contains("Mountain"))
                throw new Exception($"Expected Mountain tier, got {t3}");

            // Upgrade 4: Sea / Dark Blue
            int t4 = APChocoboManager.Upgrade();
            if (t4 != 4 || !APChocoboManager.GetTierName(t4).Contains("Sea"))
                throw new Exception($"Expected Sea tier, got {t4}");

            // Upgrade 5: Sky / Gold
            int t5 = APChocoboManager.Upgrade();
            if (t5 != 5 || !APChocoboManager.GetTierName(t5).Contains("Sky"))
                throw new Exception($"Expected Sky tier, got {t5}");

            // Upgrade 6: Should clamp at 5
            int t6 = APChocoboManager.Upgrade();
            if (t6 != 5 || APChocoboManager.ChocoboTier != 5)
                throw new Exception($"Tier should clamp at 5, got {t6}");

            // Test bounds clamp
            APChocoboManager.ChocoboTier = -10;
            if (APChocoboManager.ChocoboTier != 0)
                throw new Exception("Setting tier < 0 should clamp to 0.");

            APChocoboManager.ChocoboTier = 100;
            if (APChocoboManager.ChocoboTier != 5)
                throw new Exception("Setting tier > 5 should clamp to 5.");

        }

        // Test 18: Progressive Chocobo Item Identification & Delivery Dispatch
        [TestCase(3, "[TEST 18] Progressive Chocobo item identification & delivery dispatch")]
        public static void Test18_ProgressiveChocoboItemDispatch()
        {

            // 1. Detection by ID (must NOT collide with 190100..190120 equipment IDs)
            if (!APReceiver.TryGetChocoboUnlock(191020, "Progressive Chocobo"))
                throw new Exception("Failed to identify Chocobo by AP ID 191020.");
            if (APReceiver.TryGetChocoboUnlock(190120, "Lamia's Tiara"))
                throw new Exception("Equipment item 190120 (Lamia's Tiara) must NOT be misidentified as Chocobo.");
            if (APReceiver.TryGetCharacterUnlock(190102, "Bronze Gloves", out _, out _) ||
                APReceiver.TryGetCharacterUnlock(190104, "Mythril Gloves", out _, out _) ||
                APReceiver.TryGetCharacterUnlock(190118, "Bandana", out _, out _))
                throw new Exception("Equipment IDs in 190100..190120 must NOT be misidentified as Character Unlocks.");
            if (!APReceiver.TryGetCharacterUnlock(191002, "Unlock Dagger", out var garnetId, out var garnetName) || garnetId != Memoria.Data.CharacterId.Garnet)
                throw new Exception("Failed to identify Dagger by AP ID 191002.");

            // 2. Detection by Name
            if (!APReceiver.TryGetChocoboUnlock(999999, "Progressive Chocobo"))
                throw new Exception("Failed to identify Chocobo by name 'Progressive Chocobo'.");
            if (!APReceiver.TryGetChocoboUnlock(999999, "Unlock Chocobo"))
                throw new Exception("Failed to identify Chocobo by name 'Unlock Chocobo'.");
            if (!APReceiver.TryGetChocoboUnlock(999999, "Chocobo Whistle"))
                throw new Exception("Failed to identify Chocobo by name 'Chocobo Whistle'.");

            // Negative test
            if (APReceiver.TryGetChocoboUnlock(190260, "Gizamaluke Bell"))
                throw new Exception("Gizamaluke Bell was erroneously identified as Chocobo.");

            // 3. Delivery dispatch integration
            APChocoboManager.Reset();
            var receiver = APReceiver.Instance;
            receiver.EnqueueManual(191020, 1020, "Progressive Chocobo", "Server");
            receiver.Update();

            if (APChocoboManager.ChocoboTier != 1)
                throw new Exception($"Expected ChocoboTier 1 after delivery, got {APChocoboManager.ChocoboTier}");

            // Enqueue 2nd upgrade
            receiver.EnqueueManual(191020, 1020, "Progressive Chocobo", "Server");
            receiver.Update();

            if (APChocoboManager.ChocoboTier != 2)
                throw new Exception($"Expected ChocoboTier 2 after 2nd delivery, got {APChocoboManager.ChocoboTier}");

        }

        // Test 19: Always pre-awakened Chocobo & memory flag state
        [TestCase(4, "[TEST 19] Pre-awakened Chocobo & memory flag state")]
        public static void Test19_AwakenChocoboOptionAndFlags()
        {
            // 1. Safe execution of AwakenChoco without throwing
            APChocoboManager.AwakenChoco();

            // 3. Verify Detour_w_frameChocoboCheck null safety
            bool checkResult = APChocoboManager.Detour_w_frameChocoboCheck();
            // When off world map (in unit test harness), returns false safely
            if (checkResult)
                throw new Exception("Expected Detour_w_frameChocoboCheck to return false outside world map.");

        }

        // Test 39: StartingLevel Configuration, SlotData Sync & Starting Inventory Location Mapping
        [TestCase(5, "[TEST 39] APSpawnManager StartingLevel & Starting Inventory checks")]
        public static void Test39_SpawnManagerStartingLevelAndInventory()
        {

            // Default StartingLevel = 15 and clamping 1..99
            if (APSpawnManager.StartingLevel != 15)
                throw new Exception($"Expected default StartingLevel 15, got {APSpawnManager.StartingLevel}");

            APSpawnManager.StartingLevel = 0;
            if (APSpawnManager.StartingLevel != 1)
                throw new Exception($"Expected StartingLevel clamped to 1, got {APSpawnManager.StartingLevel}");

            APSpawnManager.StartingLevel = 150;
            if (APSpawnManager.StartingLevel != 99)
                throw new Exception($"Expected StartingLevel clamped to 99, got {APSpawnManager.StartingLevel}");

            // SlotData sync (supports both numeric and string values from bridge)
            APSpawnManager.SyncStartingLevelFromSlotData(new System.Collections.Generic.Dictionary<string, object>
            {
                { "starting_level", 12L }
            });
            if (APSpawnManager.StartingLevel != 12)
                throw new Exception($"Expected StartingLevel 12 from long slot_data, got {APSpawnManager.StartingLevel}");

            APSpawnManager.SyncStartingLevelFromSlotData(new System.Collections.Generic.Dictionary<string, object>
            {
                { "starting_level", "7" }
            });
            if (APSpawnManager.StartingLevel != 7)
                throw new Exception($"Expected StartingLevel 7 from string slot_data, got {APSpawnManager.StartingLevel}");

            APSpawnManager.StartingLevel = 15;

            // Verify all 5 Starting Inventory location IDs are mapped
            string[] expectedNames = new[]
            {
                "Starting Inventory - Potion",
                "Starting Inventory - Hi-Potion",
                "Starting Inventory - Phoenix Down",
                "Starting Inventory - Tent",
                "Starting Inventory - Moonstone"
            };
            if (APSpawnManager.StartingInventoryLocationIds.Length != 5)
                throw new Exception("Expected 5 StartingInventoryLocationIds.");

            for (int i = 0; i < 5; i++)
            {
                long id = APSpawnManager.StartingInventoryLocationIds[i];
                string name = APLocationMapper.GetLocationName(id);
                if (name != expectedNames[i])
                    throw new Exception($"Expected '{expectedNames[i]}' for ID {id}, got '{name}'.");
            }

        }

        [TestCase(6, "[TEST 40] Starting stocking for Gysahl Greens & Dead Peppers")]
        public static void Test40_StartingChocoboConsumablesStocking()
        {
            var inventory = new Dictionary<int, int>();

            APSpawnManager.StockStartingChocoboConsumables((id, count) =>
            {
                inventory[id] = (inventory.TryGetValue(id, out int cur) ? cur : 0) + count;
            });

            if (!inventory.TryGetValue(APChocoboManager.GysahlGreensItemId, out int startGreens) || startGreens != 50)
                throw new Exception($"Expected 50 Gysahl Greens (251) in starting stock, got {startGreens}.");
            if (!inventory.TryGetValue(APChocoboManager.DeadPepperItemId, out int startPeppers) || startPeppers != 50)
                throw new Exception($"Expected 50 Dead Peppers (252) in starting stock, got {startPeppers}.");
        }

        [TestCase(7, "[TEST 41] Progressive Chocograph sync, WorldChest checks, Dead Pepper bit 0 & save persistence")]
        public static void Test41_ProgressiveChocographAndWorldChestTracking()
        {
            string prevSaveDir = APSaveManager.CustomSaveDirectory;
            string tempSaveDir = Path.Combine(Path.GetTempPath(), "ff9_ap_choco_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempSaveDir);
            APSaveManager.CustomSaveDirectory = tempSaveDir;

            try
            {
                APChocoboManager.Reset();
                APLocationInterceptor.ResetHistory();
                APClientManager.Instance.Disconnect();

                // 1. SlotData sync for chocobo_side_quest
                APChocoboManager.SyncFromSlotData(new Dictionary<string, object> { { "chocobo_side_quest", 1L } });
                if (!APChocoboManager.ChocoboSideQuestEnabled)
                    throw new Exception("SyncFromSlotData(chocobo_side_quest=1) must enable ChocoboSideQuestEnabled.");

                // 2. Receiver detection & delivery dispatch (ID 191021 and name)
                if (!APReceiver.TryGetChocographUnlock(191021, "Progressive Chocograph")
                    || !APReceiver.TryGetChocographUnlock(999999, "Progressive Chocograph")
                    || APReceiver.TryGetChocographUnlock(191020, "Progressive Chocobo")
                    || APReceiver.TryGetChocoboUnlock(191021, "Progressive Chocograph"))
                {
                    throw new Exception("TryGetChocographUnlock / TryGetChocoboUnlock separation failed.");
                }

                var receiver = APReceiver.Instance;
                receiver.ClearQueue();
                receiver.EnqueueManual(191021, 1021, "Progressive Chocograph", "Server");
                receiver.EnqueueManual(191021, 1021, "Progressive Chocograph", "Server");
                receiver.EnqueueManual(191021, 1021, "Progressive Chocograph", "Server");
                receiver.Update();
                receiver.Update();
                receiver.Update();

                if (APChocoboManager.ProgressiveChocographCount != 3)
                    throw new Exception($"Expected ProgressiveChocographCount=3, got {APChocoboManager.ProgressiveChocographCount}.");

                // 3. ApplyChocographFoundMask when sideQuestEnabled=true mirrors exact lower N bits
                byte[] g = new byte[192];
                g[187] = 0xFF; // pre-polluted by Hot & Cold
                APChocoboManager.ApplyChocographFoundMask(g, sideQuestEnabled: true, progressiveCount: 3, chocoboTier: 1);
                if (g[187] != 0x07 || g[188] != 0x00 || g[189] != 0x00)
                    throw new Exception($"Expected mask 0x000007 in gEventGlobal[187..189], got 0x{g[189]:X2}{g[188]:X2}{g[187]:X2}.");

                APChocoboManager.ApplyChocographFoundMask(g, sideQuestEnabled: true, progressiveCount: 24, chocoboTier: 5);
                if (g[187] != 0xFF || g[188] != 0xFF || g[189] != 0xFF)
                    throw new Exception("Expected all 24 bits set when progressiveCount=24.");

                // 4. ApplyChocographFoundMask when sideQuestEnabled=false sets bit 0 once tier >= 1 (Dead Pepper menu)
                byte[] gOff = new byte[192];
                APChocoboManager.ApplyChocographFoundMask(gOff, sideQuestEnabled: false, progressiveCount: 0, chocoboTier: 0);
                if ((gOff[187] & 0x01) != 0)
                    throw new Exception("Bit 0 must remain clear when chocoboTier=0 and sideQuestEnabled=false.");
                APChocoboManager.ApplyChocographFoundMask(gOff, sideQuestEnabled: false, progressiveCount: 0, chocoboTier: 1);
                if ((gOff[187] & 0x01) == 0)
                    throw new Exception("Bit 0 must be set when chocoboTier>=1 and sideQuestEnabled=false so Dead Pepper menu works.");

                gOff[188] = 0x10; // simulate natural Hot & Cold find
                APChocoboManager.ApplyChocographFoundMask(gOff, sideQuestEnabled: false, progressiveCount: 4, chocoboTier: 1);
                if (gOff[187] != 0x0F || gOff[188] != 0x10)
                    throw new Exception($"Expected Progressive Chocograph bits 0..3 OR'd while preserving natural bit in g[188], got 0x{gOff[188]:X2}{gOff[187]:X2}.");

                // 5. ReadWorldChestFoundMask & EvaluateWorldChestMask (bits 0 and 23 -> #1 and #24, deduplicated)
                byte[] gChest = new byte[192];
                gChest[184] = 0x01; // Chocograph #1 (Streamside)
                gChest[186] = 0x80; // Chocograph #24 (Forgotten Island)
                int chestMask = APChocoboManager.ReadWorldChestFoundMask(gChest);
                if (chestMask != 0x800001)
                    throw new Exception($"Expected WorldChestFound mask 0x800001, got 0x{chestMask:X6}.");

                if (APChocoboManager.EvaluateWorldChestMask(chestMask, sideQuestEnabled: false) != 0)
                    throw new Exception("EvaluateWorldChestMask must trigger 0 checks when ChocoboSideQuestEnabled=false.");

                int triggered = APChocoboManager.EvaluateWorldChestMask(chestMask, sideQuestEnabled: true);
                if (triggered != 2
                    || !APLocationInterceptor.IsLocationChecked(99000001L)
                    || !APLocationInterceptor.IsLocationChecked(99000024L))
                {
                    throw new Exception($"Expected 2 triggered Chocograph checks (99000001, 99000024), got {triggered}.");
                }

                // Re-evaluating same mask triggers 0 duplicates
                if (APChocoboManager.EvaluateWorldChestMask(chestMask, sideQuestEnabled: true) != 0)
                    throw new Exception("Re-evaluating already checked Chocograph bits must trigger 0 duplicates.");

                // 6. Save/Load persistence and OnNewGame session preservation
                APSaveManager.OnSave(0, 2);
                APChocoboManager.ResetSessionState();
                if (!APChocoboManager.ChocoboSideQuestEnabled || APChocoboManager.ProgressiveChocographCount != 0)
                    throw new Exception("ResetSessionState must clear count while preserving ChocoboSideQuestEnabled.");

                APSaveManager.OnLoad(0, 2);
                if (APChocoboManager.ProgressiveChocographCount != 3)
                    throw new Exception($"APSaveManager.OnLoad must restore ProgressiveChocographCount=3, got {APChocoboManager.ProgressiveChocographCount}.");

                APSaveManager.OnNewGame();
                if (!APChocoboManager.ChocoboSideQuestEnabled || APChocoboManager.ProgressiveChocographCount != 0)
                    throw new Exception("APSaveManager.OnNewGame must clear count while preserving ChocoboSideQuestEnabled.");

                // 7. Relocated Shimmering Island ocean dive trigger (Spot 7) & Chocograph vs Dead Pepper reward gating
                byte[] diveGlobal = new byte[192];
                byte[] diveMapVars = new byte[64];
                diveMapVars[37] = 7;
                if (!APChocoboManager.TryApplyShimmeringIslandDiveSpot(new UnityEngine.Vector3(452.1f, -1.3f, -338.0f), 4, diveGlobal, diveMapVars)
                    || diveMapVars[36] != 7
                    || diveMapVars[33] != 2
                    || diveMapVars[34] != 2)
                {
                    throw new Exception("TryApplyShimmeringIslandDiveSpot failed to arm Sea Chocobo dive at relocated position.");
                }

                byte[] diveMapVarsSky = new byte[64];
                if (!APChocoboManager.TryApplyShimmeringIslandDiveSpot(new UnityEngine.Vector3(452.1f, -1.3f, -332.7f), 5, diveGlobal, diveMapVarsSky)
                    || diveMapVarsSky[36] != 7
                    || diveMapVarsSky[33] != 2)
                {
                    throw new Exception("TryApplyShimmeringIslandDiveSpot failed for Sky Chocobo at southern edge coords.");
                }

                if (APChocoboManager.TryApplyShimmeringIslandDiveSpot(new UnityEngine.Vector3(452.1f, -1.3f, -338.0f), 0, diveGlobal, diveMapVarsSky)
                    || APChocoboManager.TryApplyShimmeringIslandDiveSpot(new UnityEngine.Vector3(452.1f, -1.3f, -338.0f), 3, diveGlobal, diveMapVarsSky)
                    || APChocoboManager.TryApplyShimmeringIslandDiveSpot(new UnityEngine.Vector3(452.1f, 30f, -338.0f), 6, diveGlobal, diveMapVarsSky)
                    || APChocoboManager.TryApplyShimmeringIslandDiveSpot(new UnityEngine.Vector3(452.1f, 30f, -338.0f), 8, diveGlobal, diveMapVarsSky)
                    || APChocoboManager.TryApplyShimmeringIslandDiveSpot(new UnityEngine.Vector3(400f, 0f, -400f), 5, diveGlobal, diveMapVarsSky))
                {
                    throw new Exception("TryApplyShimmeringIslandDiveSpot must reject non-water controls and out-of-range positions.");
                }

                diveGlobal[183] = 0x02; // VARL_GenBool_1465 already collected
                if (APChocoboManager.TryApplyShimmeringIslandDiveSpot(new UnityEngine.Vector3(452.1f, -1.3f, -338.0f), 5, diveGlobal, diveMapVarsSky))
                    throw new Exception("TryApplyShimmeringIslandDiveSpot must stop triggering once VARL_GenBool_1465 is set.");

                byte[] rewardGlobal = new byte[192];
                rewardGlobal[184] = 0x01; // Streamside dug
                byte[] rewardMapVars = new byte[64];
                rewardMapVars[32] = 1; // World_Chest_39 active
                if (!APChocoboManager.ShouldInterceptWorldChocographReward(true, 1, rewardGlobal, rewardMapVars))
                    throw new Exception("ShouldInterceptWorldChocographReward must intercept active World_Chest_39 dig.");

                rewardMapVars[32] = 0; // Dead Pepper crack/dive (World_Chest_39 inactive)
                if (APChocoboManager.ShouldInterceptWorldChocographReward(true, 1, rewardGlobal, rewardMapVars))
                    throw new Exception("ShouldInterceptWorldChocographReward must NOT swallow Dead Pepper rewards when VAR_GlobUInt8_32 == 0.");

                // 8. Dead Pepper treasure checks (99000101..99000108) & vanilla reward interception
                if (APChocoboManager.GetDeadPepperLocationId(1) != 99000101L
                    || APChocoboManager.GetDeadPepperLocationId(8) != 99000108L
                    || APLocationMapper.GetLocationName(99000104L) != "Dead Pepper Dive: Shimmering Island"
                    || APLocationMapper.GetLocationName(99000106L) != "Dead Pepper Dive: Quan's Dwelling")
                {
                    throw new Exception("Dead Pepper ID or name mapping mismatch in APLocationMapper/APChocoboManager.");
                }

                byte[] dpGlobal = new byte[192];
                dpGlobal[183] = 0x42; // Spot 2 (Forgotten NE Crack) + Spot 7 (Shimmering Island Dive)
                dpGlobal[182] = 0x80; // Spot 9 (Quan's Dwelling Dive)

                if (APChocoboManager.EvaluateDeadPepperFlags(dpGlobal, sideQuestEnabled: false) != 0)
                    throw new Exception("EvaluateDeadPepperFlags must trigger 0 checks when ChocoboSideQuestEnabled=false.");

                int dpTriggered = APChocoboManager.EvaluateDeadPepperFlags(dpGlobal, sideQuestEnabled: true);
                if (dpTriggered != 3
                    || !APLocationInterceptor.IsLocationChecked(99000101L)
                    || !APLocationInterceptor.IsLocationChecked(99000104L)
                    || !APLocationInterceptor.IsLocationChecked(99000106L))
                {
                    throw new Exception($"Expected 3 Dead Pepper checks triggered (99000101, 99000104, 99000106), got {dpTriggered}.");
                }

                if (APChocoboManager.EvaluateDeadPepperFlags(dpGlobal, sideQuestEnabled: true) != 0)
                    throw new Exception("Re-evaluating already checked Dead Pepper bits must trigger 0 duplicates.");

                byte[] dpMapVars = new byte[64];
                dpMapVars[37] = 6;
                dpMapVars[36] = 2; // Forgotten NE Crack (bit 0x40 in [183])
                if (!APChocoboManager.ShouldInterceptDeadPepperReward(true, 9003, dpGlobal, dpMapVars))
                    throw new Exception("ShouldInterceptDeadPepperReward must intercept active World Map crack reward.");

                dpMapVars[37] = 7;
                dpMapVars[36] = 7; // Shimmering Island Dive (bit 0x02 in [183])
                if (!APChocoboManager.ShouldInterceptDeadPepperReward(true, 9003, dpGlobal, dpMapVars))
                    throw new Exception("ShouldInterceptDeadPepperReward must intercept active World Map dive reward.");

                dpMapVars[36] = 8; // Uncollected spot (bit 0x01 in [183] == 0)
                if (APChocoboManager.ShouldInterceptDeadPepperReward(true, 9003, dpGlobal, dpMapVars))
                    throw new Exception("ShouldInterceptDeadPepperReward must return false when spot VARL_GenBool is clear.");

                dpMapVars[37] = 0; // Not cracking or diving
                if (APChocoboManager.ShouldInterceptDeadPepperReward(true, 9003, dpGlobal, dpMapVars))
                    throw new Exception("ShouldInterceptDeadPepperReward must return false when mapvars[37] is inactive.");

                if (!APChocoboManager.ShouldInterceptDeadPepperReward(true, 9012, dpGlobal, new byte[64])
                    || APChocoboManager.ShouldInterceptDeadPepperReward(false, 9012, dpGlobal, new byte[64]))
                {
                    throw new Exception("ShouldInterceptDeadPepperReward must intercept Quan's Dwelling (9012) only when ChocoboSideQuestEnabled=true.");
                }
            }
            finally
            {
                APChocoboManager.Reset();
                APLocationInterceptor.ResetHistory();
                APSaveManager.CustomSaveDirectory = prevSaveDir;
                try { Directory.Delete(tempSaveDir, true); } catch { }
            }
        }

        // Test 84: ChocoboTier persistence across save/load & ReplayMissingItems() restoration for older sidecars
        [TestCase(8, "[TEST 84] APChocoboManager.ChocoboTier save/load persistence & bridge replay")]
        public static void Test84_ChocoboTierSaveLoadAndReplay()
        {
            string prevSaveDir = APSaveManager.CustomSaveDirectory;
            string tempSaveDir = Path.Combine(Path.GetTempPath(), "ff9_ap_chocotier_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempSaveDir);
            APSaveManager.CustomSaveDirectory = tempSaveDir;

            try
            {
                APChocoboManager.Reset();
                APBridgeClient.Instance.ClearBridgeItemsForTest();
                APSaveManager.OnNewGame();

                // 1. Save/Load persistence of ChocoboTier (e.g. Sky / Gold = 5)
                APChocoboManager.ChocoboTier = 5;
                APSaveManager.OnSave(0, 3, false);

                APSaveManager.OnNewGame();
                if (APChocoboManager.ChocoboTier != 0)
                    throw new Exception($"APSaveManager.OnNewGame must reset ChocoboTier to 0, got {APChocoboManager.ChocoboTier}.");

                APSaveManager.OnLoad(0, 3, false);
                if (APChocoboManager.ChocoboTier != 5)
                    throw new Exception($"APSaveManager.OnLoad must restore ChocoboTier=5, got {APChocoboManager.ChocoboTier}.");

                // 2. Legacy sidecar (ChocoboTier == 0) heals via ReplayMissingItems() from early Bridge items (clamped to 5)
                APSaveManager.OnNewGame();
                APSaveManager.CurrentState.LastReceivedIndex = 6;
                APSaveManager.OnSave(0, 4, false); // saves ChocoboTier = 0 with LastReceivedIndex = 6

                for (int i = 0; i < 6; i++)
                {
                    APBridgeClient.Instance.InjectBridgeItemForTest(i, 191020, 1020, "Progressive Chocobo", "Hollow");
                }

                APSaveManager.OnLoad(0, 4, false);
                if (APChocoboManager.ChocoboTier != 5)
                    throw new Exception($"ReplayMissingItems must restore clamped ChocoboTier=5 for legacy sidecar, got {APChocoboManager.ChocoboTier}.");
            }
            finally
            {
                APBridgeClient.Instance.ClearBridgeItemsForTest();
                APChocoboManager.Reset();
                APSaveManager.OnNewGame();
                APSaveManager.CustomSaveDirectory = prevSaveDir;
                try { Directory.Delete(tempSaveDir, true); } catch { }
            }
        }

        // Test 85: Frog Catching & Hot & Cold Points Multipliers, Clamping & Cecil Hooks
        [TestCase(9, "[TEST 85] Frog catching & Hot & Cold points multipliers, clamping & Cecil hooks")]
        public static void Test85_FrogAndChocoboPointsMultipliers()
        {
            try
            {
                // 1. APFrogManager defaults, clamping, slot_data sync & Reset
                APFrogManager.Reset();
                if (APFrogManager.FrogCatchingMultiplier != 5)
                    throw new Exception($"Expected default FrogCatchingMultiplier=5, got {APFrogManager.FrogCatchingMultiplier}");

                APFrogManager.FrogCatchingMultiplier = 0;
                if (APFrogManager.FrogCatchingMultiplier != 1)
                    throw new Exception($"Expected lower clamp 1, got {APFrogManager.FrogCatchingMultiplier}");

                APFrogManager.FrogCatchingMultiplier = 250;
                if (APFrogManager.FrogCatchingMultiplier != 99)
                    throw new Exception($"Expected upper clamp 99, got {APFrogManager.FrogCatchingMultiplier}");

                APFrogManager.SyncFromSlotData(new Dictionary<string, object> { { "frog_catching_multiplier", "12" } });
                if (APFrogManager.FrogCatchingMultiplier != 12 || APFrogManager.GetEffectiveFrogIncrement(1, 0) != 2 || APFrogManager.GetEffectiveFrogIncrement(1, 99) != 12)
                    throw new Exception($"Expected synced FrogCatchingMultiplier=12 with milestone clamping, got mult={APFrogManager.FrogCatchingMultiplier}");

                APFrogManager.SyncFromSlotData(new Dictionary<string, object>());
                if (APFrogManager.FrogCatchingMultiplier != 5 || APFrogManager.GetEffectiveFrogIncrement(1, 95) != 4 || APFrogManager.GetEffectiveFrogIncrement(1, 99) != 5)
                    throw new Exception($"Expected missing slot_data fallback to 5 with 95->99 clamp, got {APFrogManager.FrogCatchingMultiplier}");

                // 2. Milestone clamping simulation: 5x hits every milestone without skipping Quale (99)
                var hitMilestones5x = new List<short>();
                short frogs = 0;
                int catches5x = 0;
                while (frogs < 99)
                {
                    frogs = APFrogManager.ComputeNextFrogCount(frogs, 5);
                    catches5x++;
                    if (Array.IndexOf(APFrogManager.QualeMilestones, frogs) >= 0)
                        hitMilestones5x.Add(frogs);
                }
                if (catches5x != 23 || hitMilestones5x.Count != APFrogManager.QualeMilestones.Length)
                    throw new Exception($"Expected 23 catches hitting all 8 milestones at 5x, got catches={catches5x}, milestones={hitMilestones5x.Count}");

                // 99x hits each of the 8 milestones in 8 catches
                var hitMilestones99x = new List<short>();
                frogs = 0;
                int catches99x = 0;
                while (frogs < 99)
                {
                    frogs = APFrogManager.ComputeNextFrogCount(frogs, 99);
                    catches99x++;
                    if (Array.IndexOf(APFrogManager.QualeMilestones, frogs) >= 0)
                        hitMilestones99x.Add(frogs);
                }
                if (catches99x != 8 || hitMilestones99x.Count != 8)
                    throw new Exception($"Expected 8 catches hitting all 8 milestones at 99x, got catches={catches99x}, milestones={hitMilestones99x.Count}");

                // Post-99 progression continues normally and caps at 32767
                if (APFrogManager.ComputeNextFrogCount(99, 5) != 104 || APFrogManager.ComputeNextFrogCount(32765, 10) != 32767)
                    throw new Exception("Post-99 frog count progression/clamping failed.");

                // 3. APChocoboManager ChocoboPointsMultiplier defaults, clamping, slot_data & ResetSessionState preservation
                APChocoboManager.Reset();
                if (APChocoboManager.ChocoboPointsMultiplier != 10)
                    throw new Exception($"Expected default ChocoboPointsMultiplier=10, got {APChocoboManager.ChocoboPointsMultiplier}");

                APChocoboManager.ChocoboPointsMultiplier = -5;
                if (APChocoboManager.ChocoboPointsMultiplier != 1)
                    throw new Exception($"Expected lower clamp 1, got {APChocoboManager.ChocoboPointsMultiplier}");

                APChocoboManager.ChocoboPointsMultiplier = 999;
                if (APChocoboManager.ChocoboPointsMultiplier != 50)
                    throw new Exception($"Expected upper clamp 50, got {APChocoboManager.ChocoboPointsMultiplier}");

                APChocoboManager.SyncFromSlotData(new Dictionary<string, object> { { "chocobo_points_multiplier", 25 } });
                if (APChocoboManager.ChocoboPointsMultiplier != 25)
                    throw new Exception($"Expected synced ChocoboPointsMultiplier=25, got {APChocoboManager.ChocoboPointsMultiplier}");

                APChocoboManager.ResetSessionState();
                if (APChocoboManager.ChocoboPointsMultiplier != 25)
                    throw new Exception("ResetSessionState must preserve ChocoboPointsMultiplier.");

                APChocoboManager.Reset();
                if (APChocoboManager.ChocoboPointsMultiplier != 10)
                    throw new Exception("Reset must restore default ChocoboPointsMultiplier=10.");

                // 4. Hot & Cold points scaling math, Mene shop spend passthrough & 99,999 cap
                byte[] g = new byte[256];
                g[112] = 0xE8; // 1000 = 0x0003E8
                g[113] = 0x03;
                g[114] = 0x00;

                // Positive gain (+150 raw -> +1500 at 10x -> 2500 total)
                int scaled = APChocoboManager.ApplyHotColdPointsMultiplier(g, 1150, 10, out int rawDelta, out int scaledDelta);
                if (scaled != 2500 || rawDelta != 150 || scaledDelta != 1500)
                    throw new Exception($"Expected 2500 (+150 -> +1500), got {scaled} (+{rawDelta} -> +{scaledDelta})");

                // 1x passthrough
                int passthrough = APChocoboManager.ApplyHotColdPointsMultiplier(g, 1150, 1, out rawDelta, out scaledDelta);
                if (passthrough != 1150 || rawDelta != 0)
                    throw new Exception($"Expected 1x passthrough 1150, got {passthrough}");

                // Mene shop purchase (negative delta) must remain untouched
                int shopSpend = APChocoboManager.ApplyHotColdPointsMultiplier(g, 550, 10, out rawDelta, out scaledDelta);
                if (shopSpend != 550 || rawDelta != 0)
                    throw new Exception($"Mene shop deduction must be untouched, got {shopSpend}");

                // Zero delta must remain untouched
                int zeroDelta = APChocoboManager.ApplyHotColdPointsMultiplier(g, 1000, 10, out rawDelta, out scaledDelta);
                if (zeroDelta != 1000)
                    throw new Exception($"Zero delta must be untouched, got {zeroDelta}");

                // 99,999 cap sets gEventGlobal[111] bit 0 (Chocobo_MaxPoints)
                g[112] = 0x90; // 90000 = 0x015F90
                g[113] = 0x5F;
                g[114] = 0x01;
                int capped = APChocoboManager.ApplyHotColdPointsMultiplier(g, 92000, 10, out rawDelta, out scaledDelta);
                if (capped != 99999 || (g[111] & 0x01) == 0 || scaledDelta != 9999)
                    throw new Exception($"Expected 99999 cap with MaxPoints flag set, got {capped}, flag={g[111]:X2}, scaledDelta={scaledDelta}");

                // Fast-path passthrough on non-matching offset/type/bufferOffset
                if (APChocoboManager.AdjustEventVariableWrite(g, 110, 2, 1234, 0) != 1234 ||
                    APChocoboManager.AdjustEventVariableWrite(g, 112, 5, 1234, 0) != 1234 ||
                    APChocoboManager.AdjustEventVariableWrite(g, 112, 2, 1234, 4) != 1234)
                {
                    throw new Exception("AdjustEventVariableWrite must pass through non-HotColdPoints writes untouched.");
                }

                // 5. Cecil IL patcher injects FrogHandler.Increment & EBin.SetVariableValueInternal hooks idempotently
                string gameAsmPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assembly-CSharp.dll");
                if (!File.Exists(gameAsmPath))
                    throw new Exception($"Expected test reference Assembly-CSharp.dll at {gameAsmPath}");

                var resolver = new Mono.Cecil.DefaultAssemblyResolver();
                resolver.AddSearchDirectory(AppDomain.CurrentDomain.BaseDirectory);
                var readerParams = new Mono.Cecil.ReaderParameters { ReadWrite = false, InMemory = true, AssemblyResolver = resolver };
                using (var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(gameAsmPath, readerParams))
                {
                    var apRef = new Mono.Cecil.AssemblyNameReference("Memoria.Archipelago", new Version(0, 6, 0, 0));
                    APCecilPatcher.ApplyAllPatches(asm, apRef);

                    var globalType = asm.MainModule.GetType("FF9StateGlobal");
                    Mono.Cecil.TypeDefinition frogType = null;
                    if (globalType != null)
                    {
                        foreach (var nt in globalType.NestedTypes)
                        {
                            if (nt.Name == "FrogHandler")
                            {
                                frogType = nt;
                                break;
                            }
                        }
                    }
                    if (frogType == null)
                        throw new Exception("FF9StateGlobal/FrogHandler missing from Assembly-CSharp.dll.");

                    Mono.Cecil.MethodDefinition incMethod = null;
                    foreach (var m in frogType.Methods)
                    {
                        if (m.Name == "Increment" && m.Parameters.Count == 0)
                        {
                            incMethod = m;
                            break;
                        }
                    }
                    bool hasFrogHook = false;
                    if (incMethod != null && incMethod.HasBody)
                    {
                        foreach (var ins in incMethod.Body.Instructions)
                        {
                            if (ins.OpCode == Mono.Cecil.Cil.OpCodes.Call
                                && ins.Operand is Mono.Cecil.MethodReference mr
                                && mr.Name == "GetEffectiveFrogIncrement")
                            {
                                hasFrogHook = true;
                                break;
                            }
                        }
                    }
                    if (!hasFrogHook)
                        throw new Exception("FrogHandler.Increment was not patched with GetEffectiveFrogIncrement.");

                    var ebinType = asm.MainModule.GetType("EBin");
                    Mono.Cecil.MethodDefinition setVarMethod = null;
                    if (ebinType != null)
                    {
                        foreach (var m in ebinType.Methods)
                        {
                            if (m.Name == "SetVariableValueInternal" && m.Parameters.Count == 5)
                            {
                                setVarMethod = m;
                                break;
                            }
                        }
                    }
                    bool hasPointsHook = false;
                    if (setVarMethod != null && setVarMethod.HasBody)
                    {
                        foreach (var ins in setVarMethod.Body.Instructions)
                        {
                            if (ins.OpCode == Mono.Cecil.Cil.OpCodes.Call
                                && ins.Operand is Mono.Cecil.MethodReference mr
                                && mr.Name == "AdjustEventVariableWrite")
                            {
                                hasPointsHook = true;
                                break;
                            }
                        }
                    }
                    if (!hasPointsHook)
                        throw new Exception("EBin.SetVariableValueInternal was not patched with AdjustEventVariableWrite.");

                    if (APCecilPatcher.ApplyAllPatches(asm, apRef))
                        throw new Exception("APCecilPatcher.ApplyAllPatches must be idempotent on second pass.");
                }
            }
            finally
            {
                APFrogManager.Reset();
                APChocoboManager.Reset();
            }
        }

        // Test 86: Fat Chocobo 14-card bonus vault unlock, passthrough & save persistence
        [TestCase(10, "[TEST 86] Fat Chocobo 14-card bonus vault unlock, passthrough & save persistence")]
        public static void Test86_FatChocoboBonusCardsUnlockAndPassthrough()
        {
            string prevSaveDir = APSaveManager.CustomSaveDirectory;
            string tempSaveDir = Path.Combine(Path.GetTempPath(), "ff9_ap_fat_choco_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempSaveDir);
            APSaveManager.CustomSaveDirectory = tempSaveDir;

            try
            {
                APChocoboManager.Reset();
                APSaveManager.OnNewGame();

                // 1. Removed 14 lost-and-found card IDs pass through on Map 2955; Item_601 resolves on SID 0 and SID 9
                int[] passthroughCardIds = { 595, 598, 564, 584, 581, 593, 586, 578, 596, 575, 611, 594, 592, 597 };
                foreach (int cardId in passthroughCardIds)
                {
                    if (APLocationMapper.TryGetLocationIdForPickup(2955, 9, cardId, null, out long unexpectedId))
                        throw new Exception($"Expected Map 2955 card {cardId} to pass through to vanilla, but mapped to {unexpectedId}.");
                }

                long expected601Id = APLocationMapper.BaseLocationId + 1402955009L;
                if (!APLocationMapper.TryGetLocationIdForPickup(2955, 0, 601, null, out long locSid0) || locSid0 != expected601Id)
                    throw new Exception($"Expected Map 2955 SID 0 Item_601 -> {expected601Id}, got {locSid0}.");
                if (!APLocationMapper.TryGetLocationIdForPickup(2955, 9, 601, null, out long locSid9) || locSid9 != expected601Id)
                    throw new Exception($"Expected Map 2955 SID 9 Item_601 -> {expected601Id}, got {locSid9}.");

                // 2. ApplyFatChocoboBonusCards guards: sideQuestEnabled=false, alreadyGranted=true, VAR_GenUInt8_132 != 40
                byte[] g = new byte[192];
                g[115] = 0x01; // unrelated existing bit to ensure preservation
                g[132] = 40;
                if (APChocoboManager.ApplyFatChocoboBonusCards(g, false, false))
                    throw new Exception("ApplyFatChocoboBonusCards must return false when chocobo_side_quest is disabled.");
                if (APChocoboManager.ApplyFatChocoboBonusCards(g, true, true))
                    throw new Exception("ApplyFatChocoboBonusCards must return false when alreadyGranted is true.");

                foreach (byte nonCompletedState in new byte[] { 0, 8, 32 })
                {
                    g[132] = nonCompletedState;
                    if (APChocoboManager.ApplyFatChocoboBonusCards(g, true, false))
                        throw new Exception($"ApplyFatChocoboBonusCards must return false when gEventGlobal[132] == {nonCompletedState}.");
                }
                if (g[115] != 0x01 || g[116] != 0 || g[117] != 0 || g[118] != 0 || g[119] != 0)
                    throw new Exception("Guarded ApplyFatChocoboBonusCards calls must not modify gEventGlobal[115..119].");

                // 3. Completed state (VAR_GenUInt8_132 == 40) sets all 14 bits while preserving existing bits
                g[132] = 40;
                if (!APChocoboManager.ApplyFatChocoboBonusCards(g, true, false))
                    throw new Exception("ApplyFatChocoboBonusCards must return true when completed and side quest enabled.");

                int actualChocographMask = g[115] | (g[116] << 8) | (g[117] << 16);
                int expectedChocographMask = APChocoboManager.AllFatChocoboChocographCardsMask | 0x01;
                if (actualChocographMask != expectedChocographMask)
                    throw new Exception($"Expected g[115..117] mask 0x{expectedChocographMask:X6}, got 0x{actualChocographMask:X6}.");

                int actualDeadPepperMask = g[118] | (g[119] << 8);
                if (actualDeadPepperMask != APChocoboManager.AllFatChocoboDeadPepperCardsMask)
                    throw new Exception($"Expected g[118..119] mask 0x{APChocoboManager.AllFatChocoboDeadPepperCardsMask:X4}, got 0x{actualDeadPepperMask:X4}.");

                // 4. APSaveManager persistence round-trip for FatChocoboBonusCardsGranted
                APChocoboManager.FatChocoboBonusCardsGranted = true;
                APSaveManager.OnSave(0, 7, false);

                APSaveManager.OnNewGame();
                if (APChocoboManager.FatChocoboBonusCardsGranted)
                    throw new Exception("OnNewGame must reset FatChocoboBonusCardsGranted to false.");

                APSaveManager.OnLoad(0, 7, false);
                if (!APChocoboManager.FatChocoboBonusCardsGranted)
                    throw new Exception("OnLoad of saved slot must restore FatChocoboBonusCardsGranted=true.");

                APSaveManager.OnLoad(1, 7, false);
                if (APChocoboManager.FatChocoboBonusCardsGranted)
                    throw new Exception("OnLoad of unassociated slot must reset FatChocoboBonusCardsGranted to false.");
            }
            finally
            {
                APChocoboManager.Reset();
                APSaveManager.OnNewGame();
                APSaveManager.CustomSaveDirectory = prevSaveDir;
                try { Directory.Delete(tempSaveDir, true); } catch { }
            }
        }

        [TestCase(11, "[TEST 87] Hot & Cold delivery safety gate & deferred Chocobo color write guards (BUG-068)")]
        public static void Test87_HotColdDeliverySafetyAndDeferredChocoboColor()
        {
            foreach (int sanctuaryMap in new[] { 2950, 2951, 2952 })
            {
                if (!APChocoboManager.IsHotColdMinigameActive(sanctuaryMap, 2))
                    throw new Exception($"Expected IsHotColdMinigameActive({sanctuaryMap}, 2) == true.");
                if (APReceiver.IsFieldContextSafeForDelivery(sanctuaryMap, 2))
                    throw new Exception($"Expected IsFieldContextSafeForDelivery({sanctuaryMap}, 2) == false during active Hot & Cold.");

                foreach (int nonMinigameEntrance in new[] { 0, 3, 10000 })
                {
                    if (APChocoboManager.IsHotColdMinigameActive(sanctuaryMap, nonMinigameEntrance))
                        throw new Exception($"Expected IsHotColdMinigameActive({sanctuaryMap}, {nonMinigameEntrance}) == false.");
                    if (!APReceiver.IsFieldContextSafeForDelivery(sanctuaryMap, nonMinigameEntrance))
                        throw new Exception($"Expected IsFieldContextSafeForDelivery({sanctuaryMap}, {nonMinigameEntrance}) == true outside Hot & Cold.");
                }
            }

            foreach (int nonSanctuaryMap in new[] { 1850, 2953, 2954, 100 })
            {
                if (APChocoboManager.IsHotColdMinigameActive(nonSanctuaryMap, 2))
                    throw new Exception($"Expected IsHotColdMinigameActive({nonSanctuaryMap}, 2) == false.");
                if (!APReceiver.IsFieldContextSafeForDelivery(nonSanctuaryMap, 2))
                    throw new Exception($"Expected IsFieldContextSafeForDelivery({nonSanctuaryMap}, 2) == true on non-sanctuary map.");
            }

            foreach (int colorMap in new[] { 2950, 2951, 2952, 2953 })
            {
                if (!APChocoboManager.IsChocoboColorSensitiveMap(colorMap))
                    throw new Exception($"Expected IsChocoboColorSensitiveMap({colorMap}) == true.");
                if (!APChocoboManager.ShouldDeferChocoboColorWrite(1, colorMap))
                    throw new Exception($"Expected ShouldDeferChocoboColorWrite(mode=1, {colorMap}) == true.");
                if (APChocoboManager.ShouldDeferChocoboColorWrite(3, colorMap))
                    throw new Exception($"Expected ShouldDeferChocoboColorWrite(mode=3, {colorMap}) == false on World Map.");
            }

            foreach (int normalMap in new[] { 2954, 2955, 100, 0 })
            {
                if (APChocoboManager.IsChocoboColorSensitiveMap(normalMap))
                    throw new Exception($"Expected IsChocoboColorSensitiveMap({normalMap}) == false.");
                if (APChocoboManager.ShouldDeferChocoboColorWrite(1, normalMap))
                    throw new Exception($"Expected ShouldDeferChocoboColorWrite(mode=1, {normalMap}) == false.");
            }
        }

    }
}
