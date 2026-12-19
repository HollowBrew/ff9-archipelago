using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Memoria.Archipelago;
using Memoria.Data;

namespace Memoria.Archipelago.Tests.Suites
{
    [TestSuite(2, "Locations & Dialog")]
    public static class LocationAndDialogTests
    {
        // Test 4: APLocationMapper Mapping Lookup & Bounds Verification
        [TestCase(1, "[TEST 4] APLocationMapper offset translation & bounds")]
        public static void Test04_LocationMapperOffsetAndBounds()
        {

            // Prima Vista/Engine Roo (Map=57, SID=5, Item=240 Phoenix Down)
            long loc1 = APLocationMapper.GetLocationId(57, 5, 240);
            string name1 = APLocationMapper.GetLocationName(loc1);

            if (loc1 != 19057005 || name1 != "Prima Vista/Engine Roo (Map 57) - ChestA [5] (Phoenix Down)")
            {
                throw new Exception($"Mapping failure for Prima Vista Engine Room: Got ID {loc1}, Name '{name1}'");
            }

            // Queen Brahne consolidation (Map=151, SID=3): all 4 possible rewards resolve to canonical Moonstone check (19151003)
            foreach (int brahneItem in new[] { 229, 238, 239, 150 })
            {
                long brahneLoc = APLocationMapper.GetLocationId(151, 3, brahneItem);
                if (brahneLoc != 19151003)
                {
                    throw new Exception($"Queen Brahne consolidation mismatch for item {brahneItem}: got {brahneLoc}");
                }
            }

            // Multi-item entity disambiguation (Vivi Ticket Booth Map=104, SID=1 giving Goblin Card vs Fang Card)
            long card1 = APLocationMapper.GetLocationId(104, 1, 512);
            long card2 = APLocationMapper.GetLocationId(104, 1, 513);
            if (card1 != 19104001 || card2 != 119104001)
            {
                throw new Exception($"Multi-item disambiguation failure: Got {card1}, {card2}");
            }

            // Unmapped fallback test (Map=999, SID=99)
            long locFallback = APLocationMapper.GetLocationId(999, 99, 1);
            string nameFallback = APLocationMapper.GetLocationName(locFallback);

            if (!nameFallback.StartsWith("Map 999 - Entity 99 Chest"))
            {
                throw new Exception($"Fallback location name invalid: '{nameFallback}'");
            }

            // Map ID + Item ID composite lookup disambiguation (same item ID on different maps)
            if (!APLocationMapper.TryGetLocationId(57, 249, out long pvPinion) || pvPinion != 19057006)
            {
                throw new Exception($"TryGetLocationId(57, 249) failed: got {pvPinion}");
            }
            if (!APLocationMapper.TryGetLocationId(1865, 249, out long alexPinion) || alexPinion != 20865010)
            {
                throw new Exception($"TryGetLocationId(1865, 249) failed: got {alexPinion}");
            }
            if (APLocationMapper.TryGetLocationId(1865, 514, out _))
            {
                throw new Exception("TryGetLocationId(1865, 514) should return false for unmapped item on Map 1865.");
            }
            if (!APLocationMapper.TryGetLocationId(103, 249, out long map103Pinion) || map103Pinion != 19103021)
            {
                throw new Exception($"TryGetLocationId(103, 249) failed: got {map103Pinion}");
            }
            if (!APLocationMapper.TryGetLocationId(110, 238, out long map110Ether) || map110Ether != 19110003)
            {
                throw new Exception($"TryGetLocationId(110, 238) failed: got {map110Ether}");
            }

        }

        // Test 5: APLocationInterceptor Duplicate Prevention & Event Notification
        [TestCase(2, "[TEST 5] APLocationInterceptor check filtering & suppression")]
        public static void Test05_LocationInterceptorFilteringAndSuppression()
        {
            APLocationInterceptor.ResetHistory();

            long eventLocId = 0;
            string eventLocName = null;
            APLocationInterceptor.OnLocationChecked += (id, name) =>
            {
                eventLocId = id;
                eventLocName = name;
            };

            // First execution: should intercept and dispatch
            int res1 = APLocationInterceptor.HandleFieldItemIntercept(236, 1, 203);
            if (res1 != 1)
                throw new Exception($"HandleFieldItemIntercept returned {res1}, expected 1.");

            if (APLocationInterceptor.CheckedCount != 1)
                throw new Exception($"CheckedCount is {APLocationInterceptor.CheckedCount}, expected 1.");

            if (eventLocId == 0 || string.IsNullOrEmpty(eventLocName))
                throw new Exception("OnLocationChecked event was not fired on initial discovery.");

            // Second execution (same check): should recognize duplicate and suppress
            int prevCount = APLocationInterceptor.CheckedCount;
            eventLocId = 0;
            int res2 = APLocationInterceptor.HandleFieldItemIntercept(236, 1, 203);

            if (res2 != 1)
                throw new Exception($"Duplicate check returned {res2}, expected 1.");

            if (APLocationInterceptor.CheckedCount != prevCount)
                throw new Exception("Duplicate check incremented CheckedCount.");

            if (eventLocId != 0)
                throw new Exception("Duplicate check fired OnLocationChecked again.");

        }

        // Test 20: APLocationMapper Real Field Map Zone Resolution & Sequential Check Progression
        [TestCase(3, "[TEST 20] APLocationMapper real field map zone resolution")]
        public static void Test20_LocationMapperFieldMapZoneResolution()
        {
            APLocationInterceptor.ResetHistory();

            // 1. Verify GetZoneForMapId maps real FF9 field map IDs accurately
            if (APLocationMapper.GetZoneForMapId(2950) != "Chocobo Forest")
                throw new Exception("Expected Map 2950 to resolve to 'Chocobo Forest'.");
            if (APLocationMapper.GetZoneForMapId(651) != "Qu's Marsh")
                throw new Exception("Expected Map 651 to resolve to 'Qu's Marsh'.");
            if (APLocationMapper.GetZoneForMapId(2152) != "Lindblum")
                throw new Exception("Expected Map 2152 to resolve to 'Lindblum'.");
            if (APLocationMapper.GetZoneForMapId(2452) != "Alexandria")
                throw new Exception("Expected Map 2452 to resolve to 'Alexandria'.");

            // 2. Verify ResolveLocationId resolves an arbitrary entity SID in Qu's Marsh (Map 651, SID 14, Item 294 Kupo Nut)
            // to a registered Qu's Marsh location ID in location_table
            var checkedSet = new HashSet<long>();
            long marshCheck1 = APLocationMapper.ResolveLocationId(651, 14, 294, checkedSet);
            string marshName1 = APLocationMapper.GetLocationName(marshCheck1);
            if (marshCheck1 != 19662006 || marshName1 != "Marsh/Thicket (Map 662) - Moogle Male [6] (Kupo Nut)")
                throw new Exception($"Expected Qu's Marsh Kupo Nut pickup to match 19662006 ('Marsh/Thicket (Map 662) - Moogle Male [6] (Kupo Nut)'), got {marshCheck1} ('{marshName1}')");
            checkedSet.Add(marshCheck1);

            // Repeating the exact same physical pickup (Map 651, SID 14, Item 294) returns the same cached ID so duplicate check is suppressed
            long marshCheck1Repeat = APLocationMapper.ResolveLocationId(651, 14, 294, checkedSet);
            if (marshCheck1Repeat != marshCheck1)
                throw new Exception("Repeated physical check should return the same cached Location ID.");

            // Opening a second different pickup in Qu's Marsh (Map 653, SID 9, Item 84 Gastro Fork) resolves to the canonical Qu's Marsh Gastro Fork location
            long marshCheck2 = APLocationMapper.ResolveLocationId(653, 9, 84, checkedSet);
            string marshName2 = APLocationMapper.GetLocationName(marshCheck2);
            if (marshCheck2 != 19656000 || marshName2 != "Marsh/Pond (Map 656) - Main [0] (Gastro Fork)")
                throw new Exception($"Expected 2nd Qu's Marsh pickup to match 19656000 ('Marsh/Pond (Map 656) - Main [0] (Gastro Fork)'), got {marshCheck2} ('{marshName2}')");

        }

        // Test 29: APDialogHook one-shot replacement
        [TestCase(4, "[TEST 29] APDialogHook replaces next dialog once")]
        public static void Test29_DialogHookReplacesNextOnce()
        {
            APDialogHook.Clear();
            APDialogHook.SetPendingItemDialog("Received Potion!");
            if (APDialogHook.RewriteDialogPhraseIfPending("Vanilla") != "[STRT=0,1]Received Potion!")
                throw new Exception("First dialog should be replaced.");
            if (APDialogHook.RewriteDialogPhraseIfPending("Second") != "Second")
                throw new Exception("Second dialog must be untouched.");
            APDialogHook.SetPendingItemDialog("X");
            APDialogHook.Clear();
            if (APDialogHook.RewriteDialogPhraseIfPending("Third") != "Third")
                throw new Exception("Clear() must drop pending state.");
        }

        // Test 30: APDialogHook expiry
        [TestCase(5, "[TEST 30] APDialogHook ignores expired messages")]
        public static void Test30_DialogHookIgnoresExpired()
        {
            DateTime now = DateTime.UtcNow;
            APDialogHook.UtcNow = () => now;
            APDialogHook.SetPendingItemDialog("Stale");
            now = now.AddSeconds(2.5);
            if (APDialogHook.RewriteDialogPhraseIfPending("Vanilla") != "Vanilla")
                throw new Exception("Expired message must not replace dialog.");
            if (APDialogHook.HasPending)
                throw new Exception("Expired state must be cleared.");
            APDialogHook.SetPendingItemDialog("Fresh");
            now = now.AddSeconds(1.0);
            if (APDialogHook.RewriteDialogPhraseIfPending("Vanilla") != "[STRT=0,1]Fresh")
                throw new Exception("Fresh message should replace dialog.");
        }

        // Test 31: FormatPickupDialogMessage
        [TestCase(6, "[TEST 31] FormatPickupDialogMessage formats self / multiworld / offline")]
        public static void Test31_FormatPickupDialogMessage()
        {
            APClientManager.ClearScoutCache();
            APClientManager.CacheScoutedLocation(9001, new APClientManager.ScoutedLocationInfo("Potion", "Me", true, false));
            APClientManager.CacheScoutedLocation(9002, new APClientManager.ScoutedLocationInfo("Master Sword", "Link", false, true));
            string player = !string.IsNullOrEmpty(APClientManager.Instance.SlotName) ? APClientManager.Instance.SlotName : "Player";
            if (APClientManager.FormatPickupDialogMessage(9001, "Loc") != $"{player} found their [C8B040]Potion[383838].")
                throw new Exception("Self item format wrong.");
            if (APClientManager.FormatPickupDialogMessage(9002, "Loc") != $"{player} sent [C8B040]Master Sword[383838] to Link.")
                throw new Exception("Multiworld item format wrong.");
            if (APClientManager.FormatPickupDialogMessage(9003, "Loc Name") != $"{player} checked [C8B040]Randomized Item[383838].")
                throw new Exception("Offline fallback format wrong.");
            APClientManager.ClearScoutCache();
        }

