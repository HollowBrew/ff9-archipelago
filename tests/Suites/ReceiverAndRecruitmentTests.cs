using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Memoria.Archipelago;
using Memoria.Data;

namespace Memoria.Archipelago.Tests.Suites
{
    [TestSuite(3, "Receiver & Recruitment")]
    public static class ReceiverAndRecruitmentTests
    {
        // Test 6: APReceiver Queue FIFO & Capacity Handling
        [TestCase(1, "[TEST 6] APReceiver queue FIFO order & capacity")]
        public static void Test06_ReceiverQueueFifoAndCapacity()
        {
            var receiver = APReceiver.Instance;

            // Enqueue 3 test items
            receiver.EnqueueManual(190001, 236, "Potion", "Player2", 1);
            receiver.EnqueueManual(190002, 237, "Hi-Potion", "Player2", 1);
            receiver.EnqueueManual(190003, 239, "Elixir", "Player3", 1);

            if (receiver.QueueCount < 3)
            {
                throw new Exception($"Expected at least 3 queued items, got {receiver.QueueCount}");
            }

            // Verify item mapping helper
            int mappedId = APReceiver.MapAPItemIdToGameId(190240); // Phoenix Down
            if (mappedId != 240)
            {
                throw new Exception($"MapAPItemIdToGameId(190240) returned {mappedId}, expected 240.");
            }

        }

        // Test 7: APReceiver Safe State Validation & In-Memory Delivery
        [TestCase(2, "[TEST 7] APReceiver safe delivery & history tracking")]
        public static void Test07_ReceiverSafeDeliveryAndHistory()
        {
            var receiver = APReceiver.Instance;

            // Clear previous queue items and history for clean test
            while (receiver.QueueCount > 0)
            {
                receiver.Update();
            }
            receiver.ClearHistory();

            QueuedItem deliveredItem = null;
            receiver.OnItemDelivered += item =>
            {
                deliveredItem = item;
            };

            receiver.EnqueueManual(190015, 2, "Mage Masher", "Server", 1);

            // In offline harness without full Unity scene, IsSafeToDeliver evaluates to true
            receiver.Update();

            if (receiver.DeliveredCount != 1)
            {
                throw new Exception($"DeliveredCount expected 1, got {receiver.DeliveredCount}");
            }

            if (deliveredItem == null || deliveredItem.ItemName != "Mage Masher")
            {
                throw new Exception($"Delivered item mismatch: {deliveredItem}");
            }

        }

        // Test 8: End-to-End Loop Simulation
        [TestCase(3, "[TEST 8] End-to-End simulation (Check -> Send -> Recv -> Safe Add)")]
        public static void Test08_EndToEndSimulation()
        {
            APLocationInterceptor.ResetHistory();
            var receiver = APReceiver.Instance;

            bool loopCompleted = false;
            APLocationInterceptor.OnLocationChecked += (locId, locName) =>
            {
                // Mock remote multiworld server responding by giving item back
                receiver.EnqueueManual(190028, 28, "Excalibur", "RemotePlayer", 1);
            };

            receiver.OnItemDelivered += item =>
            {
                if (item.ItemName == "Excalibur")
                {
                    loopCompleted = true;
                }
            };

            // Simulate picking up chest item 240 in Prima Vista (Map 57)
            APLocationInterceptor.HandleFieldItemIntercept(240, 1, 57);
            receiver.Update();

            if (!loopCompleted)
            {
                throw new Exception("End-to-end multiworld loop simulation did not complete.");
            }

        }

