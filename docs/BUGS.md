# Final Fantasy IX Archipelago - Bug Tracker
This document tracks known bugs, regressions, and resolved issues for the Final Fantasy IX Archipelago Multiworld Randomizer.

---

## Bug Report Template

When adding a new bug, copy and fill out this template:

```markdown
### [BUG-XXX] Short Title
- **Status**: Open / Investigating / In Progress / Resolved
- **Severity**: Critical (Crash/Softlock) / High (Progression Block) / Medium (Gameplay Glitch) / Low (Cosmetic/Minor)
- **Component**: Client / Patcher / apworld / Launcher / In-game Logic
- **Date Reported**: YYYY-MM-DD
- **Description**: Detailed description of what occurred.
- **Steps to Reproduce**:
  1. Step 1
  2. Step 2
  3. Step 3
- **Expected Behavior**: What should have happened.
- **Actual Behavior**: What actually happened.
- **Notes / Log Output**: Any relevant lines from Archipelago.log, Memoria.log, or output_log.txt.
- **Resolution**: (Leave blank until fixed)
```

---

## Active & Open Bugs

_None currently open._

---

## Resolved Bugs

### [BUG-072] Reloading After a Boss Wipe Silently Skipped the Next Boss Check & Goal Credit
- **Discovered:** Full-run log audit (`Archipelago_08591953533684979238.log`: wiping to Ozma `Battle 211` `btl_result=6`, reloading `Autosave_ap.json`, then beating Ozma `L3451–L3460` without any `[APBossManager]` log or battle reward multipliers)
- **Details:** `APBossManager.OnBattleEndInternal()` deduplicated `ManageBattleEnd` calls solely by `(_lastHandledBattleNo, _lastHandledBattleId)` and `APSaveManager.OnLoad()` / `OnNewGame()` never cleared those cached fields. Because reloading an autosave/manual save restores FF9's `party.battle_no` counter to the exact pre-wipe value, immediately retrying and defeating the same boss hit the duplicate early-return, skipping boss/superboss checks, `APGoalManager.CheckBattleEnd()`, and `ApplyBattleRewardMultipliersIfNeeded()`. Added `APBossManager.TryClaimBattleEnd(battleNo, battleId, btlResult)` (keying deduplication on `btlResult` as well) and `APBossManager.ClearLastHandledBattle()`, called from `APSaveManager.OnLoad()` and `OnNewGame()`.

### [BUG-071] Optional Superbosses (Quale, Tantarian, etc.) Downscaled to Early-Region Levels
- **Discovered:** Full-run log audit (`Archipelago_08591953533684979238.log`: Quale `Lv 76 -> 5`, Tantarian `Lv 41 -> 17`)
- **Details:** `APEnemyScalingManager.ResolveBattleTargetLevel()` scaled optional dungeon superbosses strictly by their enclosing region's sphere target level, crushing `Quale` (`Battle 330`, `Map 656`) down to `Lachenta Wetlands` Lv `5` (`HP 65,535 -> 4,621`) and `Tantarian` (`Battle 930`, `Map 1216`) down to `Alexandria (Disc 2)` Lv `17`. Added `APEnemyScalingManager.TryGetSuperbossScalingFloor()` to enforce minimum floors and party offsets when dungeon scaling is active (`Tantarian 930`: `max(35, avg+5)`, `Behemoth 339`: `max(45, avg+5)`, `Quale 330`: `max(55, avg+10)`, `Hades 191`: `max(65, avg+15)`, `Ozma 211/57`: `max(70, avg+20)`), while preserving `all_passes=1` vanilla behavior.

### [BUG-070] Gargan Roo (`Maps 954–957`) Bosses Scaled Against `Fossil Roo` Instead of Treno / Alexandria Disc 2
- **Discovered:** Full-run log audit (`Archipelago_08591953533684979238.log`: Ralvurahva `Map 954` & Ralvuimago `Map 955` scaled to Lv `32` vs Lv `17` for Treno/Alexandria Disc 2)
- **Details:** `FF9RegionMap.ResolveRegionForFieldMap()` grouped `Maps 954–957` under `"Fossil Roo"` even though `Map 954` (`Ralvurahva`) belongs to the Treno Disc 2 Gargan Roo run and `Maps 955–957` (`Ralvuimago` & escape) belong to Alexandria Disc 2. Moved `954` into `"Treno (Disc 2)"` and `955–957` into `"Alexandria (Disc 2)"` while keeping `1400–1425` in `"Fossil Roo"`.

### [BUG-069] Hippaul Racing Lv 80 Athlete Queen Blocked by `Progressive Treno Crest` Key Item `283` Collision
- **Discovered:** Live playthrough testing (Hippaul at Level 82 on `Map 1850`, Athlete Queen not awarded) & `ff9_all_field_scripts.txt` (`Map 1850` `Hippolady_SpeakBTN`)
- **Details:** `Map 1850` (`Alexandria/Main Street`) gates Hippolady's Level 80 `Athlete Queen` reward on `(Minigame_HippaulLevel >= 80) && (GetItemCount(283) == 0)` before calling `AddItem(283, 1)`. Because Archipelago maps `Progressive Treno Crest` (`190283`) to the same FF9 Key Item ID (`283`), owning `Progressive Treno Crest` set bit `283` in FF9 inventory, causing Hippolady to skip awarding `Athlete Queen`. Added `APReceiver.SyncAthleteQueenInventoryForMap()` (mirroring `SyncLindblumPotionInventoryForMap`) to mask bit `283` on `Map 1850` until `AthleteQueenLocationId` (`19000000 + 701850007`) is checked, keep bit `283` set on `Map 1850` afterward, and restore `Progressive Treno Crest` ownership on all other maps/World Map, hooked across `APEntranceManager` transitions, `APReceiver.DeliverItem`, and `APLocationInterceptor.TryRecordAndDispatchLocation`.

### [BUG-068] Chocobo Upgrade Softlock During Chocobo Hot & Cold Minigame
- **Discovered:** Live playthrough testing & `ff9_all_field_scripts.txt` (`Maps 2950, 2951, 2952, 2953`)
- **Details:** Receiving a `Progressive Chocobo` upgrade while playing Chocobo Hot & Cold (`General_FieldEntrance == 2` on `Map 2950`/`2951`/`2952`) immediately overwrote `gEventGlobal[191]` (`Chocobo_ChocoColor`). Because `Main_Init` only initializes the single Chocobo actor matching `Chocobo_ChocoColor` on map load, changing `gEventGlobal[191]` mid-round caused `RunScriptSync` / `PretendToBe` / `GetEntryPos*` to target an uninitialized actor and softlock indefinitely. In addition, `APChocoboManager.CheckIsOnWorldMapInternal()` checked only `wldMapNo != 0` (which FF9 retains on field maps), allowing `APChocoboManager.Update()` to mutate `gEventGlobal[191]` inside field maps too. Added `APReceiver.IsFieldContextSafeForDelivery()` to pause inbound item delivery during active Hot & Cold (`General_FieldEntrance == 2` on `2950..2952`), fixed `CheckIsOnWorldMapInternal()` to require `FF9StateSystem.Instance.mode == 3`, deferred `gEventGlobal[191]` writes while on color-sensitive Chocobo field maps (`2950..2953`), and added `APChocoboManager.SyncChocoboColorBeforeMapLoad()` across map transitions so deferred upgrades apply cleanly on the next round or map exit.

### [BUG-057] World Map Spawn / Return Can Place Player Inside Airship
- **Status**: Resolved
- **Severity**: High (Progression Block)
- **Component**: Client (`APEntranceManager.WorldExit.cs`, `APSpawnManager.cs`)
- **Date Reported**: 2026-12-01
- **Description**: During the first full LIVE playthrough (seed `72481799221722400439`, `Hollow` & `Camp4r`), the player could sometimes spawn inside the airship on the World Map, causing movement/boarding/exit problems.
- **Resolution**: Confirmed solved.

### [BUG-016] Dali Field Graphical Structure Glitch
- **Status**: Resolved
- **Severity**: Low (Cosmetic/Minor)
- **Component**: Client / Field State (`APEntranceManager.cs`)
- **Date Reported**: 2026-11-17
- **Description**: A giant wooden structure/graphical glitch covered part of the screen on the Dali field during Disc 1 Dali progression.
- **Resolution**: Confirmed solved.

### [BUG-013] Ipsen's Castle End-of-Dungeon Cutscene Loop
- **Status**: Resolved
- **Severity**: Medium (Gameplay Glitch)
- **Component**: Client (`APEntranceManager.cs`)
- **Date Reported**: 2026-11-17
- **Description**: At the end of Ipsen's Castle, after rescuing Amarant, the cutscene teleported the player back to the Ipsen's Castle boss room instead of exiting cleanly back to the entrance or World Map.
- **Resolution**: Confirmed solved.

