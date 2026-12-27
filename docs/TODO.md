# Final Fantasy IX Archipelago - Features & Roadmap TODO

This document tracks completed milestones (`v0.5.0+`) and the prioritized backlog for the Final Fantasy IX Archipelago Multiworld Randomizer.

---

## Completed Milestones (`v0.5.0+`)

- [x] **Unified 15-Hook IL Patcher & Self-Healing Architecture (`APCecilPatcher.cs` / `APAutoPatcher.cs`)**:
  - Single shared `APCecilPatcher.ApplyAllPatches` used by both in-process Doorstop `APAutoPatcher` and standalone `Patcher.exe`.
  - Dedicated `.archipelago_backup` restore pipeline (`Uninstall.bat`), idempotent instruction scanning, and `Archipelago/ModDescription.xml` Memoria registration.
- [x] **Full Location Mapping & Field Interception (`505` Open Field Checks + `537` Shop Checks + `41` Story Bosses + `9` Superbosses + `100` Card Sanity + `24` Chocographs + `8` Dead Peppers + `1` Goal Event)**:
  - `world/locations.py` and `client/APLocationMapper.cs` in 1:1 parity (`505` open field locations across chests, hidden treasures, key items, cards, and gil rewards; `537` Shop Sanity checks; `41` Story Bosses; `9` Superbosses; `100` Card Sanity checks; `24` Chocograph digs; `8` Dead Pepper spots; plus `Crystal World - Defeat Necron`).
  - `AddGil` bytecode hook (`PatchEventEngineAddGil` -> `APLocationInterceptor.Detour_AddGil` / `HandleFieldGilIntercept`) for mapped field gil rewards.
  - Sequential `(mapId, itemId)` resolution (`APLocationMapper.TryGetLocationIdForPickup`) fixing multi-pickup maps (`Map 100` Potions, `Map 104` Ticket Booth cards, `853`, `1005`, `1106`, `1603`, `1950`, `2800`, etc.).
  - Burmecia `Map 764` (`Lightning Staff`), `Map 765` (`Mythril Spear`), and `Map 761` -> `762` deduplication/aliasing for Universal Tracker parity.
  - Desert Palace Bloodstones (`2213`, `2215`, `2216`, `2217`, `2221`), Desert Palace Continue/Autosave leader swap fix, and Earth Shrine World Map exit placement.
- [x] **Save Sync, Party Protection & Native Dialog Replacement**:
  - `APSaveManager` `LastReceivedIndex` persistence, checked locations, and recruited character sidecar save/load.
  - `APPartyManager` duplicate character clone prevention, reserve roster protection, `EnsureBattlePartyReady`, and `OnPostSetupPartyUID`.
  - `APDialogHook` native pickup dialog rewriting (`[STRT=0,1]`) and `APReceiver` toast notifications + sound effects.
- [x] **Multi-Era World Map, Dungeons & Progression (`APEntranceManager.cs` / `APSpawnManager.cs`)**:
  - Multi-Era Town Selector GUI (`Alexandria` Disc 1/2/3/4, `Lindblum` Disc 1/2/4, `Dali` Disc 1/4, `Treno` Disc 2/3, `Black Mage Village` Disc 2/4, `Madain Sari`, `Iifa Tree`, and Misty Era Arches `850`/`851`/`852` vs `854`/`855`/`856`).
  - `Evil Forest Pass` gate and unpetrified World Map entrance.
  - Cross-Region Story Warp Guard (`ShouldInterceptCrossRegionStoryWarp`) preventing linear story warps across regions.
  - Shimmering Island -> Terra teleport (`CheckShimmeringIslandWorldEntrance`) and Esto Gaza / Mount Gulug split (`regions.py`, `rules.py`, `APEntranceManager.cs`).
  - 5 Sphere 0 Starting Inventory checks (`Menu` region / `APSpawnManager.StartingInventoryLocationIds`) and multi-start World Map spawn coordinates (`Mist`, `Outer`, `Forgotten`, `Lost`, `Salvage Archipelago`).
  - Gizamaluke's Grotto `Map 707` reverse-entry guard + post-boss `707 -> 800` redirect (`Map 704`), and Oeilvert `9715`/`9745` entry/Planetarium/Narration party-size softlock fix.
