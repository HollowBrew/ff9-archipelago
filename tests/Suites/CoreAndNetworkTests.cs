using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Memoria.Archipelago;
using Memoria.Data;

namespace Memoria.Archipelago.Tests.Suites
{
    [TestSuite(1, "Core & Network")]
    public static class CoreAndNetworkTests
    {
        // Test 1: APBootstrap Initialization & Config Creation
        [TestCase(1, "[TEST 1] APBootstrap initialization & config check")]
        public static void Test01_BootstrapInitializationAndConfig()
        {
            APBootstrap.Initialize();

            if (!File.Exists(APBootstrap.ConfigFilePath))
            {
                throw new Exception($"Expected config file at '{APBootstrap.ConfigFilePath}', but none was found.");
            }

            if (string.IsNullOrEmpty(APBootstrap.ServerHost) || APBootstrap.ServerPort <= 0)
            {
                throw new Exception("Config did not load expected default host/port values.");
            }

            // Stop the background bridge worker so a live local bridge on 127.0.0.1:28929 cannot inject items into offline tests
            APBridgeClient.Instance?.Stop();

        }

        // Test 2: APClientManager Initial State & Resiliency
        [TestCase(2, "[TEST 2] APClientManager initial state & null safety")]
        public static void Test02_ClientManagerInitialStateAndNullSafety()
        {
            var manager = APClientManager.Instance;
            if (manager == null)
                throw new Exception("APClientManager.Instance is null.");

            if (manager.IsConnected)
                throw new Exception("manager.IsConnected should be false initially.");

            string itemName = manager.GetItemName(999);
            if (itemName != "Item_999")
                throw new Exception($"Expected fallback 'Item_999', got '{itemName}'");

            string locName = manager.GetLocationName(12345);
            if (locName != "Location_12345")
                throw new Exception($"Expected fallback 'Location_12345', got '{locName}'");

        }

        // Test 3: APClientManager Connection Refusal / Network Resilience
        [TestCase(3, "[TEST 3] APClientManager connection refusal handling")]
        public static void Test03_ClientManagerConnectionRefusal()
        {
            bool failedEventFired = false;
            APClientManager.Instance.OnConnectionFailed += errors =>
            {
                failedEventFired = true;
            };

            var result = APClientManager.Instance.Connect("127.0.0.1", 59998, "TestPlayer");

            if (result.Successful)
            {
                throw new Exception("Expected connection failure to closed port 59998, but Connect reported success.");
            }

            if (!failedEventFired)
            {
                throw new Exception("OnConnectionFailed event was not raised.");
            }

        }

        // Test 42: ClientVersion sync, APBridgeClient JSON escaping, and APCecilPatcher safety
        [TestCase(4, "[TEST 42] ClientVersion, APBridgeClient JSON payloads & APCecilPatcher")]
        public static void Test42_ClientVersionBridgeJsonAndPatcherSafety()
        {

            string versionFile = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "VERSION"));
            Version expectedVersion = File.Exists(versionFile)
                ? new Version(File.ReadAllText(versionFile).Trim())
                : new Version(0, 7, 0);
            if (APClientManager.ClientVersion != expectedVersion)
                throw new Exception($"Expected ClientVersion {expectedVersion}, got {APClientManager.ClientVersion}");

            string locPayload = APBridgeClient.FormatLocationChecksPayload(new long[] { 19000001L, 19000002L });
            var locObj = Newtonsoft.Json.Linq.JObject.Parse(locPayload);
            if ((string)locObj["cmd"] != "LocationChecks" || ((Newtonsoft.Json.Linq.JArray)locObj["locations"]).Count != 2)
                throw new Exception($"Unexpected LocationChecks JSON: {locPayload}");

            string dlPayload = APBridgeClient.FormatDeathLinkPayload("Zidane", "Fell in \"Iifa Tree\"\nline2");
            var dlObj = Newtonsoft.Json.Linq.JObject.Parse(dlPayload);
            if ((string)dlObj["cmd"] != "DeathLink" || (string)dlObj["cause"] != "Fell in \"Iifa Tree\"\nline2")
                throw new Exception($"Unexpected DeathLink JSON: {dlPayload}");
            if (dlObj["time"] == null || (double)dlObj["time"] <= 1700000000.0)
                throw new Exception($"Expected valid Unix epoch 'time' in DeathLink JSON: {dlPayload}");

            string remoteDisplay = APClientManager.ResolveScoutedItemName("Morph Ball", "MorphBall", 190001, false);
            if (remoteDisplay != "Morph Ball")
                throw new Exception($"Expected remote DisplayName 'Morph Ball', got '{remoteDisplay}'");

            string remoteFallback = APClientManager.ResolveScoutedItemName(null, null, 190001, false);
            if (remoteFallback != "Item 190001")
                throw new Exception($"Expected remote fallback 'Item 190001' without local DataPackage lookup, got '{remoteFallback}'");