        // Test 15: Character Identification & Mapping
        [TestCase(4, "[TEST 15] Character recruitment identification & mapping")]
        public static void Test15_CharacterRecruitmentIdentification()
        {
            
            // Test ID mapping (191000 range)
            CharacterId charId;
            string displayName;
            if (!APReceiver.TryGetCharacterUnlock(191001, "Unlock Vivi", out charId, out displayName) || charId != Memoria.Data.CharacterId.Vivi)
                throw new Exception($"Expected Vivi from ID 191001, got {charId}");
            if (!APReceiver.TryGetCharacterUnlock(191002, "Unlock Garnet", out charId, out displayName) || charId != Memoria.Data.CharacterId.Garnet)
                throw new Exception($"Expected Garnet from ID 191002, got {charId}");
            if (!APReceiver.TryGetCharacterUnlock(191004, "Unlock Freya", out charId, out displayName) || charId != Memoria.Data.CharacterId.Freya)
                throw new Exception($"Expected Freya from ID 191004, got {charId}");
            if (!APReceiver.TryGetCharacterUnlock(191011, "Unlock Beatrix", out charId, out displayName) || charId != Memoria.Data.CharacterId.Beatrix)
                throw new Exception($"Expected Beatrix from ID 191011, got {charId}");

            // Test Name-based fallback mapping
            if (!APReceiver.TryGetCharacterUnlock(999999, "Recruit Steiner", out charId, out displayName) || charId != Memoria.Data.CharacterId.Steiner)
                throw new Exception($"Expected Steiner from name 'Recruit Steiner', got {charId}");
            if (!APReceiver.TryGetCharacterUnlock(999999, "Unlock Dagger", out charId, out displayName) || charId != Memoria.Data.CharacterId.Garnet)
                throw new Exception($"Expected Garnet from name 'Unlock Dagger', got {charId}");
            if (!APReceiver.TryGetCharacterUnlock(999999, "Quina Party Join", out charId, out displayName) || charId != Memoria.Data.CharacterId.Quina)
                throw new Exception($"Expected Quina from name, got {charId}");

            // Negative tests: verify regular items/weapons with overlapping names are NOT treated as characters
            if (APReceiver.TryGetCharacterUnlock(190001, "Dagger", out charId, out displayName))
                throw new Exception("Dagger weapon was erroneously identified as character unlock.");
            if (APReceiver.TryGetCharacterUnlock(190003, "Mythril Dagger", out charId, out displayName))
                throw new Exception("Mythril Dagger was erroneously identified as character unlock.");
            if (APReceiver.TryGetCharacterUnlock(190228, "Garnet", out charId, out displayName))
                throw new Exception("Garnet gemstone was erroneously identified as character unlock.");
            if (APReceiver.TryGetCharacterUnlock(190260, "Gizamaluke Bell", out charId, out displayName))
                throw new Exception("Non-character item was erroneously identified as character unlock.");

        }

        // Test 16: Character Roster Tracking & Delivery Dispatch
        [TestCase(5, "[TEST 16] Character recruitment roster tracking & delivery")]
        public static void Test16_CharacterRecruitmentRosterAndDelivery()
        {
            var receiver = APReceiver.Instance;
            receiver.ResetRecruitment();

            if (!receiver.IsCharacterRecruited(Memoria.Data.CharacterId.Zidane))
                throw new Exception("Starter Zidane should be recruited by default.");
            if (receiver.IsCharacterRecruited(Memoria.Data.CharacterId.Vivi))
                throw new Exception("Vivi should not be recruited initially.");

            // Enqueue character recruitment item
            receiver.EnqueueManual(191001, 1001, "Unlock Vivi", "Server");
            receiver.Update();

            if (!receiver.IsCharacterRecruited(Memoria.Data.CharacterId.Vivi))
                throw new Exception("Vivi was not marked as recruited after delivery.");
            if (receiver.IsCharacterRecruited(Memoria.Data.CharacterId.Freya))
                throw new Exception("Freya should still not be recruited.");

            // Enqueue Freya
            receiver.EnqueueManual(191004, 1004, "Unlock Freya", "Server");
            receiver.Update();

            if (!receiver.IsCharacterRecruited(Memoria.Data.CharacterId.Freya))
                throw new Exception("Freya was not marked as recruited after delivery.");

            var roster = receiver.GetRecruitedCharacters();
            if (!roster.Contains(Memoria.Data.CharacterId.Zidane) ||
                !roster.Contains(Memoria.Data.CharacterId.Vivi) ||
                !roster.Contains(Memoria.Data.CharacterId.Freya))
            {
                throw new Exception($"Roster missing expected members. Count: {roster.Count}");
            }

        }

