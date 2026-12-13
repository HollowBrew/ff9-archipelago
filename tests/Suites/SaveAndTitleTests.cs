using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Memoria.Archipelago;
using Memoria.Data;

namespace Memoria.Archipelago.Tests.Suites
{
    [TestSuite(7, "Save & Title Screen")]
    public static class SaveAndTitleTests
    {
        // Test 26: APSaveManager Persistence & LastReceivedIndex Duplicate Item Prevention
        [TestCase(1, "[TEST 26] APSaveManager LastReceivedIndex persistence & item dedup")]
        public static void Test26_SaveManagerLastReceivedIndexAndDedup()
        {
            string tempSaveDir = Path.Combine(Path.GetTempPath(), "ap_save_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempSaveDir);
            string prevCustomDir = APSaveManager.CustomSaveDirectory;
            APSaveManager.CustomSaveDirectory = tempSaveDir;

            try
            {
                var receiver = APReceiver.Instance;
                APSaveManager.OnNewGame();

                if (APSaveManager.CurrentState.LastReceivedIndex != 0)
                    throw new Exception($"Expected LastReceivedIndex=0 after OnNewGame, got {APSaveManager.CurrentState.LastReceivedIndex}");

                // Enqueue & deliver indices 0, 1, 2
                receiver.EnqueueManual(190001, 236, "Potion", "Player2", 1, 0);
                receiver.EnqueueManual(190002, 237, "Hi-Potion", "Player2", 1, 1);
                receiver.EnqueueManual(191008, 1008, "Unlock Cinna", "Player2", 1, 2);

                if (receiver.QueueCount != 3)
                    throw new Exception($"Expected 3 queued items, got {receiver.QueueCount}");

                receiver.Update();
                receiver.Update();
                receiver.Update();

                if (APSaveManager.CurrentState.LastReceivedIndex != 3)
                    throw new Exception($"Expected LastReceivedIndex=3 after delivering indices 0..2, got {APSaveManager.CurrentState.LastReceivedIndex}");

                // Re-enqueuing items with index < LastReceivedIndex (0, 1, 2) must be ignored
                int deliveredBefore = receiver.DeliveredCount;
                receiver.EnqueueManual(190001, 236, "Potion", "Player2", 1, 0);
                receiver.EnqueueManual(190002, 237, "Hi-Potion", "Player2", 1, 1);
                receiver.EnqueueManual(191008, 1008, "Unlock Cinna", "Player2", 1, 2);
                if (receiver.QueueCount != 0)
                    throw new Exception($"Expected items with index < LastReceivedIndex (3) to be ignored, but QueueCount={receiver.QueueCount}");

                // Also test EnqueueAPItem with ItemInfo directly
                var netItemDup = new global::Archipelago.MultiClient.Net.Models.NetworkItem { Item = 190001, Location = 1, Player = 1 };
                var itemInfoDup = new global::Archipelago.MultiClient.Net.Models.ItemInfo(netItemDup, "Final Fantasy IX", "Final Fantasy IX", null, null);
                receiver.EnqueueAPItem(2, itemInfoDup);
                if (receiver.QueueCount != 0)
                    throw new Exception("EnqueueAPItem with index 2 (< 3) should have been ignored.");

                // Record a checked location and save to Slot 0 Save 0
                APLocationInterceptor.HandleFieldItemIntercept(236, 1, 203);
                receiver.ClearQueue(); // Clear any item queued by earlier tests' OnLocationChecked handlers
                APSaveManager.OnSave(0, 0, false);

                string sidecarPath = APSaveManager.GetSaveFilePath(0, 0, false);
                if (!File.Exists(sidecarPath))
                    throw new Exception($"Expected save sidecar at '{sidecarPath}', but file does not exist.");

                // Simulate receiving a new item (index 3) AFTER saving, then reloading Slot 0 Save 0
                receiver.EnqueueManual(190003, 239, "Elixir", "Player3", 1, 3);
                receiver.Update();
                if (APSaveManager.CurrentState.LastReceivedIndex != 4)
                    throw new Exception($"Expected LastReceivedIndex=4 after delivering index 3, got {APSaveManager.CurrentState.LastReceivedIndex}");

                // Simulate New Game clearing state, then loading Slot 0 Save 0
                APSaveManager.OnNewGame();
                if (APSaveManager.CurrentState.LastReceivedIndex != 0 || receiver.IsCharacterRecruited(CharacterId.Cinna))
                    throw new Exception("OnNewGame should reset LastReceivedIndex=0 and clear recruited Cinna.");

                // Also queue stale item index 1 before load (simulates Title Screen AutoConnect before loading save)
                receiver.EnqueueManual(190002, 237, "Hi-Potion", "Player2", 1, 1);
                APSaveManager.OnLoad(0, 0, false);

                if (APSaveManager.CurrentState.LastReceivedIndex != 3)
                    throw new Exception($"Expected LastReceivedIndex=3 after loading Slot 0 Save 0, got {APSaveManager.CurrentState.LastReceivedIndex}");
                if (!receiver.IsCharacterRecruited(CharacterId.Cinna))
                    throw new Exception("Expected Cinna recruitment to be restored from sidecar on load.");
                if (receiver.QueueCount != 0)
                    throw new Exception("Stale pre-load queued items should be cleared on load.");

                // Replaying index 0..2 must be ignored, while index 3 (>= 3) must be accepted and delivered
                receiver.EnqueueAPItem(1, itemInfoDup);
                var netItemNew = new global::Archipelago.MultiClient.Net.Models.NetworkItem { Item = 190003, Location = 2, Player = 1 };
                var itemInfoNew = new global::Archipelago.MultiClient.Net.Models.ItemInfo(netItemNew, "Final Fantasy IX", "Final Fantasy IX", null, null);
                receiver.EnqueueAPItem(3, itemInfoNew);

                if (receiver.QueueCount != 1)
                    throw new Exception($"Expected only index 3 to enqueue after load, got QueueCount={receiver.QueueCount}");
                receiver.Update();
                if (APSaveManager.CurrentState.LastReceivedIndex != 4)
                    throw new Exception($"Expected LastReceivedIndex=4 after delivering index 3, got {APSaveManager.CurrentState.LastReceivedIndex}");

                // Loading an unassociated save slot (Slot 1 Save 2) must reset LastReceivedIndex to 0
                APSaveManager.OnLoad(1, 2, false);
                if (APSaveManager.CurrentState.LastReceivedIndex != 0)
                    throw new Exception($"Expected LastReceivedIndex=0 when loading unassociated save, got {APSaveManager.CurrentState.LastReceivedIndex}");

                APSaveManager.OnNewGame();
            }
            finally
            {
                APSaveManager.CustomSaveDirectory = prevCustomDir;
                try { Directory.Delete(tempSaveDir, true); } catch { }
            }

        }

        // Test 45: Title screen Continue/Load blocking before AP sync & Cecil TitleUI load-guard patching
        [TestCase(2, "[TEST 45] Title Screen load lock until AP sync & TitleUI Cecil patch")]
        public static void Test45_TitleScreenLoadLockAndTitleUIPatch()
        {

            var prevSyncOverride = APClientManager.TestInitialSyncOverride;
            try
            {
                APClientManager.TestInitialSyncOverride = false;
                if (APSaveManager.IsTitleLoadAllowed()
                    || APSaveManager.CheckTitleLoadAllowed(false)
                    || APSaveManager.CheckTitleNewGameAllowed(false))
                    throw new Exception("Title New Game/Continue/Load must be blocked before AP sync completes.");

                APClientManager.TestInitialSyncOverride = true;
                if (!APSaveManager.IsTitleLoadAllowed()
                    || !APSaveManager.CheckTitleLoadAllowed(false)
                    || !APSaveManager.CheckTitleNewGameAllowed(false))
                    throw new Exception("Title New Game/Continue/Load must be allowed once AP sync completes.");
            }
            finally
            {
                APClientManager.TestInitialSyncOverride = prevSyncOverride;
            }

            string gameAsmPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assembly-CSharp.dll");
            if (!System.IO.File.Exists(gameAsmPath))
                throw new Exception($"Expected test reference Assembly-CSharp.dll at {gameAsmPath}");

            var resolver = new Mono.Cecil.DefaultAssemblyResolver();
            resolver.AddSearchDirectory(AppDomain.CurrentDomain.BaseDirectory);
            var readerParams = new Mono.Cecil.ReaderParameters { ReadWrite = false, InMemory = true, AssemblyResolver = resolver };
            using (var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(gameAsmPath, readerParams))
            {
                var apRef = new Mono.Cecil.AssemblyNameReference("Memoria.Archipelago", new Version(0, 6, 0, 0));
                APCecilPatcher.ApplyAllPatches(asm, apRef);

                var titleType = asm.MainModule.GetType("TitleUI");
                if (titleType == null)
                    throw new Exception("TitleUI type missing from Assembly-CSharp.dll.");

                var titleChecks = new[]
                {
                    ("OnNewGameButtonClick", "CheckTitleNewGameAllowed"),
                    ("OnContinueButtonClick", "CheckTitleLoadAllowed"),
                    ("OnLoadGameButtonClick", "CheckTitleLoadAllowed"),
                    ("LoadAutosave", "CheckTitleLoadAllowed")
                };
                foreach (var entry in titleChecks)
                {
                    string guarded = entry.Item1;
                    string expectedGuard = entry.Item2;
                    Mono.Cecil.MethodDefinition method = null;
                    foreach (var candidate in titleType.Methods)
                    {
                        if (candidate.Name == guarded)
                        {
                            method = candidate;
                            break;
                        }
                    }
                    bool hasCheck = false;
                    if (method != null && method.HasBody)
                    {
                        foreach (var ins in method.Body.Instructions)
                        {
                            if (ins.OpCode == Mono.Cecil.Cil.OpCodes.Call
                                && ins.Operand is Mono.Cecil.MethodReference mr
                                && mr.Name == expectedGuard)
                            {
                                hasCheck = true;
                                break;
                            }
                        }
                    }
                    if (!hasCheck)
                        throw new Exception($"TitleUI.{guarded} was not patched with {expectedGuard}.");
                }

                Mono.Cecil.MethodDefinition updateMethod = null;
                foreach (var candidate in titleType.Methods)
                {
                    if (candidate.Name == "Update" && candidate.Parameters.Count == 0)
                    {
                        updateMethod = candidate;
                        break;
                    }
                }
                bool hasUpdateHook = false;
                if (updateMethod != null && updateMethod.HasBody)
                {
                    foreach (var ins in updateMethod.Body.Instructions)
                    {
                        if (ins.OpCode == Mono.Cecil.Cil.OpCodes.Call
                            && ins.Operand is Mono.Cecil.MethodReference mr
                            && mr.Name == "OnTitleUIUpdate")
                        {
                            hasUpdateHook = true;
                            break;
                        }
                    }
                }
                if (!hasUpdateHook)
                    throw new Exception("TitleUI.Update was not patched with OnTitleUIUpdate.");

                // Second pass must be idempotent
                if (APCecilPatcher.ApplyAllPatches(asm, apRef))
                    throw new Exception("APCecilPatcher.ApplyAllPatches must be idempotent on already-patched assembly.");
            }

            if (!APEntranceManager.IsEstoGazaOrGulugFieldMap(2300)
                || !APEntranceManager.IsEstoGazaOrGulugFieldMap(2357)
                || APEntranceManager.IsEstoGazaOrGulugFieldMap(2150)
                || !APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2357, 2150)
                || (APEntranceManager.DefaultEstoGazaWorldAbsPos - APEntranceManager.DefaultWorldReturnAbsPos).sqrMagnitude < 100f)
            {
                throw new Exception("Esto Gaza / Mount Gulug return position and Map 2357 post-Meltigemini warp interception check failed.");
            }

        }