        // Test 32: IsAlreadyPatched requires dialog hook
        [TestCase(7, "[TEST 32] IsAlreadyPatched requires dialog hook signature")]
        public static void Test32_IsAlreadyPatchedRequiresDialogHook()
        {
            string stub = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ap_stub_dialog_test.dll");
            try
            {
                string baseSig = "Detour_FF9Item_Add_Generic Detour_SetNextMap FilterFrameResult CheckUserControl Detour_w_frameChocoboCheck FilterServiceEventsResult OnWorldMapInitialize Detour_FF9Play_SetParty Detour_FF9Play_Add Detour_FF9Play_Delete FilterFF9PlayChangeEquipSet OnPostSetupPartyUID OnBeforeGetObjByUID ShouldBypassEmptyPartySlotRequest EnsureBattlePartyReady OnBeforePartySettingShow ShouldSuppressBattleCharacterSpoof OnAfterSetTargetHelp OnAfterUpdateTargetStates OnBattleEnd OnNewGameClicked SafeAddAnimationClip SafeGetCharPtr SafeShadowOffField SafeShadowOnField OnSaveCompleted OnAutosaveCompleted OnLoadCompleted OnAutoloadCompleted CheckTitleNewGameAllowed CheckTitleLoadAllowed OnTitleUIUpdate OnBeforeShopInitializeData OnAfterShopDisplayList OnAfterShopDisplayItemDetail OnAfterShopStartCountItem OnAfterShopDisplayConfirmDialog OnBeforeShopKeyConfirm OnBeforeShopDisplayCharacterInfo Detour_AddGil GetCustomImportantItemName GetCustomImportantItemHelp OnDialogSetPhrase OnAfterGetChoose OnQuadMistSetCard OnQuadMistAddCard OnBeforeBattleSetBonus OnAfterEnemyDataLoad GetEffectiveFrogIncrement AdjustEventVariableWrite";
                System.IO.File.WriteAllText(stub, baseSig);
                if (APAutoPatcher.IsAlreadyPatched(stub))
                    throw new Exception("Must be false without RewriteDialogPhraseIfPending.");
                string fullSig = baseSig + " RewriteDialogPhraseIfPending";
                System.IO.File.WriteAllText(stub, fullSig);
                if (!APAutoPatcher.IsAlreadyPatched(stub))
                    throw new Exception("Must be true when all required hook symbols are present.");
                foreach (string required in new[] { "FilterFF9PlayChangeEquipSet", "OnDialogSetPhrase", "OnAfterGetChoose", "OnBeforeShopInitializeData", "OnBattleEnd", "OnAfterSetTargetHelp", "OnQuadMistSetCard", "OnQuadMistAddCard", "OnBeforeBattleSetBonus", "OnAfterEnemyDataLoad", "GetEffectiveFrogIncrement", "AdjustEventVariableWrite" })
                {
                    System.IO.File.WriteAllText(stub, fullSig.Replace(required, ""));
                    if (APAutoPatcher.IsAlreadyPatched(stub))
                        throw new Exception($"Must be false without {required}.");
                }
            }
            finally
            {
                try { System.IO.File.Delete(stub); } catch { }
            }
        }

        // Test 36: AddGil Location Interception (mapped gil suppressed vs unmapped passthrough)
        [TestCase(8, "[TEST 36] HandleFieldGilIntercept mapped & unmapped gil")]
        public static void Test37_HandleFieldGilIntercept()
        {
            APLocationInterceptor.ResetHistory();

            long gilLocId = 0;
            Action<long, string> handler = (id, name) => { gilLocId = id; };
            APLocationInterceptor.OnLocationChecked += handler;
            try
            {
                // Map 50 Entry 9 aliases to Map 51 Entry 9 Treasure_Item 1047 (47 Gil) -> Location 19051009
                uint suppressed = APLocationInterceptor.HandleFieldGilIntercept(47u, 50);
                if (suppressed != 0u)
                    throw new Exception($"Expected mapped gil pickup to return 0u, got {suppressed}u");
                if (gilLocId != 19051009)
                    throw new Exception($"Expected Location 19051009, got {gilLocId}");

                // Unmapped map/amount should pass through unchanged
                uint passthrough = APLocationInterceptor.HandleFieldGilIntercept(100u, 999);
                if (passthrough != 100u)
                    throw new Exception($"Expected unmapped gil to pass through as 100u, got {passthrough}u");
            }
            finally
            {
                APLocationInterceptor.OnLocationChecked -= handler;
                APLocationInterceptor.ResetHistory();
            }

        }

        // Test 43: Playtest fixes (Map 100 Potions, Burmecia 761/762/764/765, Map 104 Cards, Gizamaluke 707, Oeilvert)
        [TestCase(9, "[TEST 43] Map 100 Potions, Burmecia, Ticket Booth, Gizamaluke 707 & Oeilvert")]
        public static void Test43_Map100BurmeciaTicketBoothGizamalukeOeilvert()
        {

            // 1. Map 100 duplicate Potion pickups -> 19100012 then 19100013, then duplicate suppressed
            APLocationInterceptor.ResetHistory();
            APDialogHook.Clear();
            APLocationInterceptor.HandleFieldItemIntercept(236, 1, 100);
            if (!APLocationInterceptor.GetCheckedLocations().Contains(19100012L) || !APDialogHook.HasPending)
                throw new Exception("First Map 100 Potion pickup must check 19100012 and queue APDialogHook.");
            APDialogHook.Clear();

            APLocationInterceptor.HandleFieldItemIntercept(236, 1, 100);
            if (!APLocationInterceptor.GetCheckedLocations().Contains(19100013L) || !APDialogHook.HasPending)
                throw new Exception("Second Map 100 Potion pickup must check 19100013 and queue APDialogHook.");
            APDialogHook.Clear();

            APLocationInterceptor.HandleFieldItemIntercept(236, 1, 100);
            if (APDialogHook.HasPending)
                throw new Exception("Third Map 100 Potion pickup must suppress duplicate without queuing APDialogHook.");

            // 2. Burmecia 764 Lightning Staff, 765 Mythril Spear, and 761 -> 762 alias/deduplication
            var allLocIds = new HashSet<long>(APLocationMapper.GetAllLocationIds());
            if (allLocIds.Contains(19761002L) || allLocIds.Contains(19761003L))
                throw new Exception("Unreachable Map 761 chest IDs must not exist in APLocationMapper.GetAllLocationIds().");
            if (!allLocIds.Contains(19762002L) || !allLocIds.Contains(19762003L))
                throw new Exception("Post-collapse Map 762 chest IDs must exist in APLocationMapper.");

            APLocationInterceptor.HandleFieldItemIntercept(240, 1, 761);
            APLocationInterceptor.HandleFieldItemIntercept(253, 1, 761);
            if (!APLocationInterceptor.GetCheckedLocations().Contains(19762002L)
                || !APLocationInterceptor.GetCheckedLocations().Contains(19762003L))
                throw new Exception("Map 761 chest pickups must alias cleanly to Map 762 IDs.");

            APLocationInterceptor.HandleFieldItemIntercept(73, 1, 764);
            APLocationInterceptor.HandleFieldItemIntercept(32, 1, 765);
            if (!APLocationInterceptor.GetCheckedLocations().Contains(19764000L)
                || !APLocationInterceptor.GetCheckedLocations().Contains(19765004L))
                throw new Exception("Burmecia Lightning Staff (764) and Mythril Spear (765) must be checked.");

            // 3. Map 104 Alexandria Ticket Booth Cards (512, 513, 514)
            APLocationInterceptor.HandleFieldItemIntercept(512, 1, 104);
            APLocationInterceptor.HandleFieldItemIntercept(513, 1, 104);
            APLocationInterceptor.HandleFieldItemIntercept(514, 1, 104);
            if (!APLocationInterceptor.GetCheckedLocations().Contains(19104001L)
                || !APLocationInterceptor.GetCheckedLocations().Contains(119104001L)
                || !APLocationInterceptor.GetCheckedLocations().Contains(219104001L))
                throw new Exception("Alexandria Ticket Booth cards (Map 104) must all be checked.");
            APDialogHook.Clear();
            APLocationInterceptor.ResetHistory();

            // 3b. Map 1807 Pluto Knights minigame: all 4 score-tier rewards (215, 239, 238, 237) resolve to a single check (20807033)
            long plutoExpectedId = APLocationMapper.BaseLocationId + 1807033;
            int[] plutoRewardItems = new[] { 215, 239, 238, 237 };
            foreach (int itemId in plutoRewardItems)
            {
                if (!APLocationMapper.TryGetLocationIdForPickup(1807, 33, itemId, null, out long resolvedId) ||
                    resolvedId != plutoExpectedId)
                {
                    throw new Exception($"Expected Map 1807 Beatrix [33] item {itemId} to resolve to {plutoExpectedId}, got {resolvedId}.");
                }
            }

            int plutoCountInAll = 0;
            foreach (long id in APLocationMapper.GetAllLocationIds())
            {
                if (id == plutoExpectedId) plutoCountInAll++;
            }
            if (plutoCountInAll != 1)
                throw new Exception($"Expected GetAllLocationIds() to contain Pluto Knights Reward ({plutoExpectedId}) once, found {plutoCountInAll}.");

            APLocationInterceptor.HandleFieldItemIntercept(238, 1, 1807); // 1/4 score -> Ether
            APLocationInterceptor.HandleFieldItemIntercept(215, 1, 1807); // replay 4/4 -> Angel Earrings (should be suppressed)
            var plutoChecked = APLocationInterceptor.GetCheckedLocations();
            if (!plutoChecked.Contains(plutoExpectedId) || plutoChecked.Count != 1)
                throw new Exception($"Expected Map 1807 Pluto Knights minigame rewards to fire check {plutoExpectedId} once and suppress alternate score tiers (checked count={plutoChecked.Count}).");
            APDialogHook.Clear();
            APLocationInterceptor.ResetHistory();

            // 4. Gizamaluke's Grotto Map 707 reverse entry (silently disabled) & post-boss warp
            if (!APEntranceManager.IsGated(707, out GateInfo giz707Gate) || giz707Gate.RequiredItemName != "Gizamaluke Bell")
                throw new Exception("Gizamaluke Burmecia-side entrance (Map 707) must remain in gate registry with Gizamaluke Bell.");
            if (!APEntranceManager.IsSilentlyDisabledWorldMapEntrance(707) || APEntranceManager.ResolveWorldMapDungeonRedirect(707) != 707)
                throw new Exception("World Map entry into Map 707 must be silently disabled without redirecting.");
            if (APEntranceManager.ResolveFieldStoryWarpRedirect(707, 800) != 704)
                throw new Exception("Post-boss Gizamaluke warp (707 -> 800) must redirect cleanly to Map 704.");

            // 5. Oeilvert entry & Planetarium / Narration ScenarioCounter safety
            if (APEntranceManager.GetDungeonEntryScenarioCounter(2250) != 9715)
                throw new Exception("Oeilvert entry ScenarioCounter must be 9715.");
            if (APEntranceManager.GetOeilvertSafeScenarioCounter(2251, 7600) != 9715
                || APEntranceManager.GetOeilvertSafeScenarioCounter(2253, 9710) != 9715
                || APEntranceManager.GetOeilvertSafeScenarioCounter(2258, 9740) != 9745
                || APEntranceManager.GetOeilvertSafeScenarioCounter(2259, 9715) != 9715)
                throw new Exception("GetOeilvertSafeScenarioCounter returned unexpected value.");

        }

