using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Memoria.Archipelago;
using Memoria.Data;

namespace Memoria.Archipelago.Tests.Suites
{
    [TestSuite(9, "Bosses & Mognet")]
    public static class BossAndMognetTests
    {
        // Test 53: Boss Sanity & Superboss Checks (APBossManager result rules, multi-wave deduplication, slot_data, IL hook)
        [TestCase(1, "[TEST 53] Boss Sanity & Superboss Checks (result filtering, multi-wave dedupe, ManageBattleEnd IL hook)")]
        public static void Test53_BossSanityAndSuperbossChecks()
        {

            APBossManager.Reset();
            APLocationInterceptor.ResetHistory();

            if (APBossManager.BossSanityEnabled || APBossManager.SuperbossChecksEnabled)
                throw new Exception("Expected BossSanityEnabled and SuperbossChecksEnabled to default to false.");

            if (APBossManager.StoryBosses.Length != 41)
                throw new Exception($"Expected 41 story bosses, got {APBossManager.StoryBosses.Length}.");
            if (APBossManager.Superbosses.Length != 9)
                throw new Exception($"Expected 9 superbosses, got {APBossManager.Superbosses.Length}.");

            // 1. Disabled toggles must not trigger any boss check
            if (APBossManager.EvaluateAndDispatchBossBattle(326, APBossManager.BtlResultVictory))
                throw new Exception("Gizamaluke should not trigger when BossSanityEnabled is false.");
            if (APBossManager.EvaluateAndDispatchBossBattle(211, APBossManager.BtlResultVictory))
                throw new Exception("Ozma should not trigger when SuperbossChecksEnabled is false.");

            // 2. SyncFromSlotData enables story bosses only
            APBossManager.SyncFromSlotData(new Dictionary<string, object>
            {
                { "boss_sanity", 1 },
                { "superboss_checks", 0 }
            });
            if (!APBossManager.BossSanityEnabled || APBossManager.SuperbossChecksEnabled)
                throw new Exception("SyncFromSlotData failed to parse boss_sanity=1, superboss_checks=0.");

            // Superboss still blocked when only boss_sanity=1
            if (APBossManager.EvaluateAndDispatchBossBattle(191, APBossManager.BtlResultVictory))
                throw new Exception("Hades should not trigger when SuperbossChecksEnabled is false.");

            // 3. True victory vs Game Over / Escape / Defeat / Interruption on normal boss (Gizamaluke 326)
            foreach (byte badRes in new byte[] { APBossManager.BtlResultInitial, APBossManager.BtlResultDefeat, APBossManager.BtlResultEscape, APBossManager.BtlResultInterruption, APBossManager.BtlResultGameOver, APBossManager.BtlResultEnemyFlee })
            {
                if (APBossManager.EvaluateAndDispatchBossBattle(326, badRes))
                    throw new Exception($"Gizamaluke (Victory mode) must NOT trigger on btl_result={badRes}.");
            }
            if (!APBossManager.EvaluateAndDispatchBossBattle(326, APBossManager.BtlResultVictory))
                throw new Exception("Gizamaluke should trigger on BtlResultVictory (1).");
            if (APBossManager.EvaluateAndDispatchBossBattle(326, APBossManager.BtlResultVictory))
                throw new Exception("Gizamaluke must NOT double-trigger on repeat victory.");

            // 4. Scripted-end bosses (Beatrix R1=4, BW3 Cargo=296, Pandemonium Kuja=891, Trance Kuja=937)
            //    must trigger on Interruption (5) and Victory (1/2), NEVER on Defeat (3), Escape (4), or GameOver (6)
            foreach (int scriptedId in new[] { 4, 296, 891, 937 })
            {
                if (APBossManager.EvaluateAndDispatchBossBattle(scriptedId, APBossManager.BtlResultGameOver))
                    throw new Exception($"Scripted boss {scriptedId} must NOT trigger on GameOver (6).");
                if (APBossManager.EvaluateAndDispatchBossBattle(scriptedId, APBossManager.BtlResultDefeat))
                    throw new Exception($"Scripted boss {scriptedId} must NOT trigger on Defeat (3).");
                if (APBossManager.EvaluateAndDispatchBossBattle(scriptedId, APBossManager.BtlResultEscape))
                    throw new Exception($"Scripted boss {scriptedId} must NOT trigger on Escape (4).");
                if (!APBossManager.EvaluateAndDispatchBossBattle(scriptedId, APBossManager.BtlResultInterruption))
                    throw new Exception($"Scripted boss {scriptedId} should trigger on BtlResultInterruption (5).");
            }

            // 5. Zorn & Thorn (74) triggers on EnemyFlee (7), never on GameOver (6)
            if (APBossManager.EvaluateAndDispatchBossBattle(74, APBossManager.BtlResultGameOver))
                throw new Exception("Zorn & Thorn (74) must NOT trigger on GameOver (6).");
            if (!APBossManager.EvaluateAndDispatchBossBattle(74, APBossManager.BtlResultEnemyFlee))
                throw new Exception("Zorn & Thorn (74) should trigger on BtlResultEnemyFlee (7).");

            // 6. Multi-wave & variant collapsing:
            //    - Prison Cage wave 1 (302) must NOT trigger; wave 2 (301) triggers once
            if (APBossManager.EvaluateAndDispatchBossBattle(302, APBossManager.BtlResultVictory))
                throw new Exception("Prison Cage wave 1 (302) must NOT trigger a check.");
            if (!APBossManager.EvaluateAndDispatchBossBattle(301, APBossManager.BtlResultVictoryNoPose))
                throw new Exception("Prison Cage wave 2 (301) should trigger on BtlResultVictoryNoPose (2).");

            //    - Mount Gulug Red Dragon x2 variants (167/194/195) collapse to single check 79000167
            if (!APBossManager.EvaluateAndDispatchBossBattle(194, APBossManager.BtlResultVictory))
                throw new Exception("Red Dragon variant 194 should trigger Red Dragon x2 check.");
            if (APBossManager.EvaluateAndDispatchBossBattle(167, APBossManager.BtlResultVictory) ||
                APBossManager.EvaluateAndDispatchBossBattle(195, APBossManager.BtlResultVictory))
                throw new Exception("Red Dragon variants 167/195 must NOT double-trigger after 194.");

            //    - Pandemonium Gauntlet (155, 160, 163) each fire once independently
            if (!APBossManager.EvaluateAndDispatchBossBattle(155, APBossManager.BtlResultVictoryNoPose) ||
                !APBossManager.EvaluateAndDispatchBossBattle(160, APBossManager.BtlResultVictoryNoPose) ||
                !APBossManager.EvaluateAndDispatchBossBattle(163, APBossManager.BtlResultVictory))
                throw new Exception("Pandemonium gauntlet waves 155, 160, 163 should each trigger once.");

            //    - Necron (938) is Goal event only; unreachable Masked Man (336) omitted
            foreach (int omittedId in new[] { 938, 336 })
            {
                if (APBossManager.EvaluateAndDispatchBossBattle(omittedId, APBossManager.BtlResultInterruption) ||
                    APBossManager.EvaluateAndDispatchBossBattle(omittedId, APBossManager.BtlResultVictory))
                    throw new Exception($"Omitted/Goal battle {omittedId} must not trigger a boss check.");
            }

            //    - Black Waltz No. 3 Rematch (52) & Nova Dragon (931) trigger on Victory + Memoria 2756 routing & South Gate progression
            if (!APBossManager.EvaluateAndDispatchBossBattle(52, APBossManager.BtlResultVictory))
                throw new Exception("Black Waltz No. 3 Rematch (52) should trigger on Victory.");
            if (!APBossManager.EvaluateAndDispatchBossBattle(931, APBossManager.BtlResultVictory))
                throw new Exception("Nova Dragon (931) should trigger on Victory.");
            if (APEntranceManager.ResolveMemoriaEntryMap(false) != 2756
                || APEntranceManager.ResolveMemoriaEntryMap(true) != 2900
                || APEntranceManager.ResolveFieldStoryWarpRedirect(2756, 2753) != 2900
                || APEntranceManager.ResolveFieldStoryWarpRedirect(813, 814) != 810
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2756, 2900, false)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2753, 2900, false)
                || APEnemyScalingManager.ResolveRegionForFieldMap(2756) != "Memoria"
                || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("South Gate", 3900))
                throw new Exception("Nova Dragon (Map 2756/2753 -> 2900) or South Gate Summit Station routing check failed.");