- [x] **Enemy Difficulty Scaling & World Map "Bosses" (`world/__init__.py`, `world/options.py`, `APEnemyScalingManager.cs`, `APReceiver.cs`)**:
  - [x] **World Map Scaling**: Dynamically scales regular World Map encounters to the active party's average level (supporting multi-continent starting zones and XP grinding), excluding Friendly Monsters and Ragtime Mouse.
  - [x] **World Map "Bosses" (`Grand Dragon` & `Yan`)**: Configurable `world_map_boss_scaling` (`vanilla`, `party_plus_offset`, `scale_like_normal`) keeping `Grand Dragon` and hostile `Yan` as dedicated danger encounters.
  - [x] **Dungeon & City Sphere Scaling**: Full region-accessibility sphere sweep at seed generation exporting `region_spheres`, `region_tiers`, and `region_target_levels` in `slot_data` (with endgame floors for `Terra` / `Memoria` / `Airship Travel` / `Crystal World`, and keeping dungeon scaling vanilla when `all_passes` is enabled).
  - [x] **Active Party Average Level**: Updated `APReceiver.GetAveragePartyLevel` to average active party slots (`0..3`) before falling back to reserves.

---

## Prioritized Backlog

### High Priority (Stability, Logic & Softlock Prevention)
- [x] **Live Playthrough #1 Bug Fixes (Seed `72481799221722400439` — `Hollow` & `Camp4r`)**:
  - [x] **`BUG-057` — World Map Spawn / Return Can Place Player Inside Airship**: Resolved (`APEntranceManager.WorldExit.cs` / `APSpawnManager.cs`).
  - [x] **`BUG-058` — Disabled Randomization Categories Still Intercepted Instead of Staying Vanilla**: Tagged field locations in `APLocationMapper.Data.cs` with canonical `item_type` (verified 1:1 in `test_locations_and_parity.py`) and synced `slot_data` `randomize_*` toggles in `APLocationInterceptor.SyncFromSlotData` so disabled categories pass through as vanilla.
  - [x] **`BUG-059` — Unmapped Item ID `271` in Logs**: Mapped `Burmecia/Residence (Map 757) - Zidane [PC0] (Protection Bell)` (`19757000`, `important_key_items`, item ID `271`) in `world/locations.py` and `APLocationMapper.Data.cs`.
  - [x] **`BUG-060` — Lindblum Disc 2 Dragon's Gate Mogshop (`Map 1352` / `Shop 7`) Skipped by Early Zone-Out**: Expanded Lindblum Disc 2 map range to `1300..1375` (`APEntranceManager.MapRules.cs` & `FF9RegionMap.cs`) and exempted `1300..1375 <-> 1660` (Brahne's Fleet cutscene) in `ShouldInterceptCrossRegionStoryWarp`.
  - [x] **`BUG-061` — Terra Boss Kuja (`Battle 891`) Skipped After Defeating Garland (`Battle 890`)**: Exempted `2715 -> 2055 -> 2716` in `ShouldInterceptCrossRegionStoryWarp` so the post-Garland cutscene enters Kuja (`Battle 891`) cleanly.
  - [x] **`BUG-062` — Vaccine (`Item 246`) Missing From Item Shops**: Moved `Vaccine (246)` to the base tier of `APShopScalingManager.GetTieredConsumables` and added `246` to `ConsumableOnly` `essentials` (`{ 236, 240, 246 }`).
  - [x] **`BUG-063` — Treno Weapon Shop Beast — Griffin (`Battle 342`) Did Not Track**: Replaced scene-reference dedupe in `APBossManager.OnBattleEndInternal` with `(battleNo, battleId)` + `ResolveBattleId` fallback and ensured `19910000` credits on Griffin defeat when `randomize_cards` is enabled (even at max card inventory).
  - [x] **`BUG-064` — Taharka Not Spawning in Ipsen's Castle (`Map 2510`) When Mirrors Are Missing (Camp4r Only)**: Added `APEntranceManager.EnsureIpsenMuralTaharkaReady()` polled in `APBootstrap.OnGameLoopUpdate()` once `ee.GetUserControl()` is active on `Map 2510` so SC advances `10520 -> 10530` even when all 4 mirrors `278..281` are already in inventory.
  - [x] **`BUG-065` — Party Swap (`F11` / `PartySettingUI`) Not Working**: Updated `APHotkeys.OpenPartyMenuInternal()` to use `EventService.OpenPartyMenu(info)`, updated `APPartyManager.Detour_FF9Play_SetParty` and `EnforceCleanPartyState` to preserve `SavedParty` edits during `PartySetting`, and ordered `RecordPlayerParty(force: true)` + `RefreshEnginePartyUID()` in `APBootstrap.OnGameLoopUpdate` on menu exit.
  - [x] **Move Archipelago Logs Into `ap_logs/` & Trim `Key item unlocked:` Log Spam**: Created `<FF9>/ap_logs/` in `APBootstrap.SetupPaths()` and gated `APEntranceManager.UnlockItem` logging to actual key/pass/gate/progressive items.
  - [x] **Exclude Inaccessible `Prima Vista/Cargo Room (Map 51)` Pickups**: Marked `"Prima Vista/Cargo Room (Map 51) - Code8 [8] (Potion)"` and `"Prima Vista/Cargo Room (Map 51) - Code9 [9] (47 Gil)"` as always-excluded filler in `world/__init__.py`.