### [BUG-067] Leaving Terra Places Player on Foot Atop Shimmering Island Mountain Instead of Airship
- **Discovered:** Live playthrough #2 (`Archipelago_45428811750227883183.log`)
- **Details:** Reloading a save inside Terra cleared the in-memory `_terra` session (`_terra.PreTransport = 0`, `_terra.HasSavedWorldPos = false`), even though `gEventGlobal[190]` still held `9` (`Invincible`). When leaving Terra (`2652 -> 2753 -> World Map 9008`), `PrepareExitFieldToWorldState()` and `ResolveWorldMapExit()` resolved transport strictly from `_terra.PreTransport` (`0`), overwriting `gEventGlobal[190]` from `9 -> 0` and spawning Zidane on foot (`obj12_WM`) at `DefaultTerraWorldAbsPos` (`y = 9.7` after gravity) atop the Shimmering Island crater beside the hovering Invincible. Added `APEntranceManager.ResolveAerialDungeonReturnTransport()`, updated `ResolveRestoredWorldReturnAbsPos()` to lift `savedTransport == 0` when restored into a flying vehicle, and updated `PrepareExitFieldToWorldState()`, `ResolveWorldMapExit()`, and `UpdateWorldReturnPosition()` (`_terra` & `_memoria`) to preserve current/saved flying transports or fall back to the map's flying vehicle (`9` on `9008`, `8` on `9007`, `6` on `9003`) at hover altitude.

### [BUG-066] Pandemonium Abadon (Battle 160) Softlock on Zidane Entrance & Gauntlet Orphaned Units
- **Discovered:** Live playthrough #2 (`Archipelago_45428811750227883183.log`), `enemy_scripts.txt` (`Battle 155/160/163/303`), & Memoria IL (`btl_scrp.CheckForExpectedCharacters`, `btl_scrp.GetHackedSerialNumber`)
- **Details:** In `Battle 160` (Abadon), keeping Memoria's `CheckForExpectedCharacters` enabled caused `GetHackedSerialNumber` to spoof `Steiner` in Slot 2 as `Quina` whenever `Quina` was unrecruited (while keeping `Garnet` in Slot 1 unspoofed because `Steiner` was in the party). That erased `VAR_GlobUInt16_30` (Steiner = `0`), so on Turn 3 Abadon's `Main_Loop` disabled ATB (`RunBattleCode(32, 0)`), restored Zidane, skipped the `if (#(SV_PlayerTeam & VAR_GlobUInt16_30))` block that contains `RunBattleCode(35, 0)` (Enable ATB), and permanently softlocked. The same ATB lock also occurred if Zidane fought Abadon without Steiner in any slot. In addition, auditing all Pandemonium gauntlet fights showed `Amdusias` (`Battle 155`) left Amarant removed if Zidane was absent even with Freya present, and `Shell Dragon` (`Battle 163`) left Garnet removed whenever Zidane was absent. Suppressed `CheckForExpectedCharacters` spoofing for `Battle 160` in `ShouldSuppressBattleCharacterSpoofForBattle`, added `ShouldRecoverAbadonStalledAtb()` in `EnsureYouAreNotAloneBattleUnitsVisible` to call `btl_scrp.SetBattleData(35u, 0)` when `btl_phase == 1` stalls after Zidane enters without Steiner, expanded `ShouldRestoreOrphanedAmdusiasAmarant` to cover `!hasZidane`, and added `ShouldRestoreOrphanedShellDragonGarnet` + shared `RestoreBattleUnitPresence()`.

### [BUG-065] Party Swap (`F11` / `PartySettingUI`) Not Working
- **Discovered:** Live playthrough #1 (`72481799221722400439`) & IL inspection (`EventService.OpenPartyMenu`, `PartySettingUI.OnKeyCancel`)
- **Details:** `APHotkeys.OpenPartyMenuInternal()` called `ui.ChangeUIState((UIManager.UIState)16)` directly without closing dialogs or hiding the active `FieldHUD`/`WorldHUD` (unlike `EventService.OpenPartyMenu`), `APPartyManager.Detour_FF9Play_SetParty` updated `ff9.party.member` on `PartySettingUI.OnKeyCancel` without updating `SavedParty`, and `APBootstrap.OnGameLoopUpdate` could invoke `EnforceCleanPartyState()` before `RecordPlayerParty(force: true)` / `RefreshEnginePartyUID()`, reverting swaps back to the previous party. Updated `OpenPartyMenuInternal()` to guard `FieldHUD`/`WorldHUD` and call `EventService.OpenPartyMenu(info)`, updated `Detour_FF9Play_SetParty` and `EnforceCleanPartyState` to respect `IsInPartyMenu()` and sync `SavedParty`, and updated `OnGameLoopUpdate` to defer `EnforceCleanPartyState()` until after exiting `PartySetting` and recording/refreshing the party.

### [BUG-064] Taharka Not Spawning in Ipsen's Castle (`Map 2510`) When Mirrors Are Missing (Camp4r Only)
- **Discovered:** Live playthrough #1 (`72481799221722400439`, Camp4r) & `ff9_all_field_scripts.txt` (`Map 2510` `Main_Init`, `Region15_Range`, `Zidane_38`)
- **Details:** `Map 2510` `Main_Init` spawns the 4 wall mirrors only when `GetItemCount(278..281) == 0`. Players arriving in Ipsen's Castle while already holding all 4 AP passes mapped to IDs `278..281` (`Gulug Crest`, `Esto Gaza Pass`, `Ipsen Mirror`, `Daguerreo Token`) spawned 0 wall mirrors, so `OnIpsenMirrorPickedUp` never fired to advance `ScenarioCounter` (`10520 -> 10530`) for `Region15_Range -> Zidane_38` (Taharka). Added `APEntranceManager.ShouldPollAdvanceIpsenMural` / `EnsureIpsenMuralTaharkaReady()` polled from `APBootstrap.OnGameLoopUpdate()` once `ee.GetUserControl()` is active (after `Main_Init` has initialized Taharka).

### [BUG-063] Treno Weapon Shop Beast — Griffin (`Battle 342`) Did Not Track
- **Discovered:** Live playthrough #1 (`72481799221722400439`) & `APBossManager.OnBattleEndInternal`
- **Details:** `APBossManager.OnBattleEndInternal` deduplicated battles using `ReferenceEquals(btlsys.btl_scene, _lastHandledScene)`, which could skip repeated/reused battle scenes across consecutive battles, and `Map 910` (`Main_12`) skips `AddItem(557, 1)` (`19910000`) when holding 100 Tetra Master cards. Replaced scene-reference deduplication with `(battleNo, battleId)` deduplication and `ResolveBattleId(battleMapIndex, btlMapNo)` fallback, added Treno beast diagnostic logging, and explicitly credited `19910000L` on Griffin (`Battle 342`) victory when `randomize_cards` is enabled.

### [BUG-062] Vaccine (`Item 246`) Missing From Item Shops
- **Discovered:** Live playthrough #1 (`72481799221722400439`) & `APShopScalingManager.cs`
- **Details:** `GetTieredConsumables(tier)` gated `246` (`Vaccine`) behind `tier >= 0.35`, and `ConsumableOnly` (`ShopCategory.ConsumableOnly`) `BuildCappedShopInventory` only guaranteed `Potion` (`236`) and `Phoenix Down` (`240`). Moved `246` (`Vaccine`) into the base tier of `GetTieredConsumables` and added `246` to `ConsumableOnly` `essentials` (`{ 236, 240, 246 }`, threshold `>= 3`).

### [BUG-061] Terra Boss Kuja (`Battle 891`) Skipped After Defeating Garland (`Battle 890`)
- **Discovered:** Live playthrough #1 (`72481799221722400439`) & `ff9_all_field_scripts.txt` (`Map 2715`, `Map 2055`, `Map 2716`)
- **Details:** After Garland (`Battle 890`), `Map 2715` (`Pand./Event`) transitions briefly into `Map 2055` (`Invincible/Garland`) before continuing into `Map 2716` (`Pand./Event`) for Kuja (`Battle 891`). `GetFieldRegionBucket(2055)` mapped `2000..2099` to `"Alexandria"`, causing `ShouldInterceptCrossRegionStoryWarp` to intercept `2715 -> 2055` and exit Terra prematurely. Exempted `(2715 -> 2055)` and `(2055 -> 2716)` in `APEntranceManager.ShouldInterceptCrossRegionStoryWarp`.

### [BUG-060] Lindblum Disc 2 Dragon's Gate Mogshop (`Map 1352` / `Shop 7`) Skipped by Early Zone-Out
- **Discovered:** Live playthrough #1 (`72481799221722400439`) & `ff9_all_field_scripts.txt` (`Map 1307`, `Map 1660`, `Map 1363`, `Map 1370`, `Map 1352`)
- **Details:** Talking to `Lindblum_ManA` on `Map 1307` hops through `Map 1660` (`Brahne's Fleet/Event`) into `Map 1363 -> 1370 -> 1353 -> 1352` (`L. Castle/Dragon's Gate` + `Shop 7`). `GetFieldRegionBucket` mapped `1660` to `"Iifa Tree"` and omitted `1361..1370` from `"Lindblum"`, causing `ShouldInterceptCrossRegionStoryWarp` to eject players to the World Map immediately on `"Ready"`. Expanded Lindblum ranges to `1300..1375` in `GetFieldRegionBucket` and `FF9RegionMap.GetZoneForMapId`, and exempted `1300..1375 <-> 1660` in `ShouldInterceptCrossRegionStoryWarp`.