        // Test 59: Progressive Pass Double-Count Regression (Title Screen delivery guard + Bridge New Game / Load reset)
        [TestCase(3, "[TEST 59] Progressive pass single-count on Bridge New Game / Load & Title delivery guard")]
        public static void Test54_ProgressivePassSingleCountOnBridgeLoad()
        {

            // 1. Title screen / non-gameplay scenes must block item delivery (FieldState.Init sets fldMapNo=100 on Title)
            if (APReceiver.IsSceneAndUIStateSafeForDelivery("Title", 20))
                throw new Exception("Title scene with UIState.Title must block item delivery.");
            if (APReceiver.IsSceneAndUIStateSafeForDelivery("Title", 12))
                throw new Exception("Title scene Load Game (Serialize) must block item delivery.");
            if (APReceiver.IsSceneAndUIStateSafeForDelivery("BattleMap", 3))
                throw new Exception("BattleMap scene must block item delivery.");
            if (APReceiver.IsSceneAndUIStateSafeForDelivery("FieldMap", 0))
                throw new Exception("FieldMap with UIState.Initial must block item delivery.");
            if (APReceiver.IsSceneAndUIStateSafeForDelivery("WorldMap", 19))
                throw new Exception("WorldMap with UIState.GameOver must block item delivery.");
            if (!APReceiver.IsSceneAndUIStateSafeForDelivery("WorldMap", 2))
                throw new Exception("WorldMap with UIState.WorldHUD should allow item delivery.");
            if (!APReceiver.IsSceneAndUIStateSafeForDelivery("FieldMap", 1))
                throw new Exception("FieldMap with UIState.FieldHUD should allow item delivery.");
            if (APReceiver.IsSceneAndUIStateSafeForDelivery("FieldMap", 5))
                throw new Exception("FieldMap with UIState.MainMenu must block item delivery.");
            if (APReceiver.IsSceneAndUIStateSafeForDelivery("FieldMap", 2))
                throw new Exception("FieldMap with UIState.WorldHUD must block item delivery.");
            if (APReceiver.IsSceneAndUIStateSafeForDelivery("WorldMap", 1))
                throw new Exception("WorldMap with UIState.FieldHUD must block item delivery.");
            if (APReceiver.IsSceneAndUIStateSafeForDelivery("WorldMap", 5))
                throw new Exception("WorldMap with UIState.MainMenu must block item delivery.");
            if (APReceiver.IsSceneAndUIStateSafeForDelivery("FieldMap", 12))
                throw new Exception("FieldMap with UIState.Serialize/Menu must block item delivery.");

            if (APReceiver.IsGameplayInteractionSafeForDelivery(true, false, false, true))
                throw new Exception("Era prompt open must block item delivery.");
            if (APReceiver.IsGameplayInteractionSafeForDelivery(false, true, false, true))
                throw new Exception("Native era dialog active must block item delivery.");
            if (APReceiver.IsGameplayInteractionSafeForDelivery(false, false, true, true))
                throw new Exception("Paused state must block item delivery.");
            if (APReceiver.IsGameplayInteractionSafeForDelivery(false, false, false, false))
                throw new Exception("Locked user control (!GetUserControl) must block item delivery.");
            if (!APReceiver.IsGameplayInteractionSafeForDelivery(false, false, false, true))
                throw new Exception("Active unpaused gameplay with user control should allow item delivery.");

            // 2. Simulate Camp4r scenario: Launcher Bridge receives 1x Progressive Lindblum Pass BEFORE clicking New Game,
            //    even if a prior unlock existed in memory, OnNewGame + ReplayMissingItems must yield count == 1 (Disc 1 only).
            APEntranceManager.Reset();
            APBridgeClient.Instance.ClearBridgeItemsForTest();
            APSaveManager.OnNewGame();

            // Populate bridge cache with 1x Progressive Lindblum Pass at index 3 (as sent by another player before New Game)
            APBridgeClient.Instance.InjectBridgeItemForTest(0, 190001, 236, "Hi-Potion", "Hollow");
            APBridgeClient.Instance.InjectBridgeItemForTest(1, 190011, 246, "Gysahl Greens", "Hollow");
            APBridgeClient.Instance.InjectBridgeItemForTest(2, 190004, 240, "Phoenix Down", "Hollow");
            APBridgeClient.Instance.InjectBridgeItemForTest(3, 190271, 271, "Progressive Lindblum Pass", "Hollow");

            // Simulate a stale prior unlock (e.g., from previous session or premature delivery)
            APEntranceManager.UnlockItem("Progressive Lindblum Pass");

            // Click New Game: OnNewGame() -> ReplayMissingItems()
            APSaveManager.OnNewGame();
            APSaveManager.ReplayMissingItems();

            for (int tick = 0; tick < 6; tick++)
                APReceiver.Instance.Update();

            if (!APEntranceManager.TryGetMultiEraTownConfig(550, out string lindTown, out var lindOpts, out _) ||
                lindTown != "Lindblum" || lindOpts == null || lindOpts.Length != 1 || lindOpts[0].EntryMapNo != 550)
            {
                int gotCount = lindOpts != null ? lindOpts.Length : -1;
                throw new Exception($"Expected exactly 1 Lindblum era option (Disc 1 only) after Bridge New Game replay with 1 pass, got {gotCount}.");
            }

            if (APEntranceManager.HasItem("Lindblum Disc 2"))
                throw new Exception("Lindblum Disc 2 must NOT be unlocked with only 1 Progressive Lindblum Pass.");

            // 3. Simulate loading an unassociated save (LastReceivedIndex=0) in Bridge mode while 1 pass is already unlocked:
            //    ReplayMissingItems() must still reset progressive counters before replaying from index 0!
            APSaveManager.CurrentState.LastReceivedIndex = 0;
            APReceiver.Instance.ClearQueue();
            APReceiver.Instance.ClearHistory();
            APSaveManager.ReplayMissingItems();

            for (int tick = 0; tick < 6; tick++)
                APReceiver.Instance.Update();

            if (!APEntranceManager.TryGetMultiEraTownConfig(550, out _, out var lindOptsAfterReload, out _) ||
                lindOptsAfterReload == null || lindOptsAfterReload.Length != 1)
            {
                int gotCount = lindOptsAfterReload != null ? lindOptsAfterReload.Length : -1;
                throw new Exception($"Expected exactly 1 Lindblum era option after Bridge startIndex=0 reload, got {gotCount}.");
            }

            // Cleanup
            APBridgeClient.Instance.ClearBridgeItemsForTest();
            APEntranceManager.Reset();
            APSaveManager.OnNewGame();

        }