        // Test 44: APMoogleWarpManager menu augmentation & choice remapping
        [TestCase(10, "[TEST 44] APMoogleWarpManager Field Moogle, Memoria Sphere & World Moguo")]
        public static void Test44_MoogleWarpMenuAugmentationAndResolution()
        {
            APMoogleWarpManager.Clear();
            DateTime now = DateTime.UtcNow;
            APMoogleWarpManager.UtcNow = () => now;

            try
            {
                // 1. Memoria Save Sphere map bounds (2900..2934 vs Chocobo maps 2950..2953)
                if (!APMoogleWarpManager.IsMemoriaSaveSphereMap(2900) || !APMoogleWarpManager.IsMemoriaSaveSphereMap(2934))
                    throw new Exception("Memoria maps 2900..2934 must qualify as Memoria Save Sphere maps.");
                if (APMoogleWarpManager.IsMemoriaSaveSphereMap(2950) || APMoogleWarpManager.IsMemoriaSaveSphereMap(100))
                    throw new Exception("Chocobo maps (2950+) and other maps must not qualify as Memoria Save Sphere maps.");

                // 2. Field Save Moogle: English & JP Debug slot replacement + bitmask enabling + color tag stripping
                string fieldEn = "[STRT=0,1]Token “Can I help you, kupo?”\n[CHOO][PCHM=7,6]Save\nTent\nMognet\nMogshop\nSwitch party members\n [XTAB=12][B880E0][PINK]{Pink}Debug[383838]\nCancel[ENDN]";
                string augFieldEn = APMoogleWarpManager.TryAugmentChoicePhrase(
                    MoogleWarpMenuKind.FieldMoogle, fieldEn, 71, out int mask71, out bool didAugFieldEn);
                if (!didAugFieldEn || mask71 != (71 | 32))
                    throw new Exception($"Expected FieldMoogle augmentation & mask 103, got didAug={didAugFieldEn}, mask={mask71}.");
                if (!augFieldEn.Contains(" [XTAB=12]" + APMoogleWarpManager.FieldWarpLabel + "\nCancel[ENDN]")
                    || augFieldEn.Contains("Debug")
                    || augFieldEn.Contains("[B880E0]")
                    || augFieldEn.Contains("[PINK]")
                    || augFieldEn.Contains("{Pink}")
                    || augFieldEn.Contains("[383838]"))
                    throw new Exception($"Unexpected FieldMoogle rewritten phrase: {augFieldEn}");

                int resolvedFieldWarp = APMoogleWarpManager.ResolveChoiceSelection(5, out MoogleWarpAction actField, out bool ovrField);
                if (actField != MoogleWarpAction.ExitFieldToWorld || !ovrField || resolvedFieldWarp != 6)
                    throw new Exception($"Expected FieldMoogle choice 5 -> ExitFieldToWorld/override/6, got {actField}/{ovrField}/{resolvedFieldWarp}.");

                // Second read (simulated second GetDialogChoice call) must pass through 6 untouched
                int resolvedFieldSecond = APMoogleWarpManager.ResolveChoiceSelection(resolvedFieldWarp, out MoogleWarpAction actField2, out bool ovrField2);
                if (actField2 != MoogleWarpAction.None || ovrField2 || resolvedFieldSecond != 6)
                    throw new Exception("Second GetDialogChoice call must pass through without re-triggering warp.");

                // Field Moogle JP + all optional bits enabled (95 -> 127), choosing Save (0) leaves choice untouched
                string fieldJp = "[STRT=0,1]モグ 「何かご用クポ?\n[CHOO][PCHM=7,6]セーブ\nテント\nモグネット\nモグショップ\nパーティー編成\nDEBUG\nなんでもない[ENDN]";
                string augFieldJp = APMoogleWarpManager.TryAugmentChoicePhrase(
                    MoogleWarpMenuKind.FieldMoogle, fieldJp, 95, out int mask95, out bool didAugFieldJp);
                if (!didAugFieldJp || mask95 != 127 || !augFieldJp.Contains("\n" + APMoogleWarpManager.FieldWarpLabel + "\nなんでもない[ENDN]"))
                    throw new Exception($"Unexpected JP FieldMoogle rewrite: mask={mask95}, phrase={augFieldJp}");
                int resolvedSave = APMoogleWarpManager.ResolveChoiceSelection(0, out MoogleWarpAction actSave, out bool ovrSave);
                if (actSave != MoogleWarpAction.None || ovrSave || resolvedSave != 0)
                    throw new Exception("Choosing Save (0) on FieldMoogle must pass through untouched.");

                // Sub-dialog "Save, kupo?" (textId == 4 on 56 maps, 2 choices, no [PCHM=]) must NOT be augmented even with mask == 71
                string subDialog = "[STRT=0,1]Token “Save, kupo?”\n[CHOO]Save\nDon’t save[ENDN]";
                string untSub = APMoogleWarpManager.TryAugmentChoicePhrase(
                    MoogleWarpMenuKind.FieldMoogle, subDialog, 71, out int maskSub, out bool didAugSub);
                if (didAugSub || maskSub != 71 || untSub != subDialog)
                    throw new Exception("Field Moogle Save confirmation sub-dialog must never be augmented.");

                // 3. Memoria Save Sphere 454 (4 choices -> 5 choices)
                string mem454 = "[STRT=25,5]Choose option.\n[CHOO][PCHC=4,3]Save\nTent\nSelect party members\nCancel[ENDN]";
                string augMem454 = APMoogleWarpManager.TryAugmentChoicePhrase(
                    MoogleWarpMenuKind.MemoriaSaveSphere, mem454, -1, out _, out bool didAug454);
                if (!didAug454
                    || !augMem454.Contains("[STRT=25,6]")
                    || !augMem454.Contains("[PCHC=5,4]")
                    || !augMem454.Contains("Select party members\n" + APMoogleWarpManager.FieldWarpLabel + "\nCancel[ENDN]"))
                    throw new Exception($"Unexpected Memoria 454 augmentation: {augMem454}");

                int res454Warp = APMoogleWarpManager.ResolveChoiceSelection(3, out MoogleWarpAction act454, out bool ovr454);
                if (act454 != MoogleWarpAction.ExitFieldToWorld || !ovr454 || res454Warp != 3)
                    throw new Exception($"Memoria 454 choice 3 mismatch: {act454}/{ovr454}/{res454Warp}");

                // Re-augment and verify shifted Cancel (4) remaps back to original Cancel (3) without action
                APMoogleWarpManager.TryAugmentChoicePhrase(MoogleWarpMenuKind.MemoriaSaveSphere, mem454, -1, out _, out _);
                int res454Cancel = APMoogleWarpManager.ResolveChoiceSelection(4, out MoogleWarpAction act454C, out bool ovr454C);
                if (act454C != MoogleWarpAction.None || !ovr454C || res454Cancel != 3)
                    throw new Exception($"Memoria 454 shifted Cancel mismatch: {act454C}/{ovr454C}/{res454Cancel}");

                // 4. Memoria Save Sphere 455 (5 choices with Teleport -> 6 choices)
                string mem455 = "[STRT=25,6]Choose option.\n[CHOO][PCHC=5,4]Save\nTent\nSelect party members\nTeleport\nCancel[ENDN]";
                string augMem455 = APMoogleWarpManager.TryAugmentChoicePhrase(
                    MoogleWarpMenuKind.MemoriaSaveSphere, mem455, -1, out _, out bool didAug455);
                if (!didAug455
                    || !augMem455.Contains("[STRT=25,7]")
                    || !augMem455.Contains("[PCHC=6,5]")
                    || !augMem455.Contains("Teleport\n" + APMoogleWarpManager.FieldWarpLabel + "\nCancel[ENDN]"))
                    throw new Exception($"Unexpected Memoria 455 augmentation: {augMem455}");

                int res455Teleport = APMoogleWarpManager.ResolveChoiceSelection(3, out MoogleWarpAction act455Tel, out bool ovr455Tel);
                if (act455Tel != MoogleWarpAction.None || ovr455Tel || res455Teleport != 3)
                    throw new Exception("Memoria 455 Teleport (3) must pass through untouched.");

                APMoogleWarpManager.TryAugmentChoicePhrase(MoogleWarpMenuKind.MemoriaSaveSphere, mem455, -1, out _, out _);
                int res455Warp = APMoogleWarpManager.ResolveChoiceSelection(4, out MoogleWarpAction act455W, out bool ovr455W);
                if (act455W != MoogleWarpAction.ExitFieldToWorld || !ovr455W || res455Warp != 4)
                    throw new Exception($"Memoria 455 choice 4 mismatch: {act455W}/{ovr455W}/{res455Warp}");

                // 5. World Map Moguo (3 choices -> 4 choices) + one-shot goodbye rewrite
                string moguo = "[STRT=20,4]Moguo “Can I help you, kupo?”\n[CHOO][PCHC=3,2]Save\nTent\n  Cancel[ENDN]";
                string augMoguo = APMoogleWarpManager.TryAugmentChoicePhrase(
                    MoogleWarpMenuKind.WorldMapMoguo, moguo, -1, out _, out bool didAugMoguo);
                if (!didAugMoguo
                    || !augMoguo.Contains("[STRT=20,5]")
                    || !augMoguo.Contains("[PCHC=4,3]")
                    || !augMoguo.Contains("Tent\n  " + APMoogleWarpManager.WorldWarpLabel + "\n  Cancel[ENDN]"))
                    throw new Exception($"Unexpected World Map Moguo augmentation: {augMoguo}");

                int resMoguoWarp = APMoogleWarpManager.ResolveChoiceSelection(2, out MoogleWarpAction actMoguo, out bool ovrMoguo);
                if (actMoguo != MoogleWarpAction.ResetWorldSpawn || !ovrMoguo || resMoguoWarp != 2)
                    throw new Exception($"World Map Moguo choice 2 mismatch: {actMoguo}/{ovrMoguo}/{resMoguoWarp}");

                string grumpy = "[STRT=0,1]Don’t call me if you don’t need me, kupo![TIME=40][ENDN]";
                string nice = APMoogleWarpManager.TryConsumeWorldMoogleGoodbyePhrase(grumpy);
                if (nice != "[STRT=0,1]Returning to start, kupo![TIME=40][ENDN]")
                    throw new Exception($"Unexpected Moguo goodbye rewrite: {nice}");
                if (APMoogleWarpManager.TryConsumeWorldMoogleGoodbyePhrase(grumpy) != grumpy)
                    throw new Exception("Moguo goodbye rewrite must be strictly one-shot.");

                // Cancel on World Map Moguo (choice 3 -> 2) must NOT trigger goodbye rewrite
                APMoogleWarpManager.TryAugmentChoicePhrase(MoogleWarpMenuKind.WorldMapMoguo, moguo, -1, out _, out _);
                int resMoguoCancel = APMoogleWarpManager.ResolveChoiceSelection(3, out MoogleWarpAction actMoguoC, out bool ovrMoguoC);
                if (actMoguoC != MoogleWarpAction.None || !ovrMoguoC || resMoguoCancel != 2)
                    throw new Exception($"World Map Moguo shifted Cancel mismatch: {actMoguoC}/{ovrMoguoC}/{resMoguoCancel}");
                if (APMoogleWarpManager.TryConsumeWorldMoogleGoodbyePhrase(grumpy) != grumpy)
                    throw new Exception("Cancel on World Map Moguo must not queue goodbye rewrite.");

                // 6. Deferred World Map Moguo spawn reset timing
                APMoogleWarpManager.ScheduleDeferredWorldSpawnReset();
                if (!APMoogleWarpManager.HasPendingWorldSpawnReset)
                    throw new Exception("Deferred World spawn reset should be pending after scheduling.");
                if (APMoogleWarpManager.ShouldExecuteDeferredWorldSpawnReset(3, false))
                    throw new Exception("Deferred World spawn reset must wait while userHasControl=false within timeout.");
                now = now.AddSeconds(0.5);
                if (APMoogleWarpManager.ShouldExecuteDeferredWorldSpawnReset(3, false))
                    throw new Exception("Deferred World spawn reset must still wait at 0.5s while userHasControl=false.");
                if (!APMoogleWarpManager.ShouldExecuteDeferredWorldSpawnReset(3, true) || APMoogleWarpManager.HasPendingWorldSpawnReset)
                    throw new Exception("Deferred World spawn reset must fire once userHasControl=true and clear pending flag.");

                // Timeout fallback (>= 2.5s) and non-World-Map cancellation (mode != 3)
                APMoogleWarpManager.ScheduleDeferredWorldSpawnReset();
                now = now.AddSeconds(2.6);
                if (!APMoogleWarpManager.ShouldExecuteDeferredWorldSpawnReset(3, false) || APMoogleWarpManager.HasPendingWorldSpawnReset)
                    throw new Exception("Deferred World spawn reset must fire on fallback timeout (>= 2.5s).");

                APMoogleWarpManager.ScheduleDeferredWorldSpawnReset();
                if (APMoogleWarpManager.ShouldExecuteDeferredWorldSpawnReset(1, true) || APMoogleWarpManager.HasPendingWorldSpawnReset)
                    throw new Exception("Deferred World spawn reset must cancel cleanly if mode != 3.");

                // 7. Dali Disc 4 Map 450 Grandma/Chest ScenarioCounter workaround (preserves Disc 1)
                if (APEntranceManager.GetDaliFieldSafeScenarioCounter(450, 7200, "Dali", 7200) != 6500)
                    throw new Exception("Dali Disc 4 entering Map 450 must shift SC to 6500 so Grandma sits and ChestA [20] is enabled.");
                if (APEntranceManager.GetDaliFieldSafeScenarioCounter(350, 6500, "Dali", 7200) != 7200
                    || APEntranceManager.GetDaliFieldSafeScenarioCounter(353, 6500, "Dali", 7200) != 7200)
                    throw new Exception("Leaving Map 450 back to Dali village/Mayor's House must restore ActiveEraScenarioCounter 7200.");
                if (APEntranceManager.GetDaliFieldSafeScenarioCounter(450, 2600, "Dali", 2500) != 2600)
                    throw new Exception("Dali Disc 1 entering Map 450 must leave SC untouched.");

                // 8. South Gate Map 801 Gate Pass pickup dialog detection + check dispatch (19801012)
                if (!APMoogleWarpManager.IsSouthGatePassPickupDialog(1, 801, 0, 414)
                    || !APMoogleWarpManager.IsSouthGatePassPickupDialog(1, 801, 0, 415)
                    || !APMoogleWarpManager.IsSouthGatePassPickupDialog(1, 801, 0, 416))
                    throw new Exception("Map 801 TicketA_SpeakBTN (dialogId=0, textId=414..416) must match Gate Pass pickup.");
                if (APMoogleWarpManager.IsSouthGatePassPickupDialog(1, 801, 3, 415)
                    || APMoogleWarpManager.IsSouthGatePassPickupDialog(1, 801, 7, 414)
                    || APMoogleWarpManager.IsSouthGatePassPickupDialog(1, 802, 0, 414)
                    || APMoogleWarpManager.IsSouthGatePassPickupDialog(3, 801, 0, 414))
                    throw new Exception("NPC dialogs on Map 801 (dialogId 3/7), other maps, and World Map must not match Gate Pass pickup.");

                APLocationInterceptor.ResetHistory();
                APDialogHook.Clear();
                int gpRes = APLocationInterceptor.HandleFieldItemIntercept(272, 1, 801);
                if (gpRes != 1 || !APLocationInterceptor.GetCheckedLocations().Contains(19801012L) || !APDialogHook.HasPending)
                    throw new Exception("HandleFieldItemIntercept(272, 1, 801) must check 19801012 and queue APDialogHook.");
                string gpRewritten = APDialogHook.RewriteDialogPhraseIfPending("Received a Gate Pass!");
                if (!gpRewritten.StartsWith("[STRT=0,1]") || gpRewritten == "Received a Gate Pass!")
                    throw new Exception($"Expected scouted replacement for Gate Pass dialog, got '{gpRewritten}'.");
                APDialogHook.Clear();
                APLocationInterceptor.HandleFieldItemIntercept(272, 1, 801);
                if (APDialogHook.HasPending)
                    throw new Exception("Duplicate Map 801 Gate Pass pickup must not queue APDialogHook.");
                APLocationInterceptor.ResetHistory();
                APDialogHook.Clear();
            }
            finally
            {
                APMoogleWarpManager.Clear();
            }
        }

