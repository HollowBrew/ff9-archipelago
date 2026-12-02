using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Memoria.Archipelago;
using Memoria.Data;

namespace Memoria.Archipelago.Tests.Suites
{
    [TestSuite(10, "Regressions")]
    public static class RegressionTests
    {
        // v0.8.0 Playthrough Regression Tests (BUG-019..BUG-028 + Queen Brahne consolidation)
        [TestCase(1, "[TEST v0.8.0] BUG-019..BUG-028 & Queen Brahne regression checks")]
        public static void Test60_V080Bug019To028AndQueenBrahne()
        {

            // BUG-019: Airship upgrade must not capture Mist return position while initial spawn is pending
            if (APEntranceManager.ShouldCaptureWorldReturnOnAirshipUpgrade(true)
                || !APEntranceManager.ShouldCaptureWorldReturnOnAirshipUpgrade(false))
            {
                throw new Exception("ShouldCaptureWorldReturnOnAirshipUpgrade returned unexpected result.");
            }

            // BUG-020: Reserve AP key item range (256..266, 270..288) suppresses unmapped Disc 1 Ticket (262)
            foreach (int reservedId in new[] { 256, 262, 266, 270, 288 })
            {
                if (!APLocationInterceptor.IsReservedArchipelagoKeyItemId(reservedId))
                    throw new Exception($"Expected item ID {reservedId} to be reserved AP key item.");
            }
            foreach (int unreservedId in new[] { 255, 267, 268, 269, 289, 294 })
            {
                if (APLocationInterceptor.IsReservedArchipelagoKeyItemId(unreservedId))
                    throw new Exception($"Expected item ID {unreservedId} NOT to be reserved AP key item.");
            }

            APLocationInterceptor.ResetHistory();
            int suppressedChecks = 0;
            Action<long, string> itemSpy = (id, name) => { suppressedChecks++; };
            APLocationInterceptor.OnLocationChecked += itemSpy;
            try
            {
                int ticketRes = APLocationInterceptor.HandleFieldItemIntercept(262, 1, 100);
                if (ticketRes != 1 || suppressedChecks != 0)
                    throw new Exception($"Expected unmapped Disc 1 Ticket (262 on Map 100) suppression to return 1 with 0 checks, got res={ticketRes}, checks={suppressedChecks}.");
            }
            finally
            {
                APLocationInterceptor.OnLocationChecked -= itemSpy;
                APLocationInterceptor.ResetHistory();
            }

            // BUG-021: Vehicle position save/restore & native load adoption
            APEntranceManager.Reset();
            APEntranceManager.RestoreTrackedVehicleState(412.5f, 12.25f, -890.75f, true);
            APEntranceManager.GetTrackedVehicleState(out bool hasVeh, out float vx, out float vy, out float vz, out bool wasAir);
            if (!hasVeh || !wasAir || Math.Abs(vx - 412.5f) > 0.01f || Math.Abs(vy - 12.25f) > 0.01f || Math.Abs(vz + 890.75f) > 0.01f)
            {
                throw new Exception("Tracked vehicle state round-trip mismatch.");
            }
            APEntranceManager.AdoptNativeVehiclePosOnNextWorldMapLoad();
            APEntranceManager.GetTrackedVehicleState(out hasVeh, out _, out _, out _, out _);
            if (hasVeh)
                throw new Exception("AdoptNativeVehiclePosOnNextWorldMapLoad should clear cached vehicle pos.");

            // BUG-022: Earth Shrine (Map 2550) gated by Earth Mirror (263)
            APEntranceManager.Reset();
            if (!APEntranceManager.IsGated(2550, out GateInfo esGate) || esGate == null || esGate.RequiredItemName != "Earth Mirror")
                throw new Exception("Expected Map 2550 (Earth Shrine) to be gated behind Earth Mirror.");
            if (APEntranceManager.HasEarthShrineAccess(out string missingEs) || missingEs != "Earth Mirror")
                throw new Exception($"Expected HasEarthShrineAccess to fail with Earth Mirror, got missing='{missingEs}'.");
            APEntranceManager.UnlockItem("Earth Mirror");
            if (!APEntranceManager.HasEarthShrineAccess(out _))
                throw new Exception("Expected HasEarthShrineAccess to succeed once Earth Mirror is unlocked.");
            APEntranceManager.Reset();

            // BUG-023: Alexandria Disc 1 reset clears progress bytes/bits and preserves Brahne flag (bit 3793) unless disabled
            byte[] alexGlobals = new byte[512];
            for (int i = 0; i < alexGlobals.Length; i++) alexGlobals[i] = 0xFF;
            APEntranceManager.ResetAlexandriaDisc1ScenarioFlags(alexGlobals, preserveBrahneFlag: true);
            foreach (int idx in new[] { 303, 464, 465, 467, 468, 469, 470, 471, 472 })
            {
                if (alexGlobals[idx] != 0)
                    throw new Exception($"ResetAlexandriaDisc1ScenarioFlags did not zero byte {idx}.");
            }
            foreach (int bitIdx in new[] { 3784, 3794, 3795, 3796, 3797, 3798, 3799, 3811, 3815, 3840, 3848, 3849, 3850, 3851, 3852, 3853, 3854, 3855 })
            {
                if ((alexGlobals[bitIdx >> 3] & (1 << (bitIdx & 7))) != 0)
                    throw new Exception($"ResetAlexandriaDisc1ScenarioFlags did not clear bit {bitIdx}.");
            }
            if ((alexGlobals[3793 >> 3] & (1 << (3793 & 7))) == 0)
                throw new Exception("ResetAlexandriaDisc1ScenarioFlags should preserve bit 3793 when preserveBrahneFlag=true.");
            APEntranceManager.ResetAlexandriaDisc1ScenarioFlags(alexGlobals, preserveBrahneFlag: false);
            if ((alexGlobals[3793 >> 3] & (1 << (3793 & 7))) != 0)
                throw new Exception("ResetAlexandriaDisc1ScenarioFlags should clear bit 3793 when preserveBrahneFlag=false.");

            // BUG-026: PartySettingUI info sanitization clamps to recruited count & strips unrecruited chars
            var pInfo = new FF9PARTY_INFO
            {
                party_ct = 4,
                exact_party_ct = 4,
                menu = new[] { CharacterId.Garnet, CharacterId.Steiner, CharacterId.NONE, CharacterId.NONE },
                select = new[] { CharacterId.Zidane, CharacterId.Vivi, CharacterId.Freya, CharacterId.NONE },
                fix = new HashSet<CharacterId> { CharacterId.Garnet }
            };
            APPartyManager.SanitizePartySettingInfo(pInfo, cid => cid == CharacterId.Zidane || cid == CharacterId.Vivi);
            if (pInfo.party_ct != 2 || pInfo.exact_party_ct != 2)
                throw new Exception($"Expected clamped party_ct=2, exact_party_ct=2, got {pInfo.party_ct}, {pInfo.exact_party_ct}.");
            if (pInfo.menu[0] != CharacterId.Zidane || pInfo.menu[1] != CharacterId.NONE)
                throw new Exception($"Expected fallback recruited leader Zidane in menu[0] and Steiner stripped, got [{pInfo.menu[0]}, {pInfo.menu[1]}].");
            if (pInfo.fix.Count != 0)
                throw new Exception("Expected unrecruited fixed character Garnet removed from fix set.");
            if (pInfo.select[0] != CharacterId.NONE || pInfo.select[1] != CharacterId.Vivi || pInfo.select[2] != CharacterId.NONE)
                throw new Exception("Expected Vivi retained in select and Freya stripped.");

            // BUG-024, BUG-027 & Queen Brahne + Map 50 aliasing
            if (APShopScalingManager.GetCanonicalShopSanityId(7, 1352) != 7
                || APShopScalingManager.GetCanonicalShopSanityId(7, 1414) != 40)
                throw new Exception("Shop 7 / 1414 -> 40 split mismatch.");
            if (APShopScalingManager.GetFallbackRegionForShopId(11, 100) != "Alexandria (Disc 3)"
                || APShopScalingManager.GetFallbackRegionForShopId(40, 11090) != "Fossil Roo")
                throw new Exception("Shop 11 / 40 canonical region mismatch.");
            if (!APLocationMapper.TryGetShopSanityDefinition(40, out APLocationMapper.ShopSanityDefinition shop40Def)
                || shop40Def.RegionName != "Fossil Roo" || shop40Def.SlotCount != 22)
                throw new Exception("Shop 40 ShopSanityDefinition mismatch.");

            var emptySet = new HashSet<long>();
            if (!APLocationMapper.TryGetLocationIdForPickup(50, 8, 236, emptySet, out long m50Pot) || m50Pot != APLocationMapper.BaseLocationId + 51008)
                throw new Exception($"Expected Map 50 SID 8 alias -> {APLocationMapper.BaseLocationId + 51008}, got {m50Pot}.");
            if (!APLocationMapper.TryGetLocationIdForPickup(50, 9, 1047, emptySet, out long m50Gil) || m50Gil != APLocationMapper.BaseLocationId + 51009)
                throw new Exception($"Expected Map 50 SID 9 alias -> {APLocationMapper.BaseLocationId + 51009}, got {m50Gil}.");
            foreach (int brahneItem in new[] { 229, 238, 239, 150 })
            {
                if (!APLocationMapper.TryGetLocationIdForPickup(151, 3, brahneItem, emptySet, out long qId) || qId != APLocationMapper.BaseLocationId + 151003)
                    throw new Exception($"Expected Queen Brahne item {brahneItem} alias -> {APLocationMapper.BaseLocationId + 151003}, got {qId}.");
            }

            // Mount Gulug Map 2362 softlock protection (redirects 2361 -> 2362 to 2363 when not yet cleared)
            int resolvedGulugMap = APEntranceManager.ResolveMountGulugSafeTransition(2361, 2362, false, out int? gulugEnt);
            if (resolvedGulugMap != 2363 || gulugEnt != 80)
                throw new Exception($"Expected Mount Gulug safe transition (2361 -> 2362, cleared=false) -> map 2363 ent 80, got map {resolvedGulugMap} ent {gulugEnt}.");

            int resolvedGulugCleared = APEntranceManager.ResolveMountGulugSafeTransition(2361, 2362, true, out int? gulugClearedEnt);
            if (resolvedGulugCleared != 2362 || gulugClearedEnt != null)
                throw new Exception($"Expected Mount Gulug cleared transition -> map 2362 ent null, got map {resolvedGulugCleared} ent {gulugClearedEnt}.");

            // Dali Disc 4 era uses SC 7200 so Map 357 windmill stops and Map 353 mayor state works
            APEntranceManager.Reset();
            APEntranceManager.UnlockItem("Progressive Dali Pass");
            APEntranceManager.UnlockItem("Progressive Dali Pass");
            if (!APEntranceManager.TryGetMultiEraTownConfig(350, out _, out var daliEras, out _) || daliEras.Length < 2 || daliEras[1].ScenarioCounter != 7200)
                throw new Exception("Expected Dali Disc 4 era ScenarioCounter == 7200.");
            if (!APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Dali", 7200))
                throw new Exception("Expected ShouldPreserveActiveEraScenarioOnMapChange(\"Dali\", 7200) == true.");
            APEntranceManager.Reset();

            // Alexandria Disc 3 does not pin SC 6900 across map changes (prevents Map 1806 Eiko loop)
            if (APEntranceManager.ShouldPreserveActiveEraScenarioOnMapChange("Alexandria", 6900))
                throw new Exception("Expected ShouldPreserveActiveEraScenarioOnMapChange(\"Alexandria\", 6900) == false.");

            // Alexandria Disc 2 timer refresh guard prevents Game Overs in Maps 1200..1227 when SC is 5050..5089
            if (!APEntranceManager.ShouldRefreshAlexandriaDisc2Timer(1, 1205, 5050, true, 100f))
                throw new Exception("Expected ShouldRefreshAlexandriaDisc2Timer == true when enabled with 100s left.");
            if (!APEntranceManager.ShouldRefreshAlexandriaDisc2Timer(1, 1211, 5089, false, 1800f))
                throw new Exception("Expected ShouldRefreshAlexandriaDisc2Timer == true when disabled on Map 1211 at SC 5089.");
            if (APEntranceManager.ShouldRefreshAlexandriaDisc2Timer(1, 1205, 5050, true, 900f))
                throw new Exception("Expected ShouldRefreshAlexandriaDisc2Timer == false when timer already at 900s.");
            if (APEntranceManager.ShouldRefreshAlexandriaDisc2Timer(3, 1205, 5050, true, 0f))
                throw new Exception("Expected ShouldRefreshAlexandriaDisc2Timer == false outside field mode.");
            if (APEntranceManager.ShouldRefreshAlexandriaDisc2Timer(1, 100, 5050, true, 0f))
                throw new Exception("Expected ShouldRefreshAlexandriaDisc2Timer == false outside Maps 1200..1227.");

            // Ipsen's Castle Map 2510 mirror advance requires all 4 mirrors and SC < 10530
            if (APEntranceManager.ShouldAdvanceIpsenMuralScenario(10400, true, true, true, false))
                throw new Exception("Expected ShouldAdvanceIpsenMuralScenario == false with missing mirror.");
            if (APEntranceManager.ShouldAdvanceIpsenMuralScenario(10530, true, true, true, true))
                throw new Exception("Expected ShouldAdvanceIpsenMuralScenario == false at SC == 10530.");
            if (!APEntranceManager.ShouldAdvanceIpsenMuralScenario(10400, true, true, true, true))
                throw new Exception("Expected ShouldAdvanceIpsenMuralScenario == true with all 4 mirrors at SC 10400.");

            // Removed Kuja's Room check, PC0 additions, Item_569 alias, and duplicate aliases
            var allLocIds = new HashSet<long>(APLocationMapper.GetAllLocationIds());
            if (allLocIds.Contains(APLocationMapper.BaseLocationId + 2209003))
                throw new Exception("Expected Kuja's Room (2209003) to be removed from GetAllLocationIds.");

            if (!APLocationMapper.TryGetLocationIdForPickup(2803, 0, 569, emptySet, out long dagId) || dagId != APLocationMapper.BaseLocationId + 2803000)
                throw new Exception($"Expected Daguerreo 2803/0 item 569 -> {APLocationMapper.BaseLocationId + 2803000}, got {dagId}.");

            if (!APLocationMapper.TryGetLocationIdForPickup(2513, 12, 223, emptySet, out long aromaId) || aromaId != APLocationMapper.BaseLocationId + 2513012)
                throw new Exception($"Expected Ancient Aroma 2513/12 item 223 -> {APLocationMapper.BaseLocationId + 2513012}, got {aromaId}.");

            if (!APLocationMapper.TryGetLocationIdForPickup(2800, 27, 313, emptySet, out long capId) || capId != APLocationMapper.BaseLocationId + 2800027)
                throw new Exception($"Expected Capricorn 2800/27 item 313 -> {APLocationMapper.BaseLocationId + 2800027}, got {capId}.");

            var expectedAliases = new (int mapId, int sid, int itemId, long expectedId)[]
            {
                (1850, 10, 236, 19100013),
                (1912, 18, 305, 19912015),
                (1005, 2, 193, 20004003),
                (1109, 15, 212, 20059005),
                (3050, 11, 239, 20450011),
            };
            foreach (var (mapId, sid, itemId, expectedId) in expectedAliases)
            {
                if (!APLocationMapper.TryGetLocationIdForPickup(mapId, sid, itemId, emptySet, out long mappedId) || mappedId != expectedId)
                    throw new Exception($"Expected alias ({mapId}, {sid}, {itemId}) -> {expectedId}, got {mappedId}.");
            }

            // v0.8.1: Festival timer fast-forward for Zaghnol on Map 559
            if (!APEntranceManager.ShouldFastForwardFestivalTimerForZaghnol(559, 3175, true, 700f, false))
                throw new Exception("Expected ShouldFastForwardFestivalTimerForZaghnol == true on Map 559 SC 3175 with 700s remaining.");
            if (APEntranceManager.ShouldFastForwardFestivalTimerForZaghnol(559, 3175, true, 270f, false)
                || APEntranceManager.ShouldFastForwardFestivalTimerForZaghnol(559, 3175, true, 700f, true)
                || APEntranceManager.ShouldFastForwardFestivalTimerForZaghnol(550, 3175, true, 700f, false)
                || APEntranceManager.ShouldFastForwardFestivalTimerForZaghnol(559, 3170, true, 700f, false))
                throw new Exception("ShouldFastForwardFestivalTimerForZaghnol failed threshold/flag/map/SC guards.");

            // v0.8.1: Hill of Despair (Map 2928) Necron <4-party wait release
            if (!APEntranceManager.ShouldReleaseHillOfDespairNecronWait(1, 2928, true, 2, 2, 0.5f)
                || !APEntranceManager.ShouldReleaseHillOfDespairNecronWait(1, 2928, true, 1, 1, 1.0f))
                throw new Exception("Expected ShouldReleaseHillOfDespairNecronWait == true when stuck with <4 members.");
            if (APEntranceManager.ShouldReleaseHillOfDespairNecronWait(1, 2928, true, 4, 2, 1.0f)
                || APEntranceManager.ShouldReleaseHillOfDespairNecronWait(1, 2928, false, 2, 2, 1.0f)
                || APEntranceManager.ShouldReleaseHillOfDespairNecronWait(1, 2928, true, 2, 1, 1.0f)
                || APEntranceManager.ShouldReleaseHillOfDespairNecronWait(1, 2928, true, 2, 2, 0.4f)
                || APEntranceManager.ShouldReleaseHillOfDespairNecronWait(1, 2900, true, 2, 2, 1.0f))
                throw new Exception("ShouldReleaseHillOfDespairNecronWait failed guards.");

            // v0.8.1: Zaghnol moved from StoryBosses to Superbosses
            APBossManager.Reset();
            APBossManager.SyncFromSlotData(new Dictionary<string, object> { { "boss_sanity", 1 }, { "superboss_checks", 0 } });
            if (APBossManager.EvaluateAndDispatchBossBattle(14, APBossManager.BtlResultVictory))
                throw new Exception("Zaghnol (14) must not trigger with superboss_checks=0.");
            APBossManager.SyncFromSlotData(new Dictionary<string, object> { { "boss_sanity", 0 }, { "superboss_checks", 1 } });
            if (!APBossManager.EvaluateAndDispatchBossBattle(14, APBossManager.BtlResultVictory))
                throw new Exception("Zaghnol (14) should trigger as Superboss when superboss_checks=1.");
            APBossManager.Reset();

            // v0.8.1: Recruited party size scaling (with script-override fallback & +10k HP buffer preservation)
            if (APEnemyScalingManager.ResolveEffectivePartySizeForScaling(1, 1, 1) != 1
                || APEnemyScalingManager.ResolveEffectivePartySizeForScaling(2, 2, 2) != 2
                || APEnemyScalingManager.ResolveEffectivePartySizeForScaling(1, 1, 4) != 4
                || APEnemyScalingManager.ResolveEffectivePartySizeForScaling(1, 4, 4) != 1
                || APEnemyScalingManager.ResolveEffectivePartySizeForScaling(4, 4, 8) != 4)
                throw new Exception("ResolveEffectivePartySizeForScaling mismatch.");

            var muOrig = new EnemyStatSnapshot
            {
                Level = 5, MaxHp = 201, Strength = 10, Magic = 10,
                PhysicalDefence = 10, MagicalDefence = 10, Speed = 10, Spirit = 10, Exp = 0, Gil = 0
            };
            EnemyStatSnapshot muParty4 = APEnemyScalingManager.ComputeScaledStats(muOrig, 11, false, 13, 0, 4);
            EnemyStatSnapshot muParty1 = APEnemyScalingManager.ComputeScaledStats(muOrig, 11, false, 13, 0, 1);
            if (muParty4.MaxHp != 460 || muParty1.MaxHp != 276 || muParty1.Strength >= muParty4.Strength)
                throw new Exception($"Expected Mu Lv11 HP p4=460 p1=276, got p4={muParty4.MaxHp} (STR {muParty4.Strength}), p1={muParty1.MaxHp} (STR {muParty1.Strength}).");

            var zaghnolBuf = new EnemyStatSnapshot { Level = 5, MaxHp = 10200, Strength = 10, Magic = 10 };
            EnemyStatSnapshot zagSolo = APEnemyScalingManager.ComputeScaledStats(zaghnolBuf, 5, false, 14, 0, 1);
            if (zagSolo.MaxHp != 10120)
                throw new Exception($"Expected +10k buffer boss solo HP=10120, got {zagSolo.MaxHp}.");

            // Mayor's Key (284) & missing PC pickup mappings (353, 356, 358, 908/1908)
            if (!APLocationInterceptor.IsReservedArchipelagoKeyItemId(284))
                throw new Exception("Expected item 284 (Mayor's Key) to be reserved AP key item.");

            if (APEntranceManager.GetCustomImportantItemName(28) != "Mayor's Key")
                throw new Exception($"Expected ImportantItem 28 == \"Mayor's Key\", got \"{APEntranceManager.GetCustomImportantItemName(28)}\".");

            var pcPickupChecks = new (int mapId, int sid, int itemId, long expectedOffset)[]
            {
                (353, 16, 284, 353016),
                (356, 16, 304, 356016),
                (356, 17, 304, 356016),
                (358, 12, 287, 358012),
                (908, 16, 306, 908016),
                (908, 17, 306, 908016),
                (1908, 14, 306, 908016),
                // Frog Catching milestones across Maps 656..659
                (656, 0, 254, 100656000),
                (656, 0, 238, 200656000),
                (656, 0, 169, 300656000),
                (656, 0, 239, 400656000),
                (656, 0, 82, 500656000),
                (656, 0, 83, 600656000),
                (656, 0, 197, 700656000),
                (657, 0, 254, 100656000),
                (658, 0, 82, 500656000),
                (659, 0, 197, 700656000),
                // Alexandria Steeple (Map 115 / Map 1865) Hippaul's stash Tetra Master cards
                (115, 16, 520, 115016),
                (115, 16, 512, 100115016),
                (115, 16, 513, 200115016),
                (1865, 24, 520, 115016),
                (1865, 24, 512, 100115016),
                (1865, 24, 513, 200115016),
                (1865, 25, 520, 115016),
                (1865, 25, 512, 100115016),
                (1865, 25, 513, 200115016),
                (1865, 24, 571, 1865024),
                (1865, 24, 573, 101865024),
                (1865, 25, 571, 1865024),
                (1865, 25, 573, 101865024),
            };
            foreach (var (mapId, sid, itemId, expectedOffset) in pcPickupChecks)
            {
                long expectedId = APLocationMapper.BaseLocationId + expectedOffset;
                if (!APLocationMapper.TryGetLocationIdForPickup(mapId, sid, itemId, emptySet, out long gotId) || gotId != expectedId)
                    throw new Exception($"Expected ({mapId}, {sid}, {itemId}) -> {expectedId}, got {gotId}.");
            }

            APLocationInterceptor.ResetHistory();
            APDialogHook.Clear();
            APLocationInterceptor.HandleFieldItemIntercept(520, 1, 115);
            APLocationInterceptor.HandleFieldItemIntercept(512, 1, 115);
            APLocationInterceptor.HandleFieldItemIntercept(513, 1, 115);
            if (!APLocationInterceptor.GetCheckedLocations().Contains(19115016L)
                || !APLocationInterceptor.GetCheckedLocations().Contains(119115016L)
                || !APLocationInterceptor.GetCheckedLocations().Contains(219115016L))
                throw new Exception("Alexandria Steeple (Map 115) Hippaul stash cards must all be checked.");
            APDialogHook.Clear();
            APLocationInterceptor.ResetHistory();

        }

        // Test 74: BUG-060 (Lindblum D2 Dragon's Gate), BUG-061 (Terra Kuja after Garland), BUG-064 (Ipsen 2510 polling)
        [TestCase(2, "[TEST 74] BUG-060 Lindblum D2 warps, BUG-061 Terra Kuja warps & BUG-064 Map 2510 Taharka polling")]
        public static void Test74_LindblumD2TerraKujaAndTaharkaPolling()
        {
            // BUG-060: Lindblum Disc 2 Castle Hallway/Lift (1363..1370) & Brahne's Fleet cutscene (1660)
            if (APEntranceManager.GetFieldRegionBucket(1363) != "Lindblum"
                || APEntranceManager.GetFieldRegionBucket(1370) != "Lindblum"
                || APLocationMapper.GetZoneForMapId(1363) != "Lindblum"
                || APLocationMapper.GetZoneForMapId(1370) != "Lindblum")
            {
                throw new Exception("Maps 1363 and 1370 must map to Lindblum in both GetFieldRegionBucket and APLocationMapper.GetZoneForMapId.");
            }
            if (APEntranceManager.ShouldInterceptCrossRegionStoryWarp(1307, 1660)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(1660, 1363))
            {
                throw new Exception("Lindblum Disc 2 Brahne's Fleet cutscene (1307 -> 1660 -> 1363) must NOT be intercepted.");
            }
            if (!APEntranceManager.ShouldInterceptCrossRegionStoryWarp(1660, 1800))
            {
                throw new Exception("Unrelated Map 1660 -> Alexandria warp must still be intercepted.");
            }

            // BUG-061: Terra/Pandemonium post-Garland Invincible bridge hop (2715 -> 2055 -> 2716 Kuja Battle 891)
            if (APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2715, 2055)
                || APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2055, 2716))
            {
                throw new Exception("Pandemonium post-Garland cutscene (2715 -> 2055 -> 2716) must NOT be intercepted so Kuja Battle 891 triggers.");
            }
            if (!APEntranceManager.ShouldInterceptCrossRegionStoryWarp(2055, 2500))
            {
                throw new Exception("Unrelated cross-region warp from 2055 must still be intercepted.");
            }

            // BUG-064: Ipsen's Castle Mural Room (Map 2510) polling advances SC to 10530 after Main_Init when all 4 mirrors held
            if (!APEntranceManager.ShouldPollAdvanceIpsenMural(1, 2510, true, 10520, true, true, true, true))
                throw new Exception("ShouldPollAdvanceIpsenMural must return true on Map 2510 at SC 10520 with user control and all 4 mirrors.");
            if (APEntranceManager.ShouldPollAdvanceIpsenMural(1, 2510, false, 10520, true, true, true, true)
                || APEntranceManager.ShouldPollAdvanceIpsenMural(3, 2510, true, 10520, true, true, true, true)
                || APEntranceManager.ShouldPollAdvanceIpsenMural(1, 2500, true, 10520, true, true, true, true)
                || APEntranceManager.ShouldPollAdvanceIpsenMural(1, 2510, true, 10530, true, true, true, true)
                || APEntranceManager.ShouldPollAdvanceIpsenMural(1, 2510, true, 10520, true, true, false, true))
            {
                throw new Exception("ShouldPollAdvanceIpsenMural failed mode/map/control/SC/mirror guards.");
            }
        }

    }
}
