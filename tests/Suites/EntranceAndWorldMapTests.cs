using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Memoria.Archipelago;
using Memoria.Data;

namespace Memoria.Archipelago.Tests.Suites
{
    [TestSuite(5, "Entrances & World Map")]
    public static class EntranceAndWorldMapTests
    {
        // Test 11: APEntranceManager Gate Registration & Map Lookup
        [TestCase(1, "[TEST 11] APEntranceManager gate registration & lookup")]
        public static void Test11_GateRegistrationAndLookup()
        {
            APEntranceManager.Reset();

            if (APEntranceManager.RegisteredGateCount < 20)
            {
                throw new Exception($"Expected at least 20 registered gates, got {APEntranceManager.RegisteredGateCount}");
            }

            GateInfo alexGate;
            if (!APEntranceManager.IsGated(100, out alexGate) || alexGate.LocationName != "Alexandria" || alexGate.RequiredItemName != "Progressive Alexandria Pass")
            {
                throw new Exception("Map 100 (Alexandria) failed gate lookup.");
            }

            GateInfo gizGate;
            if (!APEntranceManager.IsGated(700, out gizGate) || gizGate.LocationName != "Gizamaluke's Grotto" || gizGate.RequiredItemName != "Gizamaluke Bell")
            {
                throw new Exception("Map 700 (Gizamaluke) failed gate lookup.");
            }

            GateInfo worldGate;
            if (APEntranceManager.IsGated(9000, out worldGate))
            {
                throw new Exception("Map 9000 (World Map) should NOT be gated.");
            }

        }

        // Test 12: APEntranceManager Access Evaluation & Dynamic Unlocking
        [TestCase(2, "[TEST 12] APEntranceManager access evaluation & dynamic unlocking")]
        public static void Test12_GateAccessEvaluationAndUnlocking()
        {
            APEntranceManager.Reset();

            GateInfo gate;
            APEntranceManager.IsGated(100, out gate);

            // Initial state: locked
            if (APEntranceManager.HasAccess(gate))
            {
                throw new Exception("Gate for Alexandria should be locked initially.");
            }

            // Unlock primary item
            APEntranceManager.UnlockItem("Progressive Alexandria Pass");
            if (!APEntranceManager.HasAccess(gate))
            {
                throw new Exception("Gate for Alexandria should be unlocked after granting 'Progressive Alexandria Pass'.");
            }

            // Revoke item
            APEntranceManager.LockItem("Progressive Alexandria Pass");
            if (APEntranceManager.HasAccess(gate))
            {
                throw new Exception("Gate for Alexandria should be locked again after revoking item.");
            }

        }

        // Test 13: APEntranceManager Alternative Item & Bypass Rules
        [TestCase(3, "[TEST 13] APEntranceManager alternative items & bypass mode")]
        public static void Test13_AlternativeItemsAndBypassMode()
        {
            APEntranceManager.Reset();

            GateInfo gizGate;
            APEntranceManager.IsGated(700, out gizGate);

            // Initial: locked
            if (APEntranceManager.HasAccess(gizGate))
                throw new Exception("Gizamaluke should be locked initially.");

            // Protection Bell alone should NOT unlock Gizamaluke (now strictly Gizamaluke Bell)
            APEntranceManager.UnlockItem("Protection Bell");
            if (APEntranceManager.HasAccess(gizGate))
                throw new Exception("Gizamaluke should NOT be unlocked by 'Protection Bell' alone.");

            APEntranceManager.LockItem("Protection Bell");

            APEntranceManager.UnlockItem("Gizamaluke Bell");
            if (!APEntranceManager.HasAccess(gizGate))
                throw new Exception("Gizamaluke should be unlocked by 'Gizamaluke Bell'.");

            APEntranceManager.LockItem("Gizamaluke Bell");

            // Test global bypass mode
            APEntranceManager.BypassGates = true;
            if (!APEntranceManager.HasAccess(gizGate))
                throw new Exception("Gizamaluke should be accessible when BypassGates is enabled.");

            APEntranceManager.BypassGates = false;
            if (APEntranceManager.HasAccess(gizGate))
                throw new Exception("Gizamaluke should be locked again when BypassGates is disabled.");

        }

        // Test 14: APEntranceManager FilterFrameResult Logic
        [TestCase(4, "[TEST 14] APEntranceManager FilterFrameResult frame filtering")]
        public static void Test14_FilterFrameResult()
        {
            APEntranceManager.Reset();

            // Non-transition results (e.g. 0, 1, 2) pass through untouched
            if (APEntranceManager.FilterFrameResult(0) != 0)
                throw new Exception("Result 0 was modified by FilterFrameResult.");
            if (APEntranceManager.FilterFrameResult(1) != 1)
                throw new Exception("Result 1 was modified by FilterFrameResult.");

            // Offline harness: since Unity world map singleton isn't active, FilterFrameResult returns 4 safely
            int result = APEntranceManager.FilterFrameResult(4);
            if (result != 4)
                throw new Exception($"Expected passthrough 4 in offline harness, got {result}");

        }

        // Test 21: Disc 4 World Map ScenarioCounter restoration & Aerial Memoria Portal Trigger
        [TestCase(5, "[TEST 21] Disc 4 World Map ScenarioCounter & Memoria aerial trigger")]
        public static void Test21_Disc4WorldMapScenarioAndMemoriaPortal()
        {

            if (APEntranceManager.GetDisc4WorldScenarioCounter(100) != 11090)
                throw new Exception("Expected Disc 1 ScenarioCounter 100 to restore to 11090.");
            if (APEntranceManager.GetDisc4WorldScenarioCounter(11090) != 11090)
                throw new Exception("Expected ScenarioCounter 11090 to stay 11090.");
            if (APEntranceManager.GetDisc4WorldScenarioCounter(11615) != 11615)
                throw new Exception("Expected ScenarioCounter 11615 to stay 11615.");

            if (!APEntranceManager.IsFlyingVehicleControl(6) || !APEntranceManager.IsFlyingVehicleControl(8) || !APEntranceManager.IsFlyingVehicleControl(9))
                throw new Exception("Expected control IDs 6, 8, 9 to be recognized as flying vehicles.");
            if (APEntranceManager.IsFlyingVehicleControl(0) || APEntranceManager.IsFlyingVehicleControl(5) || APEntranceManager.IsFlyingVehicleControl(7))
                throw new Exception("Expected control IDs 0, 5, 7 NOT to be treated as flying vehicles.");

            var portal = APEntranceManager.MemoriaPortalWorldPos;
            if (!APEntranceManager.IsWithinMemoriaPortal(new UnityEngine.Vector3(portal.x + 5f, portal.y, portal.z - 5f), portal))
                throw new Exception("Expected airborne position inside portal radius to match.");
            if (APEntranceManager.IsWithinMemoriaPortal(new UnityEngine.Vector3(portal.x, 12f, portal.z), portal))
                throw new Exception("Expected low ground position below Iifa Tree canopy NOT to trigger Memoria.");
            if (APEntranceManager.IsWithinMemoriaPortal(new UnityEngine.Vector3(portal.x + 30f, portal.y, portal.z), portal))
                throw new Exception("Expected far horizontal position NOT to trigger Memoria.");

            APEntranceManager.Reset();
            GateInfo memoriaGate;
            if (!APEntranceManager.IsGated(2900, out memoriaGate))
                throw new Exception("Expected Map 2900 (Memoria) to have a registered gate.");
            if (APEntranceManager.HasAccess(memoriaGate))
                throw new Exception("Expected Memoria (2900) to be locked initially.");
            APEntranceManager.UnlockItem("Memoria Shard");
            if (!APEntranceManager.HasAccess(memoriaGate))
                throw new Exception("Expected Memoria (2900) to unlock with Memoria Shard.");
            APEntranceManager.Reset();

        }

        // Test 22: Unblocked WorldDisc1 + Memoria Environment & Alexandria-only Return Filter
        [TestCase(6, "[TEST 22] Unblocked WorldDisc1 rules & Alexandria return filter")]
        public static void Test22_UnblockedWorldDisc1AndAlexandriaReturn()
        {

            if (APEntranceManager.UnblockedWorldEnvironmentRules.Length != 4
                || Array.IndexOf(APEntranceManager.UnblockedWorldEnvironmentRules, "Disc4 [Condition=false]") < 0
                || Array.IndexOf(APEntranceManager.UnblockedWorldEnvironmentRules, "Effect Memoria [Condition=true]") < 0
                || Array.IndexOf(APEntranceManager.UnblockedWorldEnvironmentRules, "Place Cleyra [Condition=true]") < 0
                || Array.IndexOf(APEntranceManager.UnblockedWorldEnvironmentRules, "Effect SandStorm [Condition=false]") < 0)
            {
                throw new Exception("UnblockedWorldEnvironmentRules is missing required Disc4/Memoria/Cleyra overrides.");
            }

            // Exiting Quan's Cave (1950) or Memoria (2900) calls WorldMap(9008), which must NOT teleport the player to Alexandria
            if (APEntranceManager.ShouldReturnOutsideAlexandria(1950, AlexandriaEra.None))
                throw new Exception("Quan's Cave (Map 1950) must NOT trigger Alexandria return warp.");
            if (APEntranceManager.ShouldReturnOutsideAlexandria(2900, AlexandriaEra.None))
                throw new Exception("Memoria (Map 2900) must NOT trigger Alexandria return warp.");

            // Exiting Alexandria (100, 1856, 2450) or active AlexandriaEra SHOULD return outside Alexandria
            if (!APEntranceManager.ShouldReturnOutsideAlexandria(2450, AlexandriaEra.None))
                throw new Exception("Disc 4 Alexandria (Map 2450) SHOULD trigger Alexandria return warp.");
            if (!APEntranceManager.ShouldReturnOutsideAlexandria(100, AlexandriaEra.Disc1Kingdom))
                throw new Exception("Disc 1 Alexandria (Map 100) SHOULD trigger Alexandria return warp.");
            if (!APEntranceManager.ShouldReturnOutsideAlexandria(0, AlexandriaEra.Disc1Kingdom))
                throw new Exception("Active AlexandriaEra.Disc1Kingdom SHOULD trigger Alexandria return warp.");

            // Exiting Memoria (2901) or piloting Invincible (transport 9) MUST preserve World Map 9008 (World_Invincible)
            if (!APEntranceManager.ShouldKeepWorld9008(2901, 9))
                throw new Exception("Memoria exit (Map 2901, transport 9) must keep World Map 9008.");
            if (!APEntranceManager.ShouldKeepWorld9008(2901, 6))
                throw new Exception("Memoria exit (Map 2901) must keep World Map 9008 regardless of prior transport.");
            if (!APEntranceManager.ShouldKeepWorld9008(1950, 9))
                throw new Exception("Invincible (transport 9) must keep World Map 9008.");
            if (APEntranceManager.ShouldKeepWorld9008(1950, 0) || APEntranceManager.ShouldKeepWorld9008(2450, 0))
                throw new Exception("On-foot non-Memoria/non-Invincible exits should remap 9008 -> 9003.");

        }

        // Test 23: Pre-Alexandria ScenarioCounter Restoration & XZ Chocobo Overlap Check
        [TestCase(7, "[TEST 23] Alexandria exit ScenarioCounter preservation & XZ overlap check")]
        public static void Test23_AlexandriaExitScenarioAndXZOverlap()
        {

            if (APEntranceManager.GetRestoredWorldScenarioCounter(11615, 9008) != 11615)
                throw new Exception("Post-Memoria ScenarioCounter 11615 on World Map 9008 must be preserved.");
            if (APEntranceManager.GetRestoredWorldScenarioCounter(11615, 9003) != 11615)
                throw new Exception("Post-Memoria ScenarioCounter 11615 on World Map 9003 must be preserved.");
            if (APEntranceManager.GetRestoredWorldScenarioCounter(100, 9008) != 11100)
                throw new Exception("Disc 1 ScenarioCounter 100 returning to 9008 must clamp to 11100.");
            if (APEntranceManager.GetRestoredWorldScenarioCounter(100, 9003) != 11090)
                throw new Exception("Disc 1 ScenarioCounter 100 returning to 9003 must clamp to 11090.");

            // Reproduces 13:03:49 F7 state: Zidane at Y=26.8 directly above Gold Chocobo at Y=9.5 (dy=17.3)
            var playerAirPos = new UnityEngine.Vector3(818.5f, 26.8f, -693.2f);
            var chocoGroundPos = new UnityEngine.Vector3(819.8f, 9.5f, -694.8f);
            if (!APEntranceManager.IsHorizontallyWithinDistance(chocoGroundPos, playerAirPos, 10f))
                throw new Exception("Horizontally overlapping Chocobo below player (dy=17.3) must still be detected.");

            var farChocoPos = new UnityEngine.Vector3(850.0f, 26.8f, -693.2f);
            if (APEntranceManager.IsHorizontallyWithinDistance(farChocoPos, playerAirPos, 10f))
                throw new Exception("Distant Chocobo (> 10 units horizontally) must not trigger overlap separation.");

            if (APEntranceManager.DefaultWorldReturnAbsPos.x < 1200f)
                throw new Exception("DefaultWorldReturnAbsPos must hold true Gaia absolute coordinates.");

            if (!APEntranceManager.IsEvilForestWorldTrigger(192, 0)
                || !APEntranceManager.IsEvilForestWorldTrigger(92, 0)
                || !APEntranceManager.IsEvilForestWorldTrigger(100, 92)
                || !APEntranceManager.IsEvilForestWorldTrigger(101, 0))
                throw new Exception("IsEvilForestWorldTrigger must detect both Disc 4 petrified (92/192) and early-disc (1/101) triggers.");

            if (APEntranceManager.IsEvilForestWorldTrigger(193, 0)
                || APEntranceManager.IsEvilForestWorldTrigger(100, 39))
                throw new Exception("IsEvilForestWorldTrigger must NOT trigger on Cleyra (193) or unrelated mapvars.");

            if (!APEntranceManager.IsEvilForestFieldMap(206) || !APEntranceManager.IsEvilForestFieldMap(262) || APEntranceManager.IsEvilForestFieldMap(300))
                throw new Exception("IsEvilForestFieldMap range mismatch.");

            if (APEntranceManager.EvilForestStartMapNo != 201 || APEntranceManager.EvilForestStartScenarioCounter != 1900)
                throw new Exception("Evil Forest must start at Map 201 with ScenarioCounter 1900.");

            if (!APEntranceManager.IsAlexandriaFieldMap(69) || !APEntranceManager.IsAlexandriaFieldMap(100))
                throw new Exception("IsAlexandriaFieldMap must include Disc 1 Escape (Map 69) and Disc 1 Town (Map 100).");

            if (!APEntranceManager.ShouldInterceptAlexandriaEscapeToEvilForest(69, 209, AlexandriaEra.Disc1Kingdom)
                || !APEntranceManager.ShouldInterceptAlexandriaEscapeToEvilForest(69, 209, AlexandriaEra.None)
                || !APEntranceManager.ShouldInterceptAlexandriaEscapeToEvilForest(163, 200, AlexandriaEra.Disc1Kingdom))
                throw new Exception("Alexandria Escape -> Evil Forest transition (Bomb/Steiner Map 69 -> Map 209) must intercept back to World Map.");

            if (APEntranceManager.ShouldInterceptAlexandriaEscapeToEvilForest(206, 250, AlexandriaEra.None)
                || APEntranceManager.ShouldInterceptAlexandriaEscapeToEvilForest(0, 201, AlexandriaEra.None))
                throw new Exception("Direct Evil Forest traversal (206 -> 250) or World Map entry (0 -> 201) must NOT intercept.");

            // Regression: Evil Forest's Vivi cutscene hops 204 -> 153 (A. Castle/Hallway) -> 204; must not be treated as an Alexandria escape
            if (APEntranceManager.ShouldInterceptAlexandriaEscapeToEvilForest(153, 204, AlexandriaEra.None, true)
                || APEntranceManager.ShouldInterceptAlexandriaEscapeToEvilForest(153, 204, AlexandriaEra.Disc1Kingdom, true))
                throw new Exception("Evil Forest session hop 153 -> 204 must NOT intercept.");
            if (!APEntranceManager.ShouldInterceptAlexandriaEscapeToEvilForest(153, 204, AlexandriaEra.None, false))
                throw new Exception("Without an Evil Forest session, 153 -> 204 is still an Alexandria escape and must intercept.");

        }

        [TestCase(8, "[TEST 24] Field Auditor map list & FMV blacklist")]
        public static void Test24_FieldAuditorMapListAndFmvBlacklist()
        {
            var allMaps = APLocationMapper.GetAllUniqueMapIds();
            if (allMaps == null || allMaps.Count < 800)
                throw new Exception($"Expected 800+ field maps from GetAllUniqueMapIds(), got {allMaps?.Count ?? 0}");

            // Verify sorted and unique
            for (int i = 1; i < allMaps.Count; i++)
            {
                if (allMaps[i] <= allMaps[i - 1])
                    throw new Exception($"GetAllUniqueMapIds() not strictly sorted/unique at index {i}: {allMaps[i - 1]} >= {allMaps[i]}");
            }

            // Verify FMV blacklist skips video-only maps and keeps playable maps
            if (!APEngineTracer.IsBlacklistedFmvMap(70)
                || !APEngineTracer.IsBlacklistedFmvMap(209)
                || !APEngineTracer.IsBlacklistedFmvMap(1661)
                || !APEngineTracer.IsBlacklistedFmvMap(2929)
                || !APEngineTracer.IsBlacklistedFmvMap(3000))
                throw new Exception("Expected pure FMV/ending maps (70, 209, 1661, 2929, 3000) to be blacklisted.");

            if (APEngineTracer.IsBlacklistedFmvMap(50)
                || APEntranceManager.IsAlexandriaFieldMap(100) && APEngineTracer.IsBlacklistedFmvMap(100)
                || APEngineTracer.IsBlacklistedFmvMap(208)
                || APEntranceManager.IsEvilForestFieldMap(262) && APEngineTracer.IsBlacklistedFmvMap(262)
                || APEngineTracer.IsBlacklistedFmvMap(2800)
                || APEngineTracer.IsBlacklistedFmvMap(3100))
                throw new Exception("Playable field maps must NOT be blacklisted as pure FMV maps.");

            if (APEngineTracer.IsFieldAuditRunning)
                throw new Exception("IsFieldAuditRunning should be false initially.");

        }

