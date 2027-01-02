# Changelog

## 2.1.1 (2027-01-01)
- **Dynamic `TitleUI` New Game Hook Resolution**:
  - Updated `PatchTitleUINewGame` in `client/Patching/APCecilPatcher.SaveTitleAndSystem.cs` to resolve the New Game callback dynamically via `ldftn` in `TitleUI.OnNewGameButtonClick()` (with `<OnNewGameButtonClick>b__` prefix and substring fallbacks) instead of hardcoding `<OnNewGameButtonClick>b__134_0`, fixing New Game spawning on older and future Memoria builds (e.g., `2026-09-14`).
- **Missing-Hook Verification, Warnings & Safety Guard**:
  - Added `TryGetMissingPatchSymbols`, `VerifyPatchedAssembly`, `MissingRequiredPatchSymbols`, `HasMissingRequiredPatches`, and `IsPatchSymbolMissing` in `client/Patching/APAutoPatcher.cs`.
  - Logged missing required hooks in `APBootstrap.Initialize()` (`client/Core/APBootstrap.cs`) after `ResetSessionLog()` so warnings persist in `Archipelago.log` and `Memoria.log`.
  - Blocked New Game in `APSaveManager.CheckTitleNewGameAllowed` (`client/Gameplay/APSaveManager.cs`) if `OnNewGameClicked` failed to patch.
- **Removed Unity Doorstop (`x64/version.dll`)**:
  - Removed `x64/version.dll` and `x64/doorstop_config.ini` from `scripts/build_mod_package.py` / `scripts/verify_package.py` and removed `Doorstop.Entrypoint` from `client/Core/APBootstrap.cs`, relying cleanly on `Install_Mod.bat` + `Patcher.exe` (which patches `Memoria.Prime.dll` and `Assembly-CSharp.dll`).
  - Updated `scripts/Install_Mod.bat` to clean up legacy `x64/version.dll` and `x64/doorstop_config.ini` on upgrade and fail loudly if `Patcher.exe` is missing or exits non-zero; kept legacy cleanup in `scripts/Uninstall.bat`.
- **Memoria Canary Compatibility & Walkable Airship Spawn Fix**:
  - Updated `APSpawnManager.SafeResetInventoryInternal` (`client/Gameplay/APSpawnManager.cs`) to invoke `ff9play.FF9Play_Update` via reflection supporting both 1-arg `(PLAYER)` and Canary `2026-12-12+` 2-arg `(PLAYER, bool isPreview = false)` signatures, and isolated the Moonstone unequip block so starting 50 Gysahl Greens & 50 Dead Peppers are always stocked.
  - Exposed `APEntranceManager.TryFindWalkableAirshipSpawnPosOnWorldMap` (`client/Entrances/APEntranceManager.Vehicles.cs`) and wired it into `APSpawnManager.ResetWorldSpawnAndVehiclePositionsInternal` and `UpdateInternal` so Moguo "Return to Start" resets and starting-zone airship spawns park on flat reachable ground instead of canyon cliffs (e.g., Forgotten Continent / Oeilvert).
- **Metadata & Version Synchronization**:
  - Added `<MinimumMemoriaVersion>2026-11-09</MinimumMemoriaVersion>` to `Archipelago/ModDescription.xml`.
  - Updated `VERSION`, `world/archipelago.json`, and `Archipelago/ModDescription.xml` to `2.1.1`.

## 2.1.0 (2026-12-27)
- **Boss & Enemy Ability Scaling — Phase 2 (`Memoria.Archipelago.dll`-only, Mod-Friendly)**:
  - Added `client/Scaling/APEnemyScalingManager.SpellTiers.cs` with bidirectional spell tier promotion/demotion across all scaled enemies (`Lv 1–19` Tier 1, `Lv 20–30` Tier 2, `Lv 31+` Tier 3) for `Fire`, `Ice`, `Thunder`, `Cure`, `Water`, and `Wind`.
  - Swaps `SFX` tokens in-memory inside `UnifiedBattleSequencer.BattleAction.threadList` (and updates fallback `VfxIndex`), preserving `[STRT=W,1]...[ENDN]` banner tags, single/multi targeting (including `Thundera__Single` `5` vs `Thundara__Multi` `73`), bespoke 3D monster bone animations, and vanilla `aa.MP` costs.
  - Added `ScaleSpellTiersEnabled` (default `true`), switched `avgOrigLevel` rounding to `MidpointRounding.AwayFromZero`, added `[TEST 94]` in `tests/Suites/ScalingAndShopTests.cs`, and checked off Phase 2 in `docs/TODO.md`.
- **Starting Gate Keys (`starting_gate_keys`)**:
  - Added `StartingGateKeys` (`0–21`, default `3`) in `world/options.py`, `templates/FF9_Player.yaml`, and `world/__init__.py` to precollect distinct zone-appropriate town/dungeon gate keys (excluding `Shimmering Pearl`, ignored when `all_passes` is enabled) so early openings feel smoother without disabling dungeon/shop scaling.
  - Removed precollected copies cleanly from the itempool and exported `starting_gate_keys` in `slot_data` (regions unlocked by starting keys automatically drop to Sphere 0 in `world/scaling.py`).
- **Battle Gil Multiplier (`gil_multiplier`)**:
  - Added `GilMultiplier` (`1–20`, default `3`) in `world/options.py`, `templates/FF9_Player.yaml`, and `world/__init__.py`, synced via `slot_data` in `APEnemyScalingManager.cs` to scale `battle.btl_bonus.gil` on victory/enemy-flee alongside EXP and AP (capped at `9,999,999`), with Python and C# unit tests (`[TEST 68]`, `test_exp_and_ap_multiplier_options`, `test_starting_gate_keys_option`).
- **Scale Enemies Choice Option (`scale_enemies`)**:
  - Converted `ScaleEnemies` in `world/options.py` and `templates/FF9_Player.yaml` from a toggle to a `Choice` (`vanilla` / `scaled`, default `scaled`, with `false`/`true` aliases for backwards compatibility), synced into `APEnemyScalingManager.EnemyScalingMode`.
  - Choosing `vanilla` keeps all enemies at their original vanilla stats, abilities, and rewards; `scaled` (default) enables stat/HP/reward scaling alongside Phase 1 dynamic `Ref.Power`/`MaxMP` scaling and Phase 2 bidirectional spell tiers & VFX.
- **Version Synchronization**:
  - Updated `VERSION`, `world/archipelago.json`, and `Archipelago/ModDescription.xml` to `2.1.0`.

## 2.0.0 (2026-12-22)
- **Boss & Enemy Ability Scaling — Phase 1 (`Memoria.Archipelago.dll`-only, Mod-Friendly)**:
  - Added `client/Scaling/APEnemyScalingManager.Abilities.cs` with `AbilityPowerScalingKind`, `ClassifyAbilityPowerScript`, `ComputeExpectedDefense`, `ComputeScaledMaxMp`, `ComputeScaledAbilityPower`, and `ScaleBattleAbilitiesInternal` to dynamically scale `btlsys.enemy_attack[i].Ref.Power` once per battle scene using bidirectional expected-defense baseline shifting for `ScriptId` `8, 9, 16, 21, 23, 85, 98, 100, 102, 107`, gentle scaling for `MagicRecovery` (`10`) and `Meteorite`/`Twister` (`18`), and explicit exclusions for percentage/fixed/level-based/weapon-multiplier/status-only scripts.
  - Extended `EnemyStatSnapshot` and `APEnemyScalingManager.cs` with `MaxMp` scaling (`ComputeScaledMaxMp`) and `ScaleAbilityPowerEnabled` (default `true`), preserving vanilla `aa.MP` costs so hardcoded `.eb` AI MP checks never stall.
  - Added `Test89_EnemyAbilityPowerAndMaxMpScaling` in `tests/Suites/ScalingAndShopTests.cs` and tracked Phases 1–3 in `docs/TODO.md`.
- **Version Synchronization**:
  - Updated `VERSION`, `world/archipelago.json`, and `Archipelago/ModDescription.xml` to `2.0.0`.

## 1.9.8 (2026-12-19)
- **Standardized Disabled Side Quests & Treno Beast Drops (Omit & Vanilla Passthrough)**:
  - Omitted all 91 disabled side-quest and Treno Weapon Shop Beast drop locations from the multiworld pool (`world/__init__.py`, `world/options.py`; Standard default seed drops from `896` to `823` active locations).
  - Updated `client/Locations/APLocationInterceptor.cs`, `client/Gameplay/APBossManager.cs`, and `client/Gameplay/APCoffeeManager.cs` so disabled side-quest and Treno beast drop checks pass through as vanilla in-game while keeping colliding reserved AP key-item IDs (`270`, `282`, `283`) suppressed, with parity and passthrough tests (`test_side_quest_option_map_csharp_parity`, `[TEST 93]`).
- **Removed Redundant `disabled_areas` Option**:
  - Removed `DisabledAreas` / `disabled_areas` from `world/options.py`, `world/__init__.py`, `world/rules.py`, and `templates/FF9_Player.yaml` in favor of Archipelago's built-in `exclude_locations` backed by `FFIXWorld.location_name_groups` expansion (including multi-era towns), wired into `generate_early()` and `create_items()`.
- **Default Starting `Mythril Dagger` (`start_inventory`)**:
  - Added `FFIXStartInventory` (`default = {"Mythril Dagger": 1}`) on `FFIXOptions` (`world/options.py`) and mirrored it in `templates/FF9_Player.yaml` to help Zidane's early game while keeping his equipped `Dagger` (`Flee`) intact.
- **Sky Chocobo Gate Cleanup & Documentation Updates**:
  - Unified `HasMemoriaAccess()` and `HasTerraAccess()` onto `HasSkyChocobo()` (`APChocoboManager.ChocoboTier >= 5`) in `client/Entrances/APEntranceManager.Gates.cs` (fixing a missing `ChocoboTier >= 5` check in `HasMemoriaAccess()` and removing dead `"Sky Chocobo"` / `"Golden Chocobo"` strings), updated player/developer guides, and added splitting Mountain Path into its own region under Medium Priority in `docs/TODO.md`.
- **Version Synchronization**:
  - Updated `VERSION`, `world/archipelago.json`, and `Archipelago/ModDescription.xml` to `1.9.8`.

## 1.9.7 (2026-12-15)
- **Walkmesh-Validated Chocobo Overlap Relocation**:
  - Generalized the World Map walkmesh ring search into `TryFindWalkableRingPosition` and added `TryResolveChocoboOverlapParkAbsPos` / `TryRelocateOverlappingChocoboOnWorldMap` (`client/Entrances/APEntranceManager.Vehicles.cs`), sharing the line-of-walk terrain validation used for airship spawns.
  - Replaced the blind pre-wrap `targetPos.z - 20f` Chocobo push-aside in `APEntranceManager.ApplySavedWorldReturnPosition` (`client/Entrances/APEntranceManager.WorldReturn.cs`) with post-wrap absolute-coordinate relocation using a tighter `5.0f` trigger radius, leaving Choco in place if no clear walkable ring spot exists so Choco no longer teleports onto unreachable mountains or cliffs behind towns such as Treno, with unit tests (`[TEST 91]`) in `tests/Suites/EntranceAndWorldMapTests.cs`.
- **Era Selection & AP Notification Dialog Isolation**:
  - Added synchronous animation-free dismissal (`DismissNativeDialogImmediately` / `CloseDialogImmediately`), Era-prompt native dialog suppression (`ShouldUseNativeNotificationDialog`), and `FlagResetChoice = false` across `client/UI/APNotificationOverlay.cs`, `client/Network/APReceiver.cs`, and `client/UI/APEraPromptUI.cs` so closing or updating notification toasts cannot fire a delayed `DialogManager.DeactivateDialogScene()` or reset choice state while the Era Selection menu (`Id = 9`) is active.
  - Added `APEntranceManager.ShouldRestoreControlsDuringClearFade` (`client/Entrances/APEntranceManager.Routing.cs`) to prevent `ProcessClearFadeFrame()` from re-enabling player/menu controls while the Era Selection menu holds input lock, with unit tests (`[TEST 92]`) in `tests/Suites/LocationAndDialogTests.cs`.