        // Test 65: APSaveManager path log sanitization & SetSeedLogName append-or-create preservation
        [TestCase(4, "[TEST 65] APSaveManager log sanitization & SetSeedLogName append-or-create")]
        public static void Test65_SaveManagerLogSanitizationAndSeedLog()
        {

            if (APSaveManager.SanitizeSavePathForLog(@"C:\Users\SecretUser\AppData\LocalLow\SquareEnix\FINAL FANTASY IX\Steam\EncryptedSavedData\Autosave_ap.json") != "Autosave_ap.json")
                throw new Exception("SanitizeSavePathForLog failed on Windows path.");
            if (APSaveManager.SanitizeSavePathForLog("/home/secret/saves/Slot0_1_ap.json") != "Slot0_1_ap.json")
                throw new Exception("SanitizeSavePathForLog failed on Unix path.");
            if (APSaveManager.SanitizeSavePathForLog(null) != "<save>" || APSaveManager.SanitizeSavePathForLog(string.Empty) != "<save>")
                throw new Exception("SanitizeSavePathForLog failed on null/empty input.");

            string prevLogPath65 = APBootstrap.LogFilePath;
            string prevCustomSaveDir65 = APSaveManager.CustomSaveDirectory;
            string tempRoot65 = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ff9_ap_privlog_" + Guid.NewGuid().ToString("N"));
            string sentinelSaveDir = System.IO.Path.Combine(tempRoot65, "PrivateUserSentinelDir", "EncryptedSavedData");
            string seedLogDir = System.IO.Path.Combine(tempRoot65, "logs");
            System.IO.Directory.CreateDirectory(sentinelSaveDir);
            System.IO.Directory.CreateDirectory(seedLogDir);

            try
            {
                APSaveManager.CustomSaveDirectory = sentinelSaveDir;
                string sessionLog = System.IO.Path.Combine(seedLogDir, "Archipelago.log");
                APBootstrap.ConfigureLogFileForTest(sessionLog);

                APSaveManager.OnNewGame();
                APSaveManager.OnSave(0, 0, true);
                APSaveManager.OnLoad(0, 0, true);

                string saveLogText = System.IO.File.ReadAllText(sessionLog);
                if (!saveLogText.Contains("Autosave_ap.json"))
                    throw new Exception("Expected APSaveManager log to contain sanitized filename 'Autosave_ap.json'.");
                if (saveLogText.Contains("PrivateUserSentinelDir"))
                    throw new Exception("APSaveManager leaked personal directory path into log output.");

                string existingSeedLog = System.IO.Path.Combine(seedLogDir, "Archipelago_append_seed.log");
                System.IO.File.WriteAllText(existingSeedLog, "prior-session-entry" + Environment.NewLine);

                APBootstrap.ConfigureLogFileForTest(sessionLog);
                APBootstrap.Log("new-session-boot");
                APBootstrap.SetSeedLogName("append_seed", seedLogDir);
                APBootstrap.Log("new-session-live");

                string appendedText = System.IO.File.ReadAllText(existingSeedLog);
                if (!appendedText.Contains("prior-session-entry")
                    || !appendedText.Contains("new-session-boot")
                    || !appendedText.Contains("new-session-live"))
                {
                    throw new Exception($"SetSeedLogName overwrote or failed to append to existing seed log. Content={appendedText}");
                }

                APBootstrap.ConfigureLogFileForTest(sessionLog);
                APBootstrap.SetSeedLogName("fresh_missing_seed", seedLogDir);
                string createdSeedLog = System.IO.Path.Combine(seedLogDir, "Archipelago_fresh_missing_seed.log");
                if (!System.IO.File.Exists(createdSeedLog))
                    throw new Exception("SetSeedLogName did not create missing seed log file.");
            }
            finally
            {
                APSaveManager.OnNewGame();
                APSaveManager.CustomSaveDirectory = prevCustomSaveDir65;
                APBootstrap.ConfigureLogFileForTest(prevLogPath65);
                try { System.IO.Directory.Delete(tempRoot65, true); } catch { }
            }

        }