        // Test 70: Native FF9 Era Selection Dialog Phrase, Choice Mapping & Debug Stripping
        [TestCase(11, "[TEST 70] Native FF9 Era Selection Dialog Phrase, Choice Mapping & Debug Stripping")]
        public static void Test70_NativeEraDialogPhraseChoiceAndDebugStripping()
        {
            try
            {
                // 1. BuildNativeEraDialogPhrase format & single-line choices without Map/ScenarioCounter
                var southGateOpts = new[]
                {
                    new TownEraOption("Disc 2: Bohden Gate & Summit Station", "Gate Pass, Shop & Black Waltz 3", 801, 3900),
                    new TownEraOption("Disc 3/4: Bohden Gate (Ladder Chest & Station)", "", 801, 11090)
                };
                string phrase = APEraPromptUI.BuildNativeEraDialogPhrase("South Gate", southGateOpts);
                string expected =
                    "[STRT=0,5][IMME][CENT]South Gate\n[CENT]Choose an era:\n[CHOO][PCHC=3,2]"
                    + "Disc 2: Bohden Gate & Summit Station\n"
                    + "Disc 3/4: Bohden Gate (Ladder Chest & Station)\n"
                    + "Cancel[ENDN]";
                if (phrase != expected)
                    throw new Exception($"Unexpected native era dialog phrase:\nExpected: {expected}\nActual:   {phrase}");
                if (phrase.Contains("Map ") || phrase.Contains("ScenarioCounter") || phrase.Contains("SC="))
                    throw new Exception($"Native era dialog phrase must not contain debug Map/ScenarioCounter text: {phrase}");

                // Null/empty options safety
                if (APEraPromptUI.BuildNativeEraDialogPhrase("South Gate", null) != null
                    || APEraPromptUI.BuildNativeEraDialogPhrase("South Gate", new TownEraOption[0]) != null)
                    throw new Exception("BuildNativeEraDialogPhrase must return null for null/empty options.");

                // 2. ResolveEraChoiceIndex mapping (valid options vs Cancel vs out-of-range)
                if (!APEraPromptUI.ResolveEraChoiceIndex(0, southGateOpts, out TownEraOption picked0)
                    || picked0.ScenarioCounter != 3900
                    || !APEraPromptUI.ResolveEraChoiceIndex(1, southGateOpts, out TownEraOption picked1)
                    || picked1.ScenarioCounter != 11090)
                {
                    throw new Exception("ResolveEraChoiceIndex failed to resolve valid era indices.");
                }
                if (APEraPromptUI.ResolveEraChoiceIndex(2, southGateOpts, out _)
                    || APEraPromptUI.ResolveEraChoiceIndex(-1, southGateOpts, out _)
                    || APEraPromptUI.ResolveEraChoiceIndex(0, null, out _))
                {
                    throw new Exception("ResolveEraChoiceIndex must return false for Cancel, negative, or null options.");
                }

                // 3. APDialogHook must never clobber a [CHOO] or {Choice} dialog when a pickup message is pending
                APDialogHook.Clear();
                APDialogHook.SetPendingItemDialog("Found: Hi-Potion!");
                if (APDialogHook.RewriteDialogPhraseIfPending(phrase) != phrase)
                    throw new Exception("APDialogHook must leave [CHOO] dialog phrases untouched.");
                string braceChoice = "[STRT=0,3]Test\n{Choice}{PreChoose 2,1}Yes\nNo{End}";
                if (APDialogHook.RewriteDialogPhraseIfPending(braceChoice) != braceChoice)
                    throw new Exception("APDialogHook must leave {Choice} dialog phrases untouched.");
                if (!APDialogHook.HasPending)
                    throw new Exception("Pending pickup message must remain queued after skipping a choice dialog.");
                APDialogHook.Clear();

                // 4. All multi-era town options must be free of debug Map / ScenarioCounter / SC= text
                APEntranceManager.Reset();
                for (int i = 0; i < 4; i++) APEntranceManager.UnlockItem("Progressive Alexandria Pass");
                for (int i = 0; i < 3; i++) APEntranceManager.UnlockItem("Progressive Lindblum Pass");
                for (int i = 0; i < 2; i++) APEntranceManager.UnlockItem("Progressive Dali Pass");
                for (int i = 0; i < 2; i++) APEntranceManager.UnlockItem("Progressive Treno Crest");
                for (int i = 0; i < 2; i++) APEntranceManager.UnlockItem("Progressive Black Mage Pass");
                APEntranceManager.UnlockItem("Madain Sari Pass");
                APEntranceManager.UnlockItem("Protection Bell");
                APEntranceManager.UnlockItem("Ipsen Mirror");
                APEntranceManager.UnlockItem("Iifa Tree Spores");

                foreach (int mapId in new[] { 2450, 550, 359, 900, 1450, 1600, 750, 2501, 1650 })
                {
                    if (!APEntranceManager.TryGetMultiEraTownConfig(mapId, out string townName, out TownEraOption[] opts, out _)
                        || opts == null || opts.Length == 0)
                    {
                        throw new Exception($"Expected multi-era options for map {mapId}.");
                    }

                    foreach (TownEraOption opt in opts)
                    {
                        string combined = (opt.Label ?? "") + " | " + (opt.Subtitle ?? "");
                        if (combined.Contains("Map ") || combined.Contains("Maps ")
                            || combined.Contains("ScenarioCounter") || combined.Contains("SC="))
                        {
                            throw new Exception($"Era option for {townName} still contains debug text: '{combined}'");
                        }
                    }
                }

                // Also verify CloseNativeEraDialog and IsEraPromptOpen = false are safe offline
                APEntranceManager.IsEraPromptOpen = false;
                APEraPromptUI.CloseNativeEraDialog();
            }
            finally
            {
                APDialogHook.Clear();
                APEntranceManager.Reset();
            }
        }