- **Version Synchronization**:
  - Updated `VERSION`, `world/archipelago.json`, and `Archipelago/ModDescription.xml` to `1.9.7`.

## 1.9.6 (2026-12-13)
- **One-Way Dungeon Tunnels, Open Mountain Path Entrances & Native Far-Side Exits**:
  - Updated `world/regions.py` and `world/rules.py` so Gizamaluke's Grotto, Fossil Roo, and Ice Cavern behave as one-way tunnels (removing reverse Fossil Roo/`Enter Gizamaluke North` logic edges and wiring Ice Cavern from `Gunitas Basin` to `Nolrich Heights` via `Exit Ice Cavern North`), while Mountain Path stays freely enterable from both World Map sides (`1555`/`1557`) with `Conde Petie Pass` gating the Conde Petie / Mountain Path boundary (`1550 -> 1504`), with updated tests in `tests/world/test_rules.py`.
  - Expanded `APEntranceManager.ShouldUseNativeWorldExitPosition` (`client/Entrances/APEntranceManager.MapRules.cs`) to include Ice Cavern North (`311`, `312`), Conde Petie (`1500`), and Mountain Path (`1555`, `1557`) alongside Gizamaluke North (`707`) and Fossil Roo (`1425`) so players emerge outside the World Map exit they walked through.
  - Added `IsSilentlyDisabledWorldMapEntrance` (`311, 312, 707, 1425, 2212`) and `DisableWorldMapEntranceTagsInEbData` (`0x8895`, `0x8C71`, `0x9979`, `0x997D`, `0x9A91`) across `APEntranceManager.Vehicles.cs`, `APEntranceManager.Routing.cs`, and `APEntranceManager.StoryWorkarounds.cs` so disabled one-way/side entrances on `9003`/`9007`/`9008` are silently non-interactive while keeping Mountain Path `1555`/`1557` (`0x8869`/`0x876D`) active and gating Conde Petie's back door (`1550 -> 1504`) via `ResolveCondePetieBackDoorGateRedirect`.
- **Preserve Memoria ScenarioCounter**:
  - Added `HighestWorldScenarioCounter`, `ObserveWorldScenarioCounter`, and `ResolvePreservedWorldScenarioCounter` across `APEntranceManager.cs`, `APEntranceManager.WorldReturn.cs`, `APEntranceManager.WorldExit.cs`, `APEntranceManager.WorldDungeons.cs`, `APEntranceManager.Routing.cs`, and `APEntranceManager.Vehicles.cs`, and persisted `HighestWorldScenarioCounter` in `APSaveManager` (`client/Gameplay/APSaveManager.cs`) so Memoria's story counter (`11100..11770+`) is never rewound when exiting Memoria, visiting earlier-disc towns, or saving/reloading.
- **Disable Desert Palace Side Entrance**:
  - Silently disabled Desert Palace side entrance (`Map 2212` / `0x8895`) in favor of the main sandpit entrance (`Map 2203`), and added a backlog item in `docs/TODO.md` to re-enable `Map 2212` later for direct access to Kuja's Throne Room (`Map 2209`).
- **World Map Airship Spawn Separation**:
  - Updated `APSpawnManager.GetStartingZoneVehicleWorldAbsPos(..., isAirship: true)` (`client/Gameplay/APSpawnManager.cs`) to use dedicated flat-land coordinates `17–20` units away from Zidane.
  - Added `TryFindWalkableAirshipSpawnPosOnWorldMap` (`client/Entrances/APEntranceManager.Vehicles.cs`), scanning a ring around Zidane using `ff9.w_cellHit` in 2-unit line-of-walk steps on first-time airship unlocks while leaving already-parked airships untouched, with unit tests in `tests/Suites/EntranceAndWorldMapTests.cs` and `tests/Suites/LocationAndDialogTests.cs`.
- **Version Synchronization**:
  - Updated `VERSION`, `world/archipelago.json`, and `Archipelago/ModDescription.xml` to `1.9.6`.

## 1.9.5 (2026-12-13)
- **Shop Help Full Item Name**:
  - Updated `APShopScalingManager.FormatShopSlotHelpText` (`client/Scaling/APShopScalingManager.ShopSanityUI.cs`) to display the full scouted item name (and recipient for multiworld slots) instead of generic `"Archipelago {Tier} Item"` labels, with unit tests in `tests/Suites/ScalingAndShopTests.cs`.
- **Safe AP Item Delivery Guard**:
  - Tightened `APReceiver.IsSceneAndUIStateSafeForDelivery` to a strict `FieldHUD` (`FieldMap`) / `WorldHUD` (`WorldMap`) allowlist and added `APReceiver.IsGameplayInteractionSafeForDelivery` (`client/Network/APReceiver.cs`) so queued items remain buffered while menus, shops, Era Selection (`IsEraPromptOpen` / `IsNativeEraDialogActive`), pause, or locked user control (`!ee.GetUserControl()`) are active, with unit tests in `tests/Suites/SaveAndTitleTests.cs`.
- **Styled AP Item Notifications & Sender Attribution**:
  - Updated `world/client.py` and `client/Network/APBridgeClient.cs` to forward sender `player_name` and item `flags` over the Launcher Bridge.
  - Added item-tier notification styling (`[C8B040]` Progression, `[68C0D8]` Useful, `[E06868]` Trap, `[383838]` Filler matching pickup dialogs and Item Shops) in `client/UI/APNotificationOverlay.cs`, and updated all `APReceiver` item/character/sidequest delivery notifications (`client/Network/APReceiver.cs`) to tint the item name by tier and display the sender, with unit tests in `tests/Suites/LocationAndDialogTests.cs`, `tests/Suites/ReceiverAndRecruitmentTests.cs`, and `tests/world/test_client.py`.
- **Version Synchronization**:
  - Updated `VERSION`, `world/archipelago.json`, and `Archipelago/ModDescription.xml` to `1.9.5`.

## 1.9.4 (2026-12-13)
- **Story-Script Equipment Reset Suppression (`SetCharacterData` / `ff9play.FF9Play_Change`)**:
  - Added `APPartyManager.FilterFF9PlayChangeEquipSet` (`client/Gameplay/APPartyManager.cs`), injected as a Mono.Cecil prefix on `ff9play.FF9Play_Change` in `client/Patching/APCecilPatcher.BattleAndParty.cs`, and registered in `APAutoPatcher.RequiredPatchSymbols` (`client/Patching/APAutoPatcher.cs`).
  - Suppresses all 33 vanilla story-recruitment `SetCharacterData(..., equipSetId != NONE)` resets (including Alexandria Disc 1 `Map 151/153` Steiner, `Map 100` Vivi, `Map 1914` Zidane, `Map 1807` Garnet, Freya, Quina, Eiko, Amarant, Beatrix, and guests) so field scripts never overwrite equipped gear back to starter sets or trigger `FF9Item_Add` unequip side effects, with unit tests (`[TEST 84]`) in `tests/Suites/PartyTests.cs`.
- **Version Synchronization**:
  - Updated `VERSION`, `world/archipelago.json`, and `Archipelago/ModDescription.xml` to `1.9.4`.

## 1.9.3 (2026-12-12)
- **World Map Exit & Sealed Dungeon Scenario Fix**:
  - Cleared pending `_returningToWorldMap` settle state on field entry (`FilterFrameJumpResult`, `ExecutePendingEraTransition`, `OpenOrRouteTownEra`, `EnterWorldDungeonFromMap`, and `OnLoadedIntoFieldMap`) and cleared stale `ActiveEraTownName` / `ActiveEraScenarioCounter` in `OnWorldMapInitialize()` and `ResolveWorldMapExit()`'s early return branch so rapid dungeon re-entries no longer cause Chocobo's Forest to exit to Gizamaluke or Gizamaluke's Grotto to load at Disc 4 `ScenarioCounter=11090`.
  - Restored active sealed story-dungeon metadata on field save load in `OnLoadedIntoFieldMap(fldMapNo)` and added regression test `[TEST 83]` in `tests/Suites/EntranceAndWorldMapTests.cs`.
- **Default Starting Level Bumped to `15`**:
  - Updated `StartingLevel.default`, `world/scaling.py` fallback, `templates/FF9_Player.yaml`, `APSpawnManager._startingLevel`, player guide (`docs/player_guide/README.md`), and C#/Python unit tests from `5` to `15`.
- **Outer Continent & Northern Mist Logic Fixes**:
  - Restricted `Donna Plains <-> Lucid Plains` / `Pualei Plains` land crossings to `Conde Petie Pass`, left `Pualei Plains <-> Lucid Plains` mutually walkable on foot, and removed the erroneous `Lucid Plains <-> Kiera Desert` Mountain Chocobo shortcut (`world/regions.py`, `world/rules.py`) so Red (Mountain) Chocobo cannot reach Madain Sari or Iifa Tree without `Conde Petie Pass`, `Blue Narciss` / Dark Blue (Sea) Chocobo, or flight.
  - Connected `Gizamaluke Grotto <-> Daines-Horse Basin` (`Exit Gizamaluke North` / `Enter Gizamaluke North` gated by `Gizamaluke Bell`) and made `Daines-Horse Basin <-> Vube Desert` walkable on foot so Gizamaluke's Grotto, Burmecia, and Cleyra are mutually connected in logic.
- **Version Synchronization**:
  - Updated `VERSION`, `world/archipelago.json`, and `Archipelago/ModDescription.xml` to `1.9.3`.

## 1.9.2 (2026-12-11)
- **Native World Map Overhead `!` Bubbles, Location-Name Box & AP Notification Toasts**:
  - Replaced the legacy IMGUI World Map proximity banner in `client/UI/APEraPromptUI.cs` with FF9's native overhead `!` bubble (`EIcon.ShowDialogBubble` / `HideDialogBubble` via cached reflection) paired with a non-blocking native `DialogManager` location-name window (`Id = 8`, `WindowStyleNoTail`, `TailPosition.UpperCenter`, `FlagButtonInh = true`).
  - Upgraded `APNotificationOverlay` (`client/UI/APNotificationOverlay.cs`) to render AP item and status toasts using FF9's native `DialogManager` window (`Id = -10`, up to 5 stacked `[RRGGBB]`-colored lines, smooth `ChangePhraseSoft` updates, automatic `LowerCenter` shift when the World Map location-name box is shown, and IMGUI fallback on Title).
  - Added `APDialogHook.SuppressRewrite` (`client/Locations/APDialogHook.cs`) so internal AP UI dialogs (location-name box, notification box, and native Era Selector) never consume or get overwritten by a pending item pickup message.
  - Wired `APEraPromptUI.UpdateNativeWorldPrompt()` into `client/Core/APBootstrap.cs`, cleanup into `client/Entrances/APEntranceManager.cs`, and `CloseVanillaWorldBlockDialogs()` into `client/Entrances/APEntranceManager.WorldDungeons.cs`, plus added `[TEST 90]` in `tests/Suites/LocationAndDialogTests.cs`.
- **Fossil Roo Exit Reverse-Entry Removed**:
  - Removed `("Donna Plains", "Fossil Roo", "Enter Fossil Roo from Outer")` from `world/regions.py` and its rule from `world/rules.py` while keeping one-way Mist -> Fossil Roo -> Outer Continent traversal intact.
  - Removed `CheckFossilRooExitReverseEntrance()`, `TriggerEnterFossilRooFromExit()`, and `IsInFossilRooExitTunnelZone()` from `client/Entrances/APEntranceManager.QuMarshAndFossilRoo.cs`, `APEntranceManager.cs`, and `APBootstrap.cs`, and updated player/developer documentation and Python/C# tests.
- **Version Synchronization**:
  - Updated `VERSION`, `world/archipelago.json`, and `Archipelago/ModDescription.xml` to `1.9.2`.