        // Test 72: APBootstrap.SetupPaths creates and targets ap_logs directory
        [TestCase(5, "[TEST 72] APBootstrap SetupPaths configures ap_logs directory")]
        public static void Test72_SetupPathsConfiguresApLogsDirectory()
        {
            string prevLogPath = APBootstrap.LogFilePath;
            string createdApLogsDir = null;
            bool existedBefore = false;

            try
            {
                string cwdCandidate = System.IO.Path.Combine(System.IO.Path.GetFullPath(System.IO.Directory.GetCurrentDirectory()), "ap_logs");
                existedBefore = System.IO.Directory.Exists(cwdCandidate);

                APBootstrap.SetupPaths();

                if (string.IsNullOrEmpty(APBootstrap.LogsDirectory))
                    throw new Exception("APBootstrap.LogsDirectory must not be null/empty after SetupPaths.");
                if (!string.Equals(System.IO.Path.GetFileName(APBootstrap.LogsDirectory), "ap_logs", StringComparison.OrdinalIgnoreCase))
                    throw new Exception($"Expected LogsDirectory to end with 'ap_logs', got '{APBootstrap.LogsDirectory}'.");
                if (!System.IO.Directory.Exists(APBootstrap.LogsDirectory))
                    throw new Exception($"Expected LogsDirectory '{APBootstrap.LogsDirectory}' to exist.");
                if (!string.Equals(APBootstrap.LogFilePath, System.IO.Path.Combine(APBootstrap.LogsDirectory, "Archipelago.log"), StringComparison.OrdinalIgnoreCase))
                    throw new Exception($"Expected default LogFilePath in ap_logs, got '{APBootstrap.LogFilePath}'.");

                if (!existedBefore && System.IO.Directory.Exists(APBootstrap.LogsDirectory)
                    && string.Equals(APBootstrap.LogsDirectory, cwdCandidate, StringComparison.OrdinalIgnoreCase))
                {
                    createdApLogsDir = APBootstrap.LogsDirectory;
                }
            }
            finally
            {
                APBootstrap.ConfigureLogFileForTest(prevLogPath);
                if (!string.IsNullOrEmpty(createdApLogsDir))
                {
                    try { System.IO.Directory.Delete(createdApLogsDir, true); } catch { }
                }
            }
        }