            // 7. Superbosses enabled: Ozma variant 57 collapses to 211; Tantarian (930) rejects EnemyFlee (7)
            APBossManager.SyncFromSlotData(new Dictionary<string, object>
            {
                { "boss_sanity", "false" },
                { "superboss_checks", "true" }
            });
            if (APBossManager.BossSanityEnabled || !APBossManager.SuperbossChecksEnabled)
                throw new Exception("SyncFromSlotData failed to parse string booleans.");

            if (APBossManager.EvaluateAndDispatchBossBattle(930, APBossManager.BtlResultEnemyFlee))
                throw new Exception("Tantarian (930) must NOT trigger on EnemyFlee (7) (timeout/close).");
            if (!APBossManager.EvaluateAndDispatchBossBattle(930, APBossManager.BtlResultVictory))
                throw new Exception("Tantarian (930) should trigger on Victory (1).");

            if (!APBossManager.EvaluateAndDispatchBossBattle(57, APBossManager.BtlResultVictory))
                throw new Exception("Ozma friendly-complete variant (57) should trigger Ozma check.");
            if (APBossManager.EvaluateAndDispatchBossBattle(211, APBossManager.BtlResultVictory))
                throw new Exception("Ozma normal variant (211) must NOT double-trigger after 57.");

            // 8. APLocationMapper name resolution & GetAllLocationIds parity
            long ozmaLocId = APBossManager.GetBossLocationId(211);
            string ozmaName = APLocationMapper.GetLocationName(ozmaLocId);
            if (ozmaName != "Chocobo's Air Garden - Superboss: Ozma")
                throw new Exception($"Unexpected Ozma location name: '{ozmaName}'.");

            long[] baseIds = APLocationMapper.GetAllLocationIds(false, false, false);
            long[] withStory = APLocationMapper.GetAllLocationIds(false, true, false);
            long[] withBoth = APLocationMapper.GetAllLocationIds(false, true, true);
            if (withStory.Length != baseIds.Length + 41)
                throw new Exception($"Expected +{41} story boss IDs, got +{withStory.Length - baseIds.Length}.");
            if (withBoth.Length != baseIds.Length + 50)
                throw new Exception($"Expected +{50} total boss IDs, got +{withBoth.Length - baseIds.Length}.");

            // 9. Verify APCecilPatcher patches FF9.btl_sys.ManageBattleEnd idempotently and serializes cleanly
            string managedAsm53 = TestPaths.GetManagedAssemblyPath();
            if (File.Exists(managedAsm53))
            {
                var resolver = new Mono.Cecil.DefaultAssemblyResolver();
                resolver.AddSearchDirectory(Path.GetDirectoryName(managedAsm53));
                var readerParams = new Mono.Cecil.ReaderParameters { AssemblyResolver = resolver };
                using (var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(managedAsm53, readerParams))
                {
                    var apRef = new Mono.Cecil.AssemblyNameReference("Memoria.Archipelago", new Version(0, 6, 0, 0));
                    APCecilPatcher.ApplyAllPatches(asm, apRef);
                    APCecilPatcher.ApplyAllPatches(asm, apRef); // idempotency

                    var btlSysType = asm.MainModule.GetType("FF9.btl_sys");
                    Mono.Cecil.MethodDefinition manageEnd = null;
                    foreach (var m in btlSysType.Methods)
                    {
                        if (m.Name == "ManageBattleEnd" && m.Parameters.Count == 1)
                        {
                            manageEnd = m;
                            break;
                        }
                    }
                    if (manageEnd == null)
                        throw new Exception("FF9.btl_sys.ManageBattleEnd not found.");

                    int hookCalls = 0;
                    foreach (var ins in manageEnd.Body.Instructions)
                    {
                        if (ins.OpCode == Mono.Cecil.Cil.OpCodes.Call &&
                            ins.Operand is Mono.Cecil.MethodReference mr &&
                            mr.DeclaringType.FullName == "Memoria.Archipelago.APBossManager" &&
                            mr.Name == "OnBattleEnd")
                        {
                            hookCalls++;
                        }
                    }
                    if (hookCalls != 1)
                        throw new Exception($"Expected exactly 1 OnBattleEnd hook call in ManageBattleEnd, got {hookCalls}.");

                    using (var ms = new MemoryStream())
                    {
                        asm.Write(ms);
                        if (ms.Length < 100000)
                            throw new Exception("Patched Assembly-CSharp.dll serialization unexpectedly small.");
                    }
                }
            }

            // 10. Boss retry deduplication (BUG-072): TryClaimBattleEnd keys on (battleNo, battleId, btlResult)
            //     and ClearLastHandledBattle / OnNewGame resets dedup across save reloads.
            APBossManager.Reset();
            if (!APBossManager.TryClaimBattleEnd(100, 211, APBossManager.BtlResultGameOver))
                throw new Exception("First Ozma GameOver outcome should be claimed.");
            if (APBossManager.TryClaimBattleEnd(100, 211, APBossManager.BtlResultGameOver))
                throw new Exception("Immediate duplicate Ozma GameOver outcome should be deduplicated.");
            if (!APBossManager.TryClaimBattleEnd(100, 211, APBossManager.BtlResultVictory))
                throw new Exception("Ozma Victory outcome with same battleNo after GameOver must NOT be deduplicated.");
            if (APBossManager.TryClaimBattleEnd(100, 211, APBossManager.BtlResultVictory))
                throw new Exception("Immediate duplicate Ozma Victory outcome should be deduplicated.");

            APBossManager.ClearLastHandledBattle();
            if (!APBossManager.TryClaimBattleEnd(100, 211, APBossManager.BtlResultVictory))
                throw new Exception("ClearLastHandledBattle should allow re-claiming same battleNo/battleId/result on reload.");