## 1.9.1 (2026-12-10)
- **Nero Brothers Protect Ring Quest & Disc 4 Lindblum Era Removed**:
  - Permanently omitted `Lindblum/Hideout (Map 2112) - ChestA [10] (Protect Ring)` in `world/__init__.py` (`_is_permanently_omitted_location()`), and removed the `protect_ring_side_quest` option from `world/options.py`, `fill_slot_data()`, `templates/FF9_Player.yaml`, and `world/docs/en_Final Fantasy IX.md`.
  - Removed the redundant `"Disc 4: Rebuilt Lindblum"` era-selector entry from `client/Entrances/APEntranceManager.MultiEra.cs` (`TryGetMultiEraTownConfig`) so `3× Progressive Lindblum Pass` opens `"Disc 3: Cid's Potion Quest"` (`Map 2100`, `SC = 9320`, which retains all 14 remaining field checks, Armory Shop 13, Synthesist, and Castle rooms), and updated `APEntranceManager.Gates.cs` tooltip, player/dev docs, and C#/Python tests.
- **Version Synchronization**:
  - Updated `VERSION`, `world/archipelago.json`, and `Archipelago/ModDescription.xml` to `1.9.1`.

## 1.9.0 (2026-12-09)
- **Crystal World Card Gate Removed**:
  - Removed the 100-unique-cards requirement from `Gate to Crystal World` (`client/Entrances/APEntranceManager.Gates.cs`, `world/rules.py`, `world/options.py`, `templates/FF9_Player.yaml`, `world/docs/en_Final Fantasy IX.md`, player guide docs, and tests) while keeping all 100 `card_sanity` checks in the item/location pool. Crystal World now requires the 4 Elemental Mirrors (plus defeating Ozma when `goal=defeat_ozma_and_necron`).
- **Boss Retry After Wipe / Save Reload Fix (`BUG-072`)**:
  - Updated `APBossManager.OnBattleEndInternal()` (`client/Gameplay/APBossManager.cs`) to deduplicate via `TryClaimBattleEnd(battleNo, battleId, btlResult)` so retrying a boss with the same `party.battle_no` after a wipe is never suppressed by the earlier Game Over/Defeat, and added `ClearLastHandledBattle()` called on `APSaveManager.OnLoad()` and `OnNewGame()` (`client/Gameplay/APSaveManager.cs`) so reloading a save/autosave always resets battle-end deduplication for boss checks, goal checks, and EXP/AP reward multipliers.
- **Chocobo Hot & Cold Upgrade Softlock Fix (`BUG-068`)**:
  - Added `APReceiver.IsFieldContextSafeForDelivery()` (`client/Network/APReceiver.cs`) to pause inbound item delivery during active Hot & Cold rounds (`General_FieldEntrance == 2` on Maps `2950..2952`), deferred `gEventGlobal[191]` writes on color-sensitive Chocobo field maps (`2950..2953`), fixed `APChocoboManager.CheckIsOnWorldMapInternal()` (`client/Gameplay/APChocoboManager.cs`) to require `mode == 3`, and flushed deferred Chocobo color upgrades on map transitions via `SyncChocoboColorBeforeMapLoad()`.
- **Hippaul Racing Athlete Queen Fix (`BUG-069`)**:
  - Added `APReceiver.SyncAthleteQueenInventoryForMap()` (`client/Network/APReceiver.cs`) to mask Key Item `283` (`Progressive Treno Crest` collision) on `Map 1850` until `Athlete Queen` (`701850007`) is checked, while restoring ownership on all other maps and the World Map.
- **Enemy Scaling Fixes (`BUG-070`, `BUG-071`)**:
  - Remapped Gargan Roo `Map 954` to `"Treno (Disc 2)"` and `Maps 955..957` to `"Alexandria (Disc 2)"` in `FF9RegionMap.ResolveRegionForFieldMap()` (`client/Core/FF9RegionMap.cs`).
  - Added `APEnemyScalingManager.TryGetSuperbossScalingFloor()` (`client/Scaling/APEnemyScalingManager.cs`) enforcing minimum level floors and party offsets for `Tantarian (930)`, `Behemoth (339)`, `Quale (330)`, `Hades (191)`, and `Ozma (211/57)` when dungeon scaling is enabled.
- **In-Field HUD Cleanup**:
  - Removed the legacy top-right `"<city name> | Exit to World"` overlay and Fossil Roo entrance confirmation prompt from `client/UI/APEraPromptUI.cs` (World Map and dungeon Moogle warp menus remain active).
- **Version Synchronization**:
  - Updated `VERSION`, `world/archipelago.json`, and `Archipelago/ModDescription.xml` to `1.9.0`.

## 1.8.1 (2026-12-07)
- **Fat Chocobo Card Rewards & Chocobo's Paradise Bonus Unlock**:
  - Removed Fat Chocobo's 14 vanilla lost-and-found card recovery entries (`Item_595`, `598`, `564`, `584`, `581`, `593`, `586`, `578`, `596`, `575`, `611`, `594`, `592`, `597`; offsets `2955009`–`1302955009`) from `world/locations.py` and `client/Locations/APLocationMapper.Data.cs`, keeping only Fat Chocobo's genuine completion reward `Item_601` (`1402955009`, `sid = 0` & `9`) and tightening its rule in `world/rules.py` to require `5x Progressive Chocobo` + `24x Progressive Chocograph` when `chocobo_side_quest=1`.
  - Added Fat Chocobo's 14-card bonus vault unlock on Chocobo's Paradise completion (`VAR_GenUInt8_132 == 40`) in `client/Gameplay/APChocoboManager.cs` (`ApplyFatChocoboBonusCards()`, `EnsureFatChocoboBonusCardsUnlocked()`) with save-sidecar persistence (`APSaveState.FatChocoboBonusCardsGranted` in `client/Gameplay/APSaveManager.cs`) so players receive all 14 rare Tetra Master cards from Fat Chocobo's `"Choose a card."` menus (which pass through to `QuadMistDatabase.MiniGame_SetCard` and also credit `card_sanity`).
  - Updated player guide docs (`docs/player_guide/02-world-regions-and-locations.md`, `docs/player_guide/03-side-quests-guide.md`) and unit tests (`tests/world/test_locations_and_parity.py`, `tests/world/test_rules.py`, `tests/world/test_bosses.py`, `tests/world/test_scaling_and_shops.py`, and `[TEST 86]` in `tests/Suites/ChocoboAndSpawnTests.cs`).
- **Version Synchronization**:
  - Updated `VERSION`, `world/archipelago.json`, and `Archipelago/ModDescription.xml` to `1.8.1`.

## 1.8.0 (2026-12-06)
- **Developer Technical Documentation (`docs/DEVELOPER_GUIDE.md` & `docs/dev/`)**:
  - Added [`docs/DEVELOPER_GUIDE.md`](docs/DEVELOPER_GUIDE.md) and the modular 6-chapter maintainer handbook under [`docs/dev/`](docs/dev/README.md):
    - `01-architecture-and-ids.md`: Unity Doorstop 4.6.0 bootstrapper, `Mono.Cecil` IL patching (`APAutoPatcher` / `APCecilPatcher`), outbound/inbound TCP Bridge & WebSocket data-flow diagram, `.apworld` lifecycle, and complete Location (`1,259`) & Item (`299`) ID allocation map.
    - `02-file-inventory.md`: Complete file-by-file inventory across `client/`, `world/`, `tests/`, `tools/`, `scripts/`, `Archipelago/`, `templates/`, and `docs/`.
    - `03-api-and-hooks-reference.md`: Full 25-patch `Mono.Cecil` hook registry, C# & Python API reference with guardrails, and verbatim code examples.
    - `04-ff9-engine-gotchas.md`: Engine quirks reference (`NoInlining` test isolation, Disc 4 open-world hybrid state, multi-era warps, key-item slot collisions, party hijacking & Pandemonium fixes, save sidecars, scaling traps, native dialogs, and World Map vehicle locks).
    - `05-maintenance-playbooks.md`: Step-by-step maintainer playbooks for adding locations, items/gates, Cecil hooks, Hades Workshop scrapes, Memoria updates, and release packaging.
    - `06-debugging-and-auditors.md`: Active hotkeys (`F5`, `F11`), Moogle warp menus, programmatic auditor entry points, and PowerShell log triage commands.
- **Version Synchronization**:
  - Updated `VERSION`, `world/archipelago.json`, and `Archipelago/ModDescription.xml` to `1.8.0`.

## 1.7.6 (2026-12-06)
- **Morrid's Rare Coffee Side Quest (`coffee_side_quest`) & 3x Progressive Rare Coffee**:
  - Added `coffee_side_quest` toggle (default OFF) to `world/options.py` (`"Side Quests"` group & `"Completionist"` preset), `world/__init__.py` (`fill_slot_data()`), `templates/FF9_Player.yaml`, and `world/docs/en_Final Fantasy IX.md`.
  - Added `"Progressive Rare Coffee"` (`ITEM_BASE_ID + 1023`, 3 copies when enabled, omitted/downgraded to filler when disabled, `"Rare Coffees"` item group) in `world/items.py` and `"Mountain/Shack (Map 457) - Morrid [4] (Mini-Prima Vista)"` (`LOCATION_BASE_ID + 457004`, `"Nolrich Heights"`, gated on `3x Progressive Rare Coffee` in `world/rules.py`) in `world/locations.py` and `APLocationMapper.Data.cs`.
  - Added `APCoffeeManager.cs` with `slot_data` sync, Observatory Mountain (`Maps 455..457`) slot `285`/`286`/`287` inventory management (preserving `"Evil Forest Pass"` on slot `285` outside and after Morrid's turn-in), turn-in detection polling, and `ProgressiveRareCoffeeCount` save/load/replay persistence across `APClientManager.cs`, `APReceiver.cs`, `APSaveManager.cs`, `APSpawnManager.cs`, and `APEntranceManager` (also extending `GetFieldRegionBucket()` to cover Maps `455..457`).
  - Added unit tests in `tests/world/test_sidequests.py` (`test_coffee_side_quest_option`), `tests/world/test_generation.py`, and `tests/Suites/BossAndMognetTests.cs` (`Test81_MorridRareCoffeeSideQuest`).

## 1.7.5 (2026-12-06)
- **Frog Catching & Hot & Cold Points YAML Multipliers (`frog_catching_multiplier`, `chocobo_points_multiplier`)**:
  - Added `frog_catching_multiplier` (`Range` `1..99`, default `5`) and `chocobo_points_multiplier` (`Range` `1..50`, default `10`) to `world/options.py` (`"Side Quests"` group), `world/__init__.py` (`fill_slot_data()`), and `templates/FF9_Player.yaml`.
  - Added `APFrogManager.cs` and `APCecilPatcher.PatchFrogCatchingMultiplier` (hooking `FF9StateGlobal/FrogHandler.Increment`) with `ClampIncrementForMilestones()` across Quale's milestones (`2, 5, 9, 15, 23, 33, 45, 99`) so no reward or the 99-frog Quale boss battle is ever skipped, wired into `APClientManager.cs`.
  - Added Chocobo Hot & Cold point scaling in `APChocoboManager.cs` (`ApplyHotColdPointsMultiplier()`, `AdjustEventVariableWrite()`) and `APCecilPatcher.PatchChocoboHotColdPoints` (hooking `EBin.SetVariableValueInternal` on `Chocobo_HotColdPoints` `gEventGlobal[112..114]` across Maps `2950`/`2951`/`2952`), scaling positive point gains up to `99,999` (`Chocobo_MaxPoints` flag `gEventGlobal[111] |= 0x01`) while leaving Mene's Prize Shop deductions untouched.
  - Added unit tests in `tests/world/test_sidequests.py` and `tests/Suites/ChocoboAndSpawnTests.cs` (`Test85_FrogAndChocoboPointsMultipliers`).
  - Tiered Qu's Marsh frog catching milestones & `Superboss: Quale` progression gates in `world/rules.py`: `2/5/9` (`Unlock Quina`), `15/23` (`Unlock Quina` + ocean/air travel), and `33/45/99` (`Gastro Fork`) / `Quale` (`Unlock Quina` + Airship/Sky Chocobo).

## 1.7.4 (2026-12-06)
- **Tracker `slot_data` Side-Quest & Disabled Areas Exports**:
  - Updated `FFIXWorld.fill_slot_data()` in `world/__init__.py` to export all 12 side-quest toggles (adding `mognet_side_quest`, `protect_ring_side_quest`, `jump_rope_side_quest`, `hippaul_racing_side_quest`, `frog_catching_side_quest`, `stiltzkin_side_quest`, `excalibur_side_quest`, `rank_s_side_quest`, `excalibur_ii_side_quest`, and `card_tournament_side_quest`) alongside `disabled_areas` (serialized as a sorted list) so Archipelago trackers (PopTracker, Universal Tracker) can accurately detect excluded checks and logic rules.
  - Added `slot_data` coverage for all side-quest flags and `disabled_areas` JSON serialization in `tests/world/test_generation.py` and `tests/world/test_sidequests.py`.

## 1.7.3 (2026-12-06)
- **World Map Pickup & Hot & Cold Sanctuary Fixes**:
  - Updated `APLocationInterceptor.ResolveCurrentMapId()` with `ResolveMapIdForMode()` to normalize World Map pickups (`FF9StateSystem.Instance.mode == 3`) to map ID `0` instead of retaining the last visited field map's `fldMapNo`, ensuring World Map Chocograph and Dead Pepper treasures are intercepted by `APChocoboManager.TryHandleWorldChocographRewardIntercept()` rather than colliding with field locations on the prior map (e.g. Mene's Prize Shop on Map `2950`).
  - Updated `APLocationMapper.TryGetLocationIdForPickup()` with `RequiresExactEntitySidForPickup()` for Chocobo sanctuary maps (`2950`, `2951`, `2952`) so random Hot & Cold ground digs (`entitySid == 0`) pass through to vanilla and never claim Mene's Prize Shop checks (`Moogle Male` SID `9` on `2950`/`2952`, SID `13` on `2951`), while preserving duplicate-buy suppression on Mene's shop.
  - Persisted `APChocoboManager.ChocoboTier` in `APSaveState` (`OnSave`/`OnLoad`) and restored early `Progressive Chocobo` upgrades in `APSaveManager.ReplayMissingItems()` so Chocobo tiers survive save/restart/reload without resetting to `0`.