        // Test 83: APSaveManager persists ProgressiveStellazzioCount across save/load and resets on New Game
        [TestCase(6, "[TEST 83] APSaveManager ProgressiveStellazzioCount persistence & reset")]
        public static void Test83_ProgressiveStellazzioSavePersistence()
        {
            string prevCustomSaveDir = APSaveManager.CustomSaveDirectory;
            string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ff9_ap_stella_save_" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(tempDir);
            try
            {
                APSaveManager.CustomSaveDirectory = tempDir;
                APSaveManager.OnNewGame();
                APStellazzioManager.ProgressiveStellazzioCount = 11;
                APSaveManager.OnSave(8, 2, false);

                APSaveManager.OnNewGame();
                if (APStellazzioManager.ProgressiveStellazzioCount != 0)
                    throw new Exception($"OnNewGame must reset ProgressiveStellazzioCount to 0 (got {APStellazzioManager.ProgressiveStellazzioCount}).");

                APSaveManager.OnLoad(8, 2, false);
                if (APStellazzioManager.ProgressiveStellazzioCount != 11)
                    throw new Exception($"OnLoad failed to restore ProgressiveStellazzioCount=11 (got {APStellazzioManager.ProgressiveStellazzioCount}).");
            }
            finally
            {
                APSaveManager.OnNewGame();
                APStellazzioManager.Reset();
                APSaveManager.CustomSaveDirectory = prevCustomSaveDir;
                try { System.IO.Directory.Delete(tempDir, true); } catch { }
            }
        }

    }
}