- [x] **Playthrough Bug Fixes (`v0.8.0`, Seed `74535227446067168405` — `Hollow` & `Camp4r`)**:
  - [x] **`BUG-019` (`v0.8.0`) — Starting Zone Spawn Overwritten to Mist Continent When Starting With `Progressive Airship`**: Fixed by adding `APEntranceManager.ShouldCaptureWorldReturnOnAirshipUpgrade` and `APSpawnManager.ResetSpawnSettleProgress` so airship-upgrade reloads while `APSpawnManager.IsSpawnRequested` is true cancel Mist return capture and anchor both Zidane and the airship to `starting_zone`.
  - [x] **`BUG-020` (`v0.8.0`) — Vanilla `Ticket` (`id=262`) in Disc 1 Alexandria Collides with Custom `Gulug Stone` (`id=262`)**: Fixed via `APLocationInterceptor.IsReservedArchipelagoKeyItemId` (`256..266`, `270..288`), suppressing unmapped vanilla key items in `HandleFieldItemIntercept`.
  - [x] **`BUG-021` (`v0.8.0`) — Game Over / Continue Resets Airship to Starting Location Away From Player**: Fixed by persisting `_trackedVehicleAbsPos` / `_trackedVehicleWasAirship` in `APSaveState` (`APSaveManager`) and calling `AdoptNativeVehiclePosOnNextWorldMapLoad()` when no tracked coordinates exist.
  - [x] **`BUG-022` (`v0.8.0`) — Earth Shrine / Earth Guardian Enterable Without a Key**: Fixed by gating `Map 2550` behind `"Earth Mirror"` (`263` / `190263`) in `APEntranceManager.InitializeGates`, `HasEarthShrineAccess`, `CheckEarthShrineWorldEntranceInternal`, and `world/rules.py` (`"Earth Shrine - Boss: Earth Guardian"`).
  - [x] **`BUG-024` (`v0.8.0`) — Alexandria (Disc 1) Includes Unreachable Items & Shops in Logic**: Fixed by moving `Shop 11` (`Alexandria Weapons Shop`, 32 slots) to `"Alexandria (Disc 3)"`, removing unreachable `Map 50` checks (`50008`, `50009` aliased to `Map 51` in C#), and consolidating Queen Brahne's 4 mutually exclusive `Map 151` rewards (`Moonstone`, `Ether`, `Elixir`, `Silk Shirt`) into 1 canonical check (`19151003`, `Moonstone`).
  - [x] **`BUG-025` (`v0.8.0`) — Pressing `F8` in Alexandria Disc 1 Warped Player to Earth Shrine**: Fixed by calling `APEntranceManager.ClearAllDungeonSessionFlags()` on save load, field load, multi-era transitions, and exit, and guarding all `_*SessionActive` checks in `PrepareExitFieldToWorldState` and `ResolveWorldMapExit` with `currentFldMap == 0`.
  - [x] **`BUG-026` (`v0.8.0`) — Party Member Select Screen Softlocks With Fewer Than 4 Recruited Characters**: Fixed via `APPartyManager.SanitizePartySettingInfo` / `OnBeforePartySettingShow` (stripping unrecruited members and clamping `party_ct`/`exact_party_ct` to the recruited count), hooked in `APBootstrap.OpenPartyMenuInternal` and Cecil-patched into `PartySettingUI.Show` and `PartySettingUI.FF9Party_Check`.
  - [x] **`BUG-027` (`v0.8.0`) — Lindblum Dragon Gate Mogshop (`Shop 7`) Shares Shop ID With Fossil Roo NPC (`Map 1414`)**: Split `Shop 7` into `Shop 7` (`Lindblum Dragon Gate Mogshop`, `"Lindblum (Disc 2)"`, `22` slots) and canonical `Shop 40` (`Fossil Roo Treasure Hunter Shop`, `"Fossil Roo"`, `22` slots) in `APShopScalingManager`, `APLocationMapper`, and `world/locations.py`.
  - [x] **`BUG-028` (`v0.8.0`) — Oeilvert Sequence & Ark Boss (`Map 2260`) Blocked by `GetOeilvertSafeScenarioCounter`**: Updated `GetOeilvertSafeScenarioCounter` so `Map 2259` only rewinds `>= 9790` back to `9715` (preserving `9745 -> 9750` for the Ark elevator on `Map 2255`), and added a HUD notification when entering `Map 2258` readies the hologram sequence.
- [ ] **World Map Vehicle & Aerial Chocobo Ground Clamping**: Prevent vehicles / Sky Chocobo from clipping or landing in invalid terrain/altitude states on the World Map.
- [ ] **Remaining Dungeon Reverse-Entry & Cutscene Softlock Audit**:
  - [x] **Ipsen's Castle End-of-Dungeon Cutscene Loop (`BUG-013`)**: Resolved.
  - [x] **Alexandria Disc 1 Exit Placement**: Tightened `ApplySavedWorldReturnPosition` pre-set tolerance (`4.0f`) and `LogPostRestoreDrift` stationary re-snap threshold (`15` units / `horizDistSq > 225f`) to catch ~21-unit post-restore drift.
  - [x] **Disc 2 Castle Rescue Starting Point (Steiner Escape)**: Resolved in `v0.9.5` by entering `Map 1212` (`ScenarioCounter=5050`, `FieldEntrance=334`) to skip the Marcus party-overwrite / `Supersoft`-removal cutscene while keeping Tantarian (`Map 1216`) and Guardhouse (`Map 1213`) accessible.
  - [x] **`BUG-023` (`v0.8.0`) — Reset Local Scenarios Upon Exiting Time-Warped Regions**: Reset Alexandria Disc 1 local `gEventGlobal` progress bytes (`303, 464, 465, 467..472`) and non-treasure progression bits (`3784, 3794..3799, 3811, 3815, 3840, 3848..3855`) on Alexandria Disc 1 entry and exit (`ResetAlexandriaDisc1ScenarioFlags`), preserving Queen Brahne's completion bit (`3793`).
  - [ ] **Bidirectional Two-Way Dungeon Tunnels (Ice Cavern, Gizamaluke's Grotto, Fossil Roo)**: Currently implemented as one-way paths with native far-side World Map exits and silently disabled reverse World Map entrances. Support full two-way traversal later without stranding vehicles or causing cutscene/exit softlocks.
  - [ ] **Desert Palace Side Entrance -> Throne Room (`Map 2212` -> `2209`)**: Re-enable the Desert Palace side entrance (`Map 2212` `Palace/Entrance`, cell `(37, 8)`) later to allow direct access to Kuja's Throne Room (`Palace/Sanctum` `Map 2209` via `2211` -> `2207`) once story flags and return state are handled cleanly; currently disabled in favor of the main sandpit entrance (`Map 2203`).
- [ ] **Notification Overlay Blocks Enter/Confirm in Menus & Battles (`APNotificationOverlay`)**: `APNotificationOverlay` allocates a `DialogManager` window (`Id = -10`) inside `DialogManager.activeDialogList` while `UIState` is in Menus or `BattleHUD`/`BattleResult`. Because `DialogManager.DeactivateDialogScene()` only clears `DialogManager.isActivate` when `activeDialogList.Count == 0`, any real dialog (shop/save/chest/in-battle dialogue) closing while a toast is active leaves `Dialogs.Activate == true`, blocking `UIKeyTrigger.HandleMenuControlKeyPressCustomInput` (Enter/Cancel) until the toast expires. Design clean non-blocking solution (e.g., IMGUI fallback in Menus/Battles or guarding `DialogManager.isActivate`).
- [x] **World Map Airship Spawning Directly on Zidane (`APEntranceManager.Vehicles.cs` / `APSpawnManager.cs`)**: Resolved by giving each starting zone dedicated airship spawn offsets (17–20 units away from Zidane) and using a walkmesh ring around Zidane (`TryFindWalkableAirshipSpawnPosOnWorldMap` with 2-unit line-of-walk steps) on first airship unlock, leaving already-parked airships untouched.
- [x] **Story Scripts Overwriting Recruited Characters' Gear & Level (`ff9play.FF9Play_Change` / `FF9Play_Build`)**: Resolved via `APPartyManager.FilterFF9PlayChangeEquipSet` hooked as a prefix on `ff9play.FF9Play_Change` (`v1.9.4`) suppressing all 33 vanilla `SetCharacterData` equipment resets; verified zero battle/enemy/Epitaph callers and zero vanilla `FF9Play_Build` level-set callers.
- [x] **Replace `F8` Exit Hotkey With Native Moogle Options (Field & World Map)**: Implemented via `APMoogleWarpManager.cs` (`v0.9.3`/`v1.0.0`: `"Exit to World Map"` on all 58 field Moogles and 7 Memoria Save Spheres, `"Return to Start"` on World Map Moguo, and `F8` removed from `APHotkeys.cs`).
- [x] **World Logic & Universal Tracker Parity**:
  - [x] **Era-Gated Pass Progression in `apworld`**: Split multi-era cities (`Alexandria` Disc 1-4, `Lindblum` Disc 1/2/4, `Dali` Disc 1/4, `Treno` Disc 2/3, `Black Mage Village` Disc 2/4) into era sub-regions in `regions.py` and gate each era progressively in `rules.py` (`Burmecia`/`Cleyra` remain single-era regions).
  - [x] **Awaken Chocobo Event / Pass Item**: Replaced `state.can_reach("King Ed Plains", "Region", player)` in `rules.py` with `"Choco Awakened"`, then superseded in `v1.7.2` by removing `awaken_chocobo` so Choco is always pre-awakened.
  - [x] **Add `Terra Pass` & Confirm `Chocobo's Paradise` / `Enter Terra` Rules**: Gated `Enter Terra` behind `"Shimmering Pearl"` + flight (`Progressive Airship >= 1` or `Sky Chocobo`), and confirmed `Chocobo's Paradise (Map 2955)` requires `Sky Chocobo`.

### Medium Priority (Core Randomizer Features & Expansions)
- [x] **Boss Defeat Checks (Boss Sanity & Superboss Checks)** (`FF9.btl_sys.ManageBattleEnd` hook -> `APBossManager.OnBattleEnd`, `boss_sanity` default ON & `superboss_checks` default OFF):
  - [x] **Story Bosses (`boss_sanity`, 42 checks; excludes unreachable Masked Man; Nova Dragon routed via Map 2756 -> 2900 & BW3 Rematch via South Gate Summit Station Map 812 -> 811)**:
    - [x] **Disc 1**: King Leo, Steiner & Pluto Knights, Bomb, Prison Cage (Wave 2), Baku, Plant Brain, Black Waltz No. 1 & Sealion, Black Waltz No. 2, Black Waltz No. 3, Zaghnol, Gizamaluke, Beatrix (Round 1).
    - [x] **Disc 2**: Black Waltz No. 3 (Rematch), Ralvurahva, Antlion, Beatrix (Round 2), Zorn & Thorn, Beatrix (Round 3), Ralvuimago, Lani, Hilgigars, Soulcage, Scarlet Hair.
    - [x] **Disc 3**: Ark, Valia Pira, Red Dragon x2 (`167`/`194`/`195` collapsed), Meltigemini, Taharka, Earth Guardian, Pandemonium Gauntlet (Amdusias, Abadon, Shell Dragon), Silver Dragon, Garland, Kuja.
    - [x] **Disc 4**: Nova Dragon, Maliris, Tiamat, Kraken, Lich, Deathguise, Trance Kuja *(Necron remains the Crystal World goal event)*.
  - [x] **Optional & Superbosses (`superboss_checks`, 9 checks)**: Zaghnol, Tantarian, Hades, Ozma (`211`/`57` collapsed), Quale, Treno Weapon Shop Beasts (Griffin, Catoblepas, Amdusias, Behemoth).
  - [x] **Boss Reachability Verification Pass**: Verified Open-World era access for all Story Bosses and Superbosses.
- [ ] **Boss & Enemy Ability Scaling (`Memoria.Archipelago.dll`-only, Mod-Friendly)**:
  - [x] **Phase 1 — Dynamic Ability `Ref.Power` & Enemy `MaxMP` Scaling (`APEnemyScalingManager.Abilities.cs`)**: Bidirectional `Power - Defense` baseline-shifted scaling for `ScriptId` `8, 9, 16, 21, 23, 85, 98, 100, 102, 107`, gentle scaling for `MagicRecovery` (`10`) and `Meteorite`/`Twister` (`18`), explicit exclusions for percentage/fixed/level-based moves (`17, 22, 25..28, 30, 86, 91, 99, 105`), and enemy `MaxMp` scaling while keeping vanilla `aa.MP` costs so `.eb` AI scripts never stall.
  - [x] **Phase 2 — Thematic Spell Tier Promotion/Demotion & In-Memory VFX Swapping (`APEnemyScalingManager.SpellTiers.cs`)**: Bidirectional spell tiering for all scaled enemies (`Lv 1–19` Tier 1, `Lv 20–30` Tier 2, `Lv 31+` Tier 3) across `Fire`, `Ice`, `Thunder`, `Cure`, `Water`, and `Wind`, preserving `[STRT=W,1]...[ENDN]` cast-banner tags, single/multi targeting (including Memoria's `Thundera__Single` `5` vs `Thundara__Multi` `73`), bespoke 3D monster animations via `UnifiedBattleSequencer.BattleAction` AST mutation, and vanilla `aa.MP` costs.
  - [ ] **Phase 3 — `boosted` Boss Passives (`saMonster` / `saExtended`) & Selective Runtime Moveset Expansion (`btl_cmd.SetEnemyCommand`)**: `enemy_ability_scaling` (`vanilla` / `scaled`, default `scaled`) shipped in `v2.1.0`; Phase 3 adds a `boosted` tier with in-memory `SupportingAbilityFeature` passives (`Counter`, `Auto-Protect`/`Auto-Shell`, `Reflect-Null`, party-size-safe status riders) for physical/late-tier bosses and optional slot-verified `SetEnemyCommand` phase unlocks (excluding scripted cutscene/flee slots).
- [ ] **Shop & Synthesis Sanity**:
  - [x] Sphere-weighted Item Shops, Equipment/Mogshops, and Synthesis Shops (`APShopScalingManager` + `scale_shops` option + `ShopUI.InitializeData` hook, keeping vanilla Gil prices, Ipsen starter weapons, and Hades secret synthesis intact).
  - [x] Shop Sanity (`shop_sanity` option + `starting_gil` option, default 1,500 Gil): randomizes all 22 reachable Equipment Shops & Mogshops (537 one-time AP checks) with hybrid classification/tier pricing (Filler 100–500, Useful 500–4,000, Progression 1,500–10,000 Gil) and full multiworld item display, while keeping Consumable-only shops repeatable.
  - [ ] Unlimited Equipment Stock in Shop Sanity (Option A): After purchasing a Shop Sanity slot holding a local FF9 weapon/armor/accessory (sending the one-time AP check), keep that slot repeatable at its vanilla (or hybrid) Gil price via direct `FF9Item_Add` so players can buy extra copies for additional party members and Synthesis recipes, while Progression/Consumable/remote-player slots still mark `SOLD`.
  - [ ] Synthesis Sanity: first-time synthesis crafts as AP checks.
- [ ] **Battle Drops & Steal Sanity**:
  - [ ] Intercept battle victory item drops (`BattleResult`) and Zidane's Steal command resolution (`BattleHUD`) for boss/enemy check pools.
- [x] **Overworld Chocobo Spots (`chocobo_side_quest`)**:
  - [x] 24 Chocograph dig locations (`v1.6.0`) and 8 Dead Pepper mountain crack & ocean dive spots (`v1.7.2`) via `APChocoboManager.cs`.
- [ ] **Remaining NPC Quest & Milestone Checks**:
  - [x] Stellazzio coin turn-in rewards (`stellazzio_side_quest` option, all 13 coins, Queen Stella reward thresholds, and Quan's Cave `Ophiuchus`).
  - [x] Morrid's Coffee quest (`coffee_side_quest` option, 3x `Progressive Rare Coffee`, and Observatory Mountain Mini-Prima Vista turn-in check).
  - [ ] Friendly Monster encounters.
- [ ] **Additional YAML Options & Goals**:
  - [ ] `brahne_always_moonstone` (default `True`): Force Moonstone reward path regardless of 100 Nobles score.
  - [ ] `character_gates`: Optionally gate Iifa Tree (Eiko), Cleyra (Freya), Fossil Roo (Quina), Ipsen's Castle (Amarant), Alexandria (Steiner), Black Mage Village (Vivi), and Terra (Dagger).
  - [ ] Non-progressive toggles (`progressive_eras`, `progressive_chocobo`, `progressive_vehicles`) and `character_pool`.
  - [x] Implement `Defeat Ozma and Necron` goal (`defeat_ozma_and_necron`, `v1.6.0`).
  - [ ] Implement standalone `Defeat Ozma` goal and `Treasure Hunter` goal (24 Chocographs + cracks/dives).
- [ ] **Overworld Vehicle Handling & Network Resilience**:
  - [x] Fix Blue Narciss appearing while mounted on Chocobo (`APEntranceManager.ShouldHideWorldVehicle` hides locked vehicles for `controlNo <= 6`).
  - [x] Automatic background reconnection with exponential backoff (`APClientManager.cs`, `v1.0.0`).
  - [ ] Local pending-check queue persistence across crashes (beyond save sidecars).
- [ ] **Pandemonium "You're Not Alone" Dynamic Party Option:** Add a YAML option/mode where Zidane starts Wave 1 solo and up to 3 recruited Archipelago reserve allies dynamically jump into slots 1..3 during Waves 2 and 3 (falling back to solo Zidane if no reserves are unlocked).
- [ ] **Split Mountain Path (`Maps 1550, 1553, 1557`, `Hilgigars`) Into Its Own Logic Region**: Separate Mountain Path checks from `"Conde Petie"` into a standalone `"Mountain Path"` region accessible from `"Lucid Plains"` / `"Pualei Plains"` without `"Conde Petie Pass"` (while keeping the Conde Petie back door `1550 -> 1504` and `"Conde Petie"` town gated behind `"Conde Petie Pass"`).

### Low Priority (Polish, Visuals & Tooling)
- [ ] **Migrate Colliding Archipelago Pass / Key Item IDs to Non-Colliding Slots**: Reassign custom Archipelago passes/keys that currently collide with active vanilla FF9 Key Item slots (e.g., `262` `Ticket` / `Gulug Stone`, `274..276` Cid's Lindblum Potions / `Black Mage Pass`, `Madain Sari Pass`, `Iifa Tree Spores`, and `283` `Athlete Queen` / `Progressive Treno Crest`) to non-colliding IDs (virtual `1000+` IDs or permanently omitted Mognet letter slots) so per-map inventory masking in `APReceiver.cs` can be removed.
- [ ] **Known Minor Issues**:
  - [x] Suppress `Error Env Play() Slot=1` popup alongside `Slot=0` (`APDialogHook.cs`).
  - [x] Trim `[APEntranceManager] Key item unlocked:` log spam in `UnlockItem` (`APEntranceManager.Gates.cs`) for regular consumables so `ap_logs\Archipelago_*.log` does not hit the 2MB truncation cap mid-run.
  - [x] Lock player movement during airship descent/landing animation (`BUG-012` / `APEngineTracer.HasActiveWorldMapScriptLock`, `v0.9.4`).
  - [x] Investigate giant wooden structure graphical glitch on Dali field during Disc 1 progression (`BUG-016`: resolved).
  - [x] Replace custom World Map proximity GUI prompts with native FF9 overhead `!` bubbles (`EIcon.ShowDialogBubble` + native `DialogManager` location-name box in `APEraPromptUI.cs`).
- [ ] **In-Game UX & QoL**:
  - [ ] In-game pause menu / overlay displaying connected slot info and check count.
  - [x] Display enemy level and stats when hovering over enemies in battle with the HELP description turned on (Name, Level, HP/MP with 10k-buffer adjustment via `BattleHUD.SetTargetHelp` / `UpdateTargetStates`).
  - [x] Battle EXP & AP multipliers (`exp_multiplier`, `ap_multiplier`, `v0.9.3`).
  - [ ] Remaining Quality-of-Life toggles (instant text, always-sprint, battle/ATB speed).
- [ ] **Packaging, Compatibility & Tooling**:
  - [ ] **Randomizer Documentation**: Create comprehensive documentation covering installation, YAML options (e.g., `starting_zone`, `all_passes`, `disabled_areas`, enemy scaling), progression logic, World Map "bosses", and multi-era town rules.
  - [ ] GitHub Releases version tag check & Archipelago Launcher autoupdate integration.
  - [ ] Automated end-to-end multiworld generation & verification script.
  - [ ] Cutscene Skip Remover mod compatibility testing (verify FMV/dialogue skips don't break `ScenarioCounter` or hooks).
  - [ ] PopTracker pack (map & item auto-tracking).