        // Test 61: APReceiver Gil Pack Parsing, Clamping, and Delivery
        [TestCase(6, "[TEST 61] APReceiver Gil pack delivery & 9,999,999 cap")]
        public static void Test61_ReceiverGilPackDeliveryAndCap()
        {

            if (!APReceiver.TryGetGilGrant(192001, 2001, "500 Gil", out uint g500) || g500 != 500u)
                throw new Exception($"Expected 500u for 192001, got {g500}.");
            if (!APReceiver.TryGetGilGrant(192002, 2002, "1,000 Gil", out uint g1000) || g1000 != 1000u)
                throw new Exception($"Expected 1000u for 192002, got {g1000}.");
            if (!APReceiver.TryGetGilGrant(192003, 2003, "2,500 Gil", out uint g2500) || g2500 != 2500u)
                throw new Exception($"Expected 2500u for 192003, got {g2500}.");
            if (!APReceiver.TryGetGilGrant(192004, 2004, "5,000 Gil", out uint g5000) || g5000 != 5000u)
                throw new Exception($"Expected 5000u for 192004, got {g5000}.");
            if (!APReceiver.TryGetGilGrant(0, 0, "12,345 Gil", out uint gName) || gName != 12345u)
                throw new Exception($"Expected name fallback 12345u, got {gName}.");
            if (APReceiver.TryGetGilGrant(190015, 15, "Ultima Weapon", out _)
                || APReceiver.TryGetGilGrant(190236, 236, "Potion", out _))
                throw new Exception("Non-Gil items must not match TryGetGilGrant.");

            if (APReceiver.AddGilClamped(1500u, 2500u) != 4000u)
                throw new Exception("AddGilClamped failed normal addition.");
            if (APReceiver.AddGilClamped(9999000u, 5000u) != APReceiver.MaxPartyGil)
                throw new Exception("AddGilClamped failed 9,999,999 Gil cap.");
            if (APReceiver.AddGilClamped(uint.MaxValue - 10u, 5000u) != APReceiver.MaxPartyGil)
                throw new Exception("AddGilClamped failed uint overflow safety.");

            APReceiver.Instance.ClearQueue();
            APReceiver.Instance.ClearHistory();
            int beforeHistory = APReceiver.Instance.DeliveredCount;
            APReceiver.Instance.EnqueueManual(192003, 2003, "2,500 Gil", "Ally", 1);
            APReceiver.Instance.Update();
            if (APReceiver.Instance.DeliveredCount != beforeHistory + 1
                || !APReceiver.Instance.HasReceivedItem(192003))
                throw new Exception("Expected Gil pack delivery (192003) to record in APReceiver history.");

            // Bridge sender fallback & item notification formatting
            if (APBridgeClient.ResolveBridgeSenderName(2, "Camp4r") != "Camp4r"
                || APBridgeClient.ResolveBridgeSenderName(2, null) != "Player 2"
                || APBridgeClient.ResolveBridgeSenderName(0, "") != "Server")
            {
                throw new Exception("ResolveBridgeSenderName returned unexpected sender name.");
            }

            APReceiver.FormatItemReceivedNotification(
                "Received ",
                "Progressive Chocobo: Ocean",
                "Camp4r",
                "!",
                1,
                out string plainNotif,
                out string nativeNotif,
                out UnityEngine.Color fallbackColor);
            if (plainNotif != "Received Progressive Chocobo: Ocean from Camp4r!"
                || nativeNotif != "[CENT][C8C8C8]Received [C8B040]Progressive Chocobo: Ocean[C8C8C8] from Camp4r!"
                || fallbackColor.r < 0.9f || fallbackColor.g < 0.8f || fallbackColor.b > 0.5f)
            {
                throw new Exception($"FormatItemReceivedNotification mismatch: plain='{plainNotif}', native='{nativeNotif}'");
            }

            if (APReceiver.ResolveEffectiveItemFlags(190264, "Fire Mirror", 0) != 1
                || APReceiver.ResolveEffectiveItemFlags(190256, "Progressive Airship", 0) != 1
                || APReceiver.ResolveEffectiveItemFlags(190271, "Progressive Lindblum Pass", 0) != 1
                || APReceiver.ResolveEffectiveItemFlags(191001, "Unlock Vivi", 0) != 1
                || APReceiver.ResolveEffectiveItemFlags(191008, "Unlock Cinna", 0) != 2
                || APReceiver.ResolveEffectiveItemFlags(190236, "Potion", 0) != 0)
            {
                throw new Exception("ResolveEffectiveItemFlags failed Server-item classification fallback.");
            }

            APReceiver.Instance.ClearQueue();
            QueuedItem flaggedItem = null;
            Action<QueuedItem> flagCapture = q => flaggedItem = q;
            APReceiver.Instance.OnItemDelivered += flagCapture;
            try
            {
                APReceiver.Instance.EnqueueManual(190265, 265, "Water Mirror", "Camp4r", 1, -1, 1);
                APReceiver.Instance.Update();
                if (flaggedItem == null || !flaggedItem.IsProgression || flaggedItem.PlayerName != "Camp4r")
                    throw new Exception($"Expected delivered QueuedItem to retain Progression flag and sender name, got: {flaggedItem}");
            }
            finally
            {
                APReceiver.Instance.OnItemDelivered -= flagCapture;
            }

        }

    }
}