### [BUG-059] Unmapped Item ID `271` in Logs
- **Discovered:** Live playthrough #1 (`72481799221722400439`) & `ff9_all_field_scripts.txt` (`Map 757` line `343832`)
- **Details:** The only vanilla `AddItem(271, 1)` call is `Burmecia/Residence (Map 757) - Zidane [PC0] (Protection Bell)` ("Check under the bed"), which `parse_field_chests.py` had skipped because its entry was `#HW newentry PC0`. Registered `"Burmecia/Residence (Map 757) - Zidane [PC0] (Protection Bell)"` (`19757000`, `"Burmecia"`, `"important_key_items"`, `defaultItemId = 271`) in `world/locations.py` and `APLocationMapper.Data.cs`.

### [BUG-058] Disabled Randomization Categories Still Intercepted Instead of Staying Vanilla
- **Discovered:** Live playthrough #1 (`72481799221722400439`) & `APLocationInterceptor.cs`
- **Details:** Tagged every `RegisterLocation(...)` call in `APLocationMapper.Data.cs` with its canonical `itemType` (`important_key_items`, `items`, `chests`, `hidden_chests`, `cards`, `gil_rewards`) verified 1:1 in `test_locations_and_parity.py`, added `APLocationInterceptor.SyncFromSlotData` (invoked from `APClientManager.Connect` and `NotifyBridgeConnected`), and made `TryRecordAndDispatchLocation` / `IsPrologueOrStartingItem` skip disabled categories so vanilla items/cards/gil pass through natively (while `IsReservedArchipelagoKeyItemId` still guards AP key IDs `256..266, 270..288`).

### [BUG-012] Airship Landing Movement Clipping
- **Discovered:** User playthrough report & `world_map_scripts.txt` (`Code2_Loop` / `Code3_Loop` / `World_*_Range`)
- **Details:** `APEngineTracer.CheckUserControlInternal()` (the Cecil detour for `ff9.GetUserControl()`) returned `true` whenever no pause menu or dialogue window was open, overriding `EventEngine.SetUserControl(false)` (`DisableMove()`) during Chocobo, Blue Narciss, Hilda Garde 3, and Invincible mount/dismount/takeoff/landing animations. Added `APEngineTracer.HasActiveWorldMapScriptLock()` (checking `mapvars[30, 32, 35, 37, 41]`) and `APEngineTracer.ShouldGrantWorldUserControl()` with a `1.5s` (`WorldControlLockGraceSeconds`) grace window so World Map vehicle/action locks are honored while preserving the anti-softlock fallback, plus defensive `mapvars[37]`/`[41]` cleanup in `ForceUnfreezeInternal()`, `EnforceVehicleAccessOnWorldMapInternal()`, and `APChocoboManager.DismountNative()`.

### [BUG-056] Lindblum Disc 3 Cid-Frog Potion Sequence & Key-Item Collisions
- **Discovered:** User playthrough report & `ff9_all_field_scripts.txt` (`Maps 2100, 2107, 2111, 2114, 2150, 2152`)
- **Details:** `Lindblum` only offered Disc 1 (`3110`), Disc 2 (`5598`), and Disc 4 (`11090`), leaving the Disc 3 Cid-frog potion sequence (`ScenarioCounter = 9320`) unreachable and missing `Strange Potion` (`Map 2111`) and `Unusual Potion` (`Map 2114`) alongside `Beautiful Potion` (`Map 2107`). Furthermore, key items `274/275/276` collide with AP's `Progressive Black Mage Pass`, `Madain Sari Pass`, and `Iifa Tree Spores`, while `Map 2100`/`2152` lock exits when `SC < 9400`. Added `"Disc 3: Cid's Potion Quest"` (`Map 2100, SC=9320`) under the 3rd `Progressive Lindblum Pass`, registered `Map 2111` (`2111010`) and `Map 2114` (`2114013`) in `world/locations.py` and `APLocationMapper.Data.cs`, added `ApplyDisc3LindblumGateState()` to keep gate exits open at `9400`, and added `APReceiver.SyncLindblumPotionInventoryForMap()` to isolate key items `274..276` inside the quest and restore AP passes afterward.

### [BUG-055] Pandemonium Shell Dragon Unkillable +10,000 HP Phantom Cutscene Buffer
- **Discovered:** User playthrough report (`Archipelago_05897922076272311034.log`, `Battle 163`) & `enemy_scripts.txt` (`Battles 155, 160, 163`)
- **Details:** Shell Dragon (`163`), Amdusias (`155`), and Abadon (`160`) carry a `+10,000` death-threshold HP buffer cleared only when specific cutscene characters (`Garnet` for `163`, `Freya+Amarant` for `155`, `Zidane` for `160`) trigger their mid-fight script phase. Without `Garnet` in `163`, Shell Dragon could drop below `10,000` HP without dying or ending the fight. Added `APEnemyScalingManager.IsTenThousandHpBufferActiveForParty()` to strip the `+10,000` HP buffer and `enemy.info.flags & 4` from both battle scaling and `TargetHelpUI` whenever the required cutscene characters are absent, while keeping normal level/stat scaling intact.

### [BUG-054] Pandemonium Amdusias (`Battle 155`) Missing Zidane in Party
- **Discovered:** User playthrough report (`Archipelago_05897922076272311034.log`) & `enemy_scripts.txt`
- **Details:** `btl_scrp.CheckForExpectedCharacters` hid Zidane at the start of Amdusias (`155`) and Shell Dragon (`163`) when party slot arrangements differed from vanilla cutscene expectations. Added `155` and `163` to `APPartyManager.ShouldSuppressBattleCharacterSpoofForBattle()` (intentionally keeping Abadon `160` enabled because its `Main_Loop` gates `RunBattleCode(35, 0)` Enable ATB on Steiner) and added `ShouldRestoreOrphanedAmdusiasAmarant()` for `155` when Amarant spawns without Freya. Also added a 2-party-member requirement to Terra access (`world/rules.py` and `APEntranceManager.HasTerraAccess()`).

### [BUG-053] Ice Cavern North Exit (`Map 312`) World Map Softlock
- **Discovered:** User playthrough report (`Archipelago_05897922076272311034.log`)
- **Details:** Entering the Ice Cavern North exit (`Map 312`) trapped the player on the one-way overlook ledge with `F8` locked or stranded outside the pass gate. Gated `Map 312` behind `Ice Cavern Pass`, redirected World Map `312 -> 300` in `ResolveWorldMapDungeonRedirect()`, and removed `9011`/`311`/`312` from `ShouldUseNativeWorldExitPosition()` so exits return to the entry side.

### [BUG-052] Black Waltz 2 & 3 (`Dali` / `Cargo Ship`) Scaling Against Disc 4 Region
- **Discovered:** Log audit (`Archipelago_05897922076272311034.log`)
- **Details:** `FF9RegionMap.ResolveRegionForFieldMap()` mapped `450..454` to `"Dali (Disc 4)"` unconditionally and omitted `500..507` (Cargo Ship / BW3), causing Disc 1 Black Waltz 2 (`Map 454`) and Cargo Ship encounters to scale at Disc 4 sphere levels. Updated `450..454` to resolve by `scenarioCounter` (`>= 6000` -> `"Dali (Disc 4)"`, `< 6000` -> `"Dali (Disc 1)"`) and mapped `500..507` to `"Dali (Disc 1)"`.

### [BUG-051] FF9 AP Client Fails to Launch & `archipelago.ini` `Host = ws` Bug
- **Discovered:** User report (`Archipelago_05897922076272311034.log`)
- **Details:** Eagerly importing `CommonClient` in `world/_compat.py` during `worlds/__init__.py` discovery triggered a circular import of `worlds.network_data_package`, silently falling back to a mock `get_base_parser()` missing `--connect` (`AttributeError: 'Namespace' object has no attribute 'connect'`). Kept `CommonClient` / `NetUtils` imports lazy in `world/client.py` (catching only `ModuleNotFoundError`), and stripped `ws://` / `wss://` schemes and trailing `/` in `sync_archipelago_ini()` before `rsplit(":", 1)`.