        // Test 73: BUG-058 disabled randomization toggles pass through to vanilla & BUG-059 Map 757 Protection Bell
        [TestCase(12, "[TEST 73] BUG-058 disabled category vanilla passthrough & BUG-059 Map 757 Protection Bell")]
        public static void Test73_DisabledCategoryPassthroughAndProtectionBell757()
        {
            var empty = new HashSet<long>();
            try
            {
                APLocationInterceptor.ResetHistory();
                APDialogHook.Clear();

                // BUG-059: Map 757 Zidane [PC0] Protection Bell (271) -> 19757000 (important_key_items)
                if (!APLocationMapper.TryGetLocationIdForPickup(757, 0, 271, empty, out long bellId)
                    || bellId != APLocationMapper.BaseLocationId + 757000)
                {
                    throw new Exception($"Expected Map 757 Protection Bell (271) -> {APLocationMapper.BaseLocationId + 757000}, got {bellId}.");
                }
                if (APLocationMapper.GetLocationItemType(bellId) != "important_key_items")
                    throw new Exception($"Expected Map 757 Protection Bell itemType == 'important_key_items', got '{APLocationMapper.GetLocationItemType(bellId)}'.");

                // BUG-058: Disable cards, gil_rewards, and hidden_chests via slot_data while keeping chests/items enabled (important_key_items always enabled)
                APLocationInterceptor.SyncFromSlotData(new Dictionary<string, object>
                {
                    { "randomize_important_key_items", 0 },
                    { "randomize_items", 1 },
                    { "randomize_chests", 1 },
                    { "randomize_hidden_chests", 0 },
                    { "randomize_card_pickups", 0 },
                    { "randomize_gil_rewards", 0 },
                });

                if (APLocationInterceptor.RandomizeCardsEnabled
                    || APLocationInterceptor.RandomizeGilRewardsEnabled
                    || APLocationInterceptor.RandomizeHiddenChestsEnabled
                    || !APLocationInterceptor.RandomizeChestsEnabled
                    || !APLocationInterceptor.IsItemTypeEnabled("important_key_items"))
                {
                    throw new Exception("SyncFromSlotData did not apply randomize_* category toggles accurately.");
                }

                // Disabled card check (Map 115 Ironite Card = 520) must pass through without recording check
                APLocationInterceptor.HandleFieldItemIntercept(520, 1, 115);
                if (APLocationInterceptor.IsLocationChecked(19115016L))
                    throw new Exception("Disabled 'cards' check (19115016) must not be recorded when randomize_cards=0.");

                // Disabled hidden chest (Map 51 Potion = 236) must pass through without recording check
                APLocationInterceptor.HandleFieldItemIntercept(236, 1, 51);
                if (APLocationInterceptor.IsLocationChecked(19051008L))
                    throw new Exception("Disabled 'hidden_chests' check (19051008) must not be recorded when randomize_hidden_chests=0.");

                // Disabled gil reward (Map 101 33 Gil = 1033) must return original 33u without recording check
                uint gilAfterDisabled = APLocationInterceptor.HandleFieldGilIntercept(33u, 101);
                if (gilAfterDisabled != 33u || APLocationInterceptor.IsLocationChecked(19101013L))
                    throw new Exception($"Disabled 'gil_rewards' check must return 33u vanilla Gil without checking 19101013 (got {gilAfterDisabled}).");

                // Enabled chest check (Map 757 Ether = 238 -> 19757004) still intercepts cleanly
                APLocationInterceptor.HandleFieldItemIntercept(238, 1, 757);
                if (!APLocationInterceptor.IsLocationChecked(19757004L))
                    throw new Exception("Enabled 'chests' check (19757004) must still intercept when other categories are disabled.");

                // Re-enabling gil_rewards restores interception
                APLocationInterceptor.SyncFromSlotData(new Dictionary<string, object> { { "randomize_gil_rewards", 1 } });
                uint gilAfterEnabled = APLocationInterceptor.HandleFieldGilIntercept(33u, 101);
                if (gilAfterEnabled != 0u || !APLocationInterceptor.IsLocationChecked(19101013L))
                    throw new Exception($"Enabled 'gil_rewards' check must intercept to 0u and check 19101013 (got {gilAfterEnabled}).");

                // Unmapped reserved AP key item IDs (e.g., 271 on Map 100) still suppress safely
                int res271 = APLocationInterceptor.HandleFieldItemIntercept(271, 1, 100);
                if (res271 != 1)
                    throw new Exception($"Expected suppressed unmapped reserved AP key item 271 to return 1, got {res271}.");
            }
            finally
            {
                APDialogHook.Clear();
                APLocationInterceptor.ResetHistory();
                APLocationInterceptor.ResetRandomizationOptions();
            }
        }

        // Test 77: New Game preserves slot_data randomization category toggles
        [TestCase(12, "[TEST 77] New Game preserves slot_data randomization category toggles")]
        public static void Test77_NewGamePreservesSlotDataRandomizationToggles()
        {
            try
            {
                APLocationInterceptor.ResetHistory();
                APLocationInterceptor.ResetRandomizationOptions();
                APDialogHook.Clear();

                APLocationInterceptor.SyncFromSlotData(new Dictionary<string, object>
                {
                    { "randomize_items", 1 },
                    { "randomize_chests", 1 },
                    { "randomize_hidden_chests", 0 },
                    { "randomize_card_pickups", 0 },
                    { "randomize_gil_rewards", 0 },
                });

                APLocationInterceptor.HandleFieldItemIntercept(238, 1, 757);
                if (!APLocationInterceptor.IsLocationChecked(19757004L))
                    throw new Exception("Expected Map 757 chest (19757004) to be checked prior to New Game.");

                APSaveManager.OnNewGame();
                APDialogHook.Clear();

                if (APLocationInterceptor.IsLocationChecked(19757004L))
                    throw new Exception("Expected APSaveManager.OnNewGame() to clear checked location history.");

                if (!APLocationInterceptor.IsItemTypeEnabled("important_key_items")
                    || !APLocationInterceptor.RandomizeItemsEnabled
                    || !APLocationInterceptor.RandomizeChestsEnabled
                    || APLocationInterceptor.RandomizeHiddenChestsEnabled
                    || APLocationInterceptor.RandomizeCardsEnabled
                    || APLocationInterceptor.RandomizeGilRewardsEnabled)
                {
                    throw new Exception("Expected APSaveManager.OnNewGame() to preserve slot_data randomization category toggles.");
                }

                // Live-log repro: Map 455 135 Gil (19455004) must pass through to vanilla when randomize_gil_rewards=0
                uint gilAfterNewGame = APLocationInterceptor.HandleFieldGilIntercept(135u, 455);
                if (gilAfterNewGame != 135u
                    || APLocationInterceptor.IsLocationChecked(19455004L)
                    || APDialogHook.HasPending)
                {
                    throw new Exception($"Expected Map 455 135 Gil to pass through after New Game without checking 19455004 or queueing dialog (got {gilAfterNewGame}).");
                }

                // Disabled card and hidden chest categories must also still pass through after New Game
                APLocationInterceptor.HandleFieldItemIntercept(520, 1, 115);
                if (APLocationInterceptor.IsLocationChecked(19115016L) || APDialogHook.HasPending)
                    throw new Exception("Expected disabled 'cards' check (19115016) to pass through after New Game.");

                APLocationInterceptor.HandleFieldItemIntercept(236, 1, 51);
                if (APLocationInterceptor.IsLocationChecked(19051008L) || APDialogHook.HasPending)
                    throw new Exception("Expected disabled 'hidden_chests' check (19051008) to pass through after New Game.");

                // Legacy 'randomize_cards' key fallback + card_sanity forcing randomize_card_pickups off
                APLocationInterceptor.SyncFromSlotData(new Dictionary<string, object>
                {
                    { "randomize_cards", 1 },
                    { "card_sanity", 0 },
                });
                if (!APLocationInterceptor.RandomizeCardsEnabled)
                    throw new Exception("Legacy 'randomize_cards=1' slot_data fallback must enable RandomizeCardsEnabled.");

                APLocationInterceptor.SyncFromSlotData(new Dictionary<string, object>
                {
                    { "randomize_card_pickups", 1 },
                    { "card_sanity", 1 },
                });
                if (APLocationInterceptor.RandomizeCardsEnabled)
                    throw new Exception("When card_sanity=1, RandomizeCardsEnabled must be forced false so field cards pass through.");
            }
            finally
            {
                APDialogHook.Clear();
                APLocationInterceptor.ResetHistory();
                APLocationInterceptor.ResetRandomizationOptions();
            }
        }