        // Test 36: Sealed dungeon internal transitions do not reset ScenarioCounter
        [TestCase(9, "[TEST 36] Sealed dungeon ScenarioCounter progression preservation")]
        public static void Test36_SealedDungeonScenarioPreservation()
        {

            if (!APEntranceManager.IsSealedDungeonName("Ice Cavern")
                || !APEntranceManager.IsSealedDungeonName("Cleyra")
                || !APEntranceManager.IsSealedDungeonName("Fossil Roo")
                || !APEntranceManager.IsSealedDungeonName("Iifa Tree"))
            {
                throw new Exception("Expected all sealed dungeons to be recognized.");
            }

            if (APEntranceManager.IsSealedDungeonName("Alexandria")
                || APEntranceManager.IsSealedDungeonName("Lindblum")
                || APEntranceManager.IsSealedDungeonName(null))
            {
                throw new Exception("Towns or null should not be classified as sealed dungeons.");
            }

            if (APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Ice Cavern", 1990)
                || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Cleyra", 4100)
                || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Burmecia", 3700)
                || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Gizamaluke's Grotto", 3500)
                || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Fossil Roo", 5600)
                || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Iifa Tree", 6690)
                || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Iifa Tree", 6890)
                || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Desert Palace", 9790)
                || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Oeilvert", 7600))
            {
                throw new Exception("Story dungeons must not pin ScenarioCounter on internal room transitions.");
            }

            // Verify GetDungeonEntryScenarioCounter table for all single-era story dungeons & Memoria
            if (APEntranceManager.GetDungeonEntryScenarioCounter(701) != 3500
                || APEntranceManager.GetDungeonEntryScenarioCounter(750) != 3700
                || APEntranceManager.GetDungeonEntryScenarioCounter(800) != 3900
                || APEntranceManager.GetDungeonEntryScenarioCounter(854) != 3900
                || APEntranceManager.GetDungeonEntryScenarioCounter(1000) != 4100
                || APEntranceManager.GetDungeonEntryScenarioCounter(1270) != 5000
                || APEntranceManager.GetDungeonEntryScenarioCounter(1422) != 5600
                || APEntranceManager.GetDungeonEntryScenarioCounter(1425) != 5600
                || APEntranceManager.GetDungeonEntryScenarioCounter(1500) != 6260
                || APEntranceManager.GetDungeonEntryScenarioCounter(1550) != 6260
                || APEntranceManager.GetDungeonEntryScenarioCounter(1650) != 6690
                || APEntranceManager.GetDungeonEntryScenarioCounter(2200) != 9820
                || APEntranceManager.GetDungeonEntryScenarioCounter(2212) != 9820
                || APEntranceManager.GetDungeonEntryScenarioCounter(2250) != 9715
                || APEntranceManager.GetDungeonEntryScenarioCounter(2300) < 11090
                || APEntranceManager.GetDungeonEntryScenarioCounter(2305) < 11090
                || APEntranceManager.GetDungeonEntryScenarioCounter(2350) != 9900
                || APEntranceManager.GetDungeonEntryScenarioCounter(2364) != 9900
                || APEntranceManager.GetDungeonEntryScenarioCounter(2500) != 10400
                || APEntranceManager.GetDungeonEntryScenarioCounter(2501) != 10400
                || APEntranceManager.GetDungeonEntryScenarioCounter(2550) != 10660
                || APEntranceManager.GetDungeonEntryScenarioCounter(2600) != 10800
                || APEntranceManager.GetDungeonEntryScenarioCounter(2700) != 10800
                || APEntranceManager.GetDungeonEntryScenarioCounter(2750) < 11090
                || APEntranceManager.GetDungeonEntryScenarioCounter(2900) < 11090)
            {
                throw new Exception("GetDungeonEntryScenarioCounter returned unexpected ScenarioCounter for story dungeon.");
            }

            // Verify Disc 4 World Map dungeon entrance redirects, silently disabled entrances, and gating
            if (APEntranceManager.ResolveWorldMapDungeonRedirect(312) != 312
                || APEntranceManager.ResolveWorldMapDungeonRedirect(707) != 707
                || APEntranceManager.ResolveWorldMapDungeonRedirect(2212) != 2212
                || APEntranceManager.ResolveWorldMapDungeonRedirect(2501) != 2500
                || APEntranceManager.ResolveWorldMapDungeonRedirect(1000) != 1000)
            {
                throw new Exception("ResolveWorldMapDungeonRedirect returned unexpected target map.");
            }

            foreach (int disabledMap in new[] { 311, 312, 707, 1425, 2212 })
            {
                if (!APEntranceManager.IsSilentlyDisabledWorldMapEntrance(disabledMap))
                    throw new Exception($"Expected World Map entrance {disabledMap} to be silently disabled.");
            }
            foreach (int activeMap in new[] { 300, 701, 1400, 1500, 1550, 1555, 1557, 2203, 2500, 2501 })
            {
                if (APEntranceManager.IsSilentlyDisabledWorldMapEntrance(activeMap))
                    throw new Exception($"Expected World Map entrance {activeMap} to remain enabled.");
            }

            if (APEntranceManager.IsGated(1550, out _) || APEntranceManager.IsGated(1555, out _) || APEntranceManager.IsGated(1557, out _))
                throw new Exception("Mountain Path (1550/1555/1557) must allow free World Map entry from both sides.");

            APEntranceManager.Reset();
            int cpBlocked = APEntranceManager.ResolveCondePetieBackDoorGateRedirect(1550, 1504, out int? cpEntranceOverride, out string cpMissing);
            if (cpBlocked != 1550 || cpEntranceOverride != 1 || cpMissing != "Conde Petie Pass")
                throw new Exception($"Conde Petie back door (1550 -> 1504) must redirect to Map 1550 (entrance 1) without Conde Petie Pass, got map={cpBlocked}, entrance={cpEntranceOverride}, missing='{cpMissing}'.");
            APEntranceManager.UnlockItem("Conde Petie Pass");
            if (APEntranceManager.ResolveCondePetieBackDoorGateRedirect(1550, 1504, out int? cpOpenOverride, out _) != 1504 || cpOpenOverride.HasValue)
                throw new Exception("Conde Petie back door (1550 -> 1504) must open once Conde Petie Pass is unlocked.");
            APEntranceManager.Reset();

            if (!APEntranceManager.IsGated(312, out GateInfo iceCavernNorthGate) || iceCavernNorthGate.RequiredItemName != "Water Mirror"
                || !APEntranceManager.IsGated(2212, out GateInfo dpEntranceGate) || dpEntranceGate.RequiredItemName != "Desert Palace Key"
                || !APEntranceManager.IsGated(2501, out GateInfo ipsenDisc4Gate) || ipsenDisc4Gate.RequiredItemName != "Ipsen Mirror")
            {
                throw new Exception("Ice Cavern North (312), Desert Palace (2212), and Ipsen's Castle (2501) World Map entrances must be gated.");
            }

            // Verify World Map trigger matching for Cleyra (radius around 904.5, -774.1), Desert Palace (38, 7), and Earth Shrine (36, 11)
            if (!APEntranceManager.IsHorizontallyWithinDistance(new UnityEngine.Vector3(904.5f, 6.2f, -774.1f), APEntranceManager.DefaultCleyraWorldAbsPos, APEntranceManager.CleyraWorldTriggerRadius)
                || APEntranceManager.IsHorizontallyWithinDistance(new UnityEngine.Vector3(925.3f, 3.2f, -774.2f), APEntranceManager.DefaultCleyraWorldAbsPos, APEntranceManager.CleyraWorldTriggerRadius)
                || !APEntranceManager.IsWorldMapCellMatch(1221.5f, -249.0f, APEntranceManager.DesertPalaceWorldCellX, APEntranceManager.DesertPalaceWorldCellY)
                || APEntranceManager.IsWorldMapCellMatch(1180f, -249.0f, APEntranceManager.DesertPalaceWorldCellX, APEntranceManager.DesertPalaceWorldCellY)
                || !APEntranceManager.IsWorldMapCellMatch(1168f, -368f, APEntranceManager.EarthShrineWorldCellX, APEntranceManager.EarthShrineWorldCellY)
                || APEntranceManager.IsWorldMapCellMatch(1130f, -368f, APEntranceManager.EarthShrineWorldCellX, APEntranceManager.EarthShrineWorldCellY))
            {
                throw new Exception("World map trigger check failed for Cleyra, Desert Palace, or Earth Shrine.");
            }

            if (APEntranceManager.ShouldInterceptCrossRegionStoryWarp(1205, 1150))
            {
                throw new Exception("Alexandria Disc 2 Zorn & Thorn cutscene return to Red Rose (1205 -> 1150) must not be intercepted.");
            }

            if (APEntranceManager.ShouldInterceptCrossRegionStoryWarp(1110, 1208))
            {
                throw new Exception("Cleyra -> Zorn & Thorn cutscene (1110 -> 1208) must not be intercepted.");
            }

            if (!APEntranceManager.ShouldInterceptCrossRegionStoryWarp(1150, 1208))
            {
                throw new Exception("Red Rose -> Alexandria Castle Rescue (1150 -> 1208) must be intercepted so Cleyra ends after Red Rose.");
            }

            if (!APEntranceManager.IsDesertPalaceFieldMap(2200)
                || !APEntranceManager.IsDesertPalaceFieldMap(2212)
                || APEntranceManager.IsDesertPalaceFieldMap(2250))
            {
                throw new Exception("IsDesertPalaceFieldMap failed.");
            }

            // Verify Desert Palace Bloodstone location mappings
            if (!APLocationMapper.TryGetLocationId(2213, 207, out long dp2213) || dp2213 != APLocationMapper.BaseLocationId + 2213010
                || !APLocationMapper.TryGetLocationId(2215, 199, out long dp2215) || dp2215 != APLocationMapper.BaseLocationId + 2215010
                || !APLocationMapper.TryGetLocationId(2216, 183, out long dp2216) || dp2216 != APLocationMapper.BaseLocationId + 2216010
                || !APLocationMapper.TryGetLocationId(2217, 96, out long dp2217) || dp2217 != APLocationMapper.BaseLocationId + 2217010
                || !APLocationMapper.TryGetLocationId(2221, 107, out long dp2221a) || dp2221a != APLocationMapper.BaseLocationId + 2221010
                || !APLocationMapper.TryGetLocationId(2221, 126, out long dp2221b) || dp2221b != APLocationMapper.BaseLocationId + 2221011)
            {
                throw new Exception("Desert Palace Bloodstone mappings in APLocationMapper failed.");
            }

            if (!APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2553, 2551))
            {
                throw new Exception("Earth Shrine post-boss transition to Water Shrine (2553 -> 2551) must be intercepted.");
            }

            if (!APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2222, 2211))
            {
                throw new Exception("Desert Palace post-boss teleporter (2222 -> 2211) must be intercepted.");
            }

            // Verify IsAirshipWorldMap only classifies 9007 and 9008 as airship maps
            int[] nonAirshipWorldMaps = { 9000, 9001, 9002, 9003, 9004, 9005, 9006, 9009, 9010, 9011, 9012 };
            if (!APEntranceManager.IsAirshipWorldMap(9007) || !APEntranceManager.IsAirshipWorldMap(9008))
                throw new Exception("IsAirshipWorldMap must return true for 9007 and 9008.");
            foreach (int wm in nonAirshipWorldMaps)
            {
                if (APEntranceManager.IsAirshipWorldMap(wm))
                    throw new Exception($"IsAirshipWorldMap must return false for non-airship World Map {wm}.");
            }

            // Verify World Map selection across 0, 1, and 2 Progressive Airships for all vanilla World Map IDs
            int[] allPlayableMaps = { 9000, 9002, 9003, 9004, 9005, 9006, 9007, 9008, 9009, 9010, 9011 };
            APEntranceManager.Reset();
            APEntranceManager.UnlockItem("Blue Narciss");
            foreach (int wm in allPlayableMaps)
            {
                if (APEntranceManager.GetTargetWorldMapNo(wm) != 9003)
                    throw new Exception($"With 0 Progressive Airships, GetTargetWorldMapNo({wm}) must remap to 9003.");
                if (APEntranceManager.ResolveWorldMapExitTarget(wm, 550, 0) != 9003)
                    throw new Exception($"With 0 Progressive Airships, ResolveWorldMapExitTarget({wm}, 550, 0) must remap to 9003.");
            }
            if (APEntranceManager.ResolveWorldMapExitTarget(9001, 503, 0) != 9001)
                throw new Exception("ResolveWorldMapExitTarget must preserve Cargo Ship event map 9001.");
            if (APEntranceManager.ResolveWorldMapExitTarget(9012, 1953, 0) != 9012)
                throw new Exception("ResolveWorldMapExitTarget must preserve Quan's Dwelling dive event map 9012.");
            if (APEntranceManager.ResolveWorldMapExitTarget(9008, 2901, 9) != 9008
                || APEntranceManager.ResolveWorldMapExitTarget(9008, 2901, 0) != 9008)
                throw new Exception("ResolveWorldMapExitTarget must preserve 9008 when exiting Memoria (2901).");
            foreach (int farExitMap in new[] { 311, 312, 707, 1425, 1500, 1555, 1557 })
            {
                if (!APEntranceManager.ShouldUseNativeWorldExitPosition(farExitMap, 9003))
                    throw new Exception($"Tunnel/pass exit ({farExitMap}) must use native World Map exit position.");
            }
            if (APEntranceManager.ShouldUseNativeWorldExitPosition(300, 9003)
                || APEntranceManager.ShouldUseNativeWorldExitPosition(1900, 9003)
                || APEntranceManager.ShouldUseNativeWorldExitPosition(701, 9003))
                throw new Exception("Entry-side tunnel doors and single-door towns must restore saved World Map position.");

            var mistVehiclePos = new UnityEngine.Vector3(889.9f, -0.7f, -995.8f);
            if (APEntranceManager.ResolveAirshipUpgradeVehiclePos(0, new UnityEngine.Vector3(945.1f, 3.9f, -992.8f), mistVehiclePos, 9003, 9010, false) != mistVehiclePos)
                throw new Exception("ResolveAirshipUpgradeVehiclePos must leave vehicle pos unchanged for non-airship map 9010.");

            APEntranceManager.UnlockItem("Progressive Airship");
            foreach (int wm in allPlayableMaps)
            {
                if (APEntranceManager.GetTargetWorldMapNo(wm) != 9007)
                    throw new Exception($"With 1 Progressive Airship, GetTargetWorldMapNo({wm}) must return 9007.");
                if (APEntranceManager.ResolveWorldMapExitTarget(wm, 550, 0) != 9007)
                    throw new Exception($"With 1 Progressive Airship, ResolveWorldMapExitTarget({wm}, 550, 0) must return 9007.");
            }
            if (APEntranceManager.ResolveWorldMapExitTarget(9001, 503, 0) != 9001)
                throw new Exception("With 1 Progressive Airship, ResolveWorldMapExitTarget must preserve 9001.");
            if (APEntranceManager.ResolveWorldMapExitTarget(9012, 1953, 0) != 9012)
                throw new Exception("With 1 Progressive Airship, ResolveWorldMapExitTarget must preserve 9012.");
            if (APEntranceManager.ResolveWorldMapExitTarget(9008, 2901, 9) != 9008)
                throw new Exception("With 1 Progressive Airship, ResolveWorldMapExitTarget must preserve 9008 from Memoria (2901, transport 9).");

            APEntranceManager.UnlockItem("Progressive Airship");
            foreach (int wm in allPlayableMaps)
            {
                if (APEntranceManager.GetTargetWorldMapNo(wm) != 9008)
                    throw new Exception($"With 2 Progressive Airships, GetTargetWorldMapNo({wm}) must return 9008.");
                if (APEntranceManager.ResolveWorldMapExitTarget(wm, 550, 0) != 9008)
                    throw new Exception($"With 2 Progressive Airships, ResolveWorldMapExitTarget({wm}, 550, 0) must return 9008.");
            }
            if (APEntranceManager.ResolveWorldMapExitTarget(9001, 503, 0) != 9001)
                throw new Exception("With 2 Progressive Airships, ResolveWorldMapExitTarget must preserve 9001.");
            if (APEntranceManager.ResolveWorldMapExitTarget(9012, 1953, 0) != 9012)
                throw new Exception("With 2 Progressive Airships, ResolveWorldMapExitTarget must preserve 9012.");
            if (APEntranceManager.GetRestoredWorldScenarioCounter(11090, 9008) != 11100)
                throw new Exception("With 2 Progressive Airships, ScenarioCounter must upgrade to 11100 for 9008.");
            APEntranceManager.Reset();

            if (!APEntranceManager.IsEarthShrineFieldMap(2550)
                || !APEntranceManager.IsEarthShrineFieldMap(2552)
                || APEntranceManager.IsEarthShrineFieldMap(2500))
            {
                throw new Exception("IsEarthShrineFieldMap range mismatch.");
            }

            // Verify Cleyra world trigger & field map helpers
            if (!APEntranceManager.IsCleyraWorldTrigger(193, 0)
                || !APEntranceManager.IsCleyraWorldTrigger(93, 0)
                || !APEntranceManager.IsCleyraWorldTrigger(0, 93)
                || APEntranceManager.IsCleyraWorldTrigger(192, 0)
                || APEntranceManager.IsCleyraWorldTrigger(92, 0))
            {
                throw new Exception("IsCleyraWorldTrigger must match Cleyra (93/193) and not Evil Forest (92/192).");
            }

            if (!APEntranceManager.IsCleyraFieldMap(1000)
                || !APEntranceManager.IsCleyraFieldMap(1109)
                || APEntranceManager.IsCleyraFieldMap(1055)
                || APEntranceManager.IsCleyraFieldMap(750))
            {
                throw new Exception("IsCleyraFieldMap range mismatch.");
            }

            if (!APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Treno", 4300)
                || !APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Dali", 7600))
            {
                throw new Exception("Non-story multi-era towns should preserve ActiveEraScenarioCounter on internal transitions.");
            }

            if (APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Alexandria", 100)
                || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Lindblum", 3110)
                || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Lindblum", 5598)
                || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Dali", 2500)
                || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Alexandria", 5030)
                || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Alexandria", 5050)
                || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Alexandria", 6900)
                || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Alexandria", 8000))
            {
                throw new Exception("Disc 1 Alexandria/Lindblum/Dali, Disc 2 Occupied Lindblum/Alexandria Castle Rescue, and Disc 3 Alexandria must not pin ScenarioCounter on internal room transitions.");
            }

            if (APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Alexandria", 11090)
                || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Alexandria", 0)
                || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange(null, 100))
            {
                throw new Exception("Disc 4 or invalid era state should not pin ScenarioCounter.");
            }

            // Also verify World Map dungeon gates for Ice Cavern, Cleyra, Mount Gulug, Fossil Roo, and Iifa Tree
            APEntranceManager.Reset();
            if (!APEntranceManager.IsGated(300, out GateInfo iceGate) || iceGate.RequiredItemName != "Water Mirror" || APEntranceManager.HasAccess(iceGate))
                throw new Exception("Ice Cavern (Map 300) should be gated by Water Mirror.");
            if (!APEntranceManager.IsGated(306, out GateInfo iceBackGate) || iceBackGate.RequiredItemName != "Water Mirror")
                throw new Exception("Ice Cavern (Map 306) should be gated by Water Mirror.");
            if (!APEntranceManager.IsGated(1000, out GateInfo cleyraGate) || cleyraGate.RequiredItemName != "Wind Mirror" || APEntranceManager.HasAccess(cleyraGate))
                throw new Exception("Cleyra (Map 1000) should be gated by Wind Mirror.");
            if (!APEntranceManager.IsGated(2350, out GateInfo gulugGate) || gulugGate.RequiredItemName != "Fire Mirror" || APEntranceManager.HasAccess(gulugGate))
                throw new Exception("Mount Gulug (Map 2350) should be gated by Fire Mirror.");
            if (!APEntranceManager.IsGated(1400, out GateInfo fossilGate) || fossilGate.RequiredItemName != "Continental Gate Key")
                throw new Exception("Fossil Roo (Map 1400) should be gated by Continental Gate Key.");
            if (!APEntranceManager.IsGated(1750, out GateInfo iifaGate) || iifaGate.RequiredItemName != "Iifa Tree Spores")
                throw new Exception("Iifa Tree (Map 1750) should be gated by Iifa Tree Spores.");

            APEntranceManager.UnlockItem("Water Mirror");
            APEntranceManager.UnlockItem("Wind Mirror");
            APEntranceManager.UnlockItem("Fire Mirror");
            if (!APEntranceManager.HasAccess(iceGate) || !APEntranceManager.HasAccess(cleyraGate) || !APEntranceManager.HasAccess(gulugGate))
                throw new Exception("Unlocking Water/Wind/Fire Mirrors should grant access to Ice Cavern, Cleyra, and Mount Gulug.");
            if (APEntranceManager.GetCustomImportantItemName(22) != null
                || APEntranceManager.GetCustomImportantItemName(30) != null
                || APEntranceManager.GetCustomImportantItemName(31) != null)
            {
                throw new Exception("Removed pass IDs 22, 30, 31 must return null from GetCustomImportantItemName.");
            }
            APEntranceManager.Reset();

            // Verify Cargo Ship (Maps 500..507) -> World Map 9001 or Lindblum (e.g. 614) is intercepted
            if (!APEntranceManager.ShouldInterceptCargoShipToWorldMap(503, 9001)
                || !APEntranceManager.ShouldInterceptCargoShipToWorldMap(503, 614)
                || !APEntranceManager.ShouldInterceptCargoShipToWorldMap(501, 550))
            {
                throw new Exception("Cargo Ship transitions to 9001 or Lindblum must be intercepted.");
            }

            if (APEntranceManager.ShouldInterceptCargoShipToWorldMap(501, 506)
                || APEntranceManager.ShouldInterceptCargoShipToWorldMap(506, 503)
                || APEntranceManager.ShouldInterceptCargoShipToWorldMap(350, 614))
            {
                throw new Exception("Internal Cargo Ship transitions and non-Cargo-Ship maps must not be intercepted.");
            }

            // Verify Cross-Region Story Warp Guard
            if (!APEntranceManager.ShouldInterceptCrossRegionStoryWarp(69, 209, false)
                || !APEntranceManager.ShouldInterceptCrossRegionStoryWarp(503, 614, false)
                || !APEntranceManager.ShouldInterceptCrossRegionStoryWarp(1255, 1300, false)
                || !APEntranceManager.ShouldInterceptCrossRegionStoryWarp(1201, 769, false)
                || !APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2350, 1850, false)
                || !APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2357, 2150, false)
                || !APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2055, 2105, false))
            {
                throw new Exception("Cross-region story warps must be intercepted.");
            }