### [BUG-050] Randomizer Marked Complete at Start of Necron Fight Instead of Battle End
- **Discovered:** User playthrough report & `ff9_all_field_scripts.txt` (`Map 2928`) / `enemy_scripts.txt` (`Battle 938`)
- **Details:** On `Hill of Despair (Map 2928)`, `Main_Loop` runs `Battle(1, 938)` and immediately executes `Field(2929)` on the same script tick to pre-stage the post-battle ending cutscene map (`SetNextMap(2929)`) before the Necron fight begins. `APEntranceManager.Detour_SetNextMap` and `FilterServiceEventsResult` called `APGoalManager.CheckFieldTransition(currentFldMap, mapNo)` on that pre-staged `2928 -> 2929` transition, marking the seed complete at the start of the Necron fight. Removed `CheckFieldTransition` from those pre-battle field hooks, added `APGoalManager.CheckBattleEnd(938, btlResult)` dispatched from `APBossManager.EvaluateAndDispatchBossBattle` (using `BossResultMode.Interruption`, accepting Victory `1`/`2` and Necron's scripted Interruption `5` while rejecting Defeat `3`/Escape `4`/Game Over `6`), expanded `IsEndingCutsceneMap` to `2929..2934`, and guarded `APGoalManager.UpdateInternal()`'s ending-map fallback with `!APBootstrap.IsActiveBattleMode()`.

### [BUG-049] Cleyra Tree Trunk Sandpit Ledge Chests (`Map 1005` `Magician Shoes` / `Silk Robe`) Blocked by `Setting_OptionalQuina` & Quina ATEs
- **Discovered:** User playthrough report & `ff9_all_field_scripts.txt` / `p0data7.bin` (`Map 1005`, `Map 1010`, `Map 1052`, `Map 1053`, `Map 1055`)
- **Details:** `Map 1005`'s isolated sandpit-ledge chests (`ChestA [3] Magician Shoes`, `VARL_GenBool_7334` = `gEventGlobal[916]` bit `6`; `ChestA [4] Silk Robe`, `VARL_GenBool_7333` = `gEventGlobal[916]` bit `5`) are only reachable via Quina's speak-triggered sandpit fall on `Map 1052` (`Cleyra/Sandpit` -> `Map 1010` -> `Map 1005`), which requires `General_ScenarioCounter < 4725 && VARL_GenUInt8_484 == 3 && VARL_GenBool_3884 == 0 && General_FieldEntrance == 801`. Because Archipelago skips Disc 1 Qu's Marsh recruitment (`Setting_OptionalQuina == 0`), `Map 1053` and `Map 1055` overwrite `VARL_GenUInt8_484 = 99`, disabling Quina's ATEs (`== 0`, `== 2`) and preventing Quina from spawning at `Map 1052`. Added `APEntranceManager.ApplyCleyraSandpitState` (called in `Detour_SetNextMap`) to set `gEventGlobal[484] = 3` and clear `VARL_GenBool_3884` (`gEventGlobal[485]` bit `4`) on `Map 1052` entry (`SC < 4725`) until both `Map 1005` ledge chests are claimed.

### [BUG-048] Treno Disc 3/4 Weapon Shop Beast Rewards (`15000 Gil`, Amdusias, Behemoth) & Endgame Auction House
- **Discovered:** User playthrough report & `ff9_all_field_scripts.txt` (`Map 1904`, `Map 1909`, `Map 1910`, `Map 1916`, `Map 1917`)
- **Details:** `APLocationInterceptor.Detour_AddGil` called `IsPrologueOrStartingItem(0)` which skipped mapped field `AddGil` checks whenever `EventEngine.autoStartEntriesDone` was `false` (such as post-battle `Main_Reinit -> Main_12` on `Map 1910` for `15000 Gil`). Meanwhile, Treno Disc 3/4 stayed pinned at `ScenarioCounter = 7200`, keeping `Map 1904`'s beast door locked on Catoblepas (`Map 1910`) instead of advancing to Amdusias (`Map 1916` at `SC >= 10400`) and Behemoth (`Map 1917` at `SC >= 11100`), and preventing Disc 4 Auction House stock on `Map 1909`. Updated `Detour_AddGil` to check `IsPrologueOrStartingItem(1000 + (int)amount)`, added progressive `ResolveTrenoMonsterDoorTransition` (`Map 1904 -> 1910 -> 1916 -> 1917` via `gEventGlobal[918]` defeat bits `0x04` / `0x02`), and promoted `Map 1909` to `SC = 11100` on entry.

### [BUG-047] Alexandria Disc 2 Escape Timer Game Over After Zorn & Thorn / Tower Climb
- **Discovered:** User playthrough report & `Archipelago_40284917022605115753.log` (`Map 1205` / `Map 1206`)
- **Details:** `ShouldRefreshAlexandriaDisc2Timer` waited until `ScenarioCounter >= 5050` (and `mode == 1`) before enabling `TimerUI`, so transitioning into `Map 1205` (`5080`) or `Map 1206` (`5070`) allowed `EventEngine` (`Code2_Loop` / `Code4_Loop`) to see `GetTimerTime == 0` on the first frame after crossing `5050` and start an uninterruptible `GameOver()` before `OnGameLoopUpdate` could refresh the timer. Expanded `ShouldRefreshAlexandriaDisc2Timer` to pre-arm `TimerUI` to `1800` across `Maps 1200..1227` starting at `SC >= 5000` (field and battle modes), keeping the countdown hidden/paused until `SC >= 5050` and clearing silent timers cleanly on exit.

### [BUG-046] Lindblum Disc 2 Scenario Not Starting (`Map 1315` `3000 Gil` Unreachable)
- **Discovered:** User playthrough report, `Archipelago_40284917022605115753.log` (`SC=5200`), & `ff9_all_field_scripts.txt`
- **Details:** `TryGetMultiEraTownConfig` entered `Disc 2: Occupied Lindblum` (`Map 1300`) at `ScenarioCounter = 5200` instead of `5598`, skipping `Map 1300`'s `switch (General_ScenarioCounter) from 5598`, and `ShouldPreserveActiveEraScenarioOnMapChange` only exempted Disc 1 Lindblum (`< 4000`). Updated Disc 2 entry to `SC = 5598` and exempted `< 6000` for Lindblum so `Map 1300 -> 1302 -> 1307 -> 1315` (`3000 Gil`) progresses normally.

### [BUG-045] Ralvurahva (`Battle 76`) Boss Check Not Sending
- **Discovered:** User playthrough report & `enemy_scripts.txt` (`#HW fileid 76`)
- **Details:** Ralvurahva ends via `Escape` (`RunBattleCode(33, 7)` / `BTL_RESULT_ENEMY_FLEE = 7`), but Battle `76` was registered with `BossResultMode.Victory` (`"victory"`) in `client/APBossManager.cs` and `world/locations.py`. Switched Battle `76` to `BossResultMode.EnemyFlee` (`BOSS_RESULT_ENEMY_FLEE`).

### [BUG-044] Zidane Missing From Plant Brain (`Battle 303`) Phase 1
- **Discovered:** User playthrough report, `enemy_scripts.txt` (`#HW fileid 303`), & `btl_scrp.CheckForExpectedCharacters` / `SetCharacterData` IL inspection
- **Details:** Memoria's `btl_scrp.CheckForExpectedCharacters` spoofs party slot 0 (`btl_id == 1`) as `Blank` (`MODEL_TYPE == 16`) in `Battle 303` whenever Blank is not in the party, causing `Battle 303`'s `Main_Init` to hide Zidane (`MODEL_OFF`, plus `PRESENCE_OFF` calling `FF9.btl_sys.DelCharacter`) during Phase 1 until Blank's Phase 2 entrance. Added `APPartyManager.ShouldSuppressBattleCharacterSpoof()` and a Cecil prefix hook in `APCecilPatcher.PatchBattleExpectedCharacters()` (detected for auto-healing by `APAutoPatcher.IsAlreadyPatched`) so `CheckForExpectedCharacters` returns `false` during Battle `303` and Zidane's real serial number (`0`/`1`) is preserved in Phase 1.

### [BUG-043] Zidane Keeps "SFX" Command After Alexandria Disc 1
- **Discovered:** User playthrough report & `ff9_all_field_scripts.txt` `SetCharacterData` audit
- **Details:** `Prima Vista/Interior` (`Maps 60, 62, 67`) calls `SetCharacterData( 0, 1, 255, 9, 16 )`, setting `PLAYER.info.menu_type = CharacterPresetId.StageZidane (16)` (plus `StageCinna = 17`, `StageMarcus = 18`, `StageBlank = 19` on `Maps 60`/`62`) for the stage play's `"SFX"` battle command. Because the Disc 1 escape skips Evil Forest (`Map 201`), `StageZidane` persisted onto the World Map and into subsequent dungeons. Added `APPartyManager.RestoreStagePlayCharacterPresets` (`StageZidane -> Zidane`, `StageCinna -> Cinna1`, `StageMarcus -> Marcus1`, `StageBlank -> Blank1`), called forcibly on Alexandria Disc 1 entry/exit in `APEntranceManager` and automatically outside stage-play maps (`60, 62, 67`) in `EnsureBattlePartyReady()` and `EnforceCleanPartyState()`.

### [BUG-042] Missing Alexandria Steeple (`Map 115` / `Map 1865`) Hippaul's Treasure Card Checks
- **Discovered:** In-game log inspection (`Map 115` `AddItem` `520`, `512`, `513` with `gEventGlobal[900]` `0xB8 -> 0xBC -> 0xBE -> 0xBF`) & `ff9_all_field_scripts.txt` audit
- **Details:** Pulling the bell rope in `Alexandria/Steeple` (`Map 115` `PC1` `Vivi` [SID 16] in Disc 1, and `Map 1865` `PC0` `Zidane` [SID 24] / `PC1` `Vivi` [SID 25] in Disc 3) drops Hippaul's hidden chest (`ChestA`), awarding `Ironite Card` (`520`, `VARL_GenBool_7202`), `Goblin Card` (`512`, `VARL_GenBool_7201`), and `Fang Card` (`513`, `VARL_GenBool_7200`) across shared Disc 1/3 flags, plus Disc 3-exclusive `Shiva Card` (`571`, `VARL_GenBool_7595`) and `Ramuh Card` (`573`, `VARL_GenBool_7594`). Like `BUG-010` and `BUG-041`, these `PC0`/`PC1` pickups were skipped by `parse_field_chests.py`. Added all 5 canonical checks (`19115016`, `119115016`, `219115016` in `"Alexandria (Disc 1)"`; `20865024`, `120865024` in `"Alexandria (Disc 3)"`) under `"cards"` in `world/locations.py` and `client/APLocationMapper.cs`, along with `Map 1865` SID `24`/`25` shared-flag aliases in `APLocationMapper.cs`.

### [BUG-041] Missing Dali/Treno PC Pickups (`Aries`, `Gemini`, `Burman Coffee`) & Suppressed `Mayor's Key` (`id=284`)
- **Discovered:** Playthrough log inspection (`Archipelago_17660822685842833384.log`: `Map 356` item `304`, `Map 353` item `284`) & `ff9_all_field_scripts.txt` audit
- **Details:** `Map 356` (`Aries`, `304`), `Map 353` (`Mayor's Key`, `284`), `Map 358` (`Burman Coffee`, `287`), and `Map 908`/`1908` (`Gemini`, `306`) were skipped by the `PC` entry scraper, and `IsReservedArchipelagoKeyItemId(284)` suppressed the vanilla `Mayor's Key` pickup on `Map 353` (blocking the locked `Map 356 -> Map 358` door). Added `"Mayor's Key"` (`190284`, `game_id=284`) to `world/items.py` and `item_name_groups["Key Items"]`, updated slot `28` name/help in `APEntranceManager.cs`, gated both `(Map 358)` checks behind `"Mayor's Key"` in `world/rules.py`, and registered all 4 checks (`353016`, `356016`, `358012`, `908016` + `Map 1908` alias) in `world/locations.py` and `APLocationMapper.cs`.

### [BUG-040] Early-Game Progression Curve (`tier ** 1.60`) & Party-Size Enemy Scaling
- **Discovered:** Playthrough scaling audit on seed `AP_15577043388562073595`
- **Details:** Even with `loc.address` fixed (`BUG-039`), `tier ** 0.85` pushed Sphere 2–4 regions to Lv 21–27 while the party only had 1–2 characters. Changed the curve in `world/__init__.py` (`compute_region_accessibility()`) to `tier ** 1.60`, and added recruited-party-size HP/ATK scaling (`ResolveEffectivePartySizeForScaling`: `1 -> 0.60× HP / 0.85× ATK` up to `4 -> 1.00×`, falling back to `activeBattlePartyCount` if a script hides slots below `SavedParty`) in `APEnemyScalingManager.cs`.

### [BUG-039] Region Spheres Collapsing to 0 in Real AP Generation (`loc.code` vs `loc.address`)
- **Discovered:** Seed `AP_15577043388562073595` `.archipelago` inspection
- **Details:** `compute_region_accessibility()` (`world/__init__.py`) checked `getattr(loc, "code", None) is None` inside `_expand_reachable()` to detect event locations. Because real Archipelago `BaseClasses.Location` objects expose `.address` rather than `.code`, every coded location was treated as a free Sphere 0 event, collapsing all 73 `region_spheres` to `0` (`tier = 0.25 * (hops / max_hops)`). Updated to `getattr(loc, "address", None) is None`.

### [BUG-038] Hill of Despair (`Map 2928`) Pre-Necron Softlock With Fewer Than 4 Party Members
- **Discovered:** Field script audit (`ff9_all_field_scripts.txt` `Map 2928`)
- **Details:** After `Menu(0, 0)` on `Map 2928`, `Main_Loop` executes `RunScript(2, 251..254, 32)` and loops `while (VAR_GlobUInt8_40 < 4)` before `Battle(1, 938)` (Necron), softlocking when fewer than 4 party members are recruited. Armed `MarkHillOfDespairPartyMenuOpened()` in `APPartyManager.OnBeforePartySettingShow` and added `APEntranceManager.EnsureHillOfDespairNecronSafe()` in `OnGameLoopUpdate()` to advance `mapvar[40]` to `4` once all active members finish.

### [BUG-037] Festival of the Hunt Timer Killed by Alexandria Cleanup & Zaghnol Reclassified
- **Discovered:** User playthrough report & `APEntranceManager.cs` / `Map 559` inspection
- **Details:** `EnsureAlexandriaDisc2TimerSafeInternal()` unconditionally stopped any active `TimerUI` outside `Maps 1200..1227`, breaking the Lindblum Festival of the Hunt timer. Gated cleanup behind `_alexandriaDisc2TimerManaged`, added `TryPrepareFestivalZaghnolTimer` to fast-forward `TimerUI` to `04:29` (`269s`) on `Map 559` entry so Zaghnol spawns without waiting 7.5 minutes, and moved Zaghnol (`battleId=14`) from `boss_sanity` (`42 -> 41`) into optional `superboss_checks` (`8 -> 9`).

### [BUG-036] Starting Gysahl Greens Cap & Kuja's Room Removal
- **Discovered:** User feedback & cleanup pass
- **Details:** Reduced starting Gysahl Greens from `99` to `50` in `APSpawnManager` (and capped `APChocoboManager` auto-stock top-ups at `50`). Removed the inaccessible `Palace/Sanctum (Map 2209) - Code3 [3] (Item_609)` check (`2209003`). Startup client version continues to be logged via `APBootstrap.Initialize` (`Client Version: <version>`).

### [BUG-035] Missing `Ancient Aroma` & `Capricorn` Checks + Mutually Exclusive Daguerreo Debate Cards
- **Discovered:** Friend's playthrough feedback & `ff9_all_field_scripts.txt` inspection
- **Details:** `Map 2513` (`Ancient Aroma`, `PC0` item `223`) and `Map 2800` (`Capricorn`, `PC0` item `313`) were omitted during `PC0` parsing. Added both to `world/locations.py` and `APLocationMapper.cs`. Consolidated Daguerreo `Map 2803` (`Item_569` / `Item_570`) mutually exclusive debate branches to 1 check with an alias in `APLocationMapper.cs`.

### [BUG-034] Duplicate Field Locations Across Reused Town/Area Maps
- **Discovered:** Friend's playthrough reports (Alexandria 3, Cleyra Cathedral/Trunk, Treno 3) + automated `VARL_GenBool` scan across `ff9_all_field_scripts.txt`
- **Details:** Reused town maps across discs share underlying `VARL_GenBool` chest/pickup flags (66 duplicate entries across Alexandria, Cleyra, Black Mage Village, Treno, Pinnacle Rocks, Bohden Gate, Memoria, and Chocobo's Paradise). Removed all 66 shared-`VARL_GenBool` duplicates from `world/locations.py` and aliased them to their canonical location IDs in `APLocationMapper.cs`. Verified `Lindblum/Hideout (Map 2112) - ChestA [10] (Protect Ring)` is NOT a duplicate (unlocked by `Map 2114` Zenero/Benero quest).

### [BUG-033] Ipsen's Castle (`Map 2510`) Earth Mirror Suppressing Taharka Progression
- **Discovered:** Friend's playthrough feedback & field script audit
- **Details:** Mirrors (`278..281`) share game IDs with AP gate items, so `IsReservedArchipelagoKeyItemId` suppressed inventory insertion and prevented `Map 2510` from reaching `SC = 10530` (Taharka trigger). Tracked the 4 mirror pickups per session in `APEntranceManager` + `APLocationInterceptor` and advanced `SC` to `10530` once all 4 are collected.

### [BUG-032] Alexandria Disc 3 Sequence Loop on `Map 1806`
- **Discovered:** Friend's playthrough report & `APEntranceManager.cs`
- **Details:** `ShouldPreserveActiveEraScenarioOnMapChange` kept resetting `ScenarioCounter` back to `6900` across Alexandria Disc 3 map transitions, looping the `Map 1806 -> 1819 -> 1806` Eiko sequence. Disabled preserving `6000 <= SC < 8000` for `Alexandria` on map changes.

### [BUG-031] Alexandria Disc 2 Escape Timer Game Overs (`Maps 1200..1227`)
- **Discovered:** Friend's playthrough report & `ff9_all_field_scripts.txt`
- **Details:** Maps `1200..1227` trigger `GameOver()` if `5050 <= ScenarioCounter < 5090` and `GetTimerTime == 0`. Added `APEntranceManager.EnsureAlexandriaDisc2TimerSafe()` called from `APBootstrap.OnGameLoopUpdate()` to keep the timer enabled and refreshed above `300s` (up to `1800s`).

### [BUG-030] Dali Disc 4 Windmill Not Stopping (`Map 357`)
- **Discovered:** Friend's playthrough report & `ff9_all_field_scripts.txt`
- **Details:** `Map 357` only stops the windmill for `6990 <= ScenarioCounter < 11090`. Switched Dali's second era in `TryGetMultiEraTownConfig` from the Disc 4 endgame counter to `7200` (which also keeps the Disc 3/4 Mayor's House exploration active).

### [BUG-029] Mount Gulug (`Map 2362`) Softlock After Red Dragon x2 (`Map 2361`)
- **Discovered:** User's reproduced log (`Archipelago_83062545154674422265.log`) & `Map 2362` field script
- **Details:** Entering `Map 2362` with `VARL_GenBool_3262 == 0` and fewer than 4 expected story party members hung on `RunScript(6, 253, 14)` / `RunScript(6, 254, 15)` waiting for `VARL_GenUInt8_408 == 2`. Added `APEntranceManager.ResolveMountGulugSafeTransition` to redirect `2361 -> 2362` to `2363` (Meltigemini room, entrance `80`) until Meltigemini (`battleId == 200`) is defeated.

### [BUG-028] Oeilvert Sequence & Ark Boss (`Map 2260`) Blocked by `GetOeilvertSafeScenarioCounter`
- **Status**: Resolved
- **Severity**: Critical (Progression Block / Softlock)
- **Version Found**: 0.8.0
- **Component**: Client (`APEntranceManager.cs`)
- **Date Reported**: 2026-11-26
- **Root Cause**: `GetOeilvertSafeScenarioCounter(2259, >= 9745)` unconditionally rewound `ScenarioCounter` to `9715`, preventing `Map 2259` (`9745 -> 9750`) and `Map 2255` (`9750 -> Map 2260` Ark elevator) from activating, while `Map 2258` skipped silently at `9740 -> 9745`.
- **Resolution**: Changed `GetOeilvertSafeScenarioCounter` so `Map 2259` only rewinds `>= 9790` back to `9715` (preserving `9745..9789` for the Ark sequence while keeping post-Oeilvert re-entry functional), and added an in-game HUD toast when `Map 2258` readies the hologram sequence.

### [BUG-027] Lindblum Dragon Gate Mogshop (`Shop 7`) Shares Shop ID With Fossil Roo NPC (`Map 1414`)
- **Status**: Resolved
- **Severity**: High (Logic Bypass / Out-of-Region Shop Access)
- **Version Found**: 0.8.0
- **Component**: Client (`APLocationMapper.cs`, `APShopScalingManager.cs`) / apworld (`world/locations.py`)
- **Date Reported**: 2026-11-26
- **Root Cause**: Vanilla FF9 invokes `Menu(2, 7)` in both `L. Castle/Dragon's Gate` (`Map 1352`) and `Fossil Roo/Nest` (`Map 1414`), exposing Dragon Gate's Shop Sanity pool in Fossil Roo.
- **Resolution**: Split `Shop 7` into `Shop 7` (`Lindblum Dragon Gate Mogshop`, `"Lindblum (Disc 2)"`, 22 slots) and canonical `Shop 40` (`Fossil Roo Treasure Hunter Shop`, `"Fossil Roo"`, 22 slots) in `world/locations.py` and `client/APLocationMapper.cs`, and updated `APShopScalingManager.GetCanonicalShopSanityId(shopId, fldMapNo)` to route `(7, 1414) -> 40`.

### [BUG-026] Party Member Select Screen Softlocks With Fewer Than 4 Recruited Characters
- **Status**: Resolved
- **Severity**: Critical (Softlock)
- **Version Found**: 0.8.0
- **Component**: Client (`APBootstrap.cs`, `APPartyManager.cs`, `APCecilPatcher.cs`, `APAutoPatcher.cs`)
- **Date Reported**: 2026-11-26
- **Root Cause**: `PartySettingUI` allowed `party_ct` / `exact_party_ct` up to 4 and unrecruited characters in `menu`/`select`/`fix`, causing `FF9Party_Check()` to block confirmation when fewer than 4 characters were recruited.
- **Resolution**: Added `APPartyManager.SanitizePartySettingInfo` / `OnBeforePartySettingShow` (called from `APBootstrap.OpenPartyMenuInternal` and Cecil-injected into `PartySettingUI.Show` and `PartySettingUI.FF9Party_Check` via `APCecilPatcher`, with `OnBeforePartySettingShow` tracked in `APAutoPatcher.IsAlreadyPatched`).

### [BUG-025] Pressing `F8` in Alexandria Disc 1 Warped Player to Earth Shrine
- **Status**: Resolved
- **Severity**: High (Gameplay Glitch)
- **Version Found**: 0.8.0
- **Component**: Client (`APEntranceManager.cs`, `APSaveManager.cs`)
- **Date Reported**: 2026-11-26
- **Root Cause**: Loading a World Map save (`fldMapNo == 0`) or entering Alexandria Disc 1 left `_earthShrineSessionActive` set, causing `PrepareExitFieldToWorldState` / `ResolveWorldMapExit` to jump back to Earth Shrine on `F8`.
- **Resolution**: Added `APEntranceManager.ClearAllDungeonSessionFlags()` called on save load (`APSaveManager.OnLoad`), field load (`OnLoadedIntoFieldMap`), town era transitions, and exits, and guarded all dungeon `_*SessionActive` branches in `PrepareExitFieldToWorldState` and `ResolveWorldMapExit` with `currentFldMap == 0`.

### [BUG-024] Alexandria (Disc 1) Includes Unreachable Items & Shops in Logic
- **Status**: Resolved
- **Severity**: High (Progression Block / Unreachable Locations)
- **Version Found**: 0.8.0
- **Component**: apworld (`world/locations.py`) / Client (`APLocationMapper.cs`, `APShopScalingManager.cs`)
- **Date Reported**: 2026-11-26
- **Root Cause**: `Shop 11` only opens in Disc 3 (`Map 1858`) / Disc 4 (`Map 2452`), `Map 50` Prima Vista Cargo Room is unreachable from `Map 100` Alexandria Disc 1 entry, and Queen Brahne (`Map 151`) listed all 4 mutually exclusive 100-Nobles rewards separately.
- **Resolution**: Reassigned `Shop 11` (`Alexandria Weapons Shop`, 32 slots) to `"Alexandria (Disc 3)"`, removed `Map 50` (`50008`/`50009` aliased to `Map 51` in C#), and consolidated Queen Brahne's 4 rewards (`Moonstone`, `Ether`, `Elixir`, `Silk Shirt`) into 1 canonical check (`19151003`, `Moonstone`) so any score awards that check.

### [BUG-023] Leaving Alexandria Disc 1 Mid-Scenario Does Not Reset Local Scenario State
- **Status**: Resolved
- **Severity**: Medium (Gameplay Glitch / Missable Sequence)
- **Version Found**: 0.8.0
- **Component**: Client (`APEntranceManager.cs`)
- **Date Reported**: 2026-11-26
- **Root Cause**: Leaving Alexandria Disc 1 restored `ScenarioCounter`, but left local `gEventGlobal` story progress bytes and non-treasure bits set.
- **Resolution**: Added `APEntranceManager.ResetAlexandriaDisc1ScenarioFlags(byte[] gEventGlobal, bool preserveBrahneFlag = true)` and invoked it on Alexandria Disc 1 entry (`OpenOrRouteTownEra`, `ExecutePendingEraTransition`) and exit (`PrepareExitFieldToWorldState`, `ResolveWorldMapExit`), preserving Queen Brahne completion bit `3793`.

### [BUG-022] Earth Shrine / Earth Guardian Enterable Without a Key
- **Status**: Resolved
- **Severity**: High (Logic Bypass)
- **Version Found**: 0.8.0
- **Component**: Client (`APEntranceManager.cs`) / apworld (`world/rules.py`)
- **Date Reported**: 2026-11-26
- **Root Cause**: `CheckEarthShrineWorldEntranceInternal` entered `Map 2550` with no item check, and `world/rules.py` placed no rule on `"Earth Shrine - Boss: Earth Guardian"`.
- **Resolution**: Registered `EarthShrineStartMapNo` (`2550`) in `InitializeGates` requiring `"Earth Mirror"` (`263` / `190263`), enforced `HasEarthShrineAccess` in `CheckEarthShrineWorldEntranceInternal`, and gated `"Earth Shrine - Boss: Earth Guardian"` behind `"Earth Mirror"` in `world/rules.py`.

### [BUG-021] Game Over / Continue Resets Airship to Starting Location Away From Player
- **Status**: Resolved
- **Severity**: Medium (Gameplay Glitch)
- **Version Found**: 0.8.0
- **Component**: Client (`APSaveManager.cs`, `APEntranceManager.cs`)
- **Date Reported**: 2026-11-26
- **Root Cause**: `APSaveState` did not persist `_trackedVehicleAbsPos` / `_trackedVehicleWasAirship`, causing `SyncVehiclePresenceOnWorldMap()` after Continue/load to reset the airship to `starting_zone`.
- **Resolution**: Added `HasTrackedVehiclePos`, `TrackedVehicleX/Y/Z`, and `TrackedVehicleWasAirship` to `APSaveState` (`OnSave`/`OnLoad`) plus `AdoptNativeVehiclePosOnNextWorldMapLoad()` fallback when loading saves without tracked coordinates.

### [BUG-020] Vanilla `Ticket` (`id=262`) in Disc 1 Alexandria Collides with Custom `Gulug Stone` (`id=262`)
- **Status**: Resolved
- **Severity**: High (Progression Block / Logic Bypass)
- **Version Found**: 0.8.0
- **Component**: Client (`APLocationInterceptor.cs`)
- **Date Reported**: 2026-11-26
- **Root Cause**: Unmapped vanilla `AddItem(262, 1)` on `Map 100` fell through to `InvokeOriginalAdd(262, 1)` -> `FF9Item_AddImportant(6)`, granting custom AP key item `Gulug Stone` (`game_id=262`).
- **Resolution**: Added `APLocationInterceptor.IsReservedArchipelagoKeyItemId(int)` covering reserved AP key items (`256..266`, `270..288`) and suppressed unmapped vanilla key items in `HandleFieldItemIntercept`.

### [BUG-019] Starting Zone Spawn Overwritten to Mist Continent When Starting With `Progressive Airship`
- **Status**: Resolved
- **Severity**: High (Progression Block / Gameplay Glitch)
- **Version Found**: 0.8.0
- **Component**: Client (`APEntranceManager.cs`, `APSpawnManager.cs`)
- **Date Reported**: 2026-11-26
- **Root Cause**: `SyncVehiclePresenceOnWorldMap` triggered `9003 -> 9007` while `APSpawnManager.IsSpawnRequested` was still active, capturing Mist coords `(945.1, 4.9, -992.8)` into `_savedWorldReturnAbsPos` and racing `APSpawnManager.UpdateInternal()`.
- **Resolution**: Added `APEntranceManager.ShouldCaptureWorldReturnOnAirshipUpgrade(bool)` and `APSpawnManager.ResetSpawnSettleProgress()`, cancelled pending Mist return when initial spawn is active, anchored airship upgrade positioning to `starting_zone`, and called `CancelPendingWorldReturn()` in `APSpawnManager.UpdateInternal()`.

### [BUG-018] Starting location spawns you at the mist continent no matter what
- **Status**: Resolved
- **Severity**: High (Gameplay Glitch)
- **Component**: Client (`APSpawnManager.cs`, `APEntranceManager.cs`)
- **Root Cause**: `APSpawnManager.UpdateInternal()` only called `SetAbsolutePositionOf` once on frame 1 without calling `WMWorld.Wrap()` or holding the target through the World Map initialization settle window, allowing FF9's World Map init script to snap Zidane back to Mist Continent.
- **Resolution**: Added `APEntranceManager.SnapAndWrapWorldActor` (wrapping `WMWorld` blocks + snapping actor/transform/last-pos) and a settle loop in `APSpawnManager` using `ShouldReleaseWorldReturnSettle` for non-Mist starting zones.

### [BUG-017] Blue Narciss gives you access to the gates in Alexandria and Lindblum
- **Status**: Resolved
- **Severity**: Medium (Gameplay Glitch)
- **Component**: Client (`APEntranceManager.cs`)
- **Root Cause**: Sailing the Blue Narciss into the World Map harbors jumps to `2403` (`A. Castle/Port`) and `2173` (`L. Castle/Harbor`), which were missing from `alexMaps`/`lindMaps` and `TryGetMultiEraTownConfig`. Additionally, `_preFieldTransport` was not saved/passed to `ApplySavedWorldReturnPosition` and `GetWorldVehicleActor(7)` returned the human actor instead of `w_movePlanePtr`.
- **Resolution**: Registered `2403` and `2173` in `InitializeGates()` and `TryGetMultiEraTownConfig()`, saved/restored `_preFieldTransport` on World Map return, and updated `GetWorldVehicleActor(7)` to return `w_movePlanePtr`.

### [BUG-015] Blue Narciss Visible When Mounted on Chocobo
- **Status**: Resolved
- **Severity**: Low (Cosmetic/Minor)
- **Component**: Client (`APEntranceManager.cs`)
- **Date Reported**: 2026-11-17
- **Description**: When riding a Chocobo on the World Map (`w_moveCHRControl_No != 0`) without `"Blue Narciss"` unlocked, `SyncVehiclePresenceOnWorldMap()` only hid `w_movePlanePtr` while `w_moveCHRControl_No == 0`, so the Blue Narciss became visible while mounted.
- **Resolution**: Extracted `APEntranceManager.ShouldHideWorldVehicle(...)` and updated the condition to `controlNo <= 6` so locked World Map vehicles stay hidden both on foot (`0`) and while riding any Chocobo (`1..6`).

### [BUG-014] Alexandria Disc 1 Exit Placement Drift
- **Status**: Resolved
- **Severity**: Medium (Gameplay Glitch)
- **Component**: Client (`APEntranceManager.cs`)
- **Date Reported**: 2026-11-17
- **Description**: Returning to the World Map after the Disc 1 Alexandria escape placed the player ~21 units off the town and ~22 units lower (local Y 3.9 vs 26.6 at the entrance) instead of right beside the entrance.
- **Root Cause**: `ApplySavedWorldReturnPosition` used an 8-unit pre-set tolerance, and `LogPostRestoreDrift()` only re-snapped late engine snap-backs exceeding `60` units (`horizDistSq > 3600f`), allowing a ~21-unit post-restore drift to persist uncorrected.
- **Resolution**: Tightened `ApplySavedWorldReturnPosition` pre-set tolerance to `4.0f` and added `APEntranceManager.ShouldResnapPostRestoreDrift` to re-snap non-moving actors when horizontal drift exceeds `15` units (`horizDistSq > 225f`).

### [BUG-011] `Error Env Play() Slot=1` Debug Popup (`Alexandria`)
- **Status**: Resolved
- **Severity**: Low (Cosmetic/Minor)
- **Component**: Client (`APDialogHook.cs`)
- **Date Reported**: 2026-11-19
- **Description**: Vanilla developer debug popup (`Error Env Play() Slot=1`) triggered when an ambient sound/env script references an unspawned party slot (`Field_AmbientSoundState2 == 9`). Does not softlock.
- **Resolution**: Broadened `APDialogHook.IsEngineDebugPopup` to match `"Error Env"` (catching `Slot=0`, `Slot=1`, and line-broken variants) and updated `RewriteDialogPhraseIfPending` to return `"[TIME=1][ENDN]"` so the dialog closes immediately.

### [BUG-010] Alexandria Ticket Booth Cards (`Map 104`) Did Not Send Checks
- **Status**: Resolved
- **Severity**: Low
- **Component**: Client (`APLocationMapper.cs`) / apworld (`world/locations.py`)
- **Date Reported**: 2026-11-19
- **Description**: Receiving the three Tetra Master cards (`Goblin`, `Fang`, `Skeleton`) from the Disc 1 Alexandria Ticket Booth (`Map 104`) did not dispatch Archipelago checks, even though card rewards (`RandomizeCards`, default ON) are included in the pool (e.g., Jump Rope cards).
- **Root Cause**: The field script scraper (`parse_field_chests.py`) skipped `#HW newentry PC1`, where `Map 104` calls `AddItem(512/513/514, 1)`.
- **Resolution**: Registered `Map 104` `Vivi [PC1]` Goblin Card (`19104001`), Fang Card (`119104001`), and Skeleton Card (`219104001`) under `"cards"` in `world/locations.py` and `client/APLocationMapper.cs`.

### [BUG-009] Oeilvert Entry Input Lock & Planetarium Softlock (`Map 2253`) Without Zidane / <4 Party Members
- **Status**: Resolved
- **Severity**: High (Progression Block)
- **Component**: Client (`APEntranceManager.cs`)
- **Date Reported**: 2026-11-19
- **Description**: Entering Oeilvert with a non-vanilla party (only Eiko and Freya, without Zidane) locked player input on entry. Pressing `F7` restored movement, but the player was softlocked from proceeding further on `Map 2253` (`Oeilvert/Planetarium`).
- **Root Cause**:
  1. `GetDungeonEntryScenarioCounter(2250..2270)` returned `7600` (outside Oeilvert's `9700..9790` range).
  2. `Map 2251` (`Entrance`, `ScenarioCounter < 9705`) runs `Region4` -> `Zidane_13`, which spins forever waiting for `Team Character 4` (`UID 254`) to set `VAR_GlobUInt8_24 = 1`.
  3. `Map 2253` (`Planetarium`, `ScenarioCounter < 9715`) locks `Path 3` until `9740` and triggers `Region7` -> `Zidane_17`, which calls `RunScriptSync` on `Team Character 2/3/4` (`252/253/254`), hanging when fewer than 4 party members are present. `Map 2258` (`Narration`, `< 9745`) similarly loops on `GetWalkpath(252/253)`.
- **Resolution**:
  1. Updated `GetDungeonEntryScenarioCounter(2250..2270)` to `9715` so `Map 2251` (door open) and `Map 2253` (Planetarium cutscene cleared) skip their 4-member locks while keeping `Map 2254..2257` hologram progression and `Map 2259` Stiltzkin (`< 9745`) fully intact.
  2. Added `APEntranceManager.GetOeilvertSafeScenarioCounter` (applied in `Detour_SetNextMap` and `FilterServiceEventsResult`) to advance `2251/2253` to `>= 9715` and `2258` to `>= 9745`.

### [BUG-008] Gizamaluke's Grotto Reverse Entry Ambush & Post-Boss Spawn Warp (`Maps 700..720`)
- **Status**: Resolved
- **Severity**: Medium (Gameplay Glitch)
- **Component**: Client (`APEntranceManager.cs`)
- **Date Reported**: 2026-11-19
- **Description**: Entering Gizamaluke's Grotto from the Burmecia side triggered the Gizamaluke boss fight immediately upon entry, and defeating Gizamaluke warped the player back to the Mist Continent starting spawn position instead of returning cleanly to the Grotto / World Map exit.
- **Root Cause**:
  1. `Map 707` (Burmecia-side World Map entrance) was missing from `gizMaps` and routed with `ScenarioCounter = 3500` (`< 3740`), immediately triggering `Map 707`'s boss fight on entry.
  2. Defeating Gizamaluke on `Map 707` sets `General_FieldEntrance = 0` and jumps to `Map 800` (`S. Gate/Bohden Gate`), triggering `ShouldInterceptCrossRegionStoryWarp` -> `WorldMap` while `ApplySavedWorldReturnPosition` could finish settling before `WORLD03` `Main_Init` placed Zidane at `General_FieldEntrance = 0` (Outside Lindblum).
- **Resolution**:
  1. Added `707` to `gizMaps` (`Gizamaluke Bell` gate) and redirected World Map entry `707 -> 704` (`Gizamaluke/Bell Room`, `ScenarioCounter = 3500`) in `ResolveWorldMapDungeonRedirect` so all 17 Grotto checks remain available without a boss ambush on reverse entry.
  2. Added `ResolveFieldStoryWarpRedirect(707, 800) -> 704` in `Detour_SetNextMap` and `FilterServiceEventsResult` so defeating Gizamaluke returns cleanly into the Bell Room.
  3. Hardened `ApplySavedWorldReturnPosition` to require `settleFrames >= 20` and horizontal proximity (`< 4.0f`) before releasing World Map return placement.

### [BUG-007] Burmecia Missing Checks (`Map 764`/`765`) & `Map 761`/`762` Universal Tracker Desync
- **Status**: Resolved
- **Severity**: High (Progression Block)
- **Component**: Client (`APLocationMapper.cs`) / apworld (`world/locations.py`)
- **Date Reported**: 2026-11-19
- **Description**:
  1. `Map 764` (`Burmecia/Vault`) `Lightning Staff` and `Map 765` (`Burmecia/Armory`) `Mythril Spear` did not send Archipelago checks.
  2. `Map 761` (pre-statue collapse) and `Map 762` (post-statue collapse) both registered `ChestA [2] (Phoenix Down)` and `ChestA [3] (Tent)`, causing Universal Tracker to display the unreachable `Map 761` IDs (`19761002` / `19761003`) while in-game pickups used `Map 762` (`19762002` / `19762003`).
- **Root Cause**: `parse_field_chests.py` skipped `PC0`/`PC4` entries (`Map 764 PC0` Lightning Staff and `Map 765 PC4` Mythril Spear) and duplicated the shared `761`/`762` chest scripts.
- **Resolution**:
  1. Registered `19764000` (`Lightning Staff`, item 73) and `19765004` (`Mythril Spear`, item 32) in `world/locations.py` and `client/APLocationMapper.cs`.
  2. Removed `19761002` and `19761003` from `world/locations.py` and `APLocationMapper.GetAllLocationIds()`, and aliased `(761, 2/3)` -> `19762002`/`19762003` in `APLocationMapper.cs`.

### [BUG-006] Duplicate `(mapId, itemId)` Pickup Collision (`Map 100` Potion & Other Multi-Pickup Maps)
- **Status**: Resolved
- **Severity**: High (Progression Block)
- **Component**: Client (`APLocationMapper.cs` / `APLocationInterceptor.cs`)
- **Date Reported**: 2026-11-19
- **Description**: Picking up the second Potion (`Code13`) on `Map 100` (`Alexandria/Main Street`, `Index/Counter: 9999/100 | Loc: 10`) showed a vanilla `"Received Potion!"` dialog and failed to send location `19100013`.
- **Root Cause**: `_mapItemToLocation[100][236]` stored only a single location ID (`19100012` for `Code12`). Picking up the second Potion (`Code13`) returned `19100012` again, which was already in `_checkedLocations`, so `APLocationInterceptor` treated it as a duplicate and left the vanilla dialog untouched. (Affected all 14 duplicate `(mapId, itemId)` pairs across the mapper.)
- **Resolution**: Added `_mapItemToLocations` (`List<long>`) and `APLocationMapper.TryGetLocationIdForPickup` (called from `APLocationInterceptor.TryRecordAndDispatchLocation`) to resolve exact `(mapId, entitySid, itemId)` matches first and otherwise select the next unchecked location ID for `(mapId, itemId)`.

### [BUG-005] Entering Alexandria Triggers Disc 3 Dagger Cutscene & Unlocks Airship / Party
- **Status**: Resolved
- **Severity**: High
- **Component**: Client (`APEntranceManager.cs` / `APSpawnManager.cs`)
- **Date Reported**: 2026-11-10
- **Description**: Entering Alexandria from the Gaia World Map triggers the long Disc 3 story cutscene where the party searches for Dagger following Alexander's destruction. When the cutscene concludes, the player is awarded the Hilda Garde 3 airship and all original party members join the active roster.
- **Root Cause**:
  1. The default World Map entrance for Alexandria routed to Map 2054 (`EVT_ALEX4_AT_GATE` / Destroyed Alexandria) because `ScenarioCounter` was set to `10300`.
  2. Map series 2000–2055 (`EVT_ALEX4`) specifically executes the scripted story event: searching for Dagger, the Queen's grave scene, cutting her hair, and boarding the airship.
  3. In Disc 4 open-world, Alexandria is rebuilt under map series 2400–2458 (`EVT_ALEX5`), starting at Map 2450 (`EVT_ALEX5_AT_STREET_A` / `FBG_N01_ALXT_MAP830_AT_MSA_W`).
- **Resolution**:
  1. Updated `APSpawnManager` to set `ScenarioCounter = 11090` (matching `w_frameScenePtr = 11090` for Disc 4 Gaia open-world).
  2. In `APEntranceManager` (`FilterFrameResult` and `Detour_FF9ChangeMap`), added automatic remapping of Alexandria entrance requests (`Maps 100, 107, 1850, 1856, 2050, 2054`) directly to **Map 2450** (`EVT_ALEX5_AT_STREET_A` - Rebuilt Alexandria Main Street).
  3. Added similar safety remapping for Lindblum entrances (`Maps 550, 1300`) to **Map 2100** (Disc 4 Lindblum Grand Gate).
  4. Verified all automated tests pass and deployed updated assembly to game directory.

### [BUG-004] Fresh Install Reverts to Vanilla FMV on New Game
- **Status**: Resolved
- **Severity**: High
- **Component**: Patcher / Installer / Doorstop
- **Date Reported**: 2026-11-10
- **Description**: On a completely clean reinstall of FF9 and Memoria, extracting the mod zip without running a patcher resulted in the Title screen launching the Disc 1 opening FMV instead of the Disc 4 Gaia world map.
- **Root Cause**: `Assembly-CSharp.dll` was unpatched. Unity Doorstop requires `version.dll` in `x64\`, and runtime patching during early boot failed to reliably modify the assembly before Unity Mono initialized.
- **Resolution**: Created automated 1-click installer `Install_Mod.bat` which auto-detects FF9 via the Steam Registry, copies all mod files, runs `Patcher.exe --patch`, and creates a pristine backup. Created `Uninstall.bat` to automatically restore pristine assemblies.

### [BUG-003] Item "Dagger" Intercepted as Character Recruit
- **Status**: Resolved
- **Severity**: High
- **Component**: Client (`APReceiver.cs`)
- **Date Reported**: 2026-11-10
- **Description**: Receiving the starter weapon "Dagger" from Archipelago treated it as a character unlock for Garnet ("Dagger") instead of adding the weapon to the player's inventory.
- **Root Cause**: `TryGetCharacterUnlock` in `APReceiver.cs` used a broad substring check `lower.Contains("dagger")`, matching both the character name and the weapon name.
- **Resolution**: Restricted character unlock parsing to explicit unlock prefixes (`Unlock`, `Recruit`, `Party`, `Join`) or AP IDs `191000`–`191011`. Explicitly excluded weapons "Dagger", "Mythril Dagger", and gemstone "Garnet" (ID 228).

### [BUG-002] Non-Key Items Not Appearing in Inventory
- **Status**: Resolved
- **Severity**: High
- **Component**: Client (`APReceiver.cs` / `APLocationInterceptor.cs`)
- **Date Reported**: 2026-11-10
- **Description**: Consumable items and equipment delivered from the Archipelago multiworld were not showing up in the player's in-game inventory.
- **Root Cause**: Direct calls through reflection to `FF9Item_Add_Generic` were encountering parameter mismatches and detour re-entrance issues.
- **Resolution**: Routed item delivery directly to `APLocationInterceptor.InvokeOriginalAdd(gameItemId, count)` using the unhooked original method pointer, bypassing interceptor loops.

### [BUG-001] Missing Pristine Assembly Backups on Patch / Corrupt Assemblies
- **Status**: Resolved
- **Severity**: Medium
- **Component**: Patcher (`tools/Patcher/Program.cs`)
- **Date Reported**: 2026-11-10
- **Description**: If a patch was interrupted or run multiple times, pristine backups could be overwritten by already-patched assemblies, making manual or script-based uninstallation impossible.
- **Root Cause**: Backup routine did not check if `.original.bak` already existed before overwriting.
- **Resolution**: Added checks ensuring `.original.bak` is only written once from a clean installation. Updated `Uninstall.bat` to restore from `.original.bak`.