        // Test 78: Card Sanity tracking, boosted drops, Phantom deck patch & Disc 4 Treno gating
        [TestCase(13, "[TEST 78] APCardManager tracking, drop boost, Phantom deck patch & Disc 4 Treno")]
        public static void Test78_CardSanityManagerAndRules()
        {
            string prevCustomSaveDir = APSaveManager.CustomSaveDirectory;
            string tempSaveDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ff9_ap_cardsanity_" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(tempSaveDir);

            try
            {
                APCardManager.Reset();
                APEntranceManager.Reset();
                APLocationInterceptor.ResetHistory();
                APDialogHook.Clear();
                APSaveManager.CustomSaveDirectory = tempSaveDir;

                // 1. Disabled by default
                if (APCardManager.RecordCardObtained(0) || APCardManager.CollectedCardCount != 0)
                    throw new Exception("RecordCardObtained must be a no-op when CardSanityEnabled=false.");

                // 2. SyncFromSlotData & location name resolution
                APCardManager.SyncFromSlotData(new Dictionary<string, object>
                {
                    { "card_sanity", 1 },
                    { "boosted_card_drops", 1 },
                });
                if (!APCardManager.CardSanityEnabled || !APCardManager.BoostedCardDropsEnabled)
                    throw new Exception("APCardManager.SyncFromSlotData failed to enable CardSanity / BoostedCardDrops.");

                if (APLocationMapper.GetLocationName(APCardManager.GetCardLocationId(0)) != "Card Collected: Goblin"
                    || APLocationMapper.GetLocationName(APCardManager.GetCardLocationId(97)) != "Card Collected: Namingway"
                    || APLocationMapper.GetLocationName(APCardManager.GetCardLocationId(99)) != "Card Collected: Airship")
                {
                    throw new Exception("APLocationMapper.GetLocationName mismatch for Card Sanity IDs.");
                }

                // 3. Unique card tracking + deduplication + invalid ID guard
                if (APCardManager.RecordCardObtained(-1) || APCardManager.RecordCardObtained(100))
                    throw new Exception("RecordCardObtained must reject out-of-range card IDs.");

                if (!APCardManager.RecordCardObtained(0) || APCardManager.CollectedCardCount != 1)
                    throw new Exception("First Goblin card obtainment should record 1/100.");
                if (APCardManager.RecordCardObtained(0) || APCardManager.CollectedCardCount != 1)
                    throw new Exception("Duplicate Goblin card must not increment CollectedCardCount.");
                if (!APLocationInterceptor.IsLocationChecked(89000000L))
                    throw new Exception("Expected Goblin check 89000000 to be marked checked.");

                // 4. Boosted card drop & uncollected-card priority logic
                if (!APCardManager.ShouldBoostBattleCardDrop(true, true, 1)
                    || APCardManager.ShouldBoostBattleCardDrop(true, false, 1)
                    || APCardManager.ShouldBoostBattleCardDrop(false, true, 1)
                    || APCardManager.ShouldBoostBattleCardDrop(true, true, 255))
                {
                    throw new Exception("ShouldBoostBattleCardDrop returned unexpected result.");
                }
                if (!APCardManager.ShouldReplaceBattleBonusCard(true, true, 0, 1, APCardManager.HasCollectedCard)
                    || APCardManager.ShouldReplaceBattleBonusCard(true, true, 1, 0, APCardManager.HasCollectedCard))
                {
                    throw new Exception("ShouldReplaceBattleBonusCard should prefer uncollected card 1 over collected card 0.");
                }

                // 5. Memoria Rare/Dark Phantom deck table injection for Namingway (97)
                byte[] mockEnemyData = new byte[64 * 16];
                for (int i = 0; i < 16; i++)
                {
                    mockEnemyData[58 * 16 + i] = 55; // Hades
                    mockEnemyData[59 * 16 + i] = 74; // Dark Matter
                }
                if (!APCardManager.PatchEnemyDeckTableForCardSanity(mockEnemyData)
                    || mockEnemyData[58 * 16 + 13] != 97
                    || mockEnemyData[59 * 16 + 10] != 97
                    || mockEnemyData[59 * 16 + 11] != 97
                    || mockEnemyData[59 * 16 + 12] != 74)
                {
                    throw new Exception("PatchEnemyDeckTableForCardSanity failed to inject Namingway (97) into Rare/Dark Phantom slots.");
                }

                // 6. Disc 4 Treno option visibility gated by CardSanityEnabled
                APEntranceManager.UnlockItem("Progressive Treno Crest");
                APEntranceManager.UnlockItem("Progressive Treno Crest");
                APCardManager.CardSanityEnabled = false;
                if (!APEntranceManager.TryGetMultiEraTownConfig(1900, out _, out var trenoOptsOff, out _) || trenoOptsOff.Length != 2)
                    throw new Exception($"With CardSanityEnabled=false, Treno should show only 2 options (Disc 2 & Disc 3), got {trenoOptsOff?.Length ?? -1}.");
                APCardManager.CardSanityEnabled = true;
                if (!APEntranceManager.TryGetMultiEraTownConfig(1900, out _, out var trenoOptsOn, out _)
                    || trenoOptsOn.Length != 3
                    || trenoOptsOn[2].ScenarioCounter < 11100)
                {
                    throw new Exception("With CardSanityEnabled=true, Treno must expose Disc 4 Card Masters option (SC >= 11100) alongside Disc 2 & Disc 3.");
                }

                // 7. Crystal World gate requires only the 4 Elemental Mirrors even when CardSanityEnabled=true
                APEntranceManager.UnlockItem("Earth Mirror");
                APEntranceManager.UnlockItem("Fire Mirror");
                APEntranceManager.UnlockItem("Water Mirror");
                APEntranceManager.UnlockItem("Wind Mirror");
                for (int cid = 1; cid < 99; cid++)
                    APCardManager.RecordCardObtained(cid);

                string missing99 = null;
                if (APCardManager.CollectedCardCount != 99 || !APEntranceManager.HasCrystalWorldAccess(out missing99) || missing99 != null)
                    throw new Exception($"Crystal World must unlock with all 4 Mirrors even at 99/100 cards when CardSanityEnabled=true (missing='{missing99}').");

                APCardManager.RecordCardObtained(99);
                if (!APCardManager.HasAllUniqueCards() || !APEntranceManager.HasCrystalWorldAccess(out string missing100) || missing100 != null)
                    throw new Exception("HasAllUniqueCards and Crystal World access should both be true at 100/100 cards.");

                // 8. Save/load persistence of CollectedCardIds
                APSaveManager.OnSave(0, 1, false);
                APCardManager.ResetCollectedCards();
                APLocationInterceptor.ResetHistory();
                if (APCardManager.CollectedCardCount != 0)
                    throw new Exception("ResetCollectedCards should clear count to 0.");

                APSaveManager.OnLoad(0, 1, false);
                if (APCardManager.CollectedCardCount != 100 || !APCardManager.HasCollectedCard(97))
                    throw new Exception($"APSaveManager.OnLoad failed to restore 100 CollectedCardIds (got {APCardManager.CollectedCardCount}).");
            }
            finally
            {
                APCardManager.Reset();
                APEntranceManager.Reset();
                APDialogHook.Clear();
                APLocationInterceptor.ResetHistory();
                APLocationInterceptor.ResetRandomizationOptions();
                APSaveManager.OnNewGame();
                APSaveManager.CustomSaveDirectory = prevCustomSaveDir;
                try { System.IO.Directory.Delete(tempSaveDir, true); } catch { }
            }
        }

        // Test 82: Queen Stella unified Map 1911 rewards (including Hammer itemId=0) & omitted Main [0] loan-backs
        [TestCase(14, "[TEST 82] Queen Stella Map 1911 rewards & Hammer itemId=0 mapping")]
        public static void Test82_QueenStellaMap1911AndHammerMapping()
        {
            var emptyChecked = new HashSet<long>();
            var expectedRewards = new (int ItemId, long ExpectedId)[]
            {
                (249, APLocationMapper.BaseLocationId + 911003L),
                (19,  APLocationMapper.BaseLocationId + 100911003L),
                (239, APLocationMapper.BaseLocationId + 200911003L),
                (201, APLocationMapper.BaseLocationId + 300911003L),
                (204, APLocationMapper.BaseLocationId + 400911003L),
                (175, APLocationMapper.BaseLocationId + 500911003L),
                (0,   APLocationMapper.BaseLocationId + 600911003L), // Hammer
            };

            foreach (var entry in expectedRewards)
            {
                if (!APLocationMapper.TryGetLocationIdForPickup(1911, 3, entry.ItemId, emptyChecked, out long resolved)
                    || resolved != entry.ExpectedId)
                {
                    throw new Exception($"Map 1911 Queen Stella item {entry.ItemId} expected {entry.ExpectedId}, got {resolved}.");
                }
            }

            if (!APLocationMapper.TryGetLocationId(1911, 0, out long hammerByMap)
                || hammerByMap != APLocationMapper.BaseLocationId + 600911003L)
            {
                throw new Exception($"TryGetLocationId(1911, 0) for Hammer failed (got {hammerByMap}).");
            }

            // Duplicate Map 911 registrations and all 12 Main [0] coin loan-backs must be absent so Main_15 passes to vanilla
            for (int coinId = 304; coinId <= 315; coinId++)
            {
                if (APLocationMapper.TryGetLocationIdForPickup(1911, 0, coinId, emptyChecked, out long unexpected1911)
                    || APLocationMapper.TryGetLocationIdForPickup(911, 0, coinId, emptyChecked, out long unexpected911))
                {
                    throw new Exception($"Main [0] loan-back coin {coinId} must NOT be mapped as an AP check.");
                }
            }

            if (APLocationMapper.TryGetLocationIdForPickup(911, 3, 249, emptyChecked, out _))
                throw new Exception("Map 911 duplicate Queen Stella reward must not be registered.");
        }