            int[] delays = new[]
            {
                APClientManager.ComputeReconnectDelayMs(0),
                APClientManager.ComputeReconnectDelayMs(1),
                APClientManager.ComputeReconnectDelayMs(2),
                APClientManager.ComputeReconnectDelayMs(3),
                APClientManager.ComputeReconnectDelayMs(4),
                APClientManager.ComputeReconnectDelayMs(8),
            };
            int[] expectedDelays = new[] { 3000, 6000, 12000, 24000, 30000, 30000 };
            for (int i = 0; i < delays.Length; i++)
            {
                if (delays[i] != expectedDelays[i])
                    throw new Exception($"Expected reconnect delay {expectedDelays[i]}ms at attempt {i}, got {delays[i]}ms");
            }

            using (var emptyAsm = Mono.Cecil.AssemblyDefinition.CreateAssembly(
                new Mono.Cecil.AssemblyNameDefinition("MockGame", new Version(1, 0, 0, 0)),
                "MockGame",
                Mono.Cecil.ModuleKind.Dll))
            {
                var apRef = new Mono.Cecil.AssemblyNameReference("Memoria.Archipelago", new Version(0, 6, 0, 0));
                bool changed = APCecilPatcher.ApplyAllPatches(emptyAsm, apRef);
                if (changed)
                    throw new Exception("APCecilPatcher.ApplyAllPatches should return false on empty assembly.");
            }

        }

        // Test 46: MapUpdate bridge payload, active map resolution, and SendCurrentMap deduplication/reset
        [TestCase(5, "[TEST 46] MapUpdate payload, ResolveActiveMapId & SendCurrentMap deduplication")]
        public static void Test46_MapUpdatePayloadAndSendCurrentMapDedup()
        {

            string mapPayload = APBridgeClient.FormatMapUpdatePayload(9008);
            var mapObj = Newtonsoft.Json.Linq.JObject.Parse(mapPayload);
            if ((string)mapObj["cmd"] != "MapUpdate" || (int)mapObj["map_id"] != 9008)
                throw new Exception($"Unexpected MapUpdate JSON: {mapPayload}");

            if (APBootstrap.ResolveActiveMapId(1, 357, 9003) != 357)
                throw new Exception("ResolveActiveMapId failed for field mode 1.");
            if (APBootstrap.ResolveActiveMapId(3, 357, 9008) != 9008)
                throw new Exception("ResolveActiveMapId failed for world mode 3.");
            if (APBootstrap.ResolveActiveMapId(2, 357, 9008) != 0)
                throw new Exception("ResolveActiveMapId should return 0 outside field/world mode.");

            APBridgeClient.Instance.Stop();
            APClientManager.Instance.Disconnect();
            APClientManager.Instance.SendCurrentMap(357);
            if (APClientManager.Instance.LastSentMapId != -1)
                throw new Exception("SendCurrentMap must not cache mapId while disconnected.");

            var sentMaps = new System.Collections.Generic.List<int>();
            var prevHandler = APClientManager.TestMapUpdateHandler;
            try
            {
                APClientManager.TestMapUpdateHandler = id => sentMaps.Add(id);

                APClientManager.Instance.SendCurrentMap(0);
                APClientManager.Instance.SendCurrentMap(-5);
                if (sentMaps.Count != 0 || APClientManager.Instance.LastSentMapId != -1)
                    throw new Exception("Non-positive map IDs must be ignored.");

                APClientManager.Instance.SendCurrentMap(357);
                APClientManager.Instance.SendCurrentMap(357); // deduplicated
                APClientManager.Instance.SendCurrentMap(9008);
                if (sentMaps.Count != 2 || sentMaps[0] != 357 || sentMaps[1] != 9008)
                    throw new Exception($"Unexpected sent map sequence: [{string.Join(", ", sentMaps)}]");

                // Reconnect via bridge resets _lastSentMapId so same mapId is sent again
                APClientManager.Instance.NotifyBridgeConnected(1, 0, "Zidane", new System.Collections.Generic.Dictionary<string, object>());
                if (APClientManager.Instance.LastSentMapId != -1)
                    throw new Exception("NotifyBridgeConnected did not reset LastSentMapId.");

                APClientManager.Instance.SendCurrentMap(9008);
                if (sentMaps.Count != 3 || sentMaps[2] != 9008)
                    throw new Exception("Map ID should re-send after NotifyBridgeConnected.");

                // Disconnect resets _lastSentMapId even when _session is null
                APClientManager.Instance.Disconnect();
                if (APClientManager.Instance.LastSentMapId != -1)
                    throw new Exception("Disconnect did not reset LastSentMapId.");

                APClientManager.Instance.SendCurrentMap(9008);
                if (sentMaps.Count != 4 || sentMaps[3] != 9008)
                    throw new Exception("Map ID should re-send after Disconnect.");
            }
            finally
            {
                APClientManager.TestMapUpdateHandler = prevHandler;
                APClientManager.Instance.Disconnect();
            }

        }

    }
}