## 1.7.2 (2026-12-06)
- **8 Dead Pepper Treasure Checks (`chocobo_side_quest`)**:
  - Added 8 Dead Pepper treasure checks (`DEAD_PEPPER_LOCATION_BASE_ID = 99000100`, IDs `99000101..99000108`, `"Dead Peppers"` location group) covering the 3 mountain cracks (Forgotten Continent NE/NW, Lost Continent North) and 5 ocean dives (Shimmering Island, Southern Ocean, Quan's Dwelling `Map 1953 -> WorldMap 9012`, Eastern Ocean, Northern Ocean) in `world/locations.py`, `world/__init__.py`, `world/rules.py`, `world/options.py`, and `world/docs/en_Final Fantasy IX.md`.
  - Added client tracking (`APChocoboManager.DeadPepperChecks` on `gEventGlobal[182..183]`, `EvaluateDeadPepperFlags()`, `PollDeadPepperChecks()`, `TryGetDeadPepperLocationName()`, `ShouldInterceptDeadPepperReward()`), `APLocationMapper.GetLocationName()` resolution, and `Map 1953`/`2953` field-load polling so vanilla drops are replaced by AP checks when `chocobo_side_quest=1` and remain vanilla when `0`.
- **Removed `awaken_chocobo` Option (Always Pre-Awakened)**:
  - Removed `AwakenChocobo` from `world/options.py`, `templates/FF9_Player.yaml`, `world/test/test_options.py`, and `slot_data`, removed the `"Choco Awakened"` event item / `"King Ed Plains - Awaken Choco"` event location, simplified `chocobo_active()` in `world/rules.py`, and removed `APChocoboManager.IsPreAwakened` so Choco is always pre-awakened.
- **Chocograph Mask Fallback When `chocobo_side_quest=false`**:
  - Updated `APChocoboManager.ApplyChocographFoundMask()` so any received `Progressive Chocograph` items (e.g. via cheat console or plando) still OR their bits into `gEventGlobal[187..189]` even when `chocobo_side_quest` is disabled, while preserving natural Hot & Cold finds.

## 1.7.1 (2026-12-06)
- **Chocobo Sanctuary Exit Fix (`IsMemoriaFieldMap`)**:
  - Narrowed `IsMemoriaFieldMap()`, `GetFieldRegionBucket()`, `GetDungeonEntryScenarioCounter()`, and `GetStoryDungeonName()` in `APEntranceManager` from `2900..2999` to `2900..2934` (excluding Chocobo sanctuaries `2950..2955`) so exiting Chocobo's Forest (`2950`) no longer invokes the Memoria aerial return path and strands Zidane in mid-air with `transport=6`.
- **Dead Pepper Locations & Chocograph Reward Fixes**:
  - Preserved World Map `9012` (Quan's Dwelling cliff dive event from `Map 1953`) in `APEntranceManager.ResolveWorldMapExitTarget()`, `ResolveWorldMapExit()`, and `SyncVehiclePresenceOnWorldMap()`.
  - Relocated the Shimmering Island ocean dive trigger (`Spot 7`, `VARL_GenBool_1465`, Ultima Weapon) to open water just south of Shimmering Island (`APChocoboManager.ShimmeringIslandDiveAbsPos = (452.1, -1.3, -338.0)`, radius `16.0`) via `TryApplyShimmeringIslandDiveSpot()` / `UpdateShimmeringIslandDiveSpot()`, and restricted `APEntranceManager.IsShimmeringIslandAllowedControl()` to flying controls (`6`, `8`, `9`).
  - Gated `APChocoboManager.TryHandleWorldChocographRewardIntercept()` on `mapvars[32] == 1` (`VAR_GlobUInt8_32`, `ShouldInterceptWorldChocographReward()`) so World Map Dead Pepper crack/dive treasures are never swallowed when `chocobo_side_quest=1` and an already-dug Chocograph stays selected in `hintmap_id`.

## 1.7.0 (2026-12-05)
- **Stellazzio Side Quest (`stellazzio_side_quest`) & 13x Progressive Stellazzio**:
  - Replaced the 13 individual Stellazzio coin items (`Aries`–`Ophiuchus`) with `"Progressive Stellazzio"` (`ITEM_BASE_ID + 1022`, 13 copies when `stellazzio_side_quest=1`, downgraded to filler when disabled), exported `stellazzio_side_quest` in `slot_data`, and updated Queen Stella reward / Quan's Cave `Ophiuchus` / `Hammer` logic rules in `world/items.py`, `world/__init__.py`, `world/options.py`, and `world/rules.py`.
  - Removed the 12 broken `Treno/Queen’s House (Map 911) - Main [0]` coin loan-back locations from `world/locations.py` and `APLocationMapper.Data.cs` so `Main_15` naturally restores `Aries` for Quan's Cave `Ophiuchus`, and indexed `Hammer` (`itemId = 0`, `mapId > 0`) in `APLocationMapper.cs`.
  - Unified Queen Stella's interior to Map `1911` via `APEntranceManager.ResolveQueenStellaRoomTransition()` (redirecting `911 -> 1911` on entry and `1911 -> 1907 -> 907` on Disc 2 Treno exit) so the complete Stellazzio quest works in both Disc 2 and Disc 3 Treno.
  - Added `APStellazzioManager.cs` with `Ophiuchus` (`316`) inventory gating (held back until 12 base coin turn-ins / `Robe of Lords` and Quan's Cave `Ophiuchus` are claimed, preventing early-Ophiuchus skips), `slot_data` sync, and `ProgressiveStellazzioCount` save/load/replay persistence across `APReceiver.cs`, `APClientManager.cs`, `APSaveManager.cs`, `APSpawnManager.cs`, `APLocationInterceptor.cs`, and `APEntranceManager.cs`.

## 1.6.0 (2026-12-05)
- **Chocobo Side Quest & 24 Progressive Chocographs (`chocobo_side_quest`)**:
  - Added `"Progressive Chocograph"` (`ITEM_BASE_ID + 1021`, 24 copies when `chocobo_side_quest=1`, downgraded to filler when disabled) and 24 World Map Chocograph dig location checks (`CHOCOGRAPH_LOCATION_BASE_ID = 99000000`, `CHOCOGRAPH_CHECKS` 1..24) grouped under `"Chocographs"`, with tier + `Progressive Chocograph` logic rules and `has_dead_pepper_menu` gating in `world/rules.py`.
  - Deduplicated the 18 shared `Chocograph Piece` barrel locations (`Maps 2950/2951/2952`) and aliased Map `2951`/`2952` Mene's Hot & Cold Prize Shop checks to Map `2950`'s 8 canonical checks in `world/locations.py` and `APLocationMapper.Data.cs` (keeping Mene's Prize Shop active under `chocobo_side_quest`).
  - Added client-side Chocograph progression sync (`gEventGlobal[187..189]`), World Map dig check polling (`gEventGlobal[184..186]`, including `Map 2953` Chocobo's Paradise), vanilla chest reward interception on the World Map (`APLocationInterceptor`), Dead Pepper Triangle menu preservation (auto-setting Bit 0 once `tier >= 1` when `chocobo_side_quest=0`), `slot_data` sync, and `ProgressiveChocographCount` save/load/replay persistence in `APChocoboManager.cs`, `APReceiver.cs`, `APClientManager.cs`, `APSaveManager.cs`, `APSpawnManager.cs`, and `APEntranceManager.cs`.
- **Defeat Ozma and Necron Goal (`defeat_ozma_and_necron`)**:
  - Added `Goal.option_defeat_ozma_and_necron` (`1`) in `world/options.py`, `templates/FF9_Player.yaml`, `world/docs/en_Final Fantasy IX.md`, and `world/rules.py`, gating `Gate to Crystal World` behind defeating Ozma in Chocobo's Air Garden before defeating Necron.
  - Tracked `OzmaDefeated` across battle end (`APBossManager` -> `APGoalManager`), `APEntranceManager.Gates.cs`, `APClientManager.cs`, and `APSaveManager.cs`.
- **Starting Dead Peppers & World Map Return Fallback Fix**:
  - Stocked 50 Dead Peppers alongside 50 Gysahl Greens on New Game via `APSpawnManager.StockStartingChocoboConsumables()` without auto-restocking, and removed unused `APChocoboManager.ToggleMount`.
  - Added `APEntranceManager.ComputeFallbackLocalReturnPos()` in `APEntranceManager.WorldDungeons.cs` so stale cross-continent `lastPos` values (`>= 10` units away) fall back to `actor.pos` instead of snapping across the map.

## 1.5.0 (2026-12-04)
- **Mirrors, Memoria, and Crystal World Gate Rework**:
  - Removed the `four_mirrors` goal option (keeping `defeat_necron` as the victory condition).
  - Replaced `Ice Cavern Pass`, `Cleyra Pass`, and `Gulug Crest` with `Water Mirror` (Ice Cavern), `Wind Mirror` (Cleyra), and `Fire Mirror` (Mount Gulug) alongside `Earth Mirror` (Earth Shrine), and included all 4 Elemental Mirrors in `all_passes`.
  - Split `Enter Memoria` (`Memoria Shard` + `Invincible` or Sky Chocobo) from `Gate to Crystal World` (`Map 2919 -> 2920/2921`, gated by all 4 Elemental Mirrors).
- **Card Sanity (`card_sanity`) & Boosted Card Drops (`boosted_card_drops`)**:
  - Renamed `randomize_cards` to `randomize_card_pickups` in options and YAML (retaining legacy `randomize_cards` `slot_data` fallback on the client).
  - Added `card_sanity` (default OFF), adding 100 one-time checks (`Card Collected: Goblin` .. `Card Collected: Airship`, IDs `89000000..89000099`) for obtaining each unique Tetra Master card species (`0..99`) and stacking all 100 unique cards on top of the 4 Elemental Mirrors to unlock `Gate to Crystal World`.
  - Added `boosted_card_drops` (default ON when `card_sanity` is enabled), raising monster battle card drop rates from 12.5% to 100% and prioritizing uncollected cards in multi-enemy battles.
  - Gated `"Disc 4: Endgame Treno & Card Masters"` (`Map 1900`, `ScenarioCounter >= 11100`) behind `card_sanity`, and injected `Namingway (97)` into Memoria Rare Phantom (`cardLevel 58`) and Dark Phantom (`cardLevel 59`) decks via `EnemyData.Load()`.
  - Added `generate_early()` `OptionError` validation preventing `card_sanity` from being combined with `randomize_card_pickups` or disabling `Treno`, `Daguerreo`, or `Memoria`.
  - Added `APCardManager.cs`, `APCecilPatcher.Cards.cs` (4 Cecil hooks registered in `APAutoPatcher.RequiredPatchSymbols`), and persistent `CollectedCardIds` tracking in `APSaveState`.
- **Removed `randomize_important_key_items` Option**:
  - Removed `randomize_important_key_items` (`RandomizeImportantKeyItems`) from options, YAML, and `slot_data`, and updated `APLocationInterceptor.cs` so `"important_key_items"` checks are always enabled.
- **Garnet Story Debuff Flag Cleanup (`gEventGlobal[17..18]`)**:
  - Cleared `battle.GARNET_DEPRESS_FLAG` (`gEventGlobal[17]`) and `battle.GARNET_SUMMON_FLAG` (`gEventGlobal[18]`, 4x summon MP cost) in `APPartyManager.EnforceCleanPartyState()` and `EnsureBattlePartyReady()`.

## 1.0.1 (2026-12-03)
- **Systemic `< 4` Party Cutscene Softlock Fix (`EventEngine` Empty Party-Slot Request Bypass)**:
  - Added `APPartyManager.OnBeforeGetObjByUID()` and `APPartyManager.ShouldBypassEmptyPartySlotRequest()` (with offline-testable helpers `IsEmptyPartySlotUid`, `RecordPartySlotLookup`, `ConsumeEmptyPartySlotBypass`, and `ResetEmptyPartySlotLookup`) plus Mono.Cecil prefix hooks on `EventEngine.GetObjByUID(int, int)` and `EventEngine.requestAcceptable(Obj, int)` in `APCecilPatcher.BattleAndParty.cs`, and registered both detour symbols in `APAutoPatcher.RequiredPatchSymbols` (44 symbols total).
  - Prevents `REQSW` (`RunScript`) and `REQEW` (`RunScriptSync`) opcodes targeting unassigned party slots (`251..254` with `_context.partyUID[uid - 251] < 0`) from spinning forever in `EventEngine.stay()`, resolving the Ipsen's Castle Mural Room (`Map 2512` Amarant cutscene and `Map 2510` Taharka trigger), Pandemonium (`Maps 2715/2716`), Hill of Despair (`Map 2928`), and Desert Palace (`Maps 2200/2201/2207/2209`) softlocks when playing with fewer than 4 party members while preserving vanilla `stay()` waits for non-party objects.
  - Added `Test78_EmptyPartySlotRequestBypass` in `tests/Suites/PartyTests.cs`.

## 1.0.0 (2026-12-01)
- **Debug Hotkeys Disabled**:
  - Disabled testing/debug hotkeys `F6` (automated field/battle audits), `F7` (engine snapshot/unfreeze), `F8` (field exit, world respawn, chocobo mount/upgrade), and `F10` (debug recruit/gate bypass) in `APHotkeys.cs`, retaining `F5` (connect/sync) and `F11` (Party Setting menu), and removed stale `[F8]` prompts from `APEraPromptUI`, `APReceiver`, and `world/docs/setup_en.md`.
- **Archipelago Standards Compliance**:
  - Added `FFIXWebWorld` (`theme = "stone"`, `rich_text_options_doc = True`), `FFIX_OPTION_GROUPS`, `FFIX_OPTION_PRESETS`, `location_name_groups`, `get_filler_item_name()`, and WebHost documentation (`world/docs/en_Final Fantasy IX.md`, `world/docs/setup_en.md`).
  - Cleaned `world/archipelago.json` to source-only fields, added `world/.apignore`, updated `scripts/package_apworld.py` to inject APContainer `version: 7` / `compatible_version: 7` only in the packaged `.apworld` (excluding `world/test/`), and updated `scripts/verify_package.py`.
  - Removed unimplemented `death_link` option and `= None`/`__post_init__` defaults from `FFIXOptions`, formatted option docstrings as reStructuredText, and synced `templates/FF9_Player.yaml`.
  - Switched the 13 Stellazzio Coins and `Kupo Nut` to `ItemClassification.progression_deprioritized_skip_balancing`.
  - Permanently omitted the 66 unreachable/missable checks (`Hilda Garde 3`, `Festival of the Hunt`, `Doctor Tot <5 cards`, `Prima Vista/Cargo Room (Map 51)`, and the 53 dead `Kupo Nut` entries) from `create_regions()`, left `disabled_areas`/disabled sidequests/Treno beast drops unfilled with `LocationProgressType.EXCLUDED`, capped `progression + useful` items to `non_excluded_slots`, added `generate_early()` `OptionError` validation + `local_early_items` for non-Mist starts, and trimmed `fill_slot_data()` via `self.options.as_dict(...)`.
  - Added `world/test/` (`WorldTestBase` suite) alongside `tests/world/`.
  - Fixed cross-game item name resolution in `APClientManager.ScoutAllLocations()` (`ResolveScoutedItemName`), added exponential-backoff WebSocket auto-reconnect on unexpected socket drops, and ensured `DeathLink` payloads populate Unix epoch `time` in `world/client.py` and `APBridgeClient.cs`.
- **Logging (`ap_logs/` & Log Spam Trim)**:
  - Created `<FF9>/ap_logs/` in `APBootstrap.SetupPaths()` (`LogsDirectory`) and directed `Archipelago.log`, per-seed `Archipelago_<seed>.log`, and `Archipelago_Doorstop_Error.log` there (with `scripts/last_snapshot.py` and `scripts/build_mod_package.py` updated to match).
  - Restricted `[APEntranceManager] Key item unlocked:` logging in `APEntranceManager.UnlockItem()` via `IsNotableKeyItemForLogging()` so regular consumables no longer flood the log.
  - Updated `world/client.py` `sync_archipelago_ini()` to write `AutoConnect = 0` so Launcher Bridge sessions don't also open a duplicate uncompressed direct WebSocket connection, gated routine `[EngineTrace]` diagnostics behind `APEngineTracer.VerboseTracingEnabled = false` by default, normalized self-pickup dialogs to lowercase `"found their"`, and suppressed redundant unmapped-location log lines when a disabled category passes through to vanilla.
- **Live Playthrough #1 Fixes (`BUG-058`–`BUG-067`)**:
  - **Disabled Randomization Categories Stay Vanilla (`BUG-058`)**: Tagged all 738 `APLocationMapper.Data.cs` entries with canonical `item_type` (verified 1:1 in `test_locations_and_parity.py`), synced `slot_data` `randomize_*` toggles in `APLocationInterceptor.SyncFromSlotData()` so disabled categories pass through to vanilla while reserved AP key IDs (`256..266`, `270..288`) stay guarded, and ensured `APLocationInterceptor.ResetHistory()` preserves `slot_data`-synced `randomize_*` toggles across `New Game` and sidecarless `Load Game`.
  - **Missing `Protection Bell` Check (`BUG-059`)**: Mapped `Burmecia/Residence (Map 757) - Zidane [PC0] (Protection Bell)` (`19757000`, `important_key_items`, ID `271`) in `world/locations.py` and `APLocationMapper.Data.cs` (`583 -> 584` coded field checks, `513 -> 514` open field slots).
  - **Lindblum Disc 2 Dragon's Gate (`BUG-060`)**: Expanded Disc 2 Lindblum ranges to `1300..1375` (`APEntranceManager.MapRules.cs`, `FF9RegionMap.cs`) and exempted `1300..1375 <-> 1660` (Brahne's Fleet cutscene) so players reach `L. Castle/Dragon's Gate (Map 1352)` and `Shop 7` cleanly.
  - **Terra Boss Kuja (`BUG-061`)**: Exempted `2715 -> 2055 -> 2716` in `ShouldInterceptCrossRegionStoryWarp()` so Pandemonium continues from Garland (`Battle 890`) to Kuja (`Battle 891`).
  - **Vaccine Missing From Item Shops (`BUG-062`)**: Moved `Vaccine` (`246`) to the base tier of `APShopScalingManager.GetTieredConsumables()` and guaranteed `{ 236, 240, 246 }` in `ConsumableOnly` item shops (`targetCount >= 3`).
  - **Treno Griffin Tracking (`BUG-063`)**: Replaced `btl_scene` reference deduplication in `APBossManager.OnBattleEndInternal()` with `(battleNo, battleId)` + `ResolveBattleId()` fallback, added Treno beast diagnostic logging, and explicitly dispatched `19910000L` on Griffin (`Battle 342`) victory when `randomize_cards` is enabled (preventing 100-card-cap misses).
  - **Ipsen's Castle Taharka Spawn (`BUG-064`)**: Added `APEntranceManager.EnsureIpsenMuralTaharkaReady()` polled in `APBootstrap.OnGameLoopUpdate()` once `GetUserControl()` is active on `Map 2510`, advancing `ScenarioCounter` (`10520 -> 10530`) even when all 4 mirrors (`278..281`) are already held and 0 wall mirrors spawn.
  - **Party Swap Fix (`BUG-065`)**: Updated `APHotkeys.OpenPartyMenuInternal()` to guard `FieldHUD`/`WorldHUD` and open via `EventService.OpenPartyMenu(info)`, synced `SavedParty` in `Detour_FF9Play_SetParty` while `IsInPartyMenu()` is active, skipped `EnforceCleanPartyState()` while `PartySettingUI` is open, and recorded `RecordPlayerParty(force: true)` + `RefreshEnginePartyUID()` on exit.
  - **Pandemonium Gauntlet & Abadon (`Battle 160`) ATB Softlock Fix (`BUG-066`)**: Suppressed Memoria's `CheckForExpectedCharacters` character spoof on `Battle 160` (which erased Steiner in Slot 2 by spoofing him as Quina when Quina was absent, skipping `RunBattleCode(35, 0)` after Turn 3 and freezing ATB), added `ShouldRecoverAbadonStalledAtb()` in `APPartyManager.StoryWorkarounds.cs` to re-enable ATB via `btl_scrp.SetBattleData(35u, 0)` when Zidane enters without Steiner, expanded `ShouldRestoreOrphanedAmdusiasAmarant()` to also restore Amarant in `Battle 155` when Zidane is absent, and added `ShouldRestoreOrphanedShellDragonGarnet()` + `RestoreBattleUnitPresence()` to restore Garnet in `Battle 163` when Zidane is absent.
  - **Terra / Memoria Aerial Return Transport Fix (`BUG-067`)**: Added `APEntranceManager.ResolveAerialDungeonReturnTransport()` and updated `PrepareExitFieldToWorldState()`, `ResolveWorldMapExit()`, `ResolveRestoredWorldReturnAbsPos()`, and `UpdateWorldReturnPosition()` so exiting Terra (including after reloading a save inside Terra) or Memoria preserves the active/saved flying transport (`gEventGlobal[190]`) or falls back to the World Map's flying vehicle (`9` Invincible / `8` Hilda Garde 3 / `6` Sky Chocobo) at hover altitude instead of dropping the player on foot atop Shimmering Island.

## 0.9.6 (2026-11-29)
- **Native FF9 Era Selection Dialog (`APEraPromptUI`)**:
  - Replaced the translucent Unity `OnGUI` era selection overlay on the World Map with FF9's native `DialogManager` choice window (`WindowStylePlain`, `TailPosition.Center`), supporting native D-pad/controller/keyboard navigation, hand cursor, and SFX (with the legacy IMGUI overlay kept only as a fallback if `DialogManager` is unavailable).
  - Configured `TryOpenNativeEraDialogInternal()` to acquire a pooled `Dialog` via `DialogManager.GetDialogFromPool()` with `IsETbDialog = true` before assigning `Phrase` and calling `Show()` once, keeping the `[CENT]` town header and `"Choose an era:"` prompt centered while `[CHOO]` choice lines remain left-aligned and indented to clear the hand cursor.
  - Added `BuildNativeEraDialogPhrase()`, `ResolveEraChoiceIndex()`, `CloseNativeEraDialog()`, and World Map input lock/restore (`EventInput.IsProcessingInput`, `UIManager`) with a mode-change safety cleanup in `APEraPromptUI.Draw()`.
  - Stripped debug `(Map ...)`, `(Maps ...)`, `ScenarioCounter=...`, and `SC=...` annotations from all `TownEraOption` labels/subtitles in `APEntranceManager.MultiEra.cs`.
  - Guarded `APDialogHook.RewriteDialogPhraseIfPending()` against `[CHOO]` and `{Choice}` phrases so queued Archipelago pickup notifications cannot overwrite native choice menus.

## 0.9.5 (2026-11-29)
- **Alexandria Tantarian Accessibility (Disc 2 & Disc 3)**:
  - Updated `"Disc 2: Castle Rescue"` in `APEntranceManager.MultiEra.cs` to enter `Map 1212` (`A. Castle/East Tower`) at `ScenarioCounter = 5050` with `FieldEntrance = 334` (added optional `FieldEntrance` parameter to `TownEraOption` and `_pendingEraFieldEntrance` tracking), skipping the Marcus cutscene, party overwrite, and `Supersoft` removal so players can reach the Library (`Map 1216`, Tantarian) and Guardhouse (`Map 1213`) before rescuing Garnet (`Map 1205`), and added `PreArmAlexandriaDisc2TimerIfNeeded()` to arm the 30:00 escape timer prior to field load.
  - Added `"Disc 3: Bahamut Attack"` (`Map 1807`, `ScenarioCounter = 8000`) under the existing 3rd `Progressive Alexandria Pass` (`hasDisc3`), covering the Pluto Knights minigame, Mistodon street battles (`Maps 2053..2050`), Dagger's altar/Hilda Garde 2 sequence (`Maps 1806..2000..2055`), and Zidane's Library visit (`Map 1808`, Tantarian), with `ShouldPreserveActiveEraScenarioOnMapChange()` widened to `< 9000` and `2055 -> 2105` cleanly intercepted back to the World Map.
  - Mapped all 4 Pluto Knights minigame score-tier rewards (`Map 1807`, `Beatrix [33]`: `Hi-Potion` `237`, `Ether` `238`, `Elixir` `239`, and `Angel Earrings` `215`) to a single canonical Archipelago check (`A. Castle/Hallway (Map 1807) - Beatrix [33] (Pluto Knights Reward)`, `LOCATION_BASE_ID + 1807033`; `582 -> 583` coded field checks, `514 -> 515` open field slots) so any score earns the check on the first run.
  - Expanded `APEntranceManager.IsAlexandriaFieldMap()` (`1200..1249`, `1800..1899`, `2000..2099`), `GetFieldRegionBucket()` (`2000..2099`), and `FF9RegionMap` (`1216..1227` moved from `"North Gate"` to `"Alexandria"`; `2000..2055` mapped to `"Alexandria"` / `"Alexandria (Disc 3)"`), and updated `APEraPromptUI.Draw()` to support dynamic `1..9` era selection hotkeys.

## 0.9.4 (2026-11-29)
- **World Map Vehicle & Action Movement Control Lock (`BUG-012`)**:
  - Updated `APEngineTracer.CheckUserControlInternal()` to respect `EventEngine.GetUserControl() == false` during active World Map script locks (`HasActiveWorldMapScriptLock(ee.GetMapVar())` checking `mapvars[30]` Moogle call, `[32]` Chocobo chest, `[35]` navigation map, `[37]` vehicle/Chocobo mount, dismount, dig, Dead Pepper, takeoff, and landing state machine, and `[41]` pre-mount boarding lock) as well as a `1.5s` (`WorldControlLockGraceSeconds`) grace window via `ShouldGrantWorldUserControl()` for short `DisableMove()` sequences before engaging the anti-softlock fallback.
  - Added defensive cleanup of stale `mapvars[37]` and `mapvars[41]` flags in `APEngineTracer.ForceUnfreezeInternal()`, `APEntranceManager.EnforceVehicleAccessOnWorldMapInternal()`, and `APChocoboManager.DismountNative()`.

## 0.9.3 (2026-11-28)
- **Moogle & Save Sphere Unstuck/Warp Menu (`APMoogleWarpManager`)**:
  - Added an `"Exit to World Map"` option to all 58 Field Save Moogles (repurposing the unused bit-5 `Debug` slot in `ETb.sChooseMask` and stripping its purple color tag so menu text renders cleanly) and all 7 Memoria Save Spheres (`Maps 2900..2934`, `TextId` `454`/`455`), triggering `APEntranceManager.TriggerExitFieldToWorld()` via `Dialog.set_Phrase` (`OnDialogSetPhrase`) and `ETb.GetChoose` (`OnAfterGetChoose`) Cecil hooks.
  - Added `"Return to Start"` to World Map Moguo (`TextId` `42`), deferring `APSpawnManager.ResetWorldSpawnAndVehiclePositions()` until Moguo finishes dismissing (`EventEngine.GetUserControl()` or `2.5s` fallback) and rewriting Moguo's goodbye line (`TextId` `49..52`) once to `"Returning to start, kupo!"`.
- **Auto-Patcher Hook Verification (`APAutoPatcher.IsAlreadyPatched`)**:
  - Expanded `IsAlreadyPatched()` to verify all 42 `APCecilPatcher` detour symbols (including ShopUI, Enemy Target Help, Boss End, and Moogle Warp hooks) so outdated or overwritten `Assembly-CSharp.dll` installs self-heal on boot.
- **Dali Disc 4 Field (`Map 450`) & South Gate (`Map 801`) Fixes**:
  - Added `APEntranceManager.GetDaliFieldSafeScenarioCounter()` in `Detour_SetNextMap` and `FilterServiceEventsResult` to temporarily shift Dali Disc 4 `ScenarioCounter` (`7200 -> 6500`) on `Map 450` (seating `Dali_GrandmaA` and enabling `ChestA [20] Elixir`) and restore `7200` when returning to `Maps 350..453` (leaving Dali Disc 1 untouched).
  - Added `"Disc 3/4: Bohden Gate (Ladder Chest & Station)"` (`Map 801`, `ScenarioCounter = 11090`) alongside `"Disc 2: Bohden Gate & Summit Station"` (removing the redundant direct Summit Station era entry) so Zidane can climb the ladder for `ChestA [19]` (`Item_585`), and hooked `TicketA_SpeakBTN` (`Map 801`, `dialogId == 0`, `TextId` `414..416`) in `APMoogleWarpManager.OnDialogSetPhrase` to fire the `Gate Pass` (`19801012`) check and display the scouted AP dialog.
- **Battle EXP & AP Multipliers (`exp_multiplier`, `ap_multiplier`)**:
  - Added `ExpMultiplier` (`exp_multiplier`) and `ApMultiplier` (`ap_multiplier`) YAML/APWorld `Range` options (`1–20`, default `3x`) in `world/options.py`, `templates/FF9_Player.yaml`, and `fill_slot_data()`.
  - Applied both multipliers once per completed battle (`Victory`, `VictoryNoPose`, `EnemyFlee`) inside `APBossManager.OnBattleEndInternal()` via `APEnemyScalingManager.ApplyBattleRewardMultipliersIfNeeded()`, scaling `battle.btl_bonus.exp` (cap `9,999,999`) and `battle.btl_bonus.ap` (cap `9,999`).
- **Lindblum Disc 3 Cid-Frog Potion Sequence & All 3 Potion Checks (`BUG-056`)**:
  - Added `"Disc 3: Cid's Potion Quest"` (`Map 2100`, `ScenarioCounter = 9320`) alongside `"Disc 4: Rebuilt Lindblum"` under the 3rd `Progressive Lindblum Pass` in `APEntranceManager.MultiEra.cs`, and allowed Disc 3 Lindblum `ScenarioCounter` values (`9300..9399`) to advance across rooms (`9320 -> 9330 -> 9350 -> 9370`).
  - Registered `Lindblum/Studio (Map 2111) - Zidane [10] (Strange Potion)` (`19000000 + 2111010`) and `Lindblum/Theater Ave. (Map 2114) - Zidane [13] (Unusual Potion)` (`19000000 + 2114013`) alongside `Beautiful Potion` (`Map 2107`, `19000000 + 2107006`) (`580 -> 582` coded field checks, `512 -> 514` open field slots).
  - Added `APEntranceManager.ApplyDisc3LindblumGateState()` so Hunter's Gate (`Map 2100`) and Dragon's Gate (`Map 2152`) temporarily run at `ScenarioCounter = 9400` (keeping World Map exits unblocked without `F8`) and restore the saved Disc 3 counter on interior Lindblum maps (`2101..2175`).
  - Added `APReceiver.SyncLindblumPotionInventoryForMap()` to mask colliding AP key item slots `274` (`Unusual Potion` / `Progressive Black Mage Pass`), `275` (`Beautiful Potion` / `Madain Sari Pass`), and `276` (`Strange Potion` / `Iifa Tree Spores`) to match collected potion state inside Disc 3 Lindblum and restore real AP passes upon reaching `ScenarioCounter >= 9350` or exiting to the World Map.
- **Terra 2-Party-Member Gate**:
  - Updated `Enter Terra` in `world/rules.py` and `APEntranceManager.HasTerraAccess()` to require at least 2 party members (Zidane + ≥ 1 progression character unlock in logic; ≥ 2 recruited/unlocked/active party members in C#) alongside `Shimmering Pearl` and flight, preventing solo-Zidane softlocks in Pandemonium.
- **Pandemonium Gauntlet Fixes (`BUG-054`, `BUG-055`)**:
  - Added Amdusias (`Battle 155`) and Shell Dragon (`Battle 163`) to `APPartyManager.ShouldSuppressBattleCharacterSpoofForBattle()` so Zidane stays spawned in battle while keeping Abadon (`Battle 160`) ATB restoration intact, plus `ShouldRestoreOrphanedAmdusiasAmarant()` when Amarant spawns mid-fight without Freya.
  - Added `APEnemyScalingManager.IsTenThousandHpBufferActiveForParty()` to strip the `+10,000` phantom cutscene HP buffer (and `enemy.info.flags & 4`) from both battle scaling and Target Help HUD when scripted cutscene allies aren't present in the party.
- **Ice Cavern North Exit Fix (`BUG-053`)**:
  - Gated Ice Cavern North exit (`Map 312`) behind `Ice Cavern Pass`, redirected World Map entry `312 -> 300`, and removed `9011`/`311`/`312` from `ShouldUseNativeWorldExitPosition()` so exits return cleanly to the entry side.
- **Black Waltz 2 & 3 Region Scaling Fix (`BUG-052`)**:
  - Updated `FF9RegionMap.ResolveRegionForFieldMap()` so Dali maps `450..454` resolve by `ScenarioCounter` (`>= 6000` -> `Dali (Disc 4)`, `< 6000` -> `Dali (Disc 1)`) and Cargo Ship maps `500..507` resolve to `Dali (Disc 1)`.
- **FF9 AP Client Launch & `archipelago.ini` Fixes (`BUG-051`)**:
  - Kept `CommonClient` / `NetUtils` imports lazy inside `world/client.py` (narrowed to `ModuleNotFoundError`) so `world/_compat.py` never triggers a circular `worlds.network_data_package` import during AP world discovery, and stripped `ws://` / `wss://` prefixes in `sync_archipelago_ini()`.

## 0.9.2 (2026-11-27)
- **Codebase Refactoring & GitHub Publication Readiness**:
  - Reorganized `client/` into domain subfolders (`Core/`, `Network/`, `Patching/`, `Entrances/`, `Gameplay/`, `Scaling/`, `Locations/`, `UI/`, `Diagnostics/`).
  - Decomposed the 7,189-line `APEntranceManager` monolith into 13 focused partial/model/UI files (all <= 929 lines) and introduced `WorldDungeonSession` to replace 7 duplicated world-map dungeon state blocks.
  - Split `APBootstrap`, `APEngineTracer`, `APShopScalingManager`, `APEnemyScalingManager`, `APLocationMapper`, `APCecilPatcher`, `APPartyManager`, and `tools/Patcher/Program.cs` (`ILInspector.cs`, fixing the duplicate `--find-field-refs` CLI branch).
  - Extracted shared C# helpers (`SlotDataParser`, `FF9RegionMap`, `APConfig`, `APLogger`, `APHotkeys`, `APEngineSafety`, `APNotificationOverlay`, `APTitleSyncBannerUI`, `APEraPromptUI`) and removed dead `MethodHook.cs`.
  - Split `tests/Program.cs` (5,685 lines) into 10 modular suites under `tests/Suites/` with `tests/TestFramework.cs` (`--filter` support), and moved `world/test_world.py` into `tests/world/`.
  - Extracted `world/_compat.py` and `world/scaling.py` in the Python APWorld, consolidated APWorld packaging into `scripts/package_apworld.py`, removed obsolete `scripts/Install.bat` and `scripts/build_apworld.py`, made `<FF9GameDir>` configurable in `.csproj` files, updated `.gitignore` to exclude raw script dumps, and added a root MIT `LICENSE`.

## 0.9.1 (2026-11-27)
- **Necron Goal Completion Timing Fix (`BUG-050`)**:
  - Fixed the randomizer marking the seed complete at the start of the Necron fight (`Map 2928` pre-stages `Field(2929)` immediately after `Battle(1, 938)` in the same script tick, firing `SetNextMap` before battle).
  - Removed premature `APGoalManager.CheckFieldTransition()` calls from `APEntranceManager.Detour_SetNextMap()` and `FilterServiceEventsResult()`.
  - Added `APGoalManager.CheckBattleEnd(938, btlResult)` invoked from `APBossManager.EvaluateAndDispatchBossBattle()` (`BossResultMode.Interruption`, accepting Victory `1`/`2` and Necron's scripted `BTL_RESULT_INTERRUPTION = 5` while rejecting Defeat/Escape/Game Over, regardless of `boss_sanity`), expanded `IsEndingCutsceneMap()` to `2929..2934`, and guarded `APGoalManager.UpdateInternal()`'s ending-map fallback with `!APBootstrap.IsActiveBattleMode()`.
- **Cleyra Tree Trunk Sandpit Ledge Chests Fix (`BUG-049`)**:
  - Fixed `Cleyra/Tree Trunk (Map 1005)` sandpit-ledge chests (`ChestA [3] Magician Shoes` and `ChestA [4] Silk Robe`) being inaccessible because Archipelago skips Disc 1 Qu's Marsh recruitment (`Setting_OptionalQuina == 0`), causing `Map 1053`/`Map 1055` to set `VARL_GenUInt8_484 = 99` and suppress Quina's Cleyra ATEs and `Map 1052` Sandpit spawn.
  - Added `APEntranceManager.ApplyCleyraSandpitState()` in `Detour_SetNextMap()` to arm `VARL_GenUInt8_484 = 3` (`gEventGlobal[484]`) and clear `VARL_GenBool_3884` (`gEventGlobal[485]` bit `4`) on `Map 1052` (`Cleyra/Sandpit`, `ScenarioCounter < 4725`) until both `Map 1005` ledge chests are claimed.
- **Treno Disc 3/4 Weapon Shop Beasts & Auction House Fixes (`BUG-048`)**:
  - Fixed `APLocationInterceptor.Detour_AddGil()` passing `0` to `IsPrologueOrStartingItem()`, which had bypassed mapped field `AddGil` checks (`15000 Gil` on `Map 1910` and `3000 Gil` on `Map 1315`) during post-battle `Main_Reinit` / cutscene `AddGil` calls.
  - Added `APEntranceManager.ResolveTrenoMonsterDoorTransition()` so the Treno Weapon Shop monster door (`Map 1904 -> 1910`) automatically progresses from **Catoblepas** (`Map 1910`) → **Amdusias** (`Map 1916`, `Running Shoes`) → **Behemoth** (`Map 1917`, `Circlet`) based on `gEventGlobal[918]` defeat flags.
  - Promoted `Map 1909` (`Treno Auction House`) to `ScenarioCounter = 11100` on entry during Disc 3/4 Treno (`ShouldPromoteTrenoAuctionHouseScenario`) so Disc 4 items such as `Magical Fingertip` and `Ribbon` can appear.
- **Logging Privacy & Seed Log Persistence**:
  - Sanitized `APSaveManager` save/load/corrupt-file log output via `SanitizeSavePathForLog()` so only sidecar filenames (e.g., `Autosave_ap.json`, `Slot0_0_ap.json`) are logged instead of full user profile directory paths.
  - Updated `APBootstrap.SetSeedLogName()` to append to an existing `Archipelago_<seed>.log` (or create it if missing) rather than overwriting prior logs on New Game or reconnect.
- **Playthrough Story, Boss & Visibility Fixes (`BUG-044`–`BUG-047`)**:
  - **Plant Brain (`Battle 303`) Phase 1 Zidane Visibility (`BUG-044`)**: Patched `btl_scrp.CheckForExpectedCharacters` via `APCecilPatcher` (`APPartyManager.ShouldSuppressBattleCharacterSpoof()`, auto-healed by `APAutoPatcher`) so Memoria no longer spoofs party slot 0 (Zidane) as Blank (`MODEL_TYPE == 16`) in Battle `303`, keeping Zidane active and visible from Phase 1.
  - **Ralvurahva Boss Result Mode (`BUG-045`)**: Updated `Treno (Disc 2) - Boss: Ralvurahva` (`Battle 76`) from `Victory` to `EnemyFlee` (`BTL_RESULT_ENEMY_FLEE = 7`) in `APBossManager.cs` and `world/locations.py`.
  - **Lindblum Disc 2 Scenario Startup (`BUG-046`)**: Changed `Disc 2: Occupied Lindblum` (`Map 1300`) entry `ScenarioCounter` from `5200` to `5598` and exempted Disc 2 Lindblum (`< 6000`) in `ShouldPreserveActiveEraScenarioOnMapChange()` so `Map 1300 -> 1302 -> 1307 -> 1315` (`3000 Gil`) triggers cleanly.
  - **Alexandria Disc 2 Escape Timer Pre-Arming (`BUG-047`)**: Expanded `APEntranceManager.ShouldRefreshAlexandriaDisc2Timer()` to pre-arm `TimerUI` to `1800` across `Maps 1200..1227` starting at `ScenarioCounter >= 5000` (in both field and battle modes, keeping the HUD hidden/paused until `5050`), preventing `GetTimerTime == 0` frame-order Game Overs on `Map 1205` / `Map 1206`.
- **Gizamaluke's Grotto, Ice Cavern Exits & World Map Battle Mode Fixes**:
  - Redirected Gizamaluke's Burmecia-side World Map reverse entry (`Map 707`) to dungeon entrance (`Map 701`) instead of `Map 704` (avoiding the `Map 705` cutscene hijack and locked Bell Doors), and added `Map 707` plus Ice Cavern north exit `Map 312` (`Ice Cavern/Outside`) alongside `Map 311` in `APEntranceManager.ShouldUseNativeWorldExitPosition()`.
  - Made Moguta's initial `Holy Bell` (`19706008`) free in `world/rules.py` (`7 -> 6` Kupo Nuts in `world/__init__.py`) and excluded `Holy Bell` (`item 270`) from `APReceiver.OnGizamalukeKupoNutRedeemed()` in `APLocationInterceptor.cs`.
  - Replaced `FF9.btlMapNo != 0` with `APBootstrap.IsActiveBattleMode()` in `APBootstrap.OnGameLoopUpdate()` so `APEnemyScalingManager.RecordNonBattleContext()` and `APPartyManager.EnforceCleanPartyState()` keep updating after the first battle (preventing World Map encounters from scaling as the last visited field map).
- **Alexandria Disc 1 Stage-Play `"SFX"` Command Fix (`BUG-043`)**:
  - Restored `CharacterPresetId.StageZidane` / `StageCinna` / `StageMarcus` / `StageBlank` (`"SFX"` command) back to their normal presets (`Zidane`, `Cinna1`, `Marcus1`, `Blank1`) via `APPartyManager.RestoreStagePlayCharacterPresets()` on Alexandria Disc 1 entry/exit in `APEntranceManager` and outside stage-play maps (`60, 62, 67`) in `EnsureBattlePartyReady()` / `EnforceCleanPartyState()`.
- **Full Equipment Catalog & Gil Packs in Item Pool**:
  - Expanded `world/items.py` from 87 to all 224 FF9 equipment items (`0..223`, pure shuffle) — restoring missing character weapons (e.g., Freya's spears, Amarant's claws, Garnet's rods, Eiko's flutes, Vivi's staves), armor, hats, armlets, and accessories — with Band 0–1 early gear classified as `filler` (100–500 Gil in Shop Sanity) and Band 2–4/rare gear as `useful` (500–4,000 Gil), plus tight-pool sampling when `shop_sanity` is off.
  - Added `500 Gil`, `1,000 Gil`, `2,500 Gil`, and `5,000 Gil` filler packs (`192001..192004`) delivered directly to `party.gil` in `APReceiver`, with a Shop Sanity `item_rule` keeping local Gil packs out of shop slots.
- **Debug Hotkey Cleanup**:
  - Removed the `F9` debug hotkey in `APBootstrap.CheckDebugHotkey()` that granted `Gizamaluke Bell` / `Protection Bell`.
- **Alexandria Steeple Hippaul's Treasure Card Checks (`BUG-042`)**:
  - Mapped the 3 Disc 1 `Map 115` `Vivi [16]` cards (`Ironite Card` `19115016`, `Goblin Card` `119115016`, `Fang Card` `219115016`) and 2 Disc 3 `Map 1865` `Zidane [24]` cards (`Shiva Card` `20865024`, `Ramuh Card` `120865024`) under `"cards"` (`575 -> 580` coded field checks, `507 -> 512` open field slots), with `Map 1865` SID `24`/`25` shared-flag aliases in `APLocationMapper.cs`.
- **Randomized `Mayor's Key` & Dali Windmill Logic (`BUG-041`)**:
  - Added `"Mayor's Key"` (`190284`, `game_id=284`) as a progression item in `world/items.py` and `FFIXWorld.item_name_groups["Key Items"]`, updated slot `28` display/help text in `APEntranceManager.cs` from legacy `"Alexandria Kingdom Pass"` to `"Mayor's Key"`, and gated both Dali Windmill back-room checks (`Map 358`: `30000 Gil` chest and `Burman Coffee`) behind `"Mayor's Key"` in `world/rules.py`.
- **Missing `PC` Pickup Locations (`BUG-041`)**:
  - Mapped 4 previously skipped `PC` field checks in `world/locations.py` and `client/APLocationMapper.cs` (`564 -> 568` coded field checks, `505 -> 509` open field slots):
    - `Dali/Mayor’s House (Map 353) - Zidane [16] (Mayor’s Key)` (`19353016`, `Dali (Disc 4)`)
    - `Dali/Windmill 1F (Map 356) - Zidane [16] (Aries)` (`19356016`, `Dali (Disc 1)`)
    - `Dali/Windmill (Map 358) - Zidane [12] (Burman Coffee)` (`19358012`, `Dali (Disc 4)`)
    - `Treno/Gate (Map 908) - Dagger [16] (Gemini)` (`19908016`, `Treno (Disc 2)`, with Disc 3 `Map 1908` runtime alias sharing `VARL_GenBool_7568`).
- **Side Quest Toggles, Frog Milestones, Rules & YAML Sync**:
  - Mapped all 7 missing Qu's Marsh Frog Catching milestone rewards (`2, 5, 9, 15, 23, 33, 45` frogs -> `Ore`, `Ether`, `Silk Robe`, `Elixir`, `Silver Fork`, `Bistro Fork`, `Battle Boots`) on `Map 656` with `Maps 657..659` runtime aliases (`568 -> 575` coded field checks).
  - Added 8 default-OFF side quest options (`jump_rope_side_quest`, `hippaul_racing_side_quest`, `frog_catching_side_quest`, `stiltzkin_side_quest`, `excalibur_side_quest`, `rank_s_side_quest`, `excalibur_ii_side_quest`, `card_tournament_side_quest`); disabled side quests are excluded and pre-filled with filler items.
  - Gated the 4 Treno Weapon Shop beast drops (`Map 910/1910/1916/1917`) behind `superboss_checks` (default OFF) and permanently excluded Doctor Tot's missable `< 5 cards` handouts (`Map 1914`) into filler.
  - Added logic rules requiring `Unlock Quina` for all 8 Frog Catching rewards, all 7 prior Stiltzkin stops (`Burmecia`, `Cleyra`, `Fossil Roo`, `Conde Petie`, `Alexandria (Disc 3)`, `Oeilvert`, `Terra`) for Stiltzkin's Disc 4 `Ribbon`, `Treno (Disc 3)` (`Magical Fingertip`) for Daguerreo `Excalibur`, and Sky Chocobo + Airship for `Rank S Medal`.
  - Synced FF9_Player.yaml 1:1 with `FFIXOptions` (added `all_passes`, `disabled_areas`, `starting_level`, `starting_gil`, `chocobo_side_quest`, `protect_ring_side_quest`, and the 8 new side quest toggles set to `false`; removed stale `shuffle_key_items`).

## 0.9.0 (2026-11-26)
- **New Option (`protect_ring_side_quest`)**:
  - Added the `Protect Ring Side Quest` toggle (default OFF); when disabled, `Lindblum/Hideout (Map 2112) - ChestA [10] (Protect Ring)` is excluded and pre-filled with a filler item.
- **Boss & Scaling Balance**:
  - Moved **Zaghnol** (`Lindblum (Disc 1)`) from `boss_sanity` (`42 -> 41` story bosses) to optional `superboss_checks` (`8 -> 9` optional/superbosses).
  - Softened early/mid-game scaling curve (`tier ** 0.85` -> `tier ** 1.60` in `world/__init__.py`) and added recruited-party-size HP/ATK scaling (`1 -> 0.60× HP / 0.85× ATK` up to `4 -> 1.00×`) in `APEnemyScalingManager` (`BUG-040`).
- **Playthrough Softlock & Progression Fixes**:
  - Fixed `compute_region_accessibility()` checking `loc.code` instead of `loc.address`, which had caused real Archipelago seeds to collapse all `region_spheres` to `0` when computing `region_tiers` and `region_target_levels` (`BUG-039`).
  - Fixed the Festival of the Hunt timer being wiped by Alexandria Disc 2's cleanup guard, and fast-forwarded `TimerUI` to `04:29` on entering `Map 559` so Zaghnol spawns immediately without a 7.5-minute wait (`BUG-037`).
  - Fixed the Hill of Despair (`Map 2928`) pre-Necron cutscene softlock when entering with fewer than 4 party members (`BUG-038`).
  - Fixed Mount Gulug `Map 2362` softlock when entering with fewer than 4 party members by routing `2361 -> 2362` directly to `Map 2363` (entrance `80`) until Meltigemini is defeated (`BUG-029`).
  - Fixed Dali Disc 4 windmill not stopping on `Map 357` by changing Dali's second era `ScenarioCounter` to `7200` (`BUG-030`).
  - Fixed Alexandria Disc 2 escape timer Game Overs across `Maps 1200..1227` by refreshing the timer above `300s` in `OnGameLoopUpdate` (`BUG-031`).
  - Fixed Alexandria Disc 3 Eiko sequence loop on `Map 1806` by stopping `ShouldPreserveActiveEraScenarioOnMapChange` from pinning `6000 <= SC < 8000` (`BUG-032`).
  - Fixed Ipsen's Castle `Map 2510` mirror progression so collecting all 4 suppressed mirrors (`278..281`) advances `ScenarioCounter` to `10530` for Taharka (`BUG-033`).
- **Location Pool & Duplicate Cleanup**:
  - Removed inaccessible Desert Palace Kuja's Room check (`2209003`), added missing `PC0` checks `I. Castle/Sword Room (Map 2513) - Zidane [12] (Ancient Aroma)` and `Daguerreo/Entrance (Map 2800) - Zidane [27] (Capricorn)`, and consolidated Daguerreo `Map 2803` debate cards (`Item_569`/`Item_570`) (`BUG-035`, `BUG-036`).
  - Deduplicated 66 shared-`VARL_GenBool` field checks across Alexandria, Cleyra, Black Mage Village, Treno, Pinnacle Rocks, Bohden Gate, Memoria, and Chocobo's Paradise (`630 -> 564` coded field checks, `571 -> 505` open slots) with canonical runtime aliases in `APLocationMapper` (`BUG-034`).
- **QoL & Inventory**:
  - Reduced starting Gysahl Greens from `99` to `50` and capped Chocobo upgrade auto-stock top-ups at `50` (`BUG-036`).

## 0.8.0 (2026-11-25)
- **New Field & Cutscene Checks**:
  - Mapped `Iifa Tree/Outer Seal (Map 1650) - Eiko [PC6] (Ruby)` (`1650006`) and `Iifa Tree/Eidolon Moun (Map 1656) - Dagger [PC2] (Aquamarine)` (`1656002`), and added `Aquamarine` (`game_id=226`) to the Archipelago item pool.
  - Mapped `Mdn. Sari/Secret Room (Map 1608) - Eiko [PC6] (Memory Earring)` (`1608006`), preventing vanilla key item `258` from slipping through and colliding with custom Key Item slot `2` (`Cargo Ship Ticket`).
- **Fossil Roo Boss Fix**:
  - Fixed **Lani** not spawning on Fossil Roo/Passage (`Map 1424`) by clearing prematurely-set `VARL_GenBool_3243` (`gEventGlobal[405]` bit 3) on map entry when Lani has not yet been defeated (`Detour_SetNextMap` + `APBossManager` victory tracking).
- **World Map Return Stability**:
  - Fixed World Map post-restore yank-backs when walking away from Lindblum and Iifa Tree by gating `ShouldResnapPostRestoreDrift` / `LogPostRestoreDrift` on sudden single-frame teleport jumps (`> 8` units/frame), disarming the guard once the player smoothly walks away, and capping consecutive re-snaps at 3.
  - Fixed Esto Gaza return / Lost Continent spawn coordinates to verified walkable terrain `(400.4, 4.5, -238.0)` and preserved on-foot breadcrumb trails in `CaptureEstoGazaWorldEntryState()`, eliminating the 4.5-second `w_movementChrFixBug` teleport tug-of-war and Hilda Garde 3 landing-spot trap.
- **HUD Polish**:
  - Removed the redundant yellow `"Checked: <location>!"` notification toast from `APLocationInterceptor.TriggerExplicitCheck`.

## 0.7.5 (2026-11-25)
- **Mognet Side Quest (`mognet_side_quest`)**:
  - Added the `mognet_side_quest` option, `Kupo Nut` / `Superslick` progression items, Disc 4 Mognet flag handling, and deterministic repeat Kupo Nut turn-in resolution at Gizamaluke's Grotto (`Map 706`).
- **In-Battle Enemy HELP Stats**:
  - Added enemy Name, Level, and adjusted HP/MP (accounting for the enemy scaling 10k buffer) to the in-battle target `HELP` display (`BattleHUD.SetTargetHelp` / `UpdateTargetStates`).
- **Location Cleanup & New Madain Sari Check**:
  - Mapped `Mdn. Sari/Open Area (Map 1601) - Zidane [PC0] (Libra)` (`1601000`).
  - Deduplicated shared-flag locations across Madain Sari (`Map 1603` Chimomo & Disc 4 `1701..1707` -> `1601..1608`), Lindblum (`1303..2113` -> Disc 1 canonical checks), and Qu's Marsh (`657..659` -> `656` `Gastro Fork`) while keeping runtime alias resolution intact.
- **World Map & Client Stability**:
  - Added on-foot breadcrumb return trails, FPS-independent World Map settle guards (`ShouldReleaseWorldReturnSettle`), bounded Evil Forest/Cleyra triggers, Ship Bridge (`2850`/`2855`) safety, progressive pass single-count guards on Bridge New Game/Load, and `Protection Bell` help text fixes.
  - Separated `ff9.apworld` into its own standalone distribution artifact outside the mod zip.

## 0.7.0 (2026-11-24)
- **Boss Sanity & Optional Superboss Checks**:
  - Added `boss_sanity` (**42** Story Bosses) and `superboss_checks` (**8** Optional/Superbosses: Tantarian, Hades, Ozma, Quale, and the 4 Treno Weapon Shop beasts) hooked into `FF9.btl_sys.ManageBattleEnd` (`APBossManager`).
  - Includes multi-wave & variant deduplication (`Prison Cage`, `Red Dragon x2`, `Ozma`), scripted-end battle result filtering (`Interruption` / `EnemyFlee`), `Nova Dragon` (`Map 2756 -> 2900`), and South Gate `BW3 Rematch` routing (`Map 812 -> 811`).
- **Stellazzio Side Quest (`stellazzio_side_quest`)**:
  - Added all 13 Stellazzio coin progression items, Queen Stella turn-in reward thresholds (`Treno`), and Quan's Cave `Ophiuchus`.
- **Bug Fixes & Location Fixes**:
  - Fixed `Error Env Play() Slot=1` debug popups (`BUG-011`), Alexandria Disc 1 exit placement drift (`BUG-014`), Blue Narciss visibility while riding a Chocobo (`BUG-015`), 4-bell Gizamaluke Cavern tracking (`702`/`703`/`704`), and Misty Era Arch aliasing (`850..852 -> 854..856`).

## 0.6.0 (2026-11-23)
- **Enemy Difficulty & Shop Scaling**:
  - Added `scale_enemies` (World Map party-average scaling + sphere-weighted Dungeon/City scaling computed at seed generation) and `world_map_boss_scaling` (`Grand Dragon` & `Yan`).
  - Added `scale_shops` (`APShopScalingManager` + `ShopUI.InitializeData` hook).
- **Shop Sanity (`shop_sanity` & `starting_gil`)**:
  - Randomized all 21 reachable Equipment Shops & Mogshops (**515** one-time checks) with classification-based hybrid pricing and full multiworld item display.
- **Era Splits, Logic & Bug Fixes**:
  - Split multi-era cities (`Alexandria`, `Lindblum`, `Dali`, `Treno`, `Black Mage Village`) into progressive era passes and sub-regions, replaced `Awaken Chocobo` reachability with a locked `Choco Awakened` event item, and gated Terra behind `Shimmering Pearl`.
  - Added Title Screen load lock until Archipelago sync completes, fixed Blue Narciss harbor gating (`2403`/`2173`) and transport state restoration (`BUG-017`), and fixed non-Mist starting zone World Map wrap/settle placement (`BUG-018`).

## 0.3.0
- Restored Cleyra trunk on the World Map (`Place Cleyra [Condition=true]`, sandstorm disabled) with `Cleyra Pass` gate enforcement, `ScenarioCounter = 4100` entry, and safe World Map 9003 return.
- Added `GetDungeonEntryScenarioCounter(int targetMapNo)` to automatically set appropriate story `ScenarioCounter` values when entering single-era story dungeons (Gizamaluke, Burmecia, South Gate, Cleyra, Pinnacle Rocks, Fossil Roo, Conde Petie, Iifa Tree, Desert Palace, Oeilvert, Esto Gaza / Mount Gulug, Ipsen's Castle, Earth Shrine, Terra / Bran Bal / Pandemonium) while preserving progression mid-dungeon and restoring `>= 11090` on exit.

## 0.1.0
- Evil Forest enterable from the World Map on foot (starts at the crash sequence, Map 201 / scenario 1900); exits back to the World Map outside the forest.
- Alexandria Disc 1 escape no longer crashes into Evil Forest; `F8` returns you outside Alexandria on foot with the Invincible preserved.
- Install scripts and `ff9.apworld` launcher fix (`client.py` included).