        // Test 89: World Map mode=3 map ID resolution & Chocobo sanctuary exact SID matching
        [TestCase(15, "[TEST 89] World Map mode=3 map ID resolution & Chocobo sanctuary exact SID matching")]
        public static void Test89_WorldMapModeAndChocoboSanctuaryExactSid()
        {
            if (APLocationInterceptor.ResolveMapIdForMode(3, 2950) != 0)
                throw new Exception("World Map mode=3 with stale fldMapNo=2950 must normalize to map 0.");
            if (APLocationInterceptor.ResolveMapIdForMode(3, 100) != 0)
                throw new Exception("World Map mode=3 with stale fldMapNo=100 must normalize to map 0.");
            if (APLocationInterceptor.ResolveMapIdForMode(1, 2950) != 2950)
                throw new Exception("Field mode=1 must preserve fldMapNo=2950.");
            if (APLocationInterceptor.ResolveMapIdForMode(0, 2950) != 2950)
                throw new Exception("Non-world mode=0 must preserve fldMapNo=2950.");

            if (!APLocationMapper.RequiresExactEntitySidForPickup(2950)
                || !APLocationMapper.RequiresExactEntitySidForPickup(2951)
                || !APLocationMapper.RequiresExactEntitySidForPickup(2952))
            {
                throw new Exception("Chocobo sanctuary maps 2950, 2951, 2952 must require exact entity SID matching.");
            }
            if (APLocationMapper.RequiresExactEntitySidForPickup(100)
                || APLocationMapper.RequiresExactEntitySidForPickup(0)
                || APLocationMapper.RequiresExactEntitySidForPickup(2953))
            {
                throw new Exception("Non-sanctuary maps must not require exact entity SID matching.");
            }

            var checkedSet = new HashSet<long>();

            // Hot & Cold ground digs (entitySid == 0) must stay vanilla and never claim Mene's Prize Shop
            var groundDigs = new (int MapId, int Sid, int ItemId)[]
            {
                (2950, 0, 254), // Ore
                (2950, 0, 238), // Ether
                (2950, 0, 251), // Gysahl Greens
                (2951, 0, 254), // Lagoon Ore
                (2952, 0, 175), // Air Garden Robe of Lords
                (2952, 0, 325), // Air Garden Strategy Guide
                (2950, 8, 254), // Wrong non-zero SID on Forest (Chocograph pieces entity)
                (2951, 9, 254), // Wrong non-zero SID on Lagoon (Mene is SID 13 on Lagoon)
            };
            foreach (var dig in groundDigs)
            {
                if (APLocationMapper.TryGetLocationIdForPickup(dig.MapId, dig.Sid, dig.ItemId, checkedSet, out long unexpected))
                    throw new Exception($"Chocobo sanctuary pickup ({dig.MapId}, SID {dig.Sid}, item {dig.ItemId}) must NOT match AP location {unexpected}.");
            }

            // Mene's Prize Shop & Air Garden Moogle exact SID pickups must resolve cleanly
            var exactShopPickups = new (int MapId, int Sid, int ItemId, long ExpectedId)[]
            {
                (2950, 9,  251, APLocationMapper.BaseLocationId + 2950009L),
                (2950, 9,  238, APLocationMapper.BaseLocationId + 502950009L),
                (2950, 9,  254, APLocationMapper.BaseLocationId + 602950009L),
                (2951, 13, 254, APLocationMapper.BaseLocationId + 602950009L),
                (2952, 9,  175, APLocationMapper.BaseLocationId + 102950009L),
                (2952, 9,  566, APLocationMapper.BaseLocationId + 802952009L),
                (2952, 9,  325, APLocationMapper.BaseLocationId + 902952009L),
            };
            foreach (var entry in exactShopPickups)
            {
                if (!APLocationMapper.TryGetLocationIdForPickup(entry.MapId, entry.Sid, entry.ItemId, checkedSet, out long resolved)
                    || resolved != entry.ExpectedId)
                {
                    throw new Exception($"Sanctuary ({entry.MapId}, SID {entry.Sid}, item {entry.ItemId}) expected {entry.ExpectedId}, got {resolved}.");
                }
            }

            // Already-checked Mene Prize Shop buy must still resolve true to suppress duplicate purchase
            long gysahlId = APLocationMapper.BaseLocationId + 2950009L;
            checkedSet.Add(gysahlId);
            if (!APLocationMapper.TryGetLocationIdForPickup(2950, 9, 251, checkedSet, out long duplicateResolved)
                || duplicateResolved != gysahlId)
            {
                throw new Exception($"Repeat Mene buy (2950, SID 9, item 251) expected {gysahlId} for duplicate suppression, got {duplicateResolved}.");
            }
        }

        // Test 90: Native World Map prompt state machine & APDialogHook suppression
        [TestCase(16, "[TEST 90] Native World Map prompt & APDialogHook suppression")]
        public static void Test90_NativeWorldMapPromptAndDialogHookSuppression()
        {
            try
            {
                // 1. Location-name box phrase formatting
                if (APEraPromptUI.BuildNativeWorldPromptPhrase("Earth Shrine") != "[STRT=0,1][IMME][CENT]Earth Shrine[ENDN]"
                    || APEraPromptUI.BuildNativeWorldPromptPhrase("  Evil Forest  ") != "[STRT=0,1][IMME][CENT]Evil Forest[ENDN]"
                    || APEraPromptUI.BuildNativeWorldPromptPhrase(null) != null
                    || APEraPromptUI.BuildNativeWorldPromptPhrase("") != null
                    || APEraPromptUI.BuildNativeWorldPromptPhrase("   ") != null)
                {
                    throw new Exception("BuildNativeWorldPromptPhrase formatting check failed.");
                }

                // 2. Display eligibility predicate
                if (!APEraPromptUI.ShouldShowNativeWorldPrompt(3, false, false, true, true, "Earth Shrine"))
                    throw new Exception("ShouldShowNativeWorldPrompt should return true in valid World Map state.");
                if (APEraPromptUI.ShouldShowNativeWorldPrompt(1, false, false, true, true, "Earth Shrine")
                    || APEraPromptUI.ShouldShowNativeWorldPrompt(3, true, false, true, true, "Earth Shrine")
                    || APEraPromptUI.ShouldShowNativeWorldPrompt(3, false, true, true, true, "Earth Shrine")
                    || APEraPromptUI.ShouldShowNativeWorldPrompt(3, false, false, false, true, "Earth Shrine")
                    || APEraPromptUI.ShouldShowNativeWorldPrompt(3, false, false, true, false, "Earth Shrine")
                    || APEraPromptUI.ShouldShowNativeWorldPrompt(3, false, false, true, true, null)
                    || APEraPromptUI.ShouldShowNativeWorldPrompt(3, false, false, true, true, ""))
                {
                    throw new Exception("ShouldShowNativeWorldPrompt must return false when any guard fails.");
                }

                // 3. State transitions (never close unowned vanilla bubbles; reopen if closed/changed)
                if (APEraPromptUI.ResolveWorldPromptTransition(null, false, false, false, "Earth Shrine") != WorldPromptAction.OpenOrRefresh)
                    throw new Exception("Entering zone should request OpenOrRefresh.");
                if (APEraPromptUI.ResolveWorldPromptTransition("Earth Shrine", true, true, true, "Earth Shrine") != WorldPromptAction.None)
                    throw new Exception("Steady state inside zone should return None.");
                if (APEraPromptUI.ResolveWorldPromptTransition("Earth Shrine", true, true, true, "Cleyra") != WorldPromptAction.OpenOrRefresh)
                    throw new Exception("Switching zones should request OpenOrRefresh.");
                if (APEraPromptUI.ResolveWorldPromptTransition("Earth Shrine", false, true, true, "Earth Shrine") != WorldPromptAction.OpenOrRefresh)
                    throw new Exception("Externally closed dialog while in zone should request OpenOrRefresh.");
                if (APEraPromptUI.ResolveWorldPromptTransition("Earth Shrine", true, false, true, "Earth Shrine") != WorldPromptAction.OpenOrRefresh)
                    throw new Exception("Externally closed bubble while in zone should request OpenOrRefresh.");
                if (APEraPromptUI.ResolveWorldPromptTransition("Earth Shrine", true, true, true, null) != WorldPromptAction.Close)
                    throw new Exception("Leaving zone while prompt is owned should request Close.");
                if (APEraPromptUI.ResolveWorldPromptTransition(null, false, false, false, null) != WorldPromptAction.None)
                    throw new Exception("Leaving zone with no owned prompt state must return None (must not disturb vanilla bubbles).");

                // 4. APDialogHook.SuppressRewrite keeps pending pickup message intact for next real pickup
                APDialogHook.Clear();
                APDialogHook.SetPendingItemDialog("Found: Phoenix Down!");
                APDialogHook.SuppressRewrite = true;
                string suppressed = APDialogHook.RewriteDialogPhraseIfPending("[STRT=0,1]Earth Shrine[ENDN]");
                if (suppressed != "[STRT=0,1]Earth Shrine[ENDN]" || !APDialogHook.HasPending)
                    throw new Exception("SuppressRewrite=true must not overwrite phrase or consume pending pickup message.");

                APDialogHook.SuppressRewrite = false;
                string rewritten = APDialogHook.RewriteDialogPhraseIfPending("[STRT=0,1]Potion[ENDN]");
                if (rewritten != "[STRT=0,1]Found: Phoenix Down!" || APDialogHook.HasPending)
                    throw new Exception($"Expected pending pickup message to apply after SuppressRewrite=false, got '{rewritten}'.");

                // 5. Offline close safety
                APEraPromptUI.CloseNativeWorldPrompt();

                // 6. APNotificationOverlay native phrase builder, color mapping & offline Update safety
                if (APNotificationOverlay.SanitizeNotificationText("  Received [Excalibur]\nfrom P2!  ") != "Received (Excalibur) from P2!"
                    || APNotificationOverlay.SanitizeNotificationText(null) != string.Empty)
                {
                    throw new Exception("SanitizeNotificationText failed.");
                }

                if (APNotificationOverlay.MapColorToFF9Hex(UnityEngine.Color.white) != "C8C8C8"
                    || APNotificationOverlay.MapColorToFF9Hex(UnityEngine.Color.green) != "68D878"
                    || APNotificationOverlay.MapColorToFF9Hex(UnityEngine.Color.cyan) != "68C0D8"
                    || APNotificationOverlay.MapColorToFF9Hex(UnityEngine.Color.yellow) != "C8B040"
                    || APNotificationOverlay.MapColorToFF9Hex(new UnityEngine.Color(1f, 0.4f, 0.4f)) != "E06868")
                {
                    throw new Exception("MapColorToFF9Hex returned unexpected hex color.");
                }

                string singleToast = APNotificationOverlay.BuildNativeNotificationPhrase(
                    new[] { "Received Potion from Player2!" },
                    new[] { UnityEngine.Color.green });
                if (singleToast != "[STRT=0,1][IMME][CENT][68D878]Received Potion from Player2![C8C8C8][ENDN]")
                    throw new Exception($"Unexpected single native toast phrase: {singleToast}");

                string cappedToast = APNotificationOverlay.BuildNativeNotificationPhrase(
                    new[] { "Line 1", "Line 2", "Line 3", "Line 4", "Line 5", "Line 6" },
                    new[]
                    {
                        UnityEngine.Color.white,
                        UnityEngine.Color.green,
                        UnityEngine.Color.cyan,
                        UnityEngine.Color.yellow,
                        UnityEngine.Color.green,
                        UnityEngine.Color.cyan,
                    });
                if (cappedToast == null
                    || !cappedToast.StartsWith("[STRT=0,5][IMME]", StringComparison.Ordinal)
                    || cappedToast.Contains("Line 1")
                    || !cappedToast.Contains("Line 2")
                    || !cappedToast.Contains("Line 6"))
                {
                    throw new Exception($"Expected capped 5-line toast keeping newest 5 lines, got: {cappedToast}");
                }

                if (APNotificationOverlay.BuildNativeNotificationPhrase(new string[0], new UnityEngine.Color[0]) != null)
                    throw new Exception("Empty notification list must return null phrase.");

                // 7. Styled item notification tier colors (matching Item Shop & pickup dialog)
                if (APNotificationOverlay.GetItemClassificationHex(1) != "C8B040"
                    || APNotificationOverlay.GetItemClassificationHex(3) != "C8B040"
                    || APNotificationOverlay.GetItemClassificationHex(2) != "68C0D8"
                    || APNotificationOverlay.GetItemClassificationHex(4) != "E06868"
                    || APNotificationOverlay.GetItemClassificationHex(0) != "C8C8C8")
                {
                    throw new Exception("GetItemClassificationHex returned unexpected dialog hex.");
                }

                string progLine = APNotificationOverlay.FormatStyledItemNotificationLine("Received ", "Water Mirror", " from Alice!", 1);
                if (progLine != "[CENT][C8C8C8]Received [C8B040]Water Mirror[C8C8C8] from Alice!")
                    throw new Exception($"Unexpected progression notification line: {progLine}");

                string usefulLine = APNotificationOverlay.FormatStyledItemNotificationLine("Received ", "Elixir", " from Bob!", 2);
                if (usefulLine != "[CENT][C8C8C8]Received [68C0D8]Elixir[C8C8C8] from Bob!")
                    throw new Exception($"Unexpected useful notification line: {usefulLine}");

                string fillerLine = APNotificationOverlay.FormatStyledItemNotificationLine("Received ", "Potion", " from Carol!", 0);
                if (fillerLine != "[CENT][C8C8C8]Received Potion from Carol!")
                    throw new Exception($"Unexpected filler notification line: {fillerLine}");

                string trapLine = APNotificationOverlay.FormatStyledItemNotificationLine("Received ", "[Excalibur]", " from Trap!", 4);
                if (trapLine != "[CENT][C8C8C8]Received [E06868](Excalibur)[C8C8C8] from Trap!")
                    throw new Exception($"Unexpected sanitized trap notification line: {trapLine}");

                string styledCapped = APNotificationOverlay.BuildNativeNotificationPhraseFromLines(
                    new[] { progLine, usefulLine, fillerLine, trapLine, "[CENT][C8C8C8]Line 5", "[CENT][C8C8C8]Line 6" });
                if (styledCapped == null
                    || !styledCapped.StartsWith("[STRT=0,5][IMME]", StringComparison.Ordinal)
                    || styledCapped.Contains("Water Mirror")
                    || !styledCapped.Contains("[68C0D8]Elixir[C8C8C8]")
                    || !styledCapped.Contains("Line 6"))
                {
                    throw new Exception($"Unexpected BuildNativeNotificationPhraseFromLines result: {styledCapped}");
                }

                var overlay = new APNotificationOverlay();
                overlay.AddNotification("Received Excalibur from Zidane!", UnityEngine.Color.green);
                overlay.AddStyledNotification("Received Water Mirror from Alice!", progLine, APNotificationOverlay.GetItemClassificationColor(1));
                overlay.Update();
            }
            finally
            {
                APDialogHook.Clear();
                APEraPromptUI.CloseNativeWorldPrompt();
            }
        }