            if (APEntranceManager.ShouldInterceptCrossRegionStoryWarp(204, 153, true)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(153, 204, true)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(454, 507, false)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(1110, 1208, false)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(956, 1201, false)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(1201, 956, false)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(955, 1250, false)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(1807, 2053, false)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2050, 1807, false)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(1821, 2008, false)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2000, 2054, false)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(1807, 1808, false)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2305, 2350, false)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2350, 2305, false)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2606, 2650, false)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2655, 2700, false)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(503, 9003, false))
            {
                throw new Exception("Same-region transitions, Evil Forest hallway hops, Dali -> Cargo Ship, Disc 2 Alexandria/Pinnacle Rocks chain, Disc 3 Bahamut Attack chain, Esto Gaza <-> Mount Gulug, Terra -> Bran Bal -> Pandemonium, and World Map exits must not be intercepted.");
            }

            if (APEntranceManager.GetFieldRegionBucket(2000) != "Alexandria"
                || APEntranceManager.GetFieldRegionBucket(2008) != "Alexandria"
                || APEntranceManager.GetFieldRegionBucket(1807) != "Alexandria"
                || APEntranceManager.GetFieldRegionBucket(1808) != "Alexandria"
                || APEntranceManager.GetFieldRegionBucket(1212) != "Alexandria"
                || APEntranceManager.GetFieldRegionBucket(1216) != "Alexandria"
                || APEntranceManager.GetFieldRegionBucket(2300) != "Esto Gaza"
                || APEntranceManager.GetFieldRegionBucket(2305) != "Esto Gaza"
                || APEntranceManager.GetFieldRegionBucket(2350) != "Mount Gulug"
                || APEntranceManager.GetFieldRegionBucket(2365) != "Mount Gulug"
                || !APEntranceManager.ShouldApplyDungeonEntryScenarioOnFieldTransition(2305, 2350)
                || APEntranceManager.ShouldApplyDungeonEntryScenarioOnFieldTransition(2350, 2351)
                || !APEntranceManager.ShouldRestoreDisc4ScenarioOnFieldTransition(2350, 2305)
                || APEntranceManager.ShouldRestoreDisc4ScenarioOnFieldTransition(2305, 2350)
                || !APEntranceManager.ShouldApplyDungeonEntryScenarioOnFieldTransition(663, 1422)
                || APEntranceManager.ShouldApplyDungeonEntryScenarioOnFieldTransition(1422, 1400)
                || !APEntranceManager.ShouldRestoreDisc4ScenarioOnFieldTransition(1422, 663)
                || APEntranceManager.ShouldRestoreDisc4ScenarioOnFieldTransition(663, 1422))
            {
                throw new Exception("Esto Gaza / Mount Gulug or Qu's Marsh / Fossil Roo field transition scenario checks failed.");
            }

            // Verify Shimmering Island -> Terra entry, Shimmering Pearl + flight gating, post-Pandemonium exit interception, and vehicle transport restoration
            GateInfo terraGate;
            if (!APEntranceManager.IsGated(2600, out terraGate)
                || terraGate.RequiredItemName != "Shimmering Pearl"
                || APEntranceManager.GetCustomImportantItemName(32) != "Shimmering Pearl"
                || !APEntranceManager.IsTerraFieldMap(2600)
                || !APEntranceManager.IsTerraFieldMap(2655)
                || !APEntranceManager.IsTerraFieldMap(2719)
                || APEntranceManager.IsTerraFieldMap(2750)
                || !APEntranceManager.IsMemoriaFieldMap(2900)
                || !APEntranceManager.IsMemoriaFieldMap(2901)
                || !APEntranceManager.IsMemoriaFieldMap(2934)
                || APEntranceManager.IsMemoriaFieldMap(2800)
                || APEntranceManager.IsMemoriaFieldMap(2950)
                || APEntranceManager.IsMemoriaFieldMap(2951)
                || APEntranceManager.IsMemoriaFieldMap(2952)
                || APEntranceManager.IsMemoriaFieldMap(2953)
                || APEntranceManager.IsMemoriaFieldMap(2954)
                || APEntranceManager.IsMemoriaFieldMap(2955)
                || APEntranceManager.GetFieldRegionBucket(2901) != "Memoria & Crystal World"
                || APEntranceManager.GetFieldRegionBucket(2950) != "Chocobo Sanctuaries"
                || APEntranceManager.GetDungeonEntryScenarioCounter(2901) != 11090
                || APEntranceManager.GetDungeonEntryScenarioCounter(2950) != 0)
            {
                throw new Exception("Terra / Memoria map classification or Shimmering Pearl gate check failed.");
            }

            bool prevBypassTerra = APEntranceManager.BypassGates;
            int prevChocoTier = APChocoboManager.ChocoboTier;
            try
            {
                APEntranceManager.Reset();
                APSaveManager.OnNewGame();
                APReceiver.Instance.ResetRecruitment();
                APEntranceManager.BypassGates = false;
                APChocoboManager.ChocoboTier = 0;

                string terraMissing;
                if (APEntranceManager.HasTerraAccess(out terraMissing) || terraMissing != "Shimmering Pearl")
                    throw new Exception($"Expected Terra to require Shimmering Pearl initially (got '{terraMissing}').");

                APEntranceManager.UnlockItem("Hilda Garde 3");
                if (APEntranceManager.HasTerraAccess(out terraMissing) || terraMissing != "Shimmering Pearl")
                    throw new Exception($"Expected Terra with flight alone to require Shimmering Pearl (got '{terraMissing}').");

                APEntranceManager.Reset();
                APReceiver.Instance.ResetRecruitment();
                APEntranceManager.UnlockItem("Shimmering Pearl");
                if (APEntranceManager.HasTerraAccess(out terraMissing))
                    throw new Exception("Expected Terra with Shimmering Pearl alone (no flight) to remain locked.");

                APEntranceManager.UnlockItem("Hilda Garde 3");
                if (APEntranceManager.HasTerraAccess(out terraMissing) || terraMissing != "At least 2 Party Members")
                    throw new Exception($"Expected Terra with solo Zidane to require 2 party members (got '{terraMissing}').");

                APEntranceManager.UnlockItem("Unlock Vivi");
                if (!APEntranceManager.HasTerraAccess(out terraMissing))
                    throw new Exception("Expected Terra to unlock with Shimmering Pearl + Hilda Garde 3 + Unlock Vivi.");

                APEntranceManager.Reset();
                APReceiver.Instance.ResetRecruitment();
                APEntranceManager.UnlockItem("Shimmering Pearl");
                APChocoboManager.ChocoboTier = 5;
                if (APEntranceManager.HasTerraAccess(out terraMissing) || terraMissing != "At least 2 Party Members")
                    throw new Exception($"Expected Terra with Sky Chocobo and solo Zidane to require 2 party members (got '{terraMissing}').");

                APReceiver.Instance.RecruitCharacter(CharacterId.Freya, "Freya", "Test");
                if (!APEntranceManager.HasTerraAccess(out terraMissing))
                    throw new Exception("Expected Terra to unlock with Shimmering Pearl + Sky Chocobo + 2 recruited characters.");
            }
            finally
            {
                APChocoboManager.ChocoboTier = prevChocoTier;
                APEntranceManager.BypassGates = prevBypassTerra;
                APReceiver.Instance.ResetRecruitment();
                APEntranceManager.Reset();
                APSaveManager.OnNewGame();
            }

            // Verify conditional multi-era town configs for Treno and Madain Sari (both eras have unique registered checks)
            bool prevBypassTown = APEntranceManager.BypassGates;
            try
            {
                APEntranceManager.BypassGates = true;
                string trenoTown, trenoReq;
                TownEraOption[] trenoOpts;
                if (!APEntranceManager.TryGetMultiEraTownConfig(900, out trenoTown, out trenoOpts, out trenoReq)
                    || trenoTown != "Treno"
                    || trenoReq != "Progressive Treno Crest"
                    || trenoOpts == null
                    || trenoOpts.Length != 2
                    || trenoOpts[0].EntryMapNo != 900 || trenoOpts[0].ScenarioCounter != 4455
                    || trenoOpts[1].EntryMapNo != 1900 || trenoOpts[1].ScenarioCounter != 7200)
                {
                    throw new Exception("Treno multi-era config mismatch (expected Progressive Treno Crest with Disc 2 SC=4455 and Disc 3/4 SC=7200).");
                }

                string msTown, msReq;
                TownEraOption[] msOpts;
                if (!APEntranceManager.TryGetMultiEraTownConfig(1600, out msTown, out msOpts, out msReq)
                    || msTown != "Madain Sari"
                    || msReq != "Madain Sari Pass"
                    || msOpts == null
                    || msOpts.Length != 3
                    || msOpts[0].EntryMapNo != 1600 || msOpts[0].ScenarioCounter != 6590
                    || msOpts[1].EntryMapNo != 1600 || msOpts[1].ScenarioCounter != 6795
                    || msOpts[2].EntryMapNo != 1700 || msOpts[2].ScenarioCounter < 11090)
                {
                    throw new Exception("Madain Sari multi-era config mismatch (expected Madain Sari Pass with Disc 2 First Visit SC=6590, Return Visit SC=6795, and Disc 4 >= 11090).");
                }

                if (APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Madain Sari", 6590)
                    || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Madain Sari", 6795)
                    || APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Treno", 4455)
                    || !APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Treno", 7200))
                {
                    throw new Exception("Madain Sari Disc 2 and Treno Disc 2 (4455) must advance ScenarioCounter while Treno Disc 3 must preserve 7200.");
                }

                if (APLocationMapper.CountRegisteredLocationsInMapRange(900, 965) == 0
                    || APLocationMapper.CountRegisteredLocationsInMapRange(1900, 1920) == 0
                    || APLocationMapper.CountRegisteredLocationsInMapRange(1600, 1615) == 0
                    || APLocationMapper.CountRegisteredLocationsInMapRange(1700, 1715) == 0
                    || APLocationMapper.HasRegisteredLocationsInMapRange(9900, 9999))
                {
                    throw new Exception("APLocationMapper registered location range counts returned unexpected values.");
                }
            }
            finally
            {
                APEntranceManager.BypassGates = prevBypassTown;
            }

            if (!APEntranceManager.IsShimmeringIslandWorldCell(464f, -304f)
                || !APEntranceManager.IsShimmeringIslandWorldCell(464f, -336f)
                || APEntranceManager.IsShimmeringIslandWorldCell(385f, -240f)
                || !APEntranceManager.IsShimmeringIslandAllowedControl(6)
                || !APEntranceManager.IsShimmeringIslandAllowedControl(8)
                || !APEntranceManager.IsShimmeringIslandAllowedControl(9)
                || APEntranceManager.IsShimmeringIslandAllowedControl(0)
                || APEntranceManager.IsShimmeringIslandAllowedControl(4)
                || APEntranceManager.IsShimmeringIslandAllowedControl(5)
                || APEntranceManager.IsShimmeringIslandAllowedControl(7))
            {
                throw new Exception("Shimmering Island World Map cell or vehicle control check failed.");
            }

            if (!APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2719, 3050, false)
                || !APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2660, 2753, false)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2715, 2055, false)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2055, 2716, false))
            {
                throw new Exception("Post-Pandemonium warps out of Terra must be intercepted while keeping 2715 -> 2055 -> 2716 (Kuja) unblocked.");
            }

            if (APEntranceManager.ResolveRestoredWorldTransport(0, 9003) != 0
                || APEntranceManager.ResolveRestoredWorldTransport(5, 9007) != 5
                || APEntranceManager.ResolveRestoredWorldTransport(6, 9008) != 6
                || APEntranceManager.ResolveRestoredWorldTransport(8, 9007) != 8
                || APEntranceManager.ResolveRestoredWorldTransport(8, 9008) != 9
                || APEntranceManager.ResolveRestoredWorldTransport(9, 9008) != 9
                || APEntranceManager.ResolveRestoredWorldTransport(9, 9007) != 8
                || APEntranceManager.ResolveRestoredWorldTransport(8, 9003) != 0)
            {
                throw new Exception("ResolveRestoredWorldTransport returned unexpected vehicle control index.");
            }

            // Leaving Terra / Memoria after reloading a save (savedTransport == 0) must preserve current
            // World_CurrentTransport (e.g. 9 = Invincible) or fall back to a flying vehicle for that map.
            if (APEntranceManager.ResolveAerialDungeonReturnTransport(0, 9, 9008) != 9
                || APEntranceManager.ResolveAerialDungeonReturnTransport(0, 0, 9008) != 9
                || APEntranceManager.ResolveAerialDungeonReturnTransport(0, 0, 9007) != 8
                || APEntranceManager.ResolveAerialDungeonReturnTransport(0, 0, 9003) != 6
                || APEntranceManager.ResolveAerialDungeonReturnTransport(6, 0, 9008) != 6
                || APEntranceManager.ResolveAerialDungeonReturnTransport(8, 0, 9008) != 9
                || APEntranceManager.ResolveAerialDungeonReturnTransport(7, 0, 9008) != 9)
            {
                throw new Exception("ResolveAerialDungeonReturnTransport failed to keep or enforce a flying return transport.");
            }

            if (APEntranceManager.ResolveRestoredWorldReturnAbsPos(new UnityEngine.Vector3(464f, 9.7f, -310f), 0, 9).y != APEntranceManager.AirshipUpgradeHoverAltitude)
            {
                throw new Exception("ResolveRestoredWorldReturnAbsPos must lift savedTransport=0 to hover altitude when restored into an airship.");
            }

        }

        // Test 38: Goal Victory Detection, Memoria Rule Alignment & Vehicle Gating
        [TestCase(10, "[TEST 38] APGoalManager, Memoria rule alignment & vehicle gating")]
        public static void Test38_GoalManagerMemoriaAndVehicleGating()
        {
            APEntranceManager.Reset();
            APGoalManager.Reset();

            // 1. Necron victory transition detection
            if (!APGoalManager.IsNecronVictoryTransition(2928, 2929)
                || !APGoalManager.IsNecronVictoryTransition(2928, 3000)
                || APGoalManager.IsNecronVictoryTransition(564, 3006))
            {
                throw new Exception("IsNecronVictoryTransition failed Crystal World vs Lindblum 3006 check.");
            }

            APGoalManager.CheckFieldTransition(2928, 2929);
            if (!APGoalManager.GoalAchieved)
                throw new Exception("CheckFieldTransition(2928, 2929) should mark GoalAchieved=true.");
            APGoalManager.Reset();
            if (APGoalManager.GoalAchieved)
                throw new Exception("APGoalManager.Reset() should clear GoalAchieved.");

            // 1b. Ending cutscene map range & Necron (Battle 938) battle-end victory timing
            if (APGoalManager.IsEndingCutsceneMap(2928))
                throw new Exception("Map 2928 (Hill of Despair) must not be treated as an ending cutscene map.");
            for (int endMap = 2929; endMap <= 2934; endMap++)
            {
                if (!APGoalManager.IsEndingCutsceneMap(endMap))
                    throw new Exception($"Ending cutscene map {endMap} must be recognized by IsEndingCutsceneMap.");
            }

            if (APGoalManager.CheckBattleEnd(938, 0)
                || APGoalManager.CheckBattleEnd(938, 3)
                || APGoalManager.CheckBattleEnd(938, 4)
                || APGoalManager.CheckBattleEnd(938, 6)
                || APGoalManager.CheckBattleEnd(937, 5)
                || APGoalManager.GoalAchieved)
            {
                throw new Exception("CheckBattleEnd must reject Defeat/Escape/GameOver/Initial and non-Necron battles.");
            }

            APBossManager.Reset(); // BossSanityEnabled = false
            APBossManager.EvaluateAndDispatchBossBattle(938, 3, 2928);
            if (APGoalManager.GoalAchieved)
                throw new Exception("Defeating/losing Necron (btl_result=3) must not mark goal achieved.");

            APBossManager.EvaluateAndDispatchBossBattle(938, 5, 2928); // BTL_RESULT_INTERRUPTION
            if (!APGoalManager.GoalAchieved)
                throw new Exception("Necron battle completion (btl_result=5 Interruption) must mark GoalAchieved=true even with BossSanity disabled.");

            APGoalManager.Reset();
            if (!APGoalManager.CheckBattleEnd(938, 1) || !APGoalManager.GoalAchieved)
                throw new Exception("CheckBattleEnd(938, 1 Victory) must mark GoalAchieved=true.");
            APGoalManager.Reset();
            if (!APGoalManager.CheckBattleEnd(938, 2) || !APGoalManager.GoalAchieved)
                throw new Exception("CheckBattleEnd(938, 2 VictoryNoPose) must mark GoalAchieved=true.");
            APGoalManager.Reset();

            // 2. Memoria access alignment (Memoria Shard + (Invincible or Sky Chocobo), no Mirrors required)
            int prevMemoriaChocoTier = APChocoboManager.ChocoboTier;
            try
            {
                APChocoboManager.ChocoboTier = 0;
                APEntranceManager.Reset();
                if (APEntranceManager.HasMemoriaAccess(out _))
                    throw new Exception("Memoria must be locked initially.");
                APEntranceManager.UnlockItem("Memoria Shard");
                if (APEntranceManager.HasMemoriaAccess(out _))
                    throw new Exception("Memoria must still require Invincible or Sky Chocobo.");

                // 1st Progressive Airship = Hilda Garde 3 (not enough for Memoria)
                APEntranceManager.UnlockItem("Progressive Airship");
                if (APEntranceManager.HasMemoriaAccess(out _))
                    throw new Exception("Memoria must not unlock with only Hilda Garde 3.");

                // 2nd Progressive Airship = Invincible (unlocks Memoria)
                APEntranceManager.UnlockItem("Progressive Airship");
                if (!APEntranceManager.HasMemoriaAccess(out _))
                    throw new Exception("Memoria should unlock with Memoria Shard + Invincible.");

                // Sky Chocobo alternative (ChocoboTier 4 blocked, ChocoboTier 5 unlocked)
                APEntranceManager.Reset();
                APChocoboManager.ChocoboTier = 4;
                APEntranceManager.UnlockItem("Memoria Shard");
                if (APEntranceManager.HasMemoriaAccess(out _))
                    throw new Exception("Memoria must not unlock with Sea Chocobo (tier 4).");
                APChocoboManager.ChocoboTier = 5;
                if (!APEntranceManager.HasMemoriaAccess(out _))
                    throw new Exception("Memoria should unlock with Memoria Shard + Sky Chocobo (tier 5).");
            }
            finally
            {
                APChocoboManager.ChocoboTier = prevMemoriaChocoTier;
            }

            // 3. Crystal World access & Map 2919 -> 2920/2921 gate redirect (4 Elemental Mirrors)
            APEntranceManager.Reset();
            if (APEntranceManager.HasCrystalWorldAccess(out _))
                throw new Exception("Crystal World must be locked without all 4 Mirrors.");

            int? cwEntrance;
            string cwMissing;
            if (APEntranceManager.ResolveCrystalWorldGateRedirect(2919, 2920, out cwEntrance, out cwMissing) != 2919 || cwEntrance != 10000 || cwMissing != "4 Elemental Mirrors")
                throw new Exception("Map 2919 -> 2920 should redirect to 2919 (entrance 10000) when missing Mirrors.");
            if (APEntranceManager.ResolveCrystalWorldGateRedirect(2919, 2921, out cwEntrance, out cwMissing) != 2919 || cwEntrance != 10000)
                throw new Exception("Map 2919 -> 2921 should redirect to 2919 (entrance 10000) when missing Mirrors.");
            if (APEntranceManager.ResolveCrystalWorldGateRedirect(2919, 2918, out cwEntrance, out _) != 2918 || cwEntrance.HasValue)
                throw new Exception("Map 2919 -> 2918 (backtrack) must not be blocked by Crystal World gate.");

            APEntranceManager.UnlockItem("Earth Mirror");
            APEntranceManager.UnlockItem("Fire Mirror");
            APEntranceManager.UnlockItem("Water Mirror");
            if (APEntranceManager.HasCrystalWorldAccess(out _))
                throw new Exception("Crystal World must require all 4 Mirrors.");
            APEntranceManager.UnlockItem("Wind Mirror");
            if (!APEntranceManager.HasCrystalWorldAccess(out _))
                throw new Exception("Crystal World should unlock once all 4 Mirrors are collected.");
            if (APEntranceManager.ResolveCrystalWorldGateRedirect(2919, 2920, out cwEntrance, out cwMissing) != 2920 || cwEntrance.HasValue || cwMissing != null)
                throw new Exception("Map 2919 -> 2920 should pass through once all 4 Mirrors are collected.");
            if (APEntranceManager.ResolveCrystalWorldGateRedirect(2919, 2921, out cwEntrance, out cwMissing) != 2921 || cwEntrance.HasValue)
                throw new Exception("Map 2919 -> 2921 should pass through once all 4 Mirrors are collected.");

            APEntranceManager.Reset();
            APEntranceManager.BypassGates = true;
            if (!APEntranceManager.HasCrystalWorldAccess(out _))
                throw new Exception("BypassGates should allow Crystal World access.");
            APEntranceManager.BypassGates = false;

            // 4. Vehicle gating lookup
            if (APEntranceManager.GetRequiredVehicleItem(7) != "Blue Narciss"
                || APEntranceManager.GetRequiredVehicleItem(8) != "Hilda Garde 3"
                || APEntranceManager.GetRequiredVehicleItem(9) != "Invincible"
                || APEntranceManager.GetRequiredVehicleItem(0) != null
                || APEntranceManager.GetRequiredVehicleItem(6) != null)
            {
                throw new Exception("GetRequiredVehicleItem mapping mismatch.");
            }

            APEntranceManager.Reset();
            APGoalManager.Reset();

        }

        // Test 40: Qu's Marsh -> Fossil Roo walkmesh path triangles always open
        [TestCase(11, "[TEST 40] Qu's Marsh -> Fossil Roo path triangle unlock")]
        public static void Test40_QuMarshFossilRooTriangleUnlock()
        {

            byte[] globals = new byte[400];
            globals[396] = 307 & 0xFF;
            globals[397] = (307 >> 8) & 0xFF;

            // Mist Continent Qu's Marsh (0x2000) + var396 == 307 on Map 655 enables triangle 23
            uint[] tris655 = APEntranceManager.GetQuMarshFossilRooTrianglesToEnable(655, 0x2000 | 42, globals);
            if (tris655.Length != 1 || tris655[0] != 23u)
                throw new Exception($"Expected triangle [23] for Map 655 Mist Marsh, got [{string.Join(", ", Array.ConvertAll(tris655, t => t.ToString()))}]");

            // Wrong continent (0x1000) or wrong var396 on Map 655 must not enable triangle 23
            if (APEntranceManager.GetQuMarshFossilRooTrianglesToEnable(655, 0x1000 | 42, globals).Length != 0)
                throw new Exception("Non-Mist Qu's Marsh should not enable Fossil Roo triangle 23.");

            globals[396] = 200;
            globals[397] = 0;
            if (APEntranceManager.GetQuMarshFossilRooTrianglesToEnable(655, 0x2000 | 42, globals).Length != 0)
                throw new Exception("Map 655 with var396=200 should not enable Fossil Roo triangle 23.");

            // Map 663 (Marsh/Cave) must enable triangles 6 and 24 to bypass Disc 3/4 cave-in
            uint[] tris663 = APEntranceManager.GetQuMarshFossilRooTrianglesToEnable(663, 0, globals);
            if (tris663.Length != 2 || tris663[0] != 6u || tris663[1] != 24u)
                throw new Exception("Expected triangles [6, 24] for Map 663.");

            // Map 1425 (Fossil Roo/Exit) must be gated by Continental Gate Key
            if (!APEntranceManager.IsGated(1425, out GateInfo fossilExitGate) || fossilExitGate.RequiredItemName != "Continental Gate Key")
                throw new Exception("Fossil Roo Exit (1425) must be gated by Continental Gate Key.");

        }

        // Test 41: World Map 9008 Obj0.ebData entrance restoration patch
        [TestCase(12, "[TEST 41] World Map 9008 Obj0.ebData entrance restoration patch")]
        public static void Test41_WorldMap9008Obj0EbDataPatch()
        {

            byte[] mockEb0 = new byte[300];
            mockEb0[0] = 0;
            mockEb0[1] = 59; // 59 original functions in EVT_WORLD_WORLD08.eb
            int origTableEnd = 2 + 59 * 4;
            for (int i = 0; i < 59; i++)
            {
                ushort tag = (ushort)(i == 0 ? 0x0000 : (0x895D + i));
                ushort off = (ushort)(origTableEnd - 2 + 10);
                mockEb0[2 + i * 4] = (byte)(tag & 0xFF);
                mockEb0[2 + i * 4 + 1] = (byte)((tag >> 8) & 0xFF);
                mockEb0[2 + i * 4 + 2] = (byte)(off & 0xFF);
                mockEb0[2 + i * 4 + 3] = (byte)((off >> 8) & 0xFF);
            }
            // Embed the Iifa Tree Disc 4 0x5B block pattern in the body
            byte[] iifaPattern = new byte[] { 0x05, 0xD5, 0x27, 0x7D, 0x5B, 0x00, 0x2C, 0x7F };
            Buffer.BlockCopy(iifaPattern, 0, mockEb0, origTableEnd + 10, iifaPattern.Length);

            byte[] patched = APEntranceManager.BuildPatchedWorld9008Obj0EbData(mockEb0);
            if (patched == null || patched[1] != 80)
                throw new Exception($"Expected patched function count 80, got {(patched != null ? patched[1] : -1)}");

            // First entry offset must be shifted by +84 (21 * 4)
            ushort firstOff = (ushort)(patched[4] | (patched[5] << 8));
            if (firstOff != (origTableEnd - 2 + 10 + 84))
                throw new Exception($"Expected shifted first offset {origTableEnd - 2 + 10 + 84}, got {firstOff}");

            // Iifa Tree pattern must be patched to 0x25 at the shifted body position
            if (patched[origTableEnd + 84 + 10 + 4] != 0x25)
                throw new Exception($"Expected Iifa Tree case patched to 0x25, got 0x{patched[origTableEnd + 84 + 10 + 4]:X2}");

            // Verify Conde Petie (0x8B71 -> 0x21), Mountain Path (0x876D -> 0x23, 0x8869 -> 0x24), and Oeilvert (0x9831 -> 0x2A) are in the table
            // while disabled one-way / side entrances (0x8895, 0x8C71, 0x9A91) are excluded
            bool foundConde = false, foundMp1557 = false, foundMp1555 = false, foundOeilvert = false, foundDisabledTag = false;
            for (int i = 0; i < patched[1]; i++)
            {
                ushort t = (ushort)(patched[2 + i * 4] | (patched[2 + i * 4 + 1] << 8));
                ushort o = (ushort)(patched[2 + i * 4 + 2] | (patched[2 + i * 4 + 3] << 8));
                int ip = 2 + o;
                if (t == 0x8B71 && patched[ip + 19] == 0x21)
                    foundConde = true;
                if (t == 0x876D && patched[ip + 19] == 0x23)
                    foundMp1557 = true;
                if (t == 0x8869 && patched[ip + 19] == 0x24)
                    foundMp1555 = true;
                if (t == 0x9831 && patched[ip + 19] == 0x2A)
                    foundOeilvert = true;
                if (t == 0x8895 || t == 0x8C71 || t == 0x9A91)
                    foundDisabledTag = true;
            }
            if (!foundConde || !foundMp1557 || !foundMp1555 || !foundOeilvert || foundDisabledTag)
                throw new Exception($"Unexpected patched 9008 table (Conde={foundConde}, MP1557={foundMp1557}, MP1555={foundMp1555}, Oeilvert={foundOeilvert}, DisabledTag={foundDisabledTag})");

            // Idempotent: calling again on already-patched buffer (count=80) returns it unchanged
            if (!ReferenceEquals(patched, APEntranceManager.BuildPatchedWorld9008Obj0EbData(patched)))
                throw new Exception("BuildPatchedWorld9008Obj0EbData must be idempotent.");

            // Verify DisableWorldMapEntranceTagsInEbData patches the 5 disabled cell handlers to RETURN (0x04)
            // while leaving Mountain Path (0x876D, 0x8869) and Conde Petie (0x8B71) untouched
            ushort[] testTags = { 0x8895, 0x8C71, 0x9979, 0x997D, 0x9A91, 0x876D, 0x8869, 0x8B71 };
            int testTableEnd = 2 + testTags.Length * 4;
            byte[] mockDisableBuf = new byte[testTableEnd + testTags.Length * 4];
            mockDisableBuf[0] = 0;
            mockDisableBuf[1] = (byte)testTags.Length;
            for (int i = 0; i < testTags.Length; i++)
            {
                int pos = 2 + i * 4;
                ushort off = (ushort)(testTableEnd - 2 + i * 4);
                mockDisableBuf[pos] = (byte)(testTags[i] & 0xFF);
                mockDisableBuf[pos + 1] = (byte)((testTags[i] >> 8) & 0xFF);
                mockDisableBuf[pos + 2] = (byte)(off & 0xFF);
                mockDisableBuf[pos + 3] = (byte)((off >> 8) & 0xFF);
                mockDisableBuf[2 + off] = 0x05;
            }
            int disabledCount = APEntranceManager.DisableWorldMapEntranceTagsInEbData(mockDisableBuf);
            if (disabledCount != 5)
                throw new Exception($"Expected 5 disabled entrance handlers, got {disabledCount}");
            for (int i = 0; i < 5; i++)
            {
                if (mockDisableBuf[testTableEnd + i * 4] != 0x04)
                    throw new Exception($"Expected disabled tag 0x{testTags[i]:X4} opcode 0x04, got 0x{mockDisableBuf[testTableEnd + i * 4]:X2}");
            }
            for (int i = 5; i < testTags.Length; i++)
            {
                if (mockDisableBuf[testTableEnd + i * 4] != 0x05)
                    throw new Exception($"Active tag 0x{testTags[i]:X4} must not be modified by DisableWorldMapEntranceTagsInEbData.");
            }
            if (APEntranceManager.DisableWorldMapEntranceTagsInEbData(mockDisableBuf) != 0)
                throw new Exception("DisableWorldMapEntranceTagsInEbData must be idempotent.");

        }

        // Test 44: Mount Gulug GenBool clear, Oeilvert 2259 Stiltzkin rewind, You're Not Alone party & seed log
        [TestCase(13, "[TEST 44] Gulug flags, Oeilvert 2259 Stiltzkin, You're Not Alone Zidane & seed log")]
        public static void Test44_GulugOeilvertYouAreNotAloneAndSeedLog()
        {

            // 1. Mount Gulug gEventGlobal premature completion bits cleared without touching chest/moogle bits
            byte[] eventGlobal = new byte[1024];
            foreach (int idx in APEntranceManager.MountGulugPrematureClearBoolIndices)
                eventGlobal[idx >> 3] |= (byte)(1 << (idx & 7));
            // Set adjacent non-story flags (3247, 3256, 3258) to verify they remain intact
            eventGlobal[3247 >> 3] |= (byte)(1 << (3247 & 7));
            eventGlobal[3256 >> 3] |= (byte)(1 << (3256 & 7));
            eventGlobal[3258 >> 3] |= (byte)(1 << (3258 & 7));

            APEntranceManager.ClearMountGulugCompletionFlags(eventGlobal);
            foreach (int idx in APEntranceManager.MountGulugPrematureClearBoolIndices)
            {
                if ((eventGlobal[idx >> 3] & (1 << (idx & 7))) != 0)
                    throw new Exception($"ClearMountGulugCompletionFlags failed to clear VARL_GenBool_{idx}.");
            }
            if ((eventGlobal[3247 >> 3] & (1 << (3247 & 7))) == 0
                || (eventGlobal[3256 >> 3] & (1 << (3256 & 7))) == 0
                || (eventGlobal[3258 >> 3] & (1 << (3258 & 7))) == 0)
            {
                throw new Exception("ClearMountGulugCompletionFlags modified unrelated chest/story bits.");
            }

            // 2. Oeilvert Map 2259 preserves 9745..9789 for Ark transition and rewinds >= 9790 back to 9715 for Stiltzkin/pedestal
            if (APEntranceManager.GetOeilvertSafeScenarioCounter(2259, 9745) != 9745
                || APEntranceManager.GetOeilvertSafeScenarioCounter(2259, 9750) != 9750
                || APEntranceManager.GetOeilvertSafeScenarioCounter(2259, 9790) != 9715
                || APEntranceManager.GetOeilvertSafeScenarioCounter(2259, 11090) != 9715
                || APEntranceManager.GetOeilvertSafeScenarioCounter(2258, 9715) != 9745)
            {
                throw new Exception("Oeilvert Map 2259/2258 ScenarioCounter transition check failed.");
            }

            // 3. You're Not Alone (2706..2708 / battles 155, 160, 163) keeps the player's active recruited party
            // and blocks vanilla scripts from wiping slots 1..3 or injecting unrecruited/unselected vanilla members
            if (!APPartyManager.IsYouAreNotAloneActive(2706, 10920, 0)
                || APPartyManager.IsYouAreNotAloneActive(2706, 10960, 0)
                || !APPartyManager.IsYouAreNotAloneActive(0, 10960, 155)
                || !APPartyManager.IsYouAreNotAloneActive(0, 10960, 160)
                || !APPartyManager.IsYouAreNotAloneActive(0, 10960, 163))
            {
                throw new Exception("IsYouAreNotAloneActive returned unexpected state.");
            }

            var prevState = APPartyManager.TestStateOverride;
            var prevUser = APPartyManager.TestUserControlOverride;
            var prevFld = APPartyManager.TestFieldMapOverride;
            var prevSc = APPartyManager.TestScenarioCounterOverride;
            var prevBtl = APPartyManager.TestBattleMapOverride;
            bool prevSusp = APPartyManager.IsPartyRestorationSuspended;

            try
            {
                var ynaFF9 = new FF9StateGlobal();
                var pZidane = new PLAYER { info = new PLAYER_INFO(CharacterId.Zidane, CharacterSerialNumber.ZIDANE_DAGGER, 0, 0, 0, CharacterPresetId.Zidane) };
                var pVivi = new PLAYER { info = new PLAYER_INFO(CharacterId.Vivi, CharacterSerialNumber.VIVI, 0, 0, 0, CharacterPresetId.Vivi) };
                var pDagger = new PLAYER { info = new PLAYER_INFO(CharacterId.Garnet, CharacterSerialNumber.GARNET_LH_ROD, 0, 0, 0, CharacterPresetId.Garnet) };
                var pSteiner = new PLAYER { info = new PLAYER_INFO(CharacterId.Steiner, CharacterSerialNumber.STEINER_OUTDOOR, 0, 0, 0, CharacterPresetId.Steiner) };
                var pFreya = new PLAYER { info = new PLAYER_INFO(CharacterId.Freya, CharacterSerialNumber.FREIJA, 0, 0, 0, CharacterPresetId.Freya) };
                var pEiko = new PLAYER { info = new PLAYER_INFO(CharacterId.Eiko, CharacterSerialNumber.EIKO_FLUTE, 0, 0, 0, CharacterPresetId.Eiko) };
                var pAmarant = new PLAYER { info = new PLAYER_INFO(CharacterId.Amarant, CharacterSerialNumber.SALAMANDER, 0, 0, 0, CharacterPresetId.Amarant) };
                var pQuina = new PLAYER { info = new PLAYER_INFO(CharacterId.Quina, (CharacterSerialNumber)0, 0, 0, 0, CharacterPresetId.Quina) };

                ynaFF9.player[CharacterId.Zidane] = pZidane;
                ynaFF9.player[CharacterId.Vivi] = pVivi;
                ynaFF9.player[CharacterId.Garnet] = pDagger;
                ynaFF9.player[CharacterId.Steiner] = pSteiner;
                ynaFF9.player[CharacterId.Freya] = pFreya;
                ynaFF9.player[CharacterId.Eiko] = pEiko;
                ynaFF9.player[CharacterId.Amarant] = pAmarant;
                ynaFF9.player[CharacterId.Quina] = pQuina;

                APSaveManager.OnNewGame();
                var rec = APReceiver.Instance;
                rec.RecruitCharacter(CharacterId.Vivi, "Vivi", "Player1");
                rec.RecruitCharacter(CharacterId.Garnet, "Dagger", "Player1");
                rec.RecruitCharacter(CharacterId.Steiner, "Steiner", "Player1");
                rec.RecruitCharacter(CharacterId.Freya, "Freya", "Player1");
                rec.RecruitCharacter(CharacterId.Eiko, "Eiko", "Player1");
                // Leave Amarant & Quina unrecruited, and Zidane in reserve (not in active 4-member SavedParty)

                APPartyManager.TestStateOverride = ynaFF9;
                APPartyManager.TestUserControlOverride = true;
                APPartyManager.TestFieldMapOverride = 2705;
                APPartyManager.TestScenarioCounterOverride = 10920;
                APPartyManager.TestBattleMapOverride = 0;
                APPartyManager.IsPartyRestorationSuspended = false;

                APPartyManager.SetPartyAuthoritative(0, CharacterId.Vivi);
                APPartyManager.SetPartyAuthoritative(1, CharacterId.Garnet);
                APPartyManager.SetPartyAuthoritative(2, CharacterId.Steiner);
                APPartyManager.SetPartyAuthoritative(3, CharacterId.Eiko);
                APPartyManager.RecordPlayerParty(true);

                // Enter 2706 cutscene (no user control): script tries to wipe all 4 slots and inject Amarant/Freya/Zidane
                APPartyManager.TestFieldMapOverride = 2706;
                APPartyManager.TestUserControlOverride = false;
                for (int s = 0; s < 4; s++)
                    APPartyManager.Detour_FF9Play_SetParty(s, CharacterId.NONE);
                APPartyManager.Detour_FF9Play_SetParty(0, CharacterId.Amarant);
                APPartyManager.Detour_FF9Play_SetParty(1, CharacterId.Freya);
                APPartyManager.Detour_FF9Play_SetParty(2, CharacterId.Zidane);

                // Check Wave 1 (155 Amdusias), Wave 2 (160 Abadon), Wave 3 (163 Shell Dragon) all preserve [Vivi, Garnet, Steiner, Eiko]
                foreach (int waveBtl in new[] { 155, 160, 163 })
                {
                    APPartyManager.TestBattleMapOverride = waveBtl;
                    APPartyManager.EnsureBattlePartyReady();
                    if (ynaFF9.party.member[0]?.info?.slot_no != CharacterId.Vivi
                        || ynaFF9.party.member[1]?.info?.slot_no != CharacterId.Garnet
                        || ynaFF9.party.member[2]?.info?.slot_no != CharacterId.Steiner
                        || ynaFF9.party.member[3]?.info?.slot_no != CharacterId.Eiko)
                    {
                        throw new Exception($"Pandemonium battle {waveBtl} altered player's chosen active party.");
                    }
                }

                // Verify 2-member chosen party [Vivi, Eiko, NONE, NONE] cannot have slots 2..3 padded by recruited/unrecruited script AddParty calls
                APPartyManager.TestBattleMapOverride = 0;
                APPartyManager.TestUserControlOverride = true;
                APPartyManager.SetPartyAuthoritative(0, CharacterId.Vivi);
                APPartyManager.SetPartyAuthoritative(1, CharacterId.Eiko);
                APPartyManager.SetPartyAuthoritative(2, CharacterId.NONE);
                APPartyManager.SetPartyAuthoritative(3, CharacterId.NONE);
                APPartyManager.RecordPlayerParty(true);

                APPartyManager.TestFieldMapOverride = 2707;
                APPartyManager.TestUserControlOverride = false;
                for (int s = 0; s < 4; s++)
                    APPartyManager.Detour_FF9Play_SetParty(s, CharacterId.NONE);
                APPartyManager.Detour_FF9Play_SetParty(0, CharacterId.Zidane);
                APPartyManager.Detour_FF9Play_SetParty(1, CharacterId.Steiner);
                APPartyManager.Detour_FF9Play_SetParty(2, CharacterId.Quina);
                APPartyManager.TestBattleMapOverride = 160;
                APPartyManager.EnsureBattlePartyReady();
                if (ynaFF9.party.member[0]?.info?.slot_no != CharacterId.Vivi
                    || ynaFF9.party.member[1]?.info?.slot_no != CharacterId.Eiko
                    || ynaFF9.party.member[2] != null
                    || ynaFF9.party.member[3] != null)
                {
                    throw new Exception("You're Not Alone script injected unexpected allies into player's 2-member party.");
                }

                // Post-sequence (ScenarioCounter >= 10960): chosen SavedParty [Vivi, Eiko, NONE, NONE] stays intact
                APPartyManager.TestFieldMapOverride = 2708;
                APPartyManager.TestBattleMapOverride = 0;
                APPartyManager.TestScenarioCounterOverride = 10960;
                APPartyManager.EnforceCleanPartyState();
                if (ynaFF9.party.member[0]?.info?.slot_no != CharacterId.Vivi
                    || ynaFF9.party.member[1]?.info?.slot_no != CharacterId.Eiko
                    || ynaFF9.party.member[2] != null)
                {
                    throw new Exception("SavedParty was not preserved after You're Not Alone sequence ended.");
                }
            }
            finally
            {
                APPartyManager.SavedParty[0] = CharacterId.Zidane;
                APPartyManager.SavedParty[1] = CharacterId.NONE;
                APPartyManager.SavedParty[2] = CharacterId.NONE;
                APPartyManager.SavedParty[3] = CharacterId.NONE;
                APPartyManager.TestStateOverride = prevState;
                APPartyManager.TestUserControlOverride = prevUser;
                APPartyManager.TestFieldMapOverride = prevFld;
                APPartyManager.TestScenarioCounterOverride = prevSc;
                APPartyManager.TestBattleMapOverride = prevBtl;
                APPartyManager.IsPartyRestorationSuspended = prevSusp;
                APSaveManager.OnNewGame();
            }

            // 4. Archipelago_<seed>.log filename switching & boot log preservation
            if (APBootstrap.SanitizeSeedForFilename("seed/123:test*") != "seed_123_test_")
                throw new Exception("SanitizeSeedForFilename failed to replace invalid characters.");

            string prevLogPath = APBootstrap.LogFilePath;
            string tempLogDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ff9_ap_log_test_" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(tempLogDir);
            try
            {
                string initialLog = System.IO.Path.Combine(tempLogDir, "Archipelago.log");
                APBootstrap.ConfigureLogFileForTest(initialLog);
                APBootstrap.Log("boot-before-seed");
                APBootstrap.SetSeedLogName("seed/abc", tempLogDir);
                APBootstrap.Log("connected-after-seed");

                string expectedLog = System.IO.Path.Combine(tempLogDir, "Archipelago_seed_abc.log");
                if (!string.Equals(APBootstrap.LogFilePath, expectedLog, StringComparison.OrdinalIgnoreCase)
                    || !System.IO.File.Exists(expectedLog))
                {
                    throw new Exception($"Expected seed log file at {expectedLog}, actual={APBootstrap.LogFilePath}");
                }
                string logContent = System.IO.File.ReadAllText(expectedLog);
                if (!logContent.Contains("boot-before-seed") || !logContent.Contains("connected-after-seed"))
                    throw new Exception("Seed log file missing pre-seed or post-seed log lines.");
            }
            finally
            {
                APBootstrap.ConfigureLogFileForTest(prevLogPath);
                try { System.IO.Directory.Delete(tempLogDir, true); } catch { }
            }

        }

        // Test 47: Disc 2 Treno Power Belt (Map 901 vs Map 908), World Map settle release, and Bridge Seed Log switch
        [TestCase(14, "[TEST 47] Disc 2 Treno Power Belt, World Map settle guard & Bridge RoomInfo Seed Log")]
        public static void Test47_Disc2TrenoPowerBeltSettleAndSeedLog()
        {

            byte[] evGlob = new byte[1024];
            evGlob[353] = 1 << 6; // Simulate Four-Armed Man vanished bit (VARL_GenBool_2830) before Power Belt claimed
            int savedSc = 0;

            // Entering Map 901 from 4455 drops to 4420 (< 4435), sets 2831=1, clears 2830=0
            int sc901 = APEntranceManager.ApplyDisc2TrenoPowerBeltState(901, 4455, evGlob, ref savedSc);
            if (sc901 != 4420 || savedSc != 4455)
                throw new Exception($"Expected 4420/saved=4455 on 901 entry, got {sc901}/saved={savedSc}");
            if ((evGlob[353] & (1 << 7)) == 0)
                throw new Exception("VARL_GenBool_2831 must be set on Map 901 entry.");
            if ((evGlob[353] & (1 << 6)) != 0)
                throw new Exception("VARL_GenBool_2830 must be cleared while Power Belt (VARL_GenBool_7348) is unclaimed.");

            // Walking into Bishop's House inner room (915) keeps active counter, walking out to 908 restores 4455
            if (APEntranceManager.ApplyDisc2TrenoPowerBeltState(915, sc901, evGlob, ref savedSc) != 4420)
                throw new Exception("Map 915 should preserve active 901 ScenarioCounter.");
            int sc908 = APEntranceManager.ApplyDisc2TrenoPowerBeltState(908, sc901, evGlob, ref savedSc);
            if (sc908 != 4455 || savedSc != 0)
                throw new Exception($"Expected 4455/saved=0 on Map 908 exit, got {sc908}/saved={savedSc}");

            // Once Power Belt claimed (VARL_GenBool_7348 = bit 4 of byte 918) and post-Supersoft (4470), preserves 2830 and restores 4470
            evGlob[918] |= 1 << 4;
            evGlob[353] |= 1 << 6;
            int scAfterTot = APEntranceManager.ApplyDisc2TrenoPowerBeltState(901, 4470, evGlob, ref savedSc);
            if (scAfterTot != 4420 || (evGlob[353] & (1 << 6)) == 0)
                throw new Exception("Claimed Power Belt should keep VARL_GenBool_2830 intact.");
            if (APEntranceManager.ApplyDisc2TrenoPowerBeltState(908, scAfterTot, evGlob, ref savedSc) != 4470 || savedSc != 0)
                throw new Exception("Exiting Map 901 after Tot Supersoft must restore 4470.");

            // Disc 3/4 Treno (7200) untouched
            if (APEntranceManager.ApplyDisc2TrenoPowerBeltState(901, 7200, evGlob, ref savedSc) != 7200)
                throw new Exception("Disc 3/4 ScenarioCounter 7200 must remain untouched on Map 901.");

            // Qu's Marsh anti-recruit guard sets VARL_GenBool_3247 (gEventGlobal[405] bit 7)
            byte[] marshGlob = new byte[1024];
            if (APEntranceManager.ApplyQuMarshAntiRecruitState(850, marshGlob) || marshGlob[405] != 0)
                throw new Exception("Non-Qu's-Marsh maps must not modify gEventGlobal[405].");
            if (!APEntranceManager.ApplyQuMarshAntiRecruitState(650, marshGlob) || (marshGlob[405] & (1 << 7)) == 0)
                throw new Exception("Entering Map 650 must set VARL_GenBool_3247 (bit 7 of gEventGlobal[405]).");
            if (APEntranceManager.ApplyQuMarshAntiRecruitState(657, marshGlob))
                throw new Exception("Second Qu's Marsh map entry should report false (already set) while keeping bit set.");
            if ((marshGlob[405] & (1 << 7)) == 0)
                throw new Exception("VARL_GenBool_3247 bit must remain set across Qu's Marsh maps.");

            // Cleyra Sandpit Quina event guard sets VARL_GenUInt8_484=3 and clears VARL_GenBool_3884 while Map 1005 ledge chests remain unclaimed
            byte[] cleyraGlob = new byte[1024];
            cleyraGlob[484] = 99;
            cleyraGlob[485] = 1 << 4; // VARL_GenBool_3884 set
            if (APEntranceManager.ApplyCleyraSandpitState(1051, 4700, cleyraGlob) || cleyraGlob[484] != 99 || cleyraGlob[485] != (1 << 4))
                throw new Exception("Non-1052 maps must not modify Cleyra sandpit state.");
            if (APEntranceManager.ApplyCleyraSandpitState(1052, 4725, cleyraGlob) || cleyraGlob[484] != 99 || cleyraGlob[485] != (1 << 4))
                throw new Exception("Map 1052 at/after Antlion (SC >= 4725) must not modify Cleyra sandpit state.");
            if (!APEntranceManager.ApplyCleyraSandpitState(1052, 4700, cleyraGlob) || cleyraGlob[484] != 3 || (cleyraGlob[485] & (1 << 4)) != 0)
                throw new Exception("Map 1052 before Antlion must set VARL_GenUInt8_484=3 and clear VARL_GenBool_3884.");

            // If only Silk Robe (VARL_GenBool_7333, bit 5 of byte 916) was claimed and player fell before grabbing Magician Shoes, still re-arm
            cleyraGlob[916] = 1 << 5;
            cleyraGlob[485] = 1 << 4;
            if (!APEntranceManager.ApplyCleyraSandpitState(1052, 4700, cleyraGlob) || (cleyraGlob[485] & (1 << 4)) != 0)
                throw new Exception("Map 1052 must still clear VARL_GenBool_3884 when only one Map 1005 ledge chest is claimed.");

            // Once both Silk Robe (bit 5) and Magician Shoes (bit 6) are claimed, preserve VARL_GenBool_3884
            cleyraGlob[916] |= 1 << 6;
            cleyraGlob[485] = 1 << 4;
            if (APEntranceManager.ApplyCleyraSandpitState(1052, 4700, cleyraGlob) || (cleyraGlob[485] & (1 << 4)) == 0)
                throw new Exception("Map 1052 must preserve VARL_GenBool_3884 once both Map 1005 ledge chests are claimed.");

            // World return settle guard: 20 frames or unsynced snap-backs must NOT release
            int stableFrames = 14;
            if (APEntranceManager.ShouldReleaseWorldReturnSettle(20, ref stableFrames, true, true))
                throw new Exception("Should not release at only 20 settle frames.");
            stableFrames = 14;
            if (APEntranceManager.ShouldReleaseWorldReturnSettle(45, ref stableFrames, false, true) || stableFrames != 0)
                throw new Exception("Engine snap-back must reset consecutiveStableFrames and refuse release.");
            for (int f = 1; f <= 14; f++)
            {
                if (APEntranceManager.ShouldReleaseWorldReturnSettle(45 + f, ref stableFrames, true, true))
                    throw new Exception("Released too early before 15 consecutive stable frames.");
            }
            if (!APEntranceManager.ShouldReleaseWorldReturnSettle(60, ref stableFrames, true, true))
                throw new Exception("Expected release once settle >= 45 and stable >= 15.");

            // Bridge NotifyBridgeSeedName switches Archipelago_<seed>.log cleanly
            string tmpLogDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ff9_ap_seed_test_" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(tmpLogDir);
            try
            {
                string defaultLog = System.IO.Path.Combine(tmpLogDir, "Archipelago.log");
                APBootstrap.ConfigureLogFileForTest(defaultLog);
                APBootstrap.Log("pre-seed startup line");
                APClientManager.Instance.NotifyBridgeSeedName("95759804909167888032");
                APBootstrap.Log("post-seed line");
                string seedLog = System.IO.Path.Combine(tmpLogDir, "Archipelago_95759804909167888032.log");
                if (!System.IO.File.Exists(seedLog))
                    throw new Exception("Seed log file was not created by NotifyBridgeSeedName.");
                string seedText = System.IO.File.ReadAllText(seedLog);
                if (!seedText.Contains("pre-seed startup line") || !seedText.Contains("post-seed line"))
                    throw new Exception("Seed log file missing migrated startup or post-seed content.");
            }
            finally
            {
                APBootstrap.ConfigureLogFileForTest(null);
                try { System.IO.Directory.Delete(tmpLogDir, true); } catch { }
            }

        }

        // Test 50: Blue Narciss Harbor Gating (Alexandria 2403 & Lindblum 2173) and Era Prompt Config
        [TestCase(15, "[TEST 50] Blue Narciss harbor gating (2403/2173) & era prompt config")]
        public static void Test50_BlueNarcissHarborGatingAndEraPrompt()
        {

            APEntranceManager.Reset();
            APEntranceManager.BypassGates = false;

            // Both harbor maps must be registered in the gate table and blocked without passes
            if (!APEntranceManager.IsGated(2403, out var alexHarborGate) || alexHarborGate?.LocationName != "Alexandria" || APEntranceManager.HasAccess(alexHarborGate))
                throw new Exception("Alexandria Harbor (Map 2403) must be gated without Progressive Alexandria Pass.");
            if (!APEntranceManager.IsGated(2173, out var lindHarborGate) || lindHarborGate?.LocationName != "Lindblum" || APEntranceManager.HasAccess(lindHarborGate))
                throw new Exception("Lindblum Harbor (Map 2173) must be gated without Progressive Lindblum Pass.");

            // Without passes, TryGetMultiEraTownConfig must recognize 2403 & 2173 and yield 0 era options
            if (!APEntranceManager.TryGetMultiEraTownConfig(2403, out string alexTown, out var alexOptsEmpty, out string alexReq) ||
                alexTown != "Alexandria" || alexReq != "Progressive Alexandria Pass" || alexOptsEmpty.Length != 0)
            {
                throw new Exception("Map 2403 should route through Alexandria multi-era config with 0 options when locked.");
            }
            if (!APEntranceManager.TryGetMultiEraTownConfig(2173, out string lindTown, out var lindOptsEmpty, out string lindReq) ||
                lindTown != "Lindblum" || lindReq != "Progressive Lindblum Pass" || lindOptsEmpty.Length != 0)
            {
                throw new Exception("Map 2173 should route through Lindblum multi-era config with 0 options when locked.");
            }

            // With 2 Progressive Alexandria Passes and 2 Progressive Lindblum Passes, harbor maps expose multiple era options
            APEntranceManager.UnlockItem("Progressive Alexandria Pass");
            APEntranceManager.UnlockItem("Progressive Alexandria Pass");
            APEntranceManager.UnlockItem("Progressive Lindblum Pass");
            APEntranceManager.UnlockItem("Progressive Lindblum Pass");

            if (!APEntranceManager.HasAccess(alexHarborGate))
                throw new Exception("Map 2403 should be unlocked after receiving Progressive Alexandria Pass.");
            if (!APEntranceManager.HasAccess(lindHarborGate))
                throw new Exception("Map 2173 should be unlocked after receiving Progressive Lindblum Pass.");

            if (!APEntranceManager.TryGetMultiEraTownConfig(2403, out _, out var alexOptsUnlocked, out _) || alexOptsUnlocked.Length != 2)
                throw new Exception($"Expected 2 Alexandria era options on Map 2403, got {alexOptsUnlocked?.Length ?? -1}.");
            if (!APEntranceManager.TryGetMultiEraTownConfig(2173, out _, out var lindOptsUnlocked, out _) || lindOptsUnlocked.Length != 2)
                throw new Exception($"Expected 2 Lindblum era options on Map 2173, got {lindOptsUnlocked?.Length ?? -1}.");

            // Blue Narciss transport (7) keeps 7 on 9003 and upgrades directly into airships (8 on 9007, 9 on 9008)
            if (APEntranceManager.ResolveRestoredWorldTransport(7, 9003) != 7)
                throw new Exception("ResolveRestoredWorldTransport(7, 9003) must preserve Blue Narciss control.");
            if (APEntranceManager.ResolveRestoredWorldTransport(7, 9007) != 8)
                throw new Exception("ResolveRestoredWorldTransport(7, 9007) must upgrade Blue Narciss directly to Hilda Garde 3.");
            if (APEntranceManager.ResolveRestoredWorldTransport(7, 9008) != 9)
                throw new Exception("ResolveRestoredWorldTransport(7, 9008) must upgrade Blue Narciss directly to Invincible.");
            if (APEntranceManager.ResolveRestoredWorldTransport(7, 9000) != 0)
                throw new Exception("ResolveRestoredWorldTransport(7, 9000) must fall back to 0 on non-playable map.");

            var seaEntryPos = new UnityEngine.Vector3(865.4f, 0.0f, -1102.9f);
            var liftedHg3Pos = APEntranceManager.ResolveRestoredWorldReturnAbsPos(seaEntryPos, 7, 8);
            if (Math.Abs(liftedHg3Pos.x - 865.4f) > 0.01f
                || Math.Abs(liftedHg3Pos.y - APEntranceManager.AirshipUpgradeHoverAltitude) > 0.01f
                || Math.Abs(liftedHg3Pos.z - (-1102.9f)) > 0.01f)
                throw new Exception("ResolveRestoredWorldReturnAbsPos must keep open-water XZ and lift Y to hover altitude when upgrading 7 -> 8.");

            var keptSeaPos = APEntranceManager.ResolveRestoredWorldReturnAbsPos(seaEntryPos, 7, 7);
            if (Math.Abs(keptSeaPos.y - 0.0f) > 0.01f)
                throw new Exception("ResolveRestoredWorldReturnAbsPos must keep sea level Y when remaining on Blue Narciss (7 -> 7).");

            var highEntryPos = new UnityEngine.Vector3(865.4f, 42.5f, -1102.9f);
            var keptHighPos = APEntranceManager.ResolveRestoredWorldReturnAbsPos(highEntryPos, 7, 9);
            if (Math.Abs(keptHighPos.y - 42.5f) > 0.01f)
                throw new Exception("ResolveRestoredWorldReturnAbsPos must preserve already-higher altitude when upgrading 7 -> 9.");

            var landFootPos = new UnityEngine.Vector3(945.1f, 3.9f, -992.8f);
            var keptFootPos = APEntranceManager.ResolveRestoredWorldReturnAbsPos(landFootPos, 0, 0);
            if (Math.Abs(keptFootPos.y - 3.9f) > 0.01f)
                throw new Exception("ResolveRestoredWorldReturnAbsPos must leave on-foot coordinates unchanged.");

            // Per-starting_zone vehicle ocean spawn coordinates
            var expectedVehicles = new (int Zone, float X, float Y, float Z)[]
            {
                (0, 889.9f, -0.7f, -995.8f),
                (1, 1064.0f, 0.0f, -363.5f),
                (2, 889.9f, -0.7f, -995.8f),
                (3, 467.0f, -0.7f, -249.0f),
                (4, 620.4f, -0.7f, -1148.0f),
            };
            foreach (var ev in expectedVehicles)
            {
                var v = APSpawnManager.GetStartingZoneVehicleWorldAbsPos(ev.Zone);
                if (Math.Abs(v.x - ev.X) > 0.01f || Math.Abs(v.y - ev.Y) > 0.01f || Math.Abs(v.z - ev.Z) > 0.01f)
                    throw new Exception($"Zone {ev.Zone} vehicle spawn mismatch: got {v}, expected ({ev.X}, {ev.Y}, {ev.Z}).");
            }
            // Every starting zone airship spawn must stay well clear of Zidane's spawn coordinates (>= 16 units away)
            for (int z = 0; z <= 4; z++)
            {
                var pPos = APSpawnManager.GetStartingZoneWorldAbsPos(z);
                var aPos = APSpawnManager.GetStartingZoneVehicleWorldAbsPos(z, true);
                if (APEntranceManager.IsHorizontallyWithinDistance(pPos, aPos, 16.0f))
                    throw new Exception($"Zone {z} airship spawn {aPos} is too close to Zidane spawn {pPos}.");
            }
            // Forgotten Continent airship spawn must be at dedicated flat-land coordinates outside Oeilvert
            var fcAirship = APSpawnManager.GetStartingZoneVehicleWorldAbsPos(2, true);
            if (Math.Abs(fcAirship.x - 428.5f) > 0.01f || Math.Abs(fcAirship.y - 3.0f) > 0.01f || Math.Abs(fcAirship.z - (-799.5f)) > 0.01f)
                throw new Exception($"Forgotten Continent airship spawn mismatch: got {fcAirship}, expected (428.5, 3.0, -799.5).");

            // Upgrading 9003 -> 9007 on Forgotten Continent spawns airship clear of Zidane's boarding hitbox (+18.0f)
            var fcPlayerPos = new UnityEngine.Vector3(430.0f, 3.0f, -750.0f);
            var mistOceanDefault = APSpawnManager.GetStartingZoneVehicleWorldAbsPos(2, false);
            var upgradedFcPos = APEntranceManager.ResolveAirshipUpgradeVehiclePos(2, fcPlayerPos, mistOceanDefault, 9003, 9007, false);
            if (Math.Abs(upgradedFcPos.x - 448.0f) > 0.01f || Math.Abs(upgradedFcPos.y - 3.0f) > 0.01f || Math.Abs(upgradedFcPos.z - (-750.0f)) > 0.01f)
                throw new Exception($"Forgotten Continent 9003->9007 upgrade spawn mismatch: got {upgradedFcPos}.");

            // Exiting a dungeon directly onto 9007 with untracked boat position also relocates airship clear of player
            var indoorsExitFcPos = APEntranceManager.ResolveAirshipUpgradeVehiclePos(2, fcPlayerPos, mistOceanDefault, 9007, 9007, false);
            if (Math.Abs(indoorsExitFcPos.x - 448.0f) > 0.01f || Math.Abs(indoorsExitFcPos.y - 3.0f) > 0.01f || Math.Abs(indoorsExitFcPos.z - (-750.0f)) > 0.01f)
                throw new Exception($"Forgotten Continent indoors->9007 airship spawn mismatch: got {indoorsExitFcPos}.");

            // Once airship is already tracked on land, upgrading 9007 -> 9008 keeps its parked location unchanged (even close to Zidane)
            var parkedOnLand = new UnityEngine.Vector3(945.0f, 3.9f, -992.0f);
            var upgradedInvinciblePos = APEntranceManager.ResolveAirshipUpgradeVehiclePos(2, fcPlayerPos, parkedOnLand, 9007, 9008, true);
            if (Math.Abs(upgradedInvinciblePos.x - 945.0f) > 0.01f || Math.Abs(upgradedInvinciblePos.z - (-992.0f)) > 0.01f)
                throw new Exception($"9007->9008 upgrade should preserve parked airship location: got {upgradedInvinciblePos}.");
            var closeParkedAirship = new UnityEngine.Vector3(fcPlayerPos.x + 6.0f, fcPlayerPos.y, fcPlayerPos.z);
            if (APEntranceManager.ResolveAirshipUpgradeVehiclePos(2, fcPlayerPos, closeParkedAirship, 9007, 9008, true) != closeParkedAirship)
                throw new Exception("Already-parked airship must stay at its tracked position instead of moving on return.");

            if (APEntranceManager.SetWorldVehiclePosition(APSpawnManager.GetStartingZoneVehicleWorldAbsPos(3)))
                throw new Exception("SetWorldVehiclePosition should safely return false offline without WMWorld.");

            // Shift+F10 BypassGates must keep World Map 9003 (Blue Narciss) unless airships are unlocked
            APEntranceManager.Reset();
            APEntranceManager.BypassGates = true;
            if (APEntranceManager.GetTargetWorldMapNo(9003) != 9003)
                throw new Exception("GetTargetWorldMapNo(9003) with BypassGates=true must keep 9003 when Invincible/HG3 are locked.");
            APEntranceManager.UnlockItem("Invincible");
            if (APEntranceManager.GetTargetWorldMapNo(9003) != 9008)
                throw new Exception("GetTargetWorldMapNo(9003) with Invincible unlocked must return 9008.");
            APEntranceManager.Reset();

        }

        // Test 52: BUG-011 (Error Env Slot=1), BUG-014 (PostRestore Drift), BUG-015 (Hide Vehicle on Chocobo)
        [TestCase(16, "[TEST 52] BUG-011/014/015 fixes (debug popup, post-restore drift, chocobo vehicle hiding)")]
        public static void Test52_Bug011_014_015Fixes()
        {

            // BUG-015: Locked vehicles must stay hidden on foot (0) AND while mounted on any Chocobo (1..6)
            for (int ctrl = 0; ctrl <= 6; ctrl++)
            {
                if (!APEntranceManager.ShouldHideWorldVehicle("Blue Narciss", bypassGates: false, hasItem: false, controlNo: ctrl))
                    throw new Exception($"Expected locked Blue Narciss to stay hidden for controlNo={ctrl}.");
            }
            if (APEntranceManager.ShouldHideWorldVehicle("Blue Narciss", bypassGates: false, hasItem: true, controlNo: 1))
                throw new Exception("Unlocked Blue Narciss should NOT be hidden while riding Chocobo.");
            if (APEntranceManager.ShouldHideWorldVehicle("Blue Narciss", bypassGates: true, hasItem: false, controlNo: 1))
                throw new Exception("BypassGates=true should NOT hide vehicle.");
            if (APEntranceManager.ShouldHideWorldVehicle("Blue Narciss", bypassGates: false, hasItem: false, controlNo: 7))
                throw new Exception("Should not hide vehicle when controlNo >= 7.");

            // BUG-014 + Playthrough fixes: PostRestore drift catches sudden stationary snap-back without yanking walking players back
            if (!APEntranceManager.ShouldResnapPostRestoreDrift(21f * 21f, isFlying: false, isMoving: false))
                throw new Exception("Expected 21-unit stationary drift to trigger re-snap.");
            if (APEntranceManager.ShouldResnapPostRestoreDrift(21f * 21f, isFlying: false, isMoving: true))
                throw new Exception("Expected 21-unit moving player NOT to trigger re-snap.");
            if (APEntranceManager.ShouldResnapPostRestoreDrift(10f * 10f, isFlying: false, isMoving: false))
                throw new Exception("Expected 10-unit drift NOT to trigger re-snap.");
            if (!APEntranceManager.ShouldResnapPostRestoreDrift(65f * 65f, isFlying: false, isMoving: true))
                throw new Exception("Expected >60-unit single-frame warp to trigger re-snap unconditionally.");
            if (APEntranceManager.ShouldResnapPostRestoreDrift(65f * 65f, isFlying: true, isMoving: false))
                throw new Exception("Expected flying vehicle NOT to trigger re-snap.");
            // Lindblum/Iifa walking past 15 units smoothly must NOT yank back even when isMoving flickers false
            if (APEntranceManager.ShouldResnapPostRestoreDrift(250f, frameDeltaHorizDistSq: 0.25f, isFlying: false, isMoving: false, playerWalkedAway: false, resnapCount: 0))
                throw new Exception("Expected smooth walking drift (>15u total, <8u frame delta) NOT to trigger re-snap.");
            if (APEntranceManager.ShouldResnapPostRestoreDrift(441f, frameDeltaHorizDistSq: 441f, isFlying: false, isMoving: false, playerWalkedAway: true, resnapCount: 0))
                throw new Exception("Expected playerWalkedAway=true NOT to trigger re-snap.");
            if (APEntranceManager.ShouldResnapPostRestoreDrift(441f, frameDeltaHorizDistSq: 441f, isFlying: false, isMoving: false, playerWalkedAway: false, resnapCount: APEntranceManager.PostRestoreMaxResnaps))
                throw new Exception("Expected resnapCount >= PostRestoreMaxResnaps NOT to trigger re-snap.");
            if (Math.Abs(APEntranceManager.DefaultEstoGazaWorldAbsPos.x - 400.4f) > 0.01f
                || Math.Abs(APEntranceManager.DefaultEstoGazaWorldAbsPos.z - (-238.0f)) > 0.01f
                || (APEntranceManager.DefaultEstoGazaWorldAbsPos - APSpawnManager.GetStartingZoneWorldAbsPos(3)).sqrMagnitude > 0.01f)
                throw new Exception("Expected DefaultEstoGazaWorldAbsPos and Lost Continent spawn to match walkable (400.4, 4.5, -238.0).");

            // BUG-011: Error Env Play() Slot=0, Slot=1, color-tagged raw FF9 phrase, and line-broken variants suppressed with [TIME=1][ENDN]
            APDialogHook.Clear();
            foreach (string dbg in new[]
            {
                "Error Env Play() Slot=0",
                "Error Env Play() Slot=1",
                "Error Env\nPlay() Slot=1",
                "[STRT=94,2][D06050][HSHD]Error [C8B040][HSHD]Env Play()\n[68C0D8][HSHD]Slot=1"
            })
            {
                if (!APDialogHook.IsEngineDebugPopup(dbg))
                    throw new Exception($"Expected IsEngineDebugPopup=true for '{dbg}'.");
                string rewritten = APDialogHook.RewriteDialogPhraseIfPending(dbg);
                if (rewritten != "[TIME=1][ENDN]")
                    throw new Exception($"Expected '[TIME=1][ENDN]' for '{dbg}', got '{rewritten}'.");
            }
            if (APDialogHook.IsEngineDebugPopup("Received Potion!"))
                throw new Exception("Normal dialog must not be flagged as engine debug popup.");

            // Gizamaluke Bell 4-bell mapping & Gate Arch 850/851/852 -> 854/855/856 aliasing
            var checkedBells = new HashSet<long>();
            long bellLoc;
            if (!APLocationMapper.TryGetLocationIdForPickup(702, 12, 268, checkedBells, out bellLoc) || bellLoc != APLocationMapper.BaseLocationId + 702012)
                throw new Exception($"Expected Map 702 soldier bell 19702012, got {bellLoc}.");
            checkedBells.Add(bellLoc);
            if (!APLocationMapper.TryGetLocationIdForPickup(703, 10, 268, checkedBells, out bellLoc) || bellLoc != APLocationMapper.BaseLocationId + 703010)
                throw new Exception($"Expected Map 703 Black Mage #1 bell 19703010, got {bellLoc}.");
            checkedBells.Add(bellLoc);
            if (!APLocationMapper.TryGetLocationIdForPickup(703, 10, 268, checkedBells, out bellLoc) || bellLoc != APLocationMapper.BaseLocationId + 100703010)
                throw new Exception($"Expected Map 703 Black Mage #2 bell 119703010, got {bellLoc}.");
            checkedBells.Add(bellLoc);
            if (!APLocationMapper.TryGetLocationIdForPickup(704, 13, 268, checkedBells, out bellLoc) || bellLoc != APLocationMapper.BaseLocationId + 704013)
                throw new Exception($"Expected Map 704 ChestA bell 19704013, got {bellLoc}.");
            long archAliasLoc;
            if (!APLocationMapper.TryGetLocationIdForPickup(850, 8, 238, null, out archAliasLoc) || archAliasLoc != APLocationMapper.BaseLocationId + 854005)
                throw new Exception($"Expected Map 850 Ether alias -> 19854005, got {archAliasLoc}.");
            if (!APLocationMapper.TryGetLocationIdForPickup(808, 4, 2610, null, out archAliasLoc) || archAliasLoc != APLocationMapper.BaseLocationId + 805004)
                throw new Exception($"Expected Map 808 1610 Gil alias -> 19805004, got {archAliasLoc}.");

        }

        // Test: Position-bounded World Map script triggers (Evil Forest / Cleyra) & Ship Bridge (Map 2850/2855) safety
        [TestCase(17, "[TEST] Bounded Evil Forest/Cleyra triggers & Map 2850/2855 Ship Bridge Safety")]
        public static void Test55_BoundedEvilForestCleyraAndShipTriggers()
        {

            // 1. Evil Forest trigger must match near Evil Forest (1215.4, 3.3, -751.5), including cells (37,23)-(38,23)
            var nearEvilForest = new UnityEngine.Vector3(1211.2f, 3.6f, -758.0f);
            if (!APEntranceManager.IsEvilForestWorldTriggerAtPosition(100, 92, nearEvilForest)
                || !APEntranceManager.IsEvilForestWorldTriggerAtPosition(192, 0, nearEvilForest))
            {
                throw new Exception("IsEvilForestWorldTriggerAtPosition must match when Zidane is actually at Evil Forest.");
            }

            // Stray mv39=1 from Alexandria Harbor (cell 42,21 -> ~1360,-688) or Lindblum south beach (~1050,-920) must be rejected
            var alexHarbor = new UnityEngine.Vector3(1360.0f, 1.0f, -688.0f);
            var lindblumBeach = new UnityEngine.Vector3(1050.0f, 1.0f, -920.0f);
            if (APEntranceManager.IsEvilForestWorldTriggerAtPosition(100, 1, alexHarbor)
                || APEntranceManager.IsEvilForestWorldTriggerAtPosition(100, 1, lindblumBeach)
                || APEntranceManager.IsEvilForestWorldTriggerAtPosition(92, 92, lindblumBeach))
            {
                throw new Exception("IsEvilForestWorldTriggerAtPosition must reject stray mapvar triggers far from Evil Forest.");
            }

            // 2. Cleyra trigger must match near DefaultCleyraWorldAbsPos and reject distant locations
            if (!APEntranceManager.IsCleyraWorldTriggerAtPosition(193, 0, APEntranceManager.DefaultCleyraWorldAbsPos)
                || !APEntranceManager.IsCleyraWorldTriggerAtPosition(100, 93, APEntranceManager.DefaultCleyraWorldAbsPos))
            {
                throw new Exception("IsCleyraWorldTriggerAtPosition must match at Cleyra coordinates.");
            }
            if (APEntranceManager.IsCleyraWorldTriggerAtPosition(193, 0, lindblumBeach)
                || APEntranceManager.IsCleyraWorldTriggerAtPosition(100, 93, nearEvilForest))
            {
                throw new Exception("IsCleyraWorldTriggerAtPosition must reject stray mapvar triggers far from Cleyra.");
            }

            // 3. Hilda Garde 3 (2850..2854) must enter with 10680 <= ScenarioCounter < 11090 so Erin exits cleanly (case +56 -> 9007)
            int hg3Scenario = APEntranceManager.GetDungeonEntryScenarioCounter(2850);
            if (hg3Scenario < 10680 || hg3Scenario >= 11090 || APEntranceManager.GetDungeonEntryScenarioCounter(2853) != hg3Scenario)
            {
                throw new Exception($"Expected Hilda Garde 3 (2850..2854) ScenarioCounter in [10680, 11090), got {hg3Scenario}.");
            }

            // 4. Blue Narciss (2855..2856) must enter with 9800 <= ScenarioCounter < 10400 so Helmsman exits cleanly (case +54 -> 9003)
            int bnScenario = APEntranceManager.GetDungeonEntryScenarioCounter(2855);
            if (bnScenario < 9800 || bnScenario >= 10400 || APEntranceManager.GetDungeonEntryScenarioCounter(2856) != bnScenario)
            {
                throw new Exception($"Expected Blue Narciss (2855..2856) ScenarioCounter in [9800, 10400), got {bnScenario}.");
            }

            // 5. World Map 9007 Shimmering Island cutscene (Map 2850, entrance=9990) must be distinguished from normal bridge (9999)
            if (!APEntranceManager.IsShimmeringIslandHildaGardeCutscene(2850, 9990)
                || APEntranceManager.IsShimmeringIslandHildaGardeCutscene(2850, 9999)
                || APEntranceManager.IsShimmeringIslandHildaGardeCutscene(2855, 9990))
            {
                throw new Exception("IsShimmeringIslandHildaGardeCutscene mismatch.");
            }

        }

        // Test: On-foot breadcrumb trail (Zamo Basin / Map 853 cliff/river warp regression) & FPS-independent World Map settle guards
        [TestCase(18, "[TEST] On-foot breadcrumb return trail & FPS-independent World Map settle guards")]
        public static void Test56_OnFootBreadcrumbTrailAndSettleGuards()
        {

            APEntranceManager.Reset();

            // 1. Repro Zamo Basin Map 853: player walks at Burmecia Arch, boards airship (clears trail),
            //    dismounts at Zamo Basin (1196.3, 2.9, -877.0), steps 1.5 units into gate -> must return to
            //    the real dismount point (1196.3, 2.9, -877.0), NEVER a synthetic 12-unit cliff/river projection.
            var burmeciaPos = new UnityEngine.Vector3(996.9f, 3.1f, -754.6f);
            APEntranceManager.RecordOnFootWorldPosition(burmeciaPos);
            APEntranceManager.ClearOnFootWorldTrail();
            if (APEntranceManager.HasSafeOnFootWorldPosition)
                throw new Exception("ClearOnFootWorldTrail must clear HasSafeOnFootWorldPosition.");

            var zamoDismount = new UnityEngine.Vector3(1196.3f, 2.9f, -877.0f);
            APEntranceManager.RecordOnFootWorldPosition(zamoDismount);
            var zamoGateTrigger = new UnityEngine.Vector3(1197.5f, 2.9f, -877.5f);
            if (!APEntranceManager.TryGetSafeReturnPositionFromTrail(zamoGateTrigger, 2.5f, 14.0f, out var zamoReturn))
                throw new Exception("Expected TryGetSafeReturnPositionFromTrail to return the real Zamo Basin dismount spot.");
            if ((zamoReturn - zamoDismount).sqrMagnitude > 0.001f)
                throw new Exception($"Expected exact Zamo Basin dismount pos {zamoDismount}, got {zamoReturn}.");

            // 2. Teleport discontinuity (> 20 units) auto-resets trail even without an explicit vehicle clear
            APEntranceManager.ClearOnFootWorldTrail();
            APEntranceManager.RecordOnFootWorldPosition(burmeciaPos);
            APEntranceManager.RecordOnFootWorldPosition(zamoDismount);
            if (!APEntranceManager.TryGetSafeReturnPositionFromTrail(zamoGateTrigger, 2.5f, 14.0f, out var afterJumpReturn)
                || (afterJumpReturn - zamoDismount).sqrMagnitude > 0.001f)
            {
                throw new Exception($"Teleport discontinuity must reset trail to {zamoDismount}, got {afterJumpReturn}.");
            }

            // 3. Curving walk along a narrow valley: returns an actual visited breadcrumb 2.5..14 units back
            //    and keeps SafeOnFootWorldPosition on a real visited ground point (~8 units back)
            APEntranceManager.ClearOnFootWorldTrail();
            var path = new[]
            {
                new UnityEngine.Vector3(100.0f, 3.0f, -100.0f),
                new UnityEngine.Vector3(102.0f, 3.0f, -100.0f),
                new UnityEngine.Vector3(104.0f, 3.0f, -100.0f),
                new UnityEngine.Vector3(106.0f, 3.0f, -100.0f),
                new UnityEngine.Vector3(108.0f, 3.0f, -100.0f),
                new UnityEngine.Vector3(110.0f, 3.0f, -100.0f),
                new UnityEngine.Vector3(110.0f, 3.0f, -102.0f),
                new UnityEngine.Vector3(110.0f, 3.0f, -104.0f),
                new UnityEngine.Vector3(110.0f, 3.0f, -106.0f),
            };
            foreach (var pt in path)
                APEntranceManager.RecordOnFootWorldPosition(pt);

            var gateEntry = new UnityEngine.Vector3(110.0f, 3.0f, -106.5f);
            if (!APEntranceManager.TryGetSafeReturnPositionFromTrail(gateEntry, 2.5f, 14.0f, out var bendReturn))
                throw new Exception("Expected breadcrumb return point along curving path.");
            bool isVisitedPoint = false;
            foreach (var pt in path)
            {
                if ((pt - bendReturn).sqrMagnitude < 0.001f) { isVisitedPoint = true; break; }
            }
            if (!isVisitedPoint)
                throw new Exception($"Return point {bendReturn} was not an actual visited breadcrumb.");
            if ((bendReturn - new UnityEngine.Vector3(110.0f, 3.0f, -104.0f)).sqrMagnitude > 0.001f)
                throw new Exception($"Expected most recent visited point >= 2.5 units back (110, 3, -104), got {bendReturn}.");

            bool ejectIsVisited = false;
            foreach (var pt in path)
            {
                if ((pt - APEntranceManager.SafeOnFootWorldPosition).sqrMagnitude < 0.001f) { ejectIsVisited = true; break; }
            }
            if (!ejectIsVisited)
                throw new Exception($"SafeOnFootWorldPosition {APEntranceManager.SafeOnFootWorldPosition} must be an actual visited breadcrumb.");

            // 4. FPS-independent World Map settle release:
            //    At 240 FPS, 120 frames (0.50s) must NOT release early; releases at >= 0.75s with >= 0.30s stable
            float elapsed240 = 0f, stable240 = 0f;
            bool released240 = false;
            int releaseFrame240 = -1;
            for (int f = 1; f <= 240; f++)
            {
                if (APEntranceManager.ShouldReleaseWorldReturnSettle(1f / 240f, ref elapsed240, ref stable240, true, true))
                {
                    released240 = true;
                    releaseFrame240 = f;
                    break;
                }
            }
            if (!released240 || releaseFrame240 < 175 || releaseFrame240 > 185)
                throw new Exception($"At 240 FPS expected release around frame 180 (0.75s), got released={released240} at frame {releaseFrame240}.");

            //    At 144 FPS, 45 frames (~0.31s) must NOT release; releases around frame 108 (0.75s)
            float elapsed144 = 0f, stable144 = 0f;
            int releaseFrame144 = -1;
            for (int f = 1; f <= 144; f++)
            {
                if (APEntranceManager.ShouldReleaseWorldReturnSettle(1f / 144f, ref elapsed144, ref stable144, true, true))
                {
                    releaseFrame144 = f;
                    break;
                }
            }
            if (releaseFrame144 < 105 || releaseFrame144 > 112)
                throw new Exception($"At 144 FPS expected release around frame 108 (0.75s), got frame {releaseFrame144}.");

            //    Single huge loading hitch (dt=5.0s) must be clamped to 0.10s and NOT release early
            float elapsedHitch = 0f, stableHitch = 0f;
            if (APEntranceManager.ShouldReleaseWorldReturnSettle(5.0f, ref elapsedHitch, ref stableHitch, true, true))
                throw new Exception("Single loading hitch frame must NOT skip the World Map settle window.");
            if (elapsedHitch > APEntranceManager.WorldReturnMaxDeltaTime + 0.001f)
                throw new Exception($"Expected clamped elapsed <= {APEntranceManager.WorldReturnMaxDeltaTime}s, got {elapsedHitch}s.");

            //    Snap-back resets consecutiveStableSeconds and delays release until 0.30s stable returns (or 2.50s max cap)
            float elapsedSnap = 0.70f, stableSnap = 0.28f;
            if (APEntranceManager.ShouldReleaseWorldReturnSettle(0.06f, ref elapsedSnap, ref stableSnap, false, true) || stableSnap != 0f)
                throw new Exception("Snap-back (preSetWithinTarget=false) must reset consecutiveStableSeconds and block release.");

            //    CancelPendingWorldReturn clears trail cleanly
            APEntranceManager.CancelPendingWorldReturn();
            if (APEntranceManager.HasSafeOnFootWorldPosition)
                throw new Exception("CancelPendingWorldReturn must clear on-foot trail.");

            APEntranceManager.Reset();

        }

        // Test 66: Treno Disc 3/4 progressive Weapon Shop monster door (1910 -> 1916 -> 1917), Auction House SC 11100, and Map 1910 15000 Gil intercept
        [TestCase(19, "[TEST 66] Treno Disc 3/4 progressive monster door, Auction House promotion & 15000 Gil intercept")]
        public static void Test66_TrenoMonsterDoorAuctionAnd15000Gil()
        {

            byte[] evGlob = new byte[1024];
            if (APEntranceManager.ResolveTrenoMonsterDoorTransition(1904, 1910, evGlob) != 1910)
                throw new Exception("Expected Map 1910 (Catoblepas) when unbeaten.");

            evGlob[918] = 0x04; // VARL_GenBool_7346 (Catoblepas defeated)
            if (APEntranceManager.ResolveTrenoMonsterDoorTransition(1904, 1910, evGlob) != 1916)
                throw new Exception("Expected Map 1916 (Amdusias) once Catoblepas defeated.");

            evGlob[918] = 0x06; // Catoblepas + Amdusias defeated
            if (APEntranceManager.ResolveTrenoMonsterDoorTransition(1904, 1910, evGlob) != 1917)
                throw new Exception("Expected Map 1917 (Behemoth) once Catoblepas and Amdusias defeated.");

            evGlob[918] = 0x07; // All three defeated
            if (APEntranceManager.ResolveTrenoMonsterDoorTransition(1904, 1910, evGlob) != 1917)
                throw new Exception("Expected Map 1917 (Behemoth) when all three defeated.");

            if (APEntranceManager.ResolveTrenoMonsterDoorTransition(1903, 1910, evGlob) != 1910
                || APEntranceManager.ResolveTrenoMonsterDoorTransition(1904, 1906, evGlob) != 1906)
            {
                throw new Exception("ResolveTrenoMonsterDoorTransition must ignore non-1904->1910 transitions.");
            }

            if (!APEntranceManager.ShouldPromoteTrenoAuctionHouseScenario(1909, 7200)
                || APEntranceManager.ShouldPromoteTrenoAuctionHouseScenario(1909, 11100)
                || APEntranceManager.ShouldPromoteTrenoAuctionHouseScenario(1909, 4455)
                || APEntranceManager.ShouldPromoteTrenoAuctionHouseScenario(1904, 7200))
            {
                throw new Exception("ShouldPromoteTrenoAuctionHouseScenario mismatch.");
            }

            APLocationInterceptor.ResetHistory();
            APDialogHook.Clear();
            APReceiver.Instance.ClearQueue();
            APReceiver.Instance.ClearHistory();

            uint remainingGil = APLocationInterceptor.HandleFieldGilIntercept(15000u, 1910);
            if (remainingGil != 0u || !APLocationInterceptor.GetCheckedLocations().Contains(20910000L))
                throw new Exception($"Expected Map 1910 15000 Gil intercept to grant location 20910000 and suppress vanilla gil; remainingGil={remainingGil}.");

            APLocationInterceptor.ResetHistory();
            APDialogHook.Clear();
            APReceiver.Instance.ClearQueue();
            APReceiver.Instance.ClearHistory();

        }

        // Test 67: Lindblum Disc 3 Cid-frog potion quest era routing, gate unblocking, key-item collision masking & 3-potion interception
        [TestCase(20, "[TEST 67] Lindblum Disc 3 Cid-frog potion quest gate bypass, key item collision sync & 3 potion checks")]
        public static void Test67_LindblumDisc3PotionQuestAndCollisionSync()
        {
            if (APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Lindblum", 9320))
                throw new Exception("Lindblum Disc 3 (SC=9320) must allow ScenarioCounter progression across rooms.");

            int savedSc = 0;
            if (APEntranceManager.ApplyDisc3LindblumGateState(2100, 9320, ref savedSc) != 9400 || savedSc != 9320)
                throw new Exception("Map 2100 should temporarily promote SC 9320 -> 9400 and save 9320.");
            if (APEntranceManager.ApplyDisc3LindblumGateState(2102, 9400, ref savedSc) != 9320 || savedSc != 0)
                throw new Exception("Map 2102 should restore saved SC 9320 after entering through Hunter's Gate.");
            if (APEntranceManager.ApplyDisc3LindblumGateState(2152, 9330, ref savedSc) != 9400 || savedSc != 9330)
                throw new Exception("Dragon's Gate (Map 2152) should temporarily promote SC 9330 -> 9400 for clean exit.");
            if (APEntranceManager.ApplyDisc3LindblumGateState(2151, 9400, ref savedSc) != 9330 || savedSc != 0)
                throw new Exception("Returning from Map 2152 to Map 2151 should restore saved SC 9330.");
            APEntranceManager.ApplyDisc3LindblumGateState(2100, 9350, ref savedSc);
            if (APEntranceManager.ApplyDisc3LindblumGateState(9003, 9400, ref savedSc) != 9400 || savedSc != 0)
                throw new Exception("Exiting to World Map should clear saved Disc 3 Lindblum SC.");

            if (!APReceiver.IsLindblumDisc3PotionQuestContext(2111, 9320, "Lindblum", 9320)
                || !APReceiver.IsLindblumDisc3PotionQuestContext(2100, 9400, "Lindblum", 9320)
                || APReceiver.IsLindblumDisc3PotionQuestContext(2107, 9350, "Lindblum", 9320)
                || APReceiver.IsLindblumDisc3PotionQuestContext(2107, 11090, "Lindblum", 11090)
                || APReceiver.IsLindblumDisc3PotionQuestContext(0, 9320, "Lindblum", 9320))
            {
                throw new Exception("IsLindblumDisc3PotionQuestContext mismatch.");
            }

            if (APReceiver.ShouldHoldLindblumCollisionKeyItem(274, inPotionQuestContext: true, potionLocationChecked: false, ownsArchipelagoPass: true))
                throw new Exception("Owned Progressive Black Mage Pass (274) must be masked while Unusual Potion check is unclaimed in Disc 3 quest.");
            if (!APReceiver.ShouldHoldLindblumCollisionKeyItem(274, inPotionQuestContext: true, potionLocationChecked: true, ownsArchipelagoPass: false))
                throw new Exception("Checked Unusual Potion (274) must be held inside Disc 3 quest even without Progressive Black Mage Pass.");
            if (!APReceiver.ShouldHoldLindblumCollisionKeyItem(275, inPotionQuestContext: false, potionLocationChecked: false, ownsArchipelagoPass: true))
                throw new Exception("Owned Madain Sari Pass (275) must be held outside Disc 3 quest even when Beautiful Potion check is unclaimed.");
            if (APReceiver.ShouldHoldLindblumCollisionKeyItem(276, inPotionQuestContext: false, potionLocationChecked: true, ownsArchipelagoPass: false))
                throw new Exception("Unowned Iifa Tree Spores (276) must NOT remain held outside Disc 3 quest.");

            APLocationInterceptor.ResetHistory();
            APDialogHook.Clear();
            APEntranceManager.Reset();
            try
            {
                APLocationInterceptor.HandleFieldItemIntercept(274, 1, 2114);
                APLocationInterceptor.HandleFieldItemIntercept(275, 1, 2107);
                APLocationInterceptor.HandleFieldItemIntercept(276, 1, 2111);

                var checkedLocs = APLocationInterceptor.GetCheckedLocations();
                if (!checkedLocs.Contains(APReceiver.UnusualPotionLocationId)
                    || !checkedLocs.Contains(APReceiver.BeautifulPotionLocationId)
                    || !checkedLocs.Contains(APReceiver.StrangePotionLocationId))
                {
                    throw new Exception("All 3 Lindblum Disc 3 potions (2114/274, 2107/275, 2111/276) must intercept to their AP location IDs.");
                }
            }
            finally
            {
                APLocationInterceptor.ResetHistory();
                APDialogHook.Clear();
                APEntranceManager.Reset();
            }
        }

        // Test 69: World Map vehicle/action movement control lock (BUG-012)
        [TestCase(21, "[TEST 69] World Map vehicle/action movement control lock (BUG-012)")]
        public static void Test69_WorldMapVehicleMovementControlLock()
        {
            if (APEngineTracer.HasActiveWorldMapScriptLock(null))
                throw new Exception("Null mapvars must not report an active World Map script lock.");
            if (APEngineTracer.HasActiveWorldMapScriptLock(new byte[20]))
                throw new Exception("Short mapvars must not report an active World Map script lock.");
            if (APEngineTracer.HasActiveWorldMapScriptLock(new byte[64]))
                throw new Exception("Zeroed mapvars must not report an active World Map script lock.");

            foreach (int idx in new[] { 30, 32, 35, 37, 41 })
            {
                byte[] mv = new byte[64];
                mv[idx] = 1;
                if (!APEngineTracer.HasActiveWorldMapScriptLock(mv))
                    throw new Exception($"mapvars[{idx}] != 0 must report an active World Map script lock.");
            }

            foreach (int idx in new[] { 0, 24, 31, 40 })
            {
                byte[] mv = new byte[64];
                mv[idx] = 1;
                if (APEngineTracer.HasActiveWorldMapScriptLock(mv))
                    throw new Exception($"Unrelated mapvars[{idx}] must not report an active World Map script lock.");
            }

            if (APEngineTracer.ShouldGrantWorldUserControl(
                menuOn: true, isBeeScene: false, hasEventEngine: true,
                engineUserControl: true, messageWindowActive: false,
                activeWorldScriptLock: false, elapsedSinceControlLostSeconds: 10f))
            {
                throw new Exception("Pause/status menu open must disable World Map user control.");
            }

            if (!APEngineTracer.ShouldGrantWorldUserControl(
                menuOn: false, isBeeScene: true, hasEventEngine: true,
                engineUserControl: false, messageWindowActive: false,
                activeWorldScriptLock: true, elapsedSinceControlLostSeconds: 0f))
            {
                throw new Exception("BeeScene debug mode must grant World Map user control.");
            }

            if (!APEngineTracer.ShouldGrantWorldUserControl(
                menuOn: false, isBeeScene: false, hasEventEngine: true,
                engineUserControl: true, messageWindowActive: false,
                activeWorldScriptLock: true, elapsedSinceControlLostSeconds: 0f))
            {
                throw new Exception("When EventEngine.GetUserControl() is true, World Map user control must be granted.");
            }

            if (APEngineTracer.ShouldGrantWorldUserControl(
                menuOn: false, isBeeScene: false, hasEventEngine: true,
                engineUserControl: false, messageWindowActive: false,
                activeWorldScriptLock: true, elapsedSinceControlLostSeconds: 10f))
            {
                throw new Exception("Active World Map vehicle/action script lock must keep user control locked even after grace window.");
            }

            if (APEngineTracer.ShouldGrantWorldUserControl(
                menuOn: false, isBeeScene: false, hasEventEngine: true,
                engineUserControl: false, messageWindowActive: true,
                activeWorldScriptLock: false, elapsedSinceControlLostSeconds: 10f))
            {
                throw new Exception("Active message window must keep user control locked even after grace window.");
            }

            if (APEngineTracer.ShouldGrantWorldUserControl(
                menuOn: false, isBeeScene: false, hasEventEngine: true,
                engineUserControl: false, messageWindowActive: false,
                activeWorldScriptLock: false, elapsedSinceControlLostSeconds: 0.0f)
                || APEngineTracer.ShouldGrantWorldUserControl(
                menuOn: false, isBeeScene: false, hasEventEngine: true,
                engineUserControl: false, messageWindowActive: false,
                activeWorldScriptLock: false, elapsedSinceControlLostSeconds: 1.49f))
            {
                throw new Exception("Short DisableMove() transitions under 1.5s must keep user control locked.");
            }

            if (!APEngineTracer.ShouldGrantWorldUserControl(
                menuOn: false, isBeeScene: false, hasEventEngine: true,
                engineUserControl: false, messageWindowActive: false,
                activeWorldScriptLock: false, elapsedSinceControlLostSeconds: 1.5f)
                || !APEngineTracer.ShouldGrantWorldUserControl(
                menuOn: false, isBeeScene: false, hasEventEngine: true,
                engineUserControl: false, messageWindowActive: false,
                activeWorldScriptLock: false, elapsedSinceControlLostSeconds: 3.0f))
            {
                throw new Exception("Anti-softlock fallback must restore user control once elapsed >= 1.5s with no active script lock or dialog.");
            }
        }

        [TestCase(22, "[TEST 75] DefeatOzmaAndNecron goal, Ozma Crystal World gate & save persistence")]
        public static void Test75_DefeatOzmaAndNecronGoalAndCrystalWorldGate()
        {
            string prevSaveDir = APSaveManager.CustomSaveDirectory;
            string tempSaveDir = Path.Combine(Path.GetTempPath(), "ff9_ap_test75_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempSaveDir);
            APSaveManager.CustomSaveDirectory = tempSaveDir;

            try
            {
                APEntranceManager.Reset();
                APGoalManager.Reset();
                APBossManager.Reset();
                APCardManager.Reset();

                // 1. SlotData parsing (int, long, string)
                APGoalManager.SyncFromSlotData(new Dictionary<string, object> { { "goal", 1L } });
                if (APGoalManager.GetActiveGoal() != APGoalType.DefeatOzmaAndNecron || !APGoalManager.RequiresOzmaForCrystalWorld)
                    throw new Exception("SyncFromSlotData(goal=1) must activate DefeatOzmaAndNecron.");

                APGoalManager.SyncFromSlotData(new Dictionary<string, object> { { "goal", "defeat_necron" } });
                if (APGoalManager.GetActiveGoal() != APGoalType.DefeatNecron || APGoalManager.RequiresOzmaForCrystalWorld)
                    throw new Exception("SyncFromSlotData(goal='defeat_necron') must activate DefeatNecron.");

                APGoalManager.SyncFromSlotData(new Dictionary<string, object> { { "goal", "defeat_ozma_and_necron" } });
                if (APGoalManager.GetActiveGoal() != APGoalType.DefeatOzmaAndNecron)
                    throw new Exception("SyncFromSlotData(goal='defeat_ozma_and_necron') must activate DefeatOzmaAndNecron.");

                // 2. Pure native flag check (VARL_GenBool_1081 -> byte 135, bit 1 / 0x02)
                byte[] gFlags = new byte[140];
                if (APGoalManager.HasNativeOzmaDefeatedFlag(gFlags))
                    throw new Exception("HasNativeOzmaDefeatedFlag must be false when bit is clear.");
                gFlags[135] = 0x02;
                if (!APGoalManager.HasNativeOzmaDefeatedFlag(gFlags))
                    throw new Exception("HasNativeOzmaDefeatedFlag must be true when gEventGlobal[135] & 0x02 is set.");

                // 3. Crystal World gate blocks with "4 Elemental Mirrors & Defeat Ozma", then "Defeat Ozma"
                if (APEntranceManager.HasCrystalWorldAccess(out string missingBoth)
                    || missingBoth != "4 Elemental Mirrors & Defeat Ozma")
                {
                    throw new Exception($"Expected '4 Elemental Mirrors & Defeat Ozma', got '{missingBoth}'.");
                }

                APEntranceManager.UnlockItem("Earth Mirror");
                APEntranceManager.UnlockItem("Fire Mirror");
                APEntranceManager.UnlockItem("Water Mirror");
                APEntranceManager.UnlockItem("Wind Mirror");

                int? cwEntrance;
                string cwMissing;
                if (APEntranceManager.ResolveCrystalWorldGateRedirect(2919, 2920, out cwEntrance, out cwMissing) != 2919
                    || cwEntrance != 10000
                    || cwMissing != "Defeat Ozma")
                {
                    throw new Exception($"Expected Crystal World redirect missing 'Defeat Ozma', got '{cwMissing}'.");
                }

                // 4. Necron victory blocked while Ozma is undefeated
                if (APGoalManager.CheckBattleEnd(APGoalManager.NecronBattleId, 5) || APGoalManager.GoalAchieved)
                    throw new Exception("Necron battle end must not trigger Victory while Ozma is undefeated.");
                APGoalManager.CheckFieldTransition(2928, 2929);
                if (APGoalManager.GoalAchieved)
                    throw new Exception("Crystal World ending transition must not trigger Victory while Ozma is undefeated.");

                // 5. Ozma defeat rejected on Defeat/Escape, accepted on Victory (both 211 & 57) even with SuperbossChecks=false
                APBossManager.EvaluateAndDispatchBossBattle(211, 3, 2952);
                APBossManager.EvaluateAndDispatchBossBattle(57, 4, 2952);
                if (APGoalManager.IsOzmaDefeated())
                    throw new Exception("Defeat/Escape against Ozma must not mark Ozma defeated.");

                APBossManager.EvaluateAndDispatchBossBattle(211, 1, 2952);
                if (!APGoalManager.IsOzmaDefeated() || APGoalManager.GoalAchieved)
                    throw new Exception("Winning Ozma battle 211 must mark OzmaDefeated=true without immediately triggering final GoalAchieved.");

                // Crystal World now unlocks
                if (!APEntranceManager.HasCrystalWorldAccess(out string missingAfterOzma) || missingAfterOzma != null)
                    throw new Exception($"Expected Crystal World unlocked after Ozma defeat, got '{missingAfterOzma}'.");
                if (APEntranceManager.ResolveCrystalWorldGateRedirect(2919, 2920, out cwEntrance, out cwMissing) != 2920 || cwEntrance.HasValue)
                    throw new Exception("Expected Map 2919 -> 2920 to pass through after Ozma defeat.");

                // 6. Save/Load persistence of OzmaDefeated & OnNewGame ResetSessionState preserving active goal
                APSaveManager.OnSave(0, 1);
                APGoalManager.ResetSessionState();
                if (APGoalManager.GetActiveGoal() != APGoalType.DefeatOzmaAndNecron || APGoalManager.IsOzmaDefeated())
                    throw new Exception("ResetSessionState must clear OzmaDefeated while preserving DefeatOzmaAndNecron.");

                APSaveManager.OnLoad(0, 1);
                if (!APGoalManager.IsOzmaDefeated())
                    throw new Exception("APSaveManager.OnLoad must restore OzmaDefeated=true from sidecar.");

                APSaveManager.OnNewGame();
                if (APGoalManager.GetActiveGoal() != APGoalType.DefeatOzmaAndNecron || APGoalManager.IsOzmaDefeated())
                    throw new Exception("APSaveManager.OnNewGame must clear OzmaDefeated while preserving DefeatOzmaAndNecron.");

                // 7. Weakened Ozma (57) also unlocks Crystal World and allows Necron Victory
                APBossManager.EvaluateAndDispatchBossBattle(57, 2, 2952);
                if (!APGoalManager.IsOzmaDefeated())
                    throw new Exception("Winning Ozma battle 57 (VictoryNoPose) must mark OzmaDefeated=true.");

                if (!APGoalManager.CheckBattleEnd(APGoalManager.NecronBattleId, 5) || !APGoalManager.GoalAchieved)
                    throw new Exception("Necron completion after Ozma defeat must mark GoalAchieved=true.");
            }
            finally
            {
                APGoalManager.Reset();
                APBossManager.Reset();
                APCardManager.Reset();
                APEntranceManager.Reset();
                APSaveManager.CustomSaveDirectory = prevSaveDir;
                try { Directory.Delete(tempSaveDir, true); } catch { }
            }
        }

        [TestCase(23, "[TEST 76] ComputeFallbackLocalReturnPos rejects stale cross-continent lastPos")]
        public static void Test76_FallbackLocalReturnPosRejectsStaleLastPos()
        {
            // 1. Normal walking step (< 10 units): steps 2.5 units back from lastPos along step direction
            UnityEngine.Vector3 normalStep = APEntranceManager.ComputeFallbackLocalReturnPos(
                new UnityEngine.Vector3(10f, 0f, 12f),
                new UnityEngine.Vector3(10f, 0f, 10f));
            if ((normalStep - new UnityEngine.Vector3(10f, 0f, 7.5f)).sqrMagnitude > 0.001f)
                throw new Exception($"Expected normal step fallback (10, 0, 7.5), got {normalStep}.");

            // 2. Standing still: returns actorPos
            UnityEngine.Vector3 stationary = APEntranceManager.ComputeFallbackLocalReturnPos(
                new UnityEngine.Vector3(10f, 0f, 10f),
                new UnityEngine.Vector3(10f, 0f, 10f));
            if ((stationary - new UnityEngine.Vector3(10f, 0f, 10f)).sqrMagnitude > 0.001f)
                throw new Exception($"Expected stationary fallback (10, 0, 10), got {stationary}.");

            // 3. Stale cross-continent lastPos (>= 10 units away): returns actorPos, never stale lastPos
            UnityEngine.Vector3 staleJump = APEntranceManager.ComputeFallbackLocalReturnPos(
                new UnityEngine.Vector3(500f, 0f, -400f),
                new UnityEngine.Vector3(10f, 0f, 10f));
            if ((staleJump - new UnityEngine.Vector3(500f, 0f, -400f)).sqrMagnitude > 0.001f)
                throw new Exception($"Expected stale lastPos fallback to return actorPos (500, 0, -400), got {staleJump}.");
        }

        [TestCase(24, "[TEST 81] Queen Stella unified Map 1911 routing & Disc 2/3 Treno exit")]
        public static void Test81_QueenStellaUnifiedRoomRouting()
        {
            if (APEntranceManager.ResolveQueenStellaRoomTransition(907, 911, 4455, "Treno", 4455) != 1911)
                throw new Exception("Expected Disc 2 Treno Queen's House entry (907 -> 911) to redirect to Map 1911.");

            if (APEntranceManager.ResolveQueenStellaRoomTransition(1907, 1911, 7200, "Treno", 7200) != 1911)
                throw new Exception("Expected Disc 3 Treno Queen's House entry (1907 -> 1911) to stay on Map 1911.");

            if (APEntranceManager.ResolveQueenStellaRoomTransition(1911, 1907, 4455, "Treno", 4455) != 907)
                throw new Exception("Expected Disc 2 Treno Queen's House exit (1911 -> 1907) to route back to Map 907.");

            if (APEntranceManager.ResolveQueenStellaRoomTransition(1911, 1907, 7200, "Treno", 7200) != 1907)
                throw new Exception("Expected Disc 3 Treno Queen's House exit (1911 -> 1907) to stay on Map 1907.");

            if (APEntranceManager.ResolveQueenStellaRoomTransition(1911, 1907, 11100, "Treno", 11100) != 1907)
                throw new Exception("Expected Disc 4 Treno Queen's House exit (1911 -> 1907) to stay on Map 1907.");
        }

        [TestCase(25, "[TEST 82] Hippaul Racing Lv 80 Athlete Queen key item 283 collision isolation (BUG-069)")]
        public static void Test82_HippaulAthleteQueenKeyItemCollision()
        {
            if (!APReceiver.IsHippaulRacingMap(1850))
                throw new Exception("Expected Map 1850 to be recognized as Hippaul Racing map.");
            if (APReceiver.IsHippaulRacingMap(1851) || APReceiver.IsHippaulRacingMap(900) || APReceiver.IsHippaulRacingMap(0))
                throw new Exception("Non-1850 maps must not be treated as Hippaul Racing map.");

            if (APReceiver.ShouldHoldAthleteQueenCollisionKeyItem(onHippaulRacingMap: true, athleteQueenLocationChecked: false, ownsTrenoCrest: true))
                throw new Exception("Owned Progressive Treno Crest (283) must be masked on Map 1850 until Athlete Queen check is claimed.");
            if (!APReceiver.ShouldHoldAthleteQueenCollisionKeyItem(onHippaulRacingMap: true, athleteQueenLocationChecked: true, ownsTrenoCrest: false))
                throw new Exception("Claimed Athlete Queen (283) must be held on Map 1850 even without Progressive Treno Crest.");
            if (!APReceiver.ShouldHoldAthleteQueenCollisionKeyItem(onHippaulRacingMap: false, athleteQueenLocationChecked: false, ownsTrenoCrest: true))
                throw new Exception("Owned Progressive Treno Crest (283) must be held outside Map 1850 even when Athlete Queen check is unclaimed.");
            if (APReceiver.ShouldHoldAthleteQueenCollisionKeyItem(onHippaulRacingMap: false, athleteQueenLocationChecked: true, ownsTrenoCrest: false))
                throw new Exception("Unowned Progressive Treno Crest (283) must NOT remain held outside Map 1850.");

            APLocationInterceptor.ResetHistory();
            APDialogHook.Clear();
            APEntranceManager.Reset();
            try
            {
                APLocationInterceptor.HandleFieldItemIntercept(283, 1, 1850);
                var checkedLocs = APLocationInterceptor.GetCheckedLocations();
                if (!checkedLocs.Contains(APReceiver.AthleteQueenLocationId))
                    throw new Exception($"Expected HandleFieldItemIntercept(283, 1, 1850) to check Athlete Queen location {APReceiver.AthleteQueenLocationId}.");
            }
            finally
            {
                APLocationInterceptor.ResetHistory();
                APDialogHook.Clear();
                APEntranceManager.Reset();
            }
        }

        [TestCase(26, "[TEST 83] Rapid dungeon re-entry & save load preserve scenario/return cleanup")]
        public static void Test83_StaleReturningToWorldMapAndDungeonLoad()
        {
            APEntranceManager.Reset();
            try
            {
                // 1. Simulate exiting a multi-era town / dungeon, then re-entering a sealed story dungeon before the 0.75s settle window finishes.
                APEntranceManager.ActiveEraTownName = "Gizamaluke's Grotto";
                APEntranceManager.ActiveEraLabel = "Gizamaluke's Grotto";
                APEntranceManager.ActiveEraScenarioCounter = 3500;
                int firstExit = APEntranceManager.ResolveWorldMapExitForTest(9000);
                if (firstExit < 9000 || !APEntranceManager.IsReturningToWorldMapPending)
                    throw new Exception($"Expected first ResolveWorldMapExit(9000) to enter settle state, got map={firstExit}, pending={APEntranceManager.IsReturningToWorldMapPending}.");
                if (APEntranceManager.ActiveEraTownName != null || APEntranceManager.ActiveEraScenarioCounter != 0)
                    throw new Exception("First ResolveWorldMapExit(9000) should clear ActiveEraTownName and ActiveEraScenarioCounter.");

                // Re-entering / loading into Map 702 must clear _returningToWorldMap and restore sealed dungeon metadata.
                APEntranceManager.OnLoadedIntoFieldMap(702);
                if (APEntranceManager.IsReturningToWorldMapPending)
                    throw new Exception("OnLoadedIntoFieldMap(702) must clear pending _returningToWorldMap.");
                if (APEntranceManager.ActiveEraTownName != "Gizamaluke's Grotto" || APEntranceManager.ActiveEraScenarioCounter != 3500)
                    throw new Exception($"OnLoadedIntoFieldMap(702) must restore Gizamaluke metadata, got '{APEntranceManager.ActiveEraTownName}' ({APEntranceManager.ActiveEraScenarioCounter}).");

                // 2. Even if _returningToWorldMap were still true when exiting again, ResolveWorldMapExit must still clear ActiveEraTownName/ScenarioCounter.
                APEntranceManager.ActiveEraTownName = "Gizamaluke's Grotto";
                APEntranceManager.ActiveEraScenarioCounter = 3500;
                APEntranceManager.ResolveWorldMapExitForTest(9000);
                APEntranceManager.ActiveEraTownName = "Gizamaluke's Grotto";
                APEntranceManager.ActiveEraLabel = "Gizamaluke's Grotto";
                APEntranceManager.ActiveEraScenarioCounter = 3500;
                APEntranceManager.CurrentAlexandriaEra = AlexandriaEra.Disc1Kingdom;

                int earlyGuardExit = APEntranceManager.ResolveWorldMapExitForTest(9000);
                if (earlyGuardExit < 9000)
                    throw new Exception($"Expected valid world map return target, got {earlyGuardExit}.");
                if (APEntranceManager.ActiveEraTownName != null || APEntranceManager.ActiveEraLabel != null || APEntranceManager.ActiveEraScenarioCounter != 0 || APEntranceManager.CurrentAlexandriaEra != AlexandriaEra.None)
                    throw new Exception("Early _returningToWorldMap guard in ResolveWorldMapExit must still clear active era state.");
            }
            finally
            {
                APEntranceManager.Reset();
            }
        }

        [TestCase(27, "[TEST 84] Memoria ScenarioCounter preservation across exits and save/load")]
        public static void Test84_MemoriaScenarioPreservationAndSaveRoundTrip()
        {
            if (APEntranceManager.ResolvePreservedWorldScenarioCounter(11615, 11090, 11090, 9008) != 11615)
                throw new Exception("Exiting Memoria at ScenarioCounter 11615 must preserve 11615.");
            if (APEntranceManager.ResolvePreservedWorldScenarioCounter(100, 11090, 11770, 9003) != 11770)
                throw new Exception("Exiting early-disc town must preserve highest observed Memoria ScenarioCounter 11770.");
            if (APEntranceManager.ResolvePreservedWorldScenarioCounter(100, 11090, 11090, 9008) != 11100)
                throw new Exception("Fresh run returning to 9008 must clamp to 11100.");

            string tempSaveDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ap_memoria_sc_test_" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(tempSaveDir);
            string prevCustomDir = APSaveManager.CustomSaveDirectory;
            APSaveManager.CustomSaveDirectory = tempSaveDir;

            try
            {
                APSaveManager.OnNewGame();
                APEntranceManager.Reset();

                // Early-disc town counters and invalid high sentinels (>= 30000) must not alter HighestWorldScenarioCounter
                APEntranceManager.ObserveWorldScenarioCounter(1900);
                APEntranceManager.ObserveWorldScenarioCounter(30000);
                if (APEntranceManager.HighestWorldScenarioCounter != 11090)
                    throw new Exception($"Expected initial HighestWorldScenarioCounter=11090, got {APEntranceManager.HighestWorldScenarioCounter}.");

                // Ratchet upward through Memoria milestones (11100 -> 11615 -> 11770)
                APEntranceManager.ObserveWorldScenarioCounter(11100);
                APEntranceManager.ObserveWorldScenarioCounter(11615);
                APEntranceManager.ObserveWorldScenarioCounter(11770);
                APEntranceManager.ObserveWorldScenarioCounter(11200);
                if (APEntranceManager.HighestWorldScenarioCounter != 11770)
                    throw new Exception($"Expected HighestWorldScenarioCounter=11770, got {APEntranceManager.HighestWorldScenarioCounter}.");

                // Save while in another area, reset in-memory state, and verify OnLoad restores 11770
                APSaveManager.OnSave(0, 0, false);
                APSaveManager.OnNewGame();
                if (APEntranceManager.HighestWorldScenarioCounter != 11090)
                    throw new Exception("OnNewGame must reset HighestWorldScenarioCounter to 11090.");

                APSaveManager.OnLoad(0, 0, false);
                if (APEntranceManager.HighestWorldScenarioCounter != 11770)
                    throw new Exception($"OnLoad must restore HighestWorldScenarioCounter=11770, got {APEntranceManager.HighestWorldScenarioCounter}.");
            }
            finally
            {
                APSaveManager.CustomSaveDirectory = prevCustomDir;
                APSaveManager.OnNewGame();
                APEntranceManager.Reset();
                try { System.IO.Directory.Delete(tempSaveDir, true); } catch { }
            }
        }

        [TestCase(28, "[TEST 91] Walkmesh-validated Chocobo overlap park & ring search")]
        public static void Test91_WalkmeshChocoboOverlapParkAndRingSearch()
        {
            var player = new UnityEngine.Vector3(1000f, 5f, -900f);

            // 1. No-op when Choco is already outside ChocoboOverlapTriggerRadius (5.0f), even within old 10f threshold
            var parkedOutside = new UnityEngine.Vector3(1000f, 5f, -894f); // 6.0f away
            APEntranceManager.WorldWalkableGroundSampler allFlatSampler = (UnityEngine.Vector3 p, out float y) =>
            {
                y = 5f;
                return true;
            };
            if (APEntranceManager.TryResolveChocoboOverlapParkAbsPos(player, parkedOutside, allFlatSampler, out var unchangedPark))
                throw new Exception("Choco 6 units away must not trigger overlap relocation.");
            if ((unchangedPark - parkedOutside).sqrMagnitude > 0.001f)
                throw new Exception($"Expected unchanged parked position {parkedOutside}, got {unchangedPark}.");

            // 2. Treno cliff scenario: unwalkable mountain south of z < -902, walkable grass north (z >= -902)
            APEntranceManager.WorldWalkableGroundSampler trenoCliffSampler = (UnityEngine.Vector3 p, out float y) =>
            {
                y = 5f;
                return p.z >= -902f;
            };

            // Overlapping Choco slightly north of player prefers northern open grass and stays outside trigger radius
            var chocoNorth = new UnityEngine.Vector3(1000f, 5f, -898f);
            if (!APEntranceManager.TryResolveChocoboOverlapParkAbsPos(player, chocoNorth, trenoCliffSampler, out var trenoParkNorth))
                throw new Exception("Expected overlapping Choco north of Treno exit to resolve a walkable park spot.");
            if (trenoParkNorth.z <= player.z || trenoParkNorth.z < -902f)
                throw new Exception($"Expected Choco parked north on walkable grass, got {trenoParkNorth}.");
            if (APEntranceManager.IsHorizontallyWithinDistance(trenoParkNorth, player, APEntranceManager.ChocoboOverlapTriggerRadius))
                throw new Exception($"Relocated Choco {trenoParkNorth} must sit outside overlap trigger radius.");
            if (APEntranceManager.TryResolveChocoboOverlapParkAbsPos(player, trenoParkNorth, trenoCliffSampler, out _))
                throw new Exception("Relocated Choco position must not re-trigger overlap relocation on subsequent settle frames.");

            // Dead-center overlap with player still avoids southern mountain cliff
            if (!APEntranceManager.TryResolveChocoboOverlapParkAbsPos(player, player, trenoCliffSampler, out var trenoParkCenter))
                throw new Exception("Expected dead-center overlapping Choco to find a walkable spot.");
            if (trenoParkCenter.z < -902f)
                throw new Exception($"Choco must never be placed onto unwalkable mountain cliff (z < -902), got {trenoParkCenter}.");

            // 3. Line-of-walk chasm/river rejection: -906 < z < -902 is unwalkable, even though z <= -906 is walkable
            APEntranceManager.WorldWalkableGroundSampler riverChasmSampler = (UnityEngine.Vector3 p, out float y) =>
            {
                y = 5f;
                return p.z >= -902f || p.z <= -906f;
            };
            var chocoSouthEdge = new UnityEngine.Vector3(1000f, 5f, -901.5f);
            if (!APEntranceManager.TryResolveChocoboOverlapParkAbsPos(player, chocoSouthEdge, riverChasmSampler, out var riverSafePark))
                throw new Exception("Expected ring search to avoid chasm and find reachable land.");
            if (riverSafePark.z <= -906f)
                throw new Exception($"Line-of-walk check must reject spots across an unwalkable chasm/river, got {riverSafePark}.");

            // 4. Steep elevation cliff rejection (> 4.0f height delta between steps)
            APEntranceManager.WorldWalkableGroundSampler steepCliffSampler = (UnityEngine.Vector3 p, out float y) =>
            {
                y = (p.z < -902f) ? 25f : 5f;
                return true;
            };
            if (!APEntranceManager.TryResolveChocoboOverlapParkAbsPos(player, chocoSouthEdge, steepCliffSampler, out var flatPark))
                throw new Exception("Expected ring search to find flat walkable spot instead of steep cliff.");
            if (Math.Abs(flatPark.y - 5f) > 0.01f || flatPark.z < -902f)
                throw new Exception($"Expected flat walkable elevation y=5, got {flatPark}.");

            // 5. Boxed-in / no valid ring candidate returns false and preserves original chocoAbsPos
            APEntranceManager.WorldWalkableGroundSampler boxedInSampler = (UnityEngine.Vector3 p, out float y) =>
            {
                y = 5f;
                return (p.x - player.x) * (p.x - player.x) + (p.z - player.z) * (p.z - player.z) <= 4f;
            };
            var chocoBoxed = new UnityEngine.Vector3(1001f, 5f, -900f);
            if (APEntranceManager.TryResolveChocoboOverlapParkAbsPos(player, chocoBoxed, boxedInSampler, out var preservedBoxed))
                throw new Exception("Boxed-in scenario with no walkable ring spot must return false.");
            if ((preservedBoxed - chocoBoxed).sqrMagnitude > 0.001f)
                throw new Exception($"Boxed-in fallback must preserve original choco position {chocoBoxed}, got {preservedBoxed}.");

            // 6. Airship ring search parity: prefers 18.0f on open ground and falls back to 14.0f when 18.0f ring is blocked
            if (!APEntranceManager.TryFindWalkableRingPosition(player, APEntranceManager.AirshipSpawnCandidateRadii, allFlatSampler, out var airshipOpen))
                throw new Exception("Airship ring search should succeed on open flat terrain.");
            float openDist = (float)Math.Sqrt((airshipOpen.x - player.x) * (airshipOpen.x - player.x) + (airshipOpen.z - player.z) * (airshipOpen.z - player.z));
            if (Math.Abs(openDist - 18.0f) > 0.1f)
                throw new Exception($"Expected AirshipSpawnCandidateRadii to pick 18.0f first, got {openDist}.");

            APEntranceManager.WorldWalkableGroundSampler ring18BlockedSampler = (UnityEngine.Vector3 p, out float y) =>
            {
                y = 5f;
                float d = (float)Math.Sqrt((p.x - player.x) * (p.x - player.x) + (p.z - player.z) * (p.z - player.z));
                return d <= 16.0f;
            };
            if (!APEntranceManager.TryFindWalkableRingPosition(player, APEntranceManager.AirshipSpawnCandidateRadii, ring18BlockedSampler, out var airshipFallback))
                throw new Exception("Airship ring search should fall back to 14.0f when 18.0f ring is blocked.");
            float fallbackDist = (float)Math.Sqrt((airshipFallback.x - player.x) * (airshipFallback.x - player.x) + (airshipFallback.z - player.z) * (airshipFallback.z - player.z));
            if (Math.Abs(fallbackDist - 14.0f) > 0.1f)
                throw new Exception($"Expected AirshipSpawnCandidateRadii fallback to 14.0f, got {fallbackDist}.");
        }

    }
}