            APSaveManager.OnNewGame();
            if (!APBossManager.TryClaimBattleEnd(100, 211, APBossManager.BtlResultVictory))
                throw new Exception("APSaveManager.OnNewGame should reset boss battle deduplication state.");

            APBossManager.Reset();
            APLocationInterceptor.ResetHistory();

        }

        // Test 53: Mognet Side Quest (Chocobo_MognetFound flags, Disc 4 ScenarioCounters, Burmecia/Ipsen era prompts, Kupo Nut tracking & deterministic Moguta turn-ins)
        [TestCase(2, "[TEST 53] Mognet Side Quest flags, Disc 4 ScenarioCounters & Kupo Nut redemption")]
        public static void Test53b_MognetSideQuestAndKupoNutRedemption()
        {

            // 1. ApplyMognetCentralOpenFlags sets Chocobo_MognetFound (g[101]|=0x80), VARL_GenBool_764 (g[95]|=0x10), VARL_GenBool_1471 (g[183]|=0x80)
            byte[] gEvent = new byte[256];
            if (!APEntranceManager.ApplyMognetCentralOpenFlags(gEvent))
                throw new Exception("ApplyMognetCentralOpenFlags should return true when initially opening Mognet Central.");
            if ((gEvent[101] & 0x80) == 0 || (gEvent[95] & 0x10) == 0 || (gEvent[183] & 0x80) == 0)
                throw new Exception("Expected gEventGlobal[101]|=0x80, [95]|=0x10, and [183]|=0x80 to be set.");
            if (APEntranceManager.ApplyMognetCentralOpenFlags(gEvent))
                throw new Exception("ApplyMognetCentralOpenFlags should be idempotent and return false on second call.");

            // 2. Disc 4 ScenarioCounter >= 11100 on Qu's Marsh (Map 662 Mois) and Daguerreo (Map 2801 Noggy)
            if (APEntranceManager.GetDungeonEntryScenarioCounter(662) != 11100 ||
                APEntranceManager.GetDungeonEntryScenarioCounter(650) != 11100 ||
                APEntranceManager.GetDungeonEntryScenarioCounter(2800) != 11100 ||
                APEntranceManager.GetDungeonEntryScenarioCounter(2801) != 11100)
            {
                throw new Exception("Qu's Marsh (650..663) and Daguerreo (2800..2810) must enter at ScenarioCounter=11100.");
            }

            // 3. Multi-era town configs: Alexandria D4 & BMV D4 >= 11100, Burmecia (3700 vs 11100), Ipsen's Castle (10400 vs 11100), Iifa Tree (6690 vs 6890)
            APEntranceManager.Reset();
            foreach (int iifaMap in new[] { 1650, 1750, 1757 })
            {
                if (!APEntranceManager.TryGetMultiEraTownConfig(iifaMap, out string lockedIifaTown, out var lockedIifaOpts, out string lockedIifaReq) ||
                    lockedIifaTown != "Iifa Tree" || lockedIifaReq != "Iifa Tree Spores" ||
                    (lockedIifaOpts != null && lockedIifaOpts.Length != 0))
                {
                    throw new Exception($"Iifa Tree (Map {iifaMap}) must require 'Iifa Tree Spores' and yield 0 options when locked.");
                }
            }

            for (int i = 0; i < 3; i++) APEntranceManager.UnlockItem("Progressive Alexandria Pass");
            if (!APEntranceManager.TryGetMultiEraTownConfig(2450, out _, out var alexD3Opts, out _) ||
                alexD3Opts.Length != 4 ||
                alexD3Opts[1].EntryMapNo != 1212 || alexD3Opts[1].ScenarioCounter != 5050 || alexD3Opts[1].FieldEntrance != 334 ||
                alexD3Opts[2].EntryMapNo != 1850 || alexD3Opts[2].ScenarioCounter != 6900 ||
                alexD3Opts[3].EntryMapNo != 1807 || alexD3Opts[3].ScenarioCounter != 8000)
            {
                throw new Exception("3 Progressive Alexandria Passes must expose Disc 1, Disc 2 (Map 1212 SC=5050 FE=334), Disc 3 Royal (Map 1850 SC=6900), and Disc 3 Bahamut Attack (Map 1807 SC=8000).");
            }

            APEntranceManager.UnlockItem("Progressive Alexandria Pass");
            for (int i = 0; i < 2; i++) APEntranceManager.UnlockItem("Progressive Black Mage Pass");
            APEntranceManager.UnlockItem("Protection Bell");
            APEntranceManager.UnlockItem("Ipsen Mirror");
            APEntranceManager.UnlockItem("Iifa Tree Spores");

            if (!APEntranceManager.TryGetMultiEraTownConfig(2450, out _, out var alexD4Opts, out _) ||
                alexD4Opts.Length != 5 ||
                alexD4Opts[1].EntryMapNo != 1212 || alexD4Opts[1].ScenarioCounter != 5050 || alexD4Opts[1].FieldEntrance != 334 ||
                alexD4Opts[2].EntryMapNo != 1850 || alexD4Opts[2].ScenarioCounter != 6900 ||
                alexD4Opts[3].EntryMapNo != 1807 || alexD4Opts[3].ScenarioCounter != 8000 ||
                alexD4Opts[4].ScenarioCounter < 11100)
                throw new Exception("Alexandria with all 4 passes must expose 5 era options including Disc 2 (1212), both Disc 3 eras (1850 & 1807), and Disc 4 (SC >= 11100).");
            if (!APEntranceManager.TryGetMultiEraTownConfig(3050, out _, out var bmvD4Opts, out _) || bmvD4Opts.Length != 2 || bmvD4Opts[1].ScenarioCounter < 11100)
                throw new Exception("Black Mage Village Disc 4 era option must use ScenarioCounter >= 11100 (for Mogryo Mognet).");
            if (!APEntranceManager.TryGetMultiEraTownConfig(750, out string burmTown, out var burmOpts, out string burmReq) ||
                burmTown != "Burmecia" || burmReq != "Protection Bell" || burmOpts.Length != 2 ||
                burmOpts[0].ScenarioCounter != 3700 || burmOpts[1].ScenarioCounter < 11100)
            {
                throw new Exception("Burmecia must expose Disc 1 (SC=3700) and Disc 4 Mognet (SC>=11100) era options.");
            }
            if (!APEntranceManager.TryGetMultiEraTownConfig(2501, out string ipsenTown, out var ipsenOpts, out string ipsenReq) ||
                ipsenTown != "Ipsen's Castle" || ipsenReq != "Ipsen Mirror" || ipsenOpts.Length != 2 ||
                ipsenOpts[0].ScenarioCounter != 10400 || ipsenOpts[1].ScenarioCounter < 11100)
            {
                throw new Exception("Ipsen's Castle must expose Disc 3 (SC=10400) and Disc 4 Mognet (SC>=11100) era options.");
            }
            foreach (int iifaMap in new[] { 1650, 1750, 1757 })
            {
                if (!APEntranceManager.TryGetMultiEraTownConfig(iifaMap, out string iifaTown, out var iifaOpts, out string iifaReq) ||
                    iifaTown != "Iifa Tree" || iifaReq != "Iifa Tree Spores" || iifaOpts == null || iifaOpts.Length != 2 ||
                    iifaOpts[0].EntryMapNo != 1650 || iifaOpts[0].ScenarioCounter != 6690 ||
                    iifaOpts[1].EntryMapNo != 1757 || iifaOpts[1].ScenarioCounter != 6890)
                {
                    throw new Exception($"Iifa Tree (Map {iifaMap}) must expose First Visit (1650, SC=6690) and Return (1757, SC=6890) era options.");
                }
            }
            if (!APEntranceManager.IsMultiEraWorldMapEntrance(1757) ||
                !APEntranceManager.IsMultiEraWorldMapEntrance(1650) ||
                !APEntranceManager.IsMultiEraWorldMapEntrance(750) ||
                !APEntranceManager.IsMultiEraWorldMapEntrance(2501) ||
                !APEntranceManager.IsMultiEraWorldMapEntrance(800) ||
                !APEntranceManager.IsMultiEraWorldMapEntrance(850) ||
                APEntranceManager.IsMultiEraWorldMapEntrance(1422) ||
                APEntranceManager.IsMultiEraWorldMapEntrance(2212))
            {
                throw new Exception("IsMultiEraWorldMapEntrance returned unexpected classification.");
            }
            if (!APEntranceManager.ShouldInterceptCrossRegionStoryWarp(1659, 1800) ||
                APEntranceManager.ShouldInterceptCrossRegionStoryWarp(1657, 1663) ||
                APEntranceManager.ShouldInterceptCrossRegionStoryWarp(1663, 1655) ||
                APEntranceManager.ShouldInterceptCrossRegionStoryWarp(1655, 1656) ||
                APEntranceManager.ShouldInterceptCrossRegionStoryWarp(1656, 1662) ||
                APEntranceManager.ShouldInterceptCrossRegionStoryWarp(1658, 1659))
            {
                throw new Exception("Iifa Tree Return (Kuja/Mistodons/Aquamarine) story warp interception check failed.");
            }

            // 4. Kupo Nut item detection, counter tracking, redemption, and save/load persistence
            APSaveManager.OnNewGame();
            if (!APReceiver.IsKupoNutItem(190294, 294, "Kupo Nut") ||
                !APReceiver.IsKupoNutItem(0, 294, "") ||
                APReceiver.IsKupoNutItem(190324, 324, "Superslick"))
            {
                throw new Exception("APReceiver.IsKupoNutItem classification mismatch.");
            }

            for (int i = 0; i < 3; i++)
            {
                APReceiver.Instance.EnqueueManual(190294, 294, "Kupo Nut", "Friend", 1, i);
                APReceiver.Instance.Update();
            }
            if (APReceiver.ReceivedKupoNuts != 3 || APReceiver.RedeemedKupoNuts != 0 || APReceiver.UnredeemedKupoNuts != 3)
                throw new Exception($"Expected 3 received / 0 redeemed Kupo Nuts, got {APReceiver.ReceivedKupoNuts}/{APReceiver.RedeemedKupoNuts}.");

            APReceiver.OnGizamalukeKupoNutRedeemed();
            if (APReceiver.RedeemedKupoNuts != 1 || APReceiver.UnredeemedKupoNuts != 2)
                throw new Exception($"Expected 1 redeemed / 2 unredeemed Kupo Nuts, got {APReceiver.RedeemedKupoNuts}/{APReceiver.UnredeemedKupoNuts}.");

            string tempDir = Path.Combine(Path.GetTempPath(), "ff9_ap_mognet_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                APSaveManager.CustomSaveDirectory = tempDir;
                APSaveManager.OnSave(9, 9, false);
                APSaveManager.OnNewGame();
                if (APReceiver.ReceivedKupoNuts != 0 || APReceiver.RedeemedKupoNuts != 0)
                    throw new Exception("OnNewGame should reset Kupo Nut counters to 0.");
                APSaveManager.OnLoad(9, 9, false);
                if (APReceiver.ReceivedKupoNuts != 3 || APReceiver.RedeemedKupoNuts != 1 || APReceiver.UnredeemedKupoNuts != 2)
                    throw new Exception($"Save/Load did not restore Kupo Nut counters (got {APReceiver.ReceivedKupoNuts}/{APReceiver.RedeemedKupoNuts}).");
            }
            finally
            {
                APSaveManager.CustomSaveDirectory = null;
                try { Directory.Delete(tempDir, true); } catch { }
            }

            // 5. Deterministic Gizamaluke Moguta (Map 706, SID 8) repeat resolution: rolling Elixir (239) 6 times yields 6 distinct repeat checks (never Holy Bell 270)
            var mogutaChecked = new HashSet<long>();
            long holyBellLocId = 19706008L;
            for (int turnIn = 0; turnIn < 6; turnIn++)
            {
                if (!APLocationMapper.TryGetLocationIdForPickup(706, 8, 239, mogutaChecked, out long resolvedId))
                    throw new Exception($"Expected Moguta repeat turn-in #{turnIn + 1} to resolve a location.");
                if (resolvedId == holyBellLocId)
                    throw new Exception("Repeat Kupo Nut turn-in must not collide with Holy Bell (19706008).");
                if (!mogutaChecked.Add(resolvedId))
                    throw new Exception($"Moguta repeat turn-in #{turnIn + 1} returned duplicate location {resolvedId}.");
            }
            if (mogutaChecked.Count != 6)
                throw new Exception($"Expected 6 unique Moguta repeat rewards, got {mogutaChecked.Count}.");

            APEntranceManager.Reset();
            APSaveManager.OnNewGame();

        }

        // Test 59: Protection Bell Help Text & Madain Sari Duplicate Location Aliasing
        [TestCase(3, "[TEST 59] Protection Bell help text & Madain Sari alias mapping")]
        public static void Test59_ProtectionBellAndMadainSariAliasing()
        {
            string protBellHelp = APEntranceManager.GetCustomImportantItemHelp(3);
            if (string.IsNullOrEmpty(protBellHelp) ||
                protBellHelp.IndexOf("Burmecia", StringComparison.OrdinalIgnoreCase) < 0 ||
                protBellHelp.IndexOf("Gizamaluke", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                throw new Exception($"Protection Bell help text should mention Burmecia only, got: '{protBellHelp}'");
            }

            if (!APLocationMapper.HasRegisteredLocationsInMapRange(1700, 1715))
                throw new Exception("Expected Disc 4 Madain Sari map range (1700..1715) to have registered aliased locations.");

            var expectedAliases = new (int MapId, int Sid, int ItemId, long ExpectedOffset)[]
            {
                (1603, 7, 9, 1603011),
                (1603, 7, 239, 1603012),
                (1701, 9, 253, 1601016),
                (1703, 6, 9, 1603011),
                (1703, 7, 239, 1603012),
                (1705, 8, 254, 1606026),
                (1705, 9, 249, 1606027),
                (1706, 9, 286, 1607025),
                (1707, 4, 157, 1608007),
                (1707, 5, 240, 1608008),
                (656, 0, 84, 656000),
                (657, 0, 84, 656000),
                (658, 0, 84, 656000),
                (659, 0, 84, 656000),
                (1303, 5, 1163, 553005),
                (2103, 4, 1163, 553005),
                (1313, 2, 1127, 566009),
                (2113, 6, 1127, 566009),
                (2108, 3, 103, 560003),
                (1312, 4, 291, 565004),
                (1355, 14, 241, 558006),
                (1601, 0, 310, 1601000),
                (1701, 0, 310, 1601000),
                (1601, 17, 310, 1601000),
                (1656, 2, 226, 1656002),
                (1656, 10, 226, 1656002),
                (1650, 6, 230, 1650006),
                (1650, 19, 230, 1650006),
                (1608, 6, 258, 1608006),
                (1608, 15, 258, 1608006),
            };

            var emptyChecked = new HashSet<long>();
            foreach (var entry in expectedAliases)
            {
                long resolvedId;
                if (!APLocationMapper.TryGetLocationIdForPickup(entry.MapId, entry.Sid, entry.ItemId, emptyChecked, out resolvedId))
                    throw new Exception($"Failed to resolve aliased Madain Sari pickup Map={entry.MapId} SID={entry.Sid} Item={entry.ItemId}.");

                long expectedId = APLocationMapper.BaseLocationId + entry.ExpectedOffset;
                if (resolvedId != expectedId)
                    throw new Exception($"Madain Sari alias mismatch for Map={entry.MapId} SID={entry.Sid} Item={entry.ItemId}: expected {expectedId}, got {resolvedId}.");
            }

            // Fossil Roo Lani spawn flag (VARL_GenBool_3243 = gEventGlobal[405] bit 3)
            byte[] laniGlobals = new byte[512];
            laniGlobals[405] = 0xFC; // Exact byte observed in Disc 4 Esto Gaza / Qu's Marsh catch-up delta
            APEntranceManager.ClearFossilRooLaniCompletionFlag(laniGlobals);
            if (laniGlobals[405] != 0xF4)
                throw new Exception($"Expected gEventGlobal[405] to clear bit 3 (0xFC -> 0xF4) while preserving other bits (e.g. 3247), got 0x{laniGlobals[405]:X2}.");
            if (!APEntranceManager.ShouldClearFossilRooLaniFlagOnMapEntry(1424, clearedInSession: false, bossLocationChecked: false))
                throw new Exception("Expected Map 1424 entry to clear Lani flag when undefeated.");
            if (APEntranceManager.ShouldClearFossilRooLaniFlagOnMapEntry(1424, clearedInSession: true, bossLocationChecked: false)
                || APEntranceManager.ShouldClearFossilRooLaniFlagOnMapEntry(1424, clearedInSession: false, bossLocationChecked: true)
                || APEntranceManager.ShouldClearFossilRooLaniFlagOnMapEntry(1423, clearedInSession: false, bossLocationChecked: false))
                throw new Exception("ShouldClearFossilRooLaniFlagOnMapEntry failed defeated/other-map guard.");

        }

        // Test 64: Plant Brain Zidane visibility, Ralvurahva flee mode, Lindblum D2 SC 5598, and Alexandria D2 timer pre-arming
        [TestCase(4, "[TEST 64] Plant Brain visibility, Ralvurahva flee, Lindblum D2 SC 5598, and Alexandria D2 timer pre-arm")]
        public static void Test64_PlantBrainRalvurahvaLindblumAndAlexandriaD2()
        {

            // 1. Plant Brain (303), Amdusias (155), Abadon (160), and Shell Dragon (163) must suppress Memoria's
            //    CheckForExpectedCharacters spoof via Cecil detour so real party serial numbers are reported.
            if (!APPartyManager.ShouldSuppressBattleCharacterSpoofForBattle(303)
                || !APPartyManager.ShouldSuppressBattleCharacterSpoofForBattle(155)
                || !APPartyManager.ShouldSuppressBattleCharacterSpoofForBattle(160)
                || !APPartyManager.ShouldSuppressBattleCharacterSpoofForBattle(163))
                throw new Exception("Expected ShouldSuppressBattleCharacterSpoofForBattle to return true for Battles 303, 155, 160, and 163.");
            if (APPartyManager.ShouldSuppressBattleCharacterSpoofForBattle(301)
                || APPartyManager.ShouldSuppressBattleCharacterSpoofForBattle(302)
                || APPartyManager.ShouldSuppressBattleCharacterSpoofForBattle(0))
            {
                throw new Exception("ShouldSuppressBattleCharacterSpoofForBattle must only target Battles 303, 155, 160, and 163 (not 301, 302, or 0).");
            }
            if (!APPartyManager.ShouldRestoreOrphanedAmdusiasAmarant(155, 4, hasFreya: false, hasAmarant: true)
                || !APPartyManager.ShouldRestoreOrphanedAmdusiasAmarant(155, 4, hasFreya: true, hasAmarant: true, hasZidane: false)
                || APPartyManager.ShouldRestoreOrphanedAmdusiasAmarant(155, 4, hasFreya: true, hasAmarant: true, hasZidane: true)
                || APPartyManager.ShouldRestoreOrphanedAmdusiasAmarant(155, 1, hasFreya: false, hasAmarant: true)
                || APPartyManager.ShouldRestoreOrphanedAmdusiasAmarant(160, 4, hasFreya: false, hasAmarant: true))
            {
                throw new Exception("ShouldRestoreOrphanedAmdusiasAmarant returned unexpected result.");
            }
            if (!APPartyManager.ShouldRestoreOrphanedShellDragonGarnet(163, 4, hasZidane: false, hasGarnet: true)
                || APPartyManager.ShouldRestoreOrphanedShellDragonGarnet(163, 4, hasZidane: true, hasGarnet: true)
                || APPartyManager.ShouldRestoreOrphanedShellDragonGarnet(163, 1, hasZidane: false, hasGarnet: true)
                || APPartyManager.ShouldRestoreOrphanedShellDragonGarnet(160, 4, hasZidane: false, hasGarnet: true))
            {
                throw new Exception("ShouldRestoreOrphanedShellDragonGarnet returned unexpected result.");
            }
            if (!APPartyManager.ShouldRecoverAbadonStalledAtb(160, 1, hasZidane: true, hasSteiner: false, reachedActivePhase: true, zidaneInBattleList: true, stalledPhase1Ticks: 2)
                || APPartyManager.ShouldRecoverAbadonStalledAtb(160, 1, hasZidane: true, hasSteiner: false, reachedActivePhase: true, zidaneInBattleList: true, stalledPhase1Ticks: 1)
                || APPartyManager.ShouldRecoverAbadonStalledAtb(160, 1, hasZidane: true, hasSteiner: true, reachedActivePhase: true, zidaneInBattleList: true, stalledPhase1Ticks: 2)
                || APPartyManager.ShouldRecoverAbadonStalledAtb(160, 1, hasZidane: true, hasSteiner: false, reachedActivePhase: false, zidaneInBattleList: true, stalledPhase1Ticks: 2)
                || APPartyManager.ShouldRecoverAbadonStalledAtb(160, 1, hasZidane: true, hasSteiner: false, reachedActivePhase: true, zidaneInBattleList: false, stalledPhase1Ticks: 2)
                || APPartyManager.ShouldRecoverAbadonStalledAtb(160, 4, hasZidane: true, hasSteiner: false, reachedActivePhase: true, zidaneInBattleList: true, stalledPhase1Ticks: 2)
                || APPartyManager.ShouldRecoverAbadonStalledAtb(163, 1, hasZidane: true, hasSteiner: false, reachedActivePhase: true, zidaneInBattleList: true, stalledPhase1Ticks: 2))
            {
                throw new Exception("ShouldRecoverAbadonStalledAtb returned unexpected result.");
            }

            string gameAsmPath64 = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assembly-CSharp.dll");
            if (System.IO.File.Exists(gameAsmPath64))
            {
                var resolver64 = new Mono.Cecil.DefaultAssemblyResolver();
                resolver64.AddSearchDirectory(AppDomain.CurrentDomain.BaseDirectory);
                var readerParams64 = new Mono.Cecil.ReaderParameters { ReadWrite = false, InMemory = true, AssemblyResolver = resolver64 };
                using (var asm64 = Mono.Cecil.AssemblyDefinition.ReadAssembly(gameAsmPath64, readerParams64))
                {
                    var apRef64 = new Mono.Cecil.AssemblyNameReference("Memoria.Archipelago", new Version(0, 9, 1, 0));
                    APCecilPatcher.ApplyAllPatches(asm64, apRef64);
                    if (APCecilPatcher.ApplyAllPatches(asm64, apRef64))
                        throw new Exception("APCecilPatcher.ApplyAllPatches should be idempotent on btl_scrp.CheckForExpectedCharacters.");

                    var btlScrpType = asm64.MainModule.GetType("btl_scrp");
                    var checkExpected = btlScrpType != null
                        ? System.Linq.Enumerable.FirstOrDefault(btlScrpType.Methods, m => m.Name == "CheckForExpectedCharacters" && m.Parameters.Count == 2)
                        : null;
                    bool hasHook = checkExpected != null && System.Linq.Enumerable.Any(checkExpected.Body.Instructions, ins =>
                        ins.Operand is Mono.Cecil.MethodReference mr && mr.Name == "ShouldSuppressBattleCharacterSpoof");
                    if (!hasHook)
                        throw new Exception("Expected ShouldSuppressBattleCharacterSpoof hook inside btl_scrp.CheckForExpectedCharacters.");
                }
            }

            // 2. Ralvurahva (Battle 76) finishes via BTL_RESULT_ENEMY_FLEE (7)
            APBossManager.Reset();
            APBossManager.SyncFromSlotData(new Dictionary<string, object> { { "boss_sanity", 1 } });
            if (APBossManager.EvaluateAndDispatchBossBattle(76, APBossManager.BtlResultDefeat))
                throw new Exception("Ralvurahva (Battle 76) must not credit on Defeat.");
            if (!APBossManager.EvaluateAndDispatchBossBattle(76, APBossManager.BtlResultEnemyFlee))
                throw new Exception("Expected Ralvurahva (Battle 76) to credit on BTL_RESULT_ENEMY_FLEE (7).");
            APBossManager.Reset();

            // 3. Lindblum Disc 2 enters Map 1300 at SC 5598 and allows internal progression (5598 -> 5600 -> 5660 -> 5670)
            APEntranceManager.Reset();
            APEntranceManager.UnlockItem("Progressive Lindblum Pass");
            APEntranceManager.UnlockItem("Progressive Lindblum Pass");
            if (!APEntranceManager.TryGetMultiEraTownConfig(1300, out string lindTown, out TownEraOption[] lindOpts, out _)
                || lindTown != "Lindblum"
                || lindOpts.Length != 2
                || lindOpts[1].EntryMapNo != 1300
                || lindOpts[1].ScenarioCounter != 5598)
            {
                throw new Exception("Expected Disc 2 Occupied Lindblum to enter Map 1300 at ScenarioCounter=5598.");
            }
            if (APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Lindblum", 5598))
                throw new Exception("Expected Lindblum Disc 2 (SC=5598) not to pin ScenarioCounter across room transitions.");
            APEntranceManager.Reset();

            // 4. Alexandria Disc 2 pre-arms escape timer across Maps 1200..1227 starting at SC 5000 (field & battle modes)
            if (!APEntranceManager.ShouldRefreshAlexandriaDisc2Timer(1, 1201, 5030, false, 0f))
                throw new Exception("Expected ShouldRefreshAlexandriaDisc2Timer == true to pre-arm timer on Map 1201 at SC 5030.");
            if (!APEntranceManager.ShouldRefreshAlexandriaDisc2Timer(1, 1212, 5050, false, 0f))
                throw new Exception("Expected ShouldRefreshAlexandriaDisc2Timer == true to pre-arm timer on Map 1212 at SC 5050.");
            if (!APEntranceManager.ShouldRefreshAlexandriaDisc2Timer(2, 1205, 5030, false, 0f))
                throw new Exception("Expected ShouldRefreshAlexandriaDisc2Timer == true during battles in Maps 1200..1227.");
            if (APEntranceManager.ShouldRefreshAlexandriaDisc2Timer(1, 1205, 5090, false, 0f))
                throw new Exception("Expected ShouldRefreshAlexandriaDisc2Timer == false once SC >= 5090.");
            if (APEntranceManager.ShouldRefreshAlexandriaDisc2Timer(3, 1205, 5030, false, 0f))
                throw new Exception("Expected ShouldRefreshAlexandriaDisc2Timer == false on World Map.");

        }

        // Test 76: BUG-063 Griffin (Battle 342) tracking, battle ID fallback resolution, and 19910000 card guard
        [TestCase(5, "[TEST 76] BUG-063 Griffin (Battle 342) tracking, battle ID resolution & card reward")]
        public static void Test76_GriffinTrackingAndCardCheck()
        {
            try
            {
                APBossManager.Reset();
                APLocationInterceptor.ResetHistory();

                // 1. ResolveBattleId prefers whichever index matches a registered boss check
                if (APBossManager.ResolveBattleId(342, 0) != 342
                    || APBossManager.ResolveBattleId(-1, 342) != 342
                    || APBossManager.ResolveBattleId(999, 342) != 342)
                {
                    throw new Exception("APBossManager.ResolveBattleId failed to resolve Griffin Battle 342.");
                }

                APBossManager.SyncFromSlotData(new Dictionary<string, object> { { "boss_sanity", 1 }, { "superboss_checks", 1 } });

                // 2. When randomize_card_pickups=0, beating Griffin tracks Boss 342 (79000342) without falsely checking card 19910000
                APLocationInterceptor.SyncFromSlotData(new Dictionary<string, object> { { "randomize_card_pickups", 0 } });
                if (APBossManager.EvaluateAndDispatchBossBattle(342, APBossManager.BtlResultDefeat, 910))
                    throw new Exception("Griffin defeat must NOT track Boss 342.");
                if (!APBossManager.EvaluateAndDispatchBossBattle(342, APBossManager.BtlResultVictory, 910))
                    throw new Exception("Griffin victory after prior defeat must track Boss 342.");
                if (!APLocationInterceptor.IsLocationChecked(APBossManager.GetBossLocationId(342)))
                    throw new Exception("Expected 79000342 (Griffin) to be checked.");
                if (APLocationInterceptor.IsLocationChecked(19910000L))
                    throw new Exception("Griffin card check 19910000 must NOT be auto-checked when randomize_card_pickups=0.");

                // 3. When randomize_card_pickups=1 and superboss_checks=0, Griffin card 19910000 must NOT be dispatched
                APBossManager.Reset();
                APLocationInterceptor.ResetHistory();
                APBossManager.SyncFromSlotData(new Dictionary<string, object> { { "boss_sanity", 0 }, { "superboss_checks", 0 } });
                APLocationInterceptor.SyncFromSlotData(new Dictionary<string, object> { { "randomize_card_pickups", 1 }, { "superboss_checks", 0 } });
                APBossManager.EvaluateAndDispatchBossBattle(342, APBossManager.BtlResultVictory, 910);
                if (APLocationInterceptor.IsLocationChecked(19910000L))
                    throw new Exception("Griffin card check 19910000 must NOT be auto-checked when superboss_checks=0.");

                // 4. When randomize_card_pickups=1 and superboss_checks=1, beating Griffin guarantees card check 19910000 (even at 100 card cap)
                APBossManager.Reset();
                APLocationInterceptor.ResetHistory();
                APBossManager.SyncFromSlotData(new Dictionary<string, object> { { "superboss_checks", 1 } });
                APLocationInterceptor.SyncFromSlotData(new Dictionary<string, object> { { "randomize_card_pickups", 1 }, { "superboss_checks", 1 } });
                if (!APBossManager.EvaluateAndDispatchBossBattle(342, APBossManager.BtlResultVictory, 910))
                    throw new Exception("Expected Griffin victory to track.");
                if (!APLocationInterceptor.IsLocationChecked(19910000L))
                    throw new Exception("Expected Griffin card check 19910000 to be checked when randomize_card_pickups=1 and superboss_checks=1.");
            }
            finally
            {
                APBossManager.Reset();
                APLocationInterceptor.ResetHistory();
                APLocationInterceptor.ResetRandomizationOptions();
            }
        }

        // Test 80: Progressive Stellazzio Coins, Ophiuchus gating & receiver unlock
        [TestCase(6, "[TEST 80] APStellazzioManager progression, Ophiuchus gating & receiver unlock")]
        public static void Test80_ProgressiveStellazzioAndOphiuchusGating()
        {
            try
            {
                APStellazzioManager.Reset();
                APSaveManager.OnNewGame();

                // 1. Slot data sync & reset session state
                APStellazzioManager.SyncFromSlotData(new Dictionary<string, object> { { "stellazzio_side_quest", 1 } });
                if (!APStellazzioManager.StellazzioSideQuestEnabled)
                    throw new Exception("APStellazzioManager.SyncFromSlotData failed to enable StellazzioSideQuestEnabled.");

                // 2. Coin names & game IDs (1..13 -> Aries..Ophiuchus / 304..316)
                if (APStellazzioManager.GetCoinName(1) != "Aries"
                    || APStellazzioManager.GetCoinGameItemId(1) != 304
                    || APStellazzioManager.GetCoinName(12) != "Pisces"
                    || APStellazzioManager.GetCoinGameItemId(12) != 315
                    || APStellazzioManager.GetCoinName(13) != "Ophiuchus"
                    || APStellazzioManager.GetCoinGameItemId(13) != 316
                    || APStellazzioManager.GetCoinGameItemId(0) != -1
                    || APStellazzioManager.GetCoinGameItemId(14) != -1)
                {
                    throw new Exception("APStellazzioManager coin name/game ID mapping mismatch.");
                }

                // 3. Receiver unlock identification
                if (!APReceiver.TryGetStellazzioUnlock(191022L, "")
                    || !APReceiver.TryGetStellazzioUnlock(0, "Progressive Stellazzio")
                    || APReceiver.TryGetStellazzioUnlock(191021L, "Progressive Chocograph"))
                {
                    throw new Exception("APReceiver.TryGetStellazzioUnlock failed item identification.");
                }

                // 4. ShouldHoldOphiuchus gating matrix
                if (APStellazzioManager.ShouldHoldOphiuchus(12, true, true, false)
                    || APStellazzioManager.ShouldHoldOphiuchus(13, false, true, false)
                    || APStellazzioManager.ShouldHoldOphiuchus(13, true, false, false)
                    || APStellazzioManager.ShouldHoldOphiuchus(13, true, true, true)
                    || !APStellazzioManager.ShouldHoldOphiuchus(13, true, true, false))
                {
                    throw new Exception("APStellazzioManager.ShouldHoldOphiuchus gating matrix failed.");
                }

                // 5. gEventGlobal bit checks and checked-location fallbacks
                byte[] globals = new byte[960];
                if (APStellazzioManager.IsRobeOfLordsClaimed(globals, false)
                    || APStellazzioManager.IsQuansCaveOphiuchusClaimed(globals, false)
                    || APStellazzioManager.IsHammerClaimed(globals, false))
                {
                    throw new Exception("Claimed flags must be false when gEventGlobal bits and location checks are clear.");
                }

                globals[APStellazzioManager.StellaRewardsGlobalByteOffset] = APStellazzioManager.RobeOfLordsBitMask;
                globals[APStellazzioManager.QuansOphiuchusGlobalByteOffset] = APStellazzioManager.QuansOphiuchusBitMask;
                if (!APStellazzioManager.IsRobeOfLordsClaimed(globals, false)
                    || !APStellazzioManager.IsQuansCaveOphiuchusClaimed(globals, false)
                    || APStellazzioManager.IsHammerClaimed(globals, false))
                {
                    throw new Exception("gEventGlobal Robe/Quan's Cave bit detection failed.");
                }

                globals[APStellazzioManager.StellaRewardsGlobalByteOffset] |= APStellazzioManager.HammerBitMask;
                if (!APStellazzioManager.IsHammerClaimed(globals, false))
                    throw new Exception("gEventGlobal Hammer bit detection failed.");

                if (!APStellazzioManager.IsRobeOfLordsClaimed(null, true)
                    || !APStellazzioManager.IsQuansCaveOphiuchusClaimed(null, true)
                    || !APStellazzioManager.IsHammerClaimed(null, true))
                {
                    throw new Exception("Checked-location fallback for Stellazzio flags failed.");
                }

                // 6. UnlockNextCoin increments and clamps at 13, and ResetSessionState preserves slot_data toggle
                for (int i = 1; i <= 14; i++)
                {
                    int c = APStellazzioManager.UnlockNextCoin(out string name, out _);
                    int expectedCount = Math.Min(13, i);
                    string expectedName = APStellazzioManager.GetCoinName(expectedCount);
                    if (c != expectedCount || name != expectedName)
                        throw new Exception($"UnlockNextCoin step {i} expected {expectedCount}/{expectedName}, got {c}/{name}.");
                }

                APStellazzioManager.ResetSessionState();
                if (APStellazzioManager.ProgressiveStellazzioCount != 0 || !APStellazzioManager.StellazzioSideQuestEnabled)
                    throw new Exception("ResetSessionState must clear count while preserving StellazzioSideQuestEnabled.");
            }
            finally
            {
                APStellazzioManager.Reset();
                APSaveManager.OnNewGame();
            }
        }

        // Test 81: Morrid's Rare Coffee Side Quest (APCoffeeManager)
        [TestCase(6, "[TEST 81] APCoffeeManager progression, slot 285 collision safety & region bucket")]
        public static void Test81_MorridRareCoffeeSideQuest()
        {
            try
            {
                APCoffeeManager.Reset();
                APSaveManager.OnNewGame();

                // 1. Slot data sync
                APCoffeeManager.SyncFromSlotData(new Dictionary<string, object> { { "coffee_side_quest", 1 } });
                if (!APCoffeeManager.CoffeeSideQuestEnabled)
                    throw new Exception("APCoffeeManager.SyncFromSlotData failed to enable CoffeeSideQuestEnabled.");

                // 2. Coffee names & game IDs (1..3 -> Moccha/Kirman/Burman / 285..287)
                if (APCoffeeManager.GetCoffeeName(1) != "Moccha Coffee"
                    || APCoffeeManager.GetCoffeeGameItemId(1) != 285
                    || APCoffeeManager.GetCoffeeName(2) != "Kirman Coffee"
                    || APCoffeeManager.GetCoffeeGameItemId(2) != 286
                    || APCoffeeManager.GetCoffeeName(3) != "Burman Coffee"
                    || APCoffeeManager.GetCoffeeGameItemId(3) != 287
                    || APCoffeeManager.GetCoffeeGameItemId(0) != -1
                    || APCoffeeManager.GetCoffeeGameItemId(4) != -1)
                {
                    throw new Exception("APCoffeeManager coffee name/game ID mapping mismatch.");
                }

                // 3. Receiver unlock identification
                if (!APReceiver.TryGetCoffeeUnlock(191023L, "")
                    || !APReceiver.TryGetCoffeeUnlock(0, "Progressive Rare Coffee")
                    || APReceiver.TryGetCoffeeUnlock(191022L, "Progressive Stellazzio"))
                {
                    throw new Exception("APReceiver.TryGetCoffeeUnlock failed item identification.");
                }

                // 4. Observatory Mountain map detection & region bucket parity (455..457 -> Dali)
                if (APCoffeeManager.IsObservatoryMountainMap(454)
                    || !APCoffeeManager.IsObservatoryMountainMap(455)
                    || !APCoffeeManager.IsObservatoryMountainMap(456)
                    || !APCoffeeManager.IsObservatoryMountainMap(457)
                    || APCoffeeManager.IsObservatoryMountainMap(458))
                {
                    throw new Exception("APCoffeeManager.IsObservatoryMountainMap boundary check failed.");
                }

                if (APEntranceManager.GetFieldRegionBucket(455) != "Dali"
                    || APEntranceManager.GetFieldRegionBucket(456) != "Dali"
                    || APEntranceManager.GetFieldRegionBucket(457) != "Dali")
                {
                    throw new Exception("APEntranceManager.GetFieldRegionBucket(455..457) must map to 'Dali'.");
                }

                // 5. ShouldArmMorridTurnIn matrix
                if (APCoffeeManager.ShouldArmMorridTurnIn(0, 3, false)
                    || APCoffeeManager.ShouldArmMorridTurnIn(457, 2, false)
                    || APCoffeeManager.ShouldArmMorridTurnIn(457, 3, true)
                    || !APCoffeeManager.ShouldArmMorridTurnIn(455, 3, false)
                    || !APCoffeeManager.ShouldArmMorridTurnIn(457, 3, false))
                {
                    throw new Exception("APCoffeeManager.ShouldArmMorridTurnIn matrix failed.");
                }

                // 6. ShouldHoldCoffeeSlot matrix (285 Evil Forest Pass collision safety)
                if (APCoffeeManager.ShouldHoldCoffeeSlot(285, false, false)
                    || !APCoffeeManager.ShouldHoldCoffeeSlot(285, false, true)
                    || !APCoffeeManager.ShouldHoldCoffeeSlot(285, true, false)
                    || !APCoffeeManager.ShouldHoldCoffeeSlot(285, true, true)
                    || APCoffeeManager.ShouldHoldCoffeeSlot(286, false, true)
                    || !APCoffeeManager.ShouldHoldCoffeeSlot(286, true, false)
                    || APCoffeeManager.ShouldHoldCoffeeSlot(287, false, true)
                    || !APCoffeeManager.ShouldHoldCoffeeSlot(287, true, false))
                {
                    throw new Exception("APCoffeeManager.ShouldHoldCoffeeSlot matrix failed.");
                }

                // 7. IsTurnInConsumed matrix
                if (APCoffeeManager.IsTurnInConsumed(false, 457, false, false, false, false)
                    || APCoffeeManager.IsTurnInConsumed(true, 0, false, false, false, false)
                    || APCoffeeManager.IsTurnInConsumed(true, 457, true, false, false, false)
                    || APCoffeeManager.IsTurnInConsumed(true, 457, false, true, false, false)
                    || APCoffeeManager.IsTurnInConsumed(true, 457, false, false, true, false)
                    || APCoffeeManager.IsTurnInConsumed(true, 457, false, false, false, true)
                    || !APCoffeeManager.IsTurnInConsumed(true, 457, false, false, false, false))
                {
                    throw new Exception("APCoffeeManager.IsTurnInConsumed matrix failed.");
                }

                // 8. UnlockNextCoffee increments and clamps at 3, and ResetSessionState preserves slot_data toggle
                for (int i = 1; i <= 5; i++)
                {
                    int c = APCoffeeManager.UnlockNextCoffee(out string name, out bool ready);
                    int expectedCount = Math.Min(3, i);
                    string expectedName = APCoffeeManager.GetCoffeeName(expectedCount);
                    bool expectedReady = expectedCount >= 3;
                    if (c != expectedCount || name != expectedName || ready != expectedReady)
                        throw new Exception($"UnlockNextCoffee step {i} expected {expectedCount}/{expectedName}/{expectedReady}, got {c}/{name}/{ready}.");
                }

                APCoffeeManager.ResetSessionState();
                if (APCoffeeManager.ProgressiveRareCoffeeCount != 0 || !APCoffeeManager.CoffeeSideQuestEnabled)
                    throw new Exception("ResetSessionState must clear count while preserving CoffeeSideQuestEnabled.");
            }
            finally
            {
                APCoffeeManager.Reset();
                APSaveManager.OnNewGame();
            }
        }

    }
}