        [TestCase(17, "[TEST 92] Era prompt notification suppression & clear-fade control lock")]
        public static void Test92_EraPromptNotificationSuppressionAndClearFadeGuard()
        {
            if (!APNotificationOverlay.ShouldUseNativeNotificationDialog(
                hasUIAndDialogManager: true,
                isBlockedUIState: false,
                isEraPromptOpen: false,
                isNativeEraDialogActive: false))
            {
                throw new Exception("ShouldUseNativeNotificationDialog must return true in playable HUD with no era prompt.");
            }

            if (APNotificationOverlay.ShouldUseNativeNotificationDialog(true, false, true, false)
                || APNotificationOverlay.ShouldUseNativeNotificationDialog(true, false, false, true)
                || APNotificationOverlay.ShouldUseNativeNotificationDialog(false, false, false, false)
                || APNotificationOverlay.ShouldUseNativeNotificationDialog(true, true, false, false))
            {
                throw new Exception("ShouldUseNativeNotificationDialog must suppress native notification dialogs during era prompt or blocked UI states.");
            }

            if (!APEntranceManager.ShouldRestoreControlsDuringClearFade(isEraPromptOpen: false, isNativeEraDialogActive: false))
                throw new Exception("ShouldRestoreControlsDuringClearFade must return true when no era prompt is active.");

            if (APEntranceManager.ShouldRestoreControlsDuringClearFade(true, false)
                || APEntranceManager.ShouldRestoreControlsDuringClearFade(false, true)
                || APEntranceManager.ShouldRestoreControlsDuringClearFade(true, true))
            {
                throw new Exception("ShouldRestoreControlsDuringClearFade must return false while era prompt or native era dialog is active.");
            }

            var overlay = new APNotificationOverlay();
            overlay.AddNotification("Received Excalibur!", UnityEngine.Color.green);
            overlay.DismissNativeDialogImmediately();
            APReceiver.Instance.DismissNativeNotificationImmediately();
        }

        [TestCase(18, "[TEST 93] Disabled side-quest vanilla passthrough & reserved key suppression")]
        public static void Test93_SideQuestVanillaPassthroughAndReservedKeySuppression()
        {
            try
            {
                APDialogHook.Clear();
                APLocationInterceptor.ResetHistory();
                APLocationInterceptor.ResetRandomizationOptions();

                APLocationInterceptor.SyncFromSlotData(new Dictionary<string, object>
                {
                    { "randomize_items", 1 },
                    { "randomize_chests", 1 },
                    { "randomize_hidden_chests", 1 },
                    { "randomize_card_pickups", 1 },
                    { "randomize_gil_rewards", 1 },
                    { "chocobo_side_quest", 0 },
                    { "stellazzio_side_quest", 0 },
                    { "coffee_side_quest", 0 },
                    { "mognet_side_quest", 0 },
                    { "jump_rope_side_quest", 0 },
                    { "hippaul_racing_side_quest", 0 },
                    { "frog_catching_side_quest", 0 },
                    { "stiltzkin_side_quest", 0 },
                    { "excalibur_side_quest", 0 },
                    { "rank_s_side_quest", 0 },
                    { "excalibur_ii_side_quest", 0 },
                    { "card_tournament_side_quest", 0 },
                    { "superboss_checks", 0 },
                });

                if (APLocationInterceptor.IsLocationEnabled(20903000L) // Card Tournament Rebirth Ring
                    || APLocationInterceptor.IsLocationEnabled(21803023L) // Daguerreo Excalibur
                    || APLocationInterceptor.IsLocationEnabled(21919003L) // Excalibur II
                    || APLocationInterceptor.IsLocationEnabled(19457004L) // Morrid Mini-Prima Vista
                    || APLocationInterceptor.IsLocationEnabled(19910000L)) // Treno Griffin card drop
                {
                    throw new Exception("Disabled side-quest and Treno beast drop locations must report IsLocationEnabled == false.");
                }

                // Normal non-reserved reward passes through to vanilla (not recorded as checked, no pending dialog)
                APLocationInterceptor.HandleFieldItemIntercept(208, 1, 1903); // Rebirth Ring
                if (APLocationInterceptor.IsLocationChecked(20903000L) || APDialogHook.HasPending)
                    throw new Exception("Disabled card_tournament_side_quest check (20903000) must pass through as vanilla.");

                APLocationInterceptor.HandleFieldItemIntercept(30, 1, 2919); // Excalibur II
                if (APLocationInterceptor.IsLocationChecked(21919003L) || APDialogHook.HasPending)
                    throw new Exception("Disabled excalibur_ii_side_quest check (21919003) must pass through as vanilla.");

                APLocationInterceptor.HandleFieldGilIntercept(15000u, 1910); // Treno beast 15000 Gil
                if (APLocationInterceptor.IsLocationChecked(20910000L) || APDialogHook.HasPending)
                    throw new Exception("Disabled superboss_checks Treno beast Gil check (20910000) must pass through as vanilla.");

                // Colliding reserved key-item IDs (270 Holy Bell, 282 King of Jump Rope, 283 Athlete Queen) must NOT be checked AND must return 1 (suppressed)
                if (APLocationInterceptor.HandleFieldItemIntercept(270, 1, 706) != 1 || APLocationInterceptor.IsLocationChecked(19706008L))
                    throw new Exception("Reserved key item 270 (Holy Bell) must stay suppressed when mognet_side_quest=0.");
                if (APLocationInterceptor.HandleFieldItemIntercept(282, 1, 103) != 1 || APLocationInterceptor.IsLocationChecked(519103008L))
                    throw new Exception("Reserved key item 282 (King of Jump Rope) must stay suppressed when jump_rope_side_quest=0.");
                if (APLocationInterceptor.HandleFieldItemIntercept(283, 1, 1850) != 1 || APLocationInterceptor.IsLocationChecked(720850007L))
                    throw new Exception("Reserved key item 283 (Athlete Queen) must stay suppressed when hippaul_racing_side_quest=0.");

                // Resetting restores full interception
                APLocationInterceptor.ResetRandomizationOptions();
                if (!APLocationInterceptor.IsLocationEnabled(20903000L) || !APLocationInterceptor.IsLocationEnabled(19910000L))
                    throw new Exception("ResetRandomizationOptions must re-enable side-quest and superboss checks.");
            }
            finally
            {
                APDialogHook.Clear();
                APLocationInterceptor.ResetHistory();
                APLocationInterceptor.ResetRandomizationOptions();
            }
        }

    }
}
