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

        // Test 19: Awaken Chocobo Option & Memory Flag State
        [TestCase(4, "[TEST 19] Awaken Chocobo option & memory flag state")]
        public static void Test19_AwakenChocoboOptionAndFlags()
        {

            // 1. Default when disconnected is pre-awakened (True)
            if (!APChocoboManager.IsPreAwakened)
                throw new Exception("Expected IsPreAwakened to default to true when disconnected.");

            // 2. Safe execution of AwakenChoco without throwing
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

            // Default StartingLevel = 5 and clamping 1..99
            if (APSpawnManager.StartingLevel != 5)
                throw new Exception($"Expected default StartingLevel 5, got {APSpawnManager.StartingLevel}");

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

            APSpawnManager.StartingLevel = 5;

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

    }
}
