# 04. FFIX Engine Quirks & "Gotchas" Reference

Final Fantasy IX's event bytecode (`EBin`), Memoria's C# wrappers, and Unity 5's Mono runtime contain numerous pitfalls. This chapter documents the hard-won fixes already built into the codebase so future maintainers do not accidentally re-introduce resolved softlocks or regressions.

---

## 1. Offline Test Isolation (`NoInlining` `*Internal()` Pattern)

`Memoria.Archipelago.Tests.exe` runs outside the Unity player without initializing Unity native ECalls or Memoria singletons. If a C# method called by unit tests directly references `UnityEngine`, `FF9StateSystem`, `EventEngine`, or `ff9item` types in its IL body, the .NET JIT compiler will throw a `TypeLoadException` / `MissingMethodException` before the first line of the method even executes.

- **Rule:** Whenever a manager method needs to run safely in offline tests while still calling Unity/Memoria types in-game, keep the outer method pure C# and isolate all engine references inside a `[MethodImpl(MethodImplOptions.NoInlining)] private static void FooInternal(...)` helper called inside a `try/catch`.
- Never inline `*Internal()` helpers back into public methods tested by `tests/Suites/`.

---

## 2. Disc 4 Open-World Hybrid State

The randomizer spawns the player into a **Disc 4 Open-World "Free Enterprise"** state ([`APSpawnManager.cs`](../../client/Gameplay/APSpawnManager.cs), [`APEntranceManager.Vehicles.cs`](../../client/Entrances/APEntranceManager.Vehicles.cs), [`APEntranceManager.WorldReturn.cs`](../../client/Entrances/APEntranceManager.WorldReturn.cs)), which relies on a delicate combination of variables:

- **`wldMapNo` (`9003` / `9007` / `9008`):**
  - `9003` (`World_Blue_Narciss`): Default world map; Blue Narciss is hidden via `ShouldHideWorldVehicle` until unlocked.
  - `9007` (`World_Hilda_Garde_3`): Activated upon 1st `Progressive Airship`.
  - `9008` (`World_Invincible`): Activated upon 2nd `Progressive Airship`.
  - Event maps `9001` (Cargo Ship) and `9012` (Quan's Dwelling cliff dive) are preserved without overriding.
- **`ScenarioCounter` (`ff9.w_frameScenePtr` & `gEventGlobal`):**
  - On `9003` and `9007`, World Map `ScenarioCounter` is clamped to **`>= 11090`** (`GetDisc4WorldScenarioCounter`).
  - On `9008` (`Invincible`), it is kept at **`>= 11100`** (`GetRestoredWorldScenarioCounter`).
  - When entering earlier-disc town eras or custom Disc 1–3 dungeons, `ScenarioCounter` is temporarily rewound for that field session, and **restored** on World Map return (`ResolveWorldMapExit`).
- **`ff9.w_frameDisc = 1` + `Environment.txt` Override:**
  - `APEntranceManager.OnWorldMapInitialize()` sets `ff9.w_frameDisc = 1` and invokes `ApplyUnblockedWorldMapEnvironment()`, which loads [`Archipelago/StreamingAssets/Data/World/Environment.txt`](../../Archipelago/StreamingAssets/Data/World/Environment.txt) (`Disc4=false`, `Effect Memoria=true`, `Place Cleyra=false`, `Effect SandStorm=false`).
  - **Why:** In Disc 4, vanilla Iifa Tree roots block Mist Continent towns and lock Memoria behind Disc 4 conditions. Setting `w_frameDisc = 1` with `Environment.txt` keeps Gaia's terrain unblocked while keeping the Memoria portal effect visible above Iifa Tree and keeping Cleyra's trunk accessible.
  - `ApplyMognetCentralOpenFlags()` also sets `Chocobo_MognetFound=1`, `VARL_GenBool_764=1`, and `VARL_GenBool_1471=1` so Mognet Central (`Map 3100`) is usable without Disc 4 story completion.

---

## 3. Multi-Era Towns & Cross-Region Story Warps

- **Multi-Era Towns (`APEntranceManager.MultiEra.cs`):**
  - Towns like Alexandria (Disc 1/2/3/4), Lindblum (Disc 1/2/3/4), Dali (Disc 1/4), Treno (Disc 2/3), and Black Mage Village (Disc 2/4) have completely different chests, NPCs, and shops depending on `ScenarioCounter`.
  - Stepping into a multi-era World Map entrance triggers `OpenOrRouteTownEra()`: if 1 era is unlocked, it enters directly; if 2+ eras are unlocked, it opens `APEraPromptUI` (`Id=9` native `[CHOO]` dialog).
  - **Era Persistence While Inside:** `ShouldPreserveActiveEraScenarioOnMapChange` ensures room-to-room transitions inside an early-disc town do not snap `ScenarioCounter` back to `11090`.
  - **Alexandria Disc 1 Reset (`BUG-023`):** Re-entering Disc 1 Alexandria resets local `gEventGlobal` progress bytes (`303, 464, 465, 467..472`) and non-treasure progression bits (`ResetAlexandriaDisc1ScenarioFlags`), **while intentionally preserving Queen Brahne's reward completion bit (`3793`)**.
- **Cross-Region Story Warp Guard (`APEntranceManager.MapRules.cs`):**
  - Vanilla FF9 field scripts frequently jump across continents after cutscenes or boss fights (e.g., Dali -> Cargo Ship -> Lindblum, or Alexandria -> Evil Forest).
  - `ShouldInterceptCrossRegionStoryWarp` compares `GetFieldRegionBucket(prevMap)` vs. `GetFieldRegionBucket(nextMap)` (26 buckets) and ejects unauthorized cross-region jumps cleanly to the World Map.
  - **Critical Whitelisted Exceptions (do not break these):**
    - `2715 -> 2055 -> 2716` (`BUG-061`): Garland (`Battle 890`) briefly hops through `Map 2055` (`Invincible/Garland`) before Kuja (`Battle 891`) in `Map 2716`.
    - `1300..1375 <-> 1660` (`BUG-060`): Lindblum Disc 2 Dragon's Gate (`Shop 7`) hops through `Map 1660` (`Brahne's Fleet/Event`).
    - Esto Gaza (`2300..2310`) <-> Mount Gulug (`2350..2370`), Evil Forest <-> `Map 153`, Treno/Gargan Roo <-> Alexandria Disc 2 -> Pinnacle Rocks, Invincible (`2753`/`2756`) -> Memoria (`2900`).
- **Dungeon-Specific Softlock Fixes (`StoryWorkarounds.cs` & `WorldDungeons.cs`):**
  - **Alexandria Disc 2 (`BUG-013`/v0.9.5):** Enters at `Map 1212` (`SC=5050, FieldEntrance=334`) to bypass the Marcus party-overwrite & Supersoft-removal cutscene while preserving Tantarian (`1216`) and Guardhouse (`1213`).
  - **Oeilvert (`BUG-028`):** `GetOeilvertSafeScenarioCounter` only rewinds `>= 9790` back to `9715` on `Map 2259`, preserving `9745 -> 9750` so the Ark elevator (`Map 2255`) remains usable.
  - **Mount Gulug:** Bypasses `Map 2361 -> 2362` to `Map 2363` (`entrance 80`) until Meltigemini is cleared (`ResolveMountGulugSafeTransition`).
  - **Ice Cavern North Exit (`BUG-053`):** Redirects World Map `312 -> 300` so exiting North does not strand the player behind the pass gate.

---

## 4. Key Item Slot Collisions & Virtual Counters

FF9 only has a fixed range of vanilla Important Item IDs, so Archipelago reuses several IDs for custom passes. Left unmanaged, vanilla field scripts would check or consume AP passes!

| Game Item ID(s) | Archipelago Use | Vanilla Collision & Mitigation |
| :--- | :--- | :--- |
| `256..266, 270..288` | Custom AP vehicles, mirrors, keys & passes | `APLocationInterceptor.IsReservedArchipelagoKeyItemId` suppresses unmapped vanilla pickups (`BUG-020`: vanilla `Ticket` `262` colliding with `Gulug Stone` `262`). |
| `274, 275, 276` | `Progressive Black Mage Pass`, `Madain Sari Pass`, `Iifa Tree Spores` | **Lindblum Disc 3 Cid-Frog Potions (`BUG-056`):** `APReceiver.SyncLindblumPotionInventoryForMap()` swaps out AP passes for quest potions `274..276` only inside Lindblum `Maps 2100..2175` (`SC 9300..9349` / `9400`), then restores AP passes on exit. |
| `285` | `Evil Forest Pass` | **Morrid's Moccha Coffee (`APCoffeeManager`):** Slots `285..287` are only armed on Observatory Mountain (`Maps 455..457`) when all 3 `Progressive Rare Coffee` are held and `MorridRewardLocationId` (`19457004L`) is unclaimed; `Evil Forest Pass` is restored right after turn-in. |
| `278..281` | `Gulug Stone`/`Crest`, `Esto Gaza Pass`, `Ipsen Mirror`, `Daguerreo Token` | **Ipsen's Castle (`BUG-064`):** `Map 2510` `Main_Init` only spawns wall mirrors if `GetItemCount(278..281) == 0`. `APEntranceManager.EnsureIpsenMuralTaharkaReady()` polls on `Map 2510` once `ee.GetUserControl()` is active to advance `SC 10520 -> 10530` so Taharka spawns even when passes are already held. |
| `294` | `Kupo Nut` (x6) | **1-Bit Vanilla Flag:** FF9 tracks Kupo Nut as a 1-bit boolean (can't hold >1). `APReceiver` maintains virtual counters (`ReceivedKupoNuts` / `RedeemedKupoNuts`) and only arms Game ID `294` while on `Map 706` (Gizamaluke Cavern) with `UnredeemedKupoNuts > 0`. |
| `316` | `Ophiuchus` (13th Stellazzio) | `APStellazzioManager.ShouldHoldOphiuchus` withholds `316` from FF9 inventory until all 13 coins are received, Queen Stella's `Robe of Lords` (`19000000 + 500911003`) & Quan's Cave (`19000000 + 101950007`) are checked, and `Hammer` (`19000000 + 600911003`) is not yet checked. |

---

## 5. Party Hijacking, Guest Characters & Story Workarounds

Vanilla FF9 scripts constantly call `FF9Play_SetParty`, `FF9Play_Add`, and `FF9Play_Delete` to force story parties or delete party members.

- **Hijack & Clone Prevention ([`APPartyManager.cs`](../../client/Gameplay/APPartyManager.cs)):**
  - `APReceiver` tracks `_recruitedCharacters` (`HashSet<CharacterId>`, seeded with `Zidane`).
  - Cecil detours on `ff9play.FF9Play_SetParty`, `FF9Play_Add`, and `FF9Play_Delete` block unrecruited characters, block unauthorized swaps when `!AllowAuthoritativePartyChange && !HasUserControl() && !IsInPartyMenu()`, prevent duplicate character clones across active slots `0..3`, and call `AssignFallbackLeader` so slot 0 is never empty.
  - `EnforceCleanPartyState()` runs in `APBootstrap.OnGameLoopUpdate()` (deferred while `PartySetting` menu is open, `BUG-065`), syncing `SavedParty` and `EventEngine.SetupPartyUID` (`RefreshEnginePartyUID`).
- **Guest Characters (Cinna, Marcus, Blank, Beatrix):**
  - `Cinna` (`1008`), `Marcus` (`1009`), and `Blank` (`1010`) are `useful` unlocks; `Beatrix` (`1011`) is `progression`. Until their unlock item is received, `IsCharacterRecruited` returns `false`, so story sequences (e.g., Evil Forest, Treno, Alexandria Disc 2) cannot inject them into the party or keep them after leaving.
  - **Stage-Play Presets:** `Maps 60, 62, 67` swap Zidane/Cinna/Marcus/Blank to `Stage*` preset IDs; `RestoreStagePlayCharacterPresets()` restores normal presets off those maps.
- **Party Menu (`F11` / `PartySettingUI`, `BUG-026` & `BUG-065`):**
  - Vanilla `PartySettingUI` softlocks if `< 4` characters exist in the roster. `APPartyManager.SanitizePartySettingInfo` (hooked via `PartySettingUI.Show` & `FF9Party_Check` and called by `APHotkeys.OpenPartyMenuInternal`) strips unrecruited characters and clamps `party_ct` and `exact_party_ct` to `Math.Min(4, available.Count)`.
  - `OpenPartyMenuInternal` uses `EventService.OpenPartyMenu(info)` (never raw `ChangeUIState(16)`) so `FieldHUD`/`WorldHUD` are cleanly hidden.
- **Empty Party Slot `REQSW`/`REQEW` Deadlocks:**
  - Field scripts calling `requestAcceptable(p, ...)` on unassigned party slot UIDs `251..254` hang indefinitely when `p == null`. `OnBeforeGetObjByUID` + `ShouldBypassEmptyPartySlotRequest` return `true` to prevent softlocks.
- **Garnet Story Debuffs & Desert Palace Candles:**
  - `ClearGarnetStoryDebuffFlags()` zeros `gEventGlobal[17]` (`GARNET_DEPRESS_FLAG`, random action skip) and `gEventGlobal[18]` (`GARNET_SUMMON_FLAG`, 4x summon MP cost).
  - `SwapLeaderForDesertPalace()` / `RestoreLeaderAfterDesertPalace()` swap a candle-capable leader (`Eiko, Vivi, Steiner, Freya`) into slot 0 for Desert Palace candle rooms (`APPartyManager.StoryWorkarounds.cs`).
- **Pandemonium "You're Not Alone!" (`Battles 155, 160, 163`) & Plant Brain (`Battle 303`, `BUG-054` / `BUG-066`):**
  - `ShouldSuppressBattleCharacterSpoofForBattle` disables Memoria's `btl_scrp.CheckForExpectedCharacters` spoofing on `303` (Plant Brain), `155` (Amdusias), `160` (Abadon), and `163` (Shell Dragon) — otherwise `GetHackedSerialNumber` hides Zidane or spoofs Steiner as Quina, which breaks Abadon's Turn-3 `RunBattleCode(35, 0)` (Enable ATB) block and softlocks!
  - `EnsureYouAreNotAloneBattleUnitsVisible()` restores orphaned Amarant (`155`) and Garnet (`163`) via `btl_sys.AddCharacter`, and calls `btl_scrp.SetBattleData(35u, 0)` if Abadon (`160`) stalls ATB (`btl_phase == 1`) when Steiner is absent.

---

## 6. Save Synchronization & Title Screen Safety

- **Anti-Duplication Sidecar ([`APSaveManager.cs`](../../client/Gameplay/APSaveManager.cs)):**
  - Every save/autosave writes a sidecar JSON (`Slot{slotId}_{saveId}_ap.json` or `Autosave_ap.json`) storing `LastReceivedIndex`, `SeedName`, `CheckedLocations`, `RecruitedCharacters`, `ReceivedKupoNuts`/`RedeemedKupoNuts`, `TrackedVehicle*`, `CollectedCardIds`, `OzmaDefeated`, and progressive sidequest counters.
  - On load (`OnLoadCompleted` / `OnAutoloadCompleted`), `APSaveManager` clears `APReceiver`'s in-memory queue/history, restores sidecar state (resetting `LastReceivedIndex = 0` if seed mismatches or no sidecar exists), and calls `ReplayMissingItems()`:
    - Indices `0 .. LastReceivedIndex - 1` rebuild non-inventory unlock state (passes, keys, progressive Chocobo/sidequests) **without** re-granting consumables, equipment, or Gil packs.
    - Indices `>= LastReceivedIndex` are enqueued normally for delivery.
- **Title Screen `fldMapNo = 100` Trap (`APReceiver.cs` & `APSaveManager.cs`):**
  - `FieldState.Awake()` pre-populates `fldMapNo = 100` while the player is still on the Title Screen (`UIManager.State == 20`).
  - `APReceiver.IsSceneAndUIStateSafeForDelivery()` explicitly requires `SceneDirector.CurrentScene` to be `"FieldMap"` or `"WorldMap"` and blocks delivery during UI states `0` (Initial), `3` (BattleHUD), `17` (BattleResult), `19` (GameOver), `20` (Title), `23` (Quit), `25..27` (Endings).
  - `TitleUI` New Game / Continue / Load / Autosave clicks are gated by `APSaveManager.IsTitleLoadAllowed()` (`APClientManager.Instance.IsInitialSyncComplete`) so players cannot load into a save before `SlotData` and initial items arrive.

---

## 7. Enemy & Economy Scaling Traps

- **Enemy Level Scaling & `Level 5 Death` / `Level 4 Holy` ([`APEnemyScalingManager.cs`](../../client/Scaling/APEnemyScalingManager.cs)):**
  - World Map encounters scale to active party average level (`GetAveragePartyLevel`, slots `0..3` first); dungeons/cities scale to `region_target_levels` from `slot_data` (or remain vanilla when `all_passes != 0`). Friendly Monsters and Ragtime Mouse (`ExcludedSpecialBattleIds`) are excluded.
  - **Important Caveat:** `APEnemyScalingManager` writes `btl.level` and `enemy.et.level` directly to `(byte)Clamp(targetLevel, 1, 99)` with **no** level-divisibility avoidance logic. Consequently, `Level 5 Death` and `Level 4 Holy` check against the enemy's scaled `targetLevel` (e.g., an enemy scaled to level 20 becomes vulnerable to both).
- **AP Preservation & Reward Multipliers:**
  - `ComputeScaledStats` scales `HP`, `STR`, `MGC`, `PDEF`, `MDEF`, `SPD`, `SPR`, `bonus_exp`, and `bonus_gil`, but **leaves base enemy AP (`enemy.et.bonus_ap`) untouched**.
  - At battle end (`ApplyBattleRewardMultipliersIfNeeded`, on Victory `1`/`2` or EnemyFlee `7`), `battle.btl_bonus.exp` and `battle.btl_bonus.ap` are multiplied by `ExpMultiplier` (default `3`, cap `9,999,999`) and `ApMultiplier` (default `3`, cap `9,999`).
- **Scripted Threshold Fights & Phantom HP Buffers (`BUG-055`):**
  - **+10,000 HP Buffers (`TenThousandHpBufferBattles`, 37 IDs):** Fights like Beatrix (`4, 299, 73`), Pandemonium gauntlet (`155, 160, 163`), Ozma (`57, 211`), Hades (`191`), and Necron (`938`), or any enemy with `(enemy.info.flags & 4) != 0`, carry a vanilla `+10,000` HP death-threshold buffer. `ComputeScaledStats` subtracts `10000u` before scaling and re-adds it only when allowed.
  - **Pandemonium Phantom Buffer Fix:** `IsTenThousandHpBufferActiveForParty(battleId, hasZidane, hasGarnet, hasFreya, hasAmarant)` checks whether the party actually contains the cutscene characters needed to clear the buffer (`155`: Zidane+Freya+Amarant; `160`: Zidane; `163`: Zidane+Garnet). When missing, the `+10,000` HP buffer is **stripped** (even when scaling is off) and `enemy.info.flags &= ~4` is cleared so the boss can die normally.
  - **Inverted 65k HP Script Battles (`Inverted65kHpScriptBattles`, 14 IDs):** Battles such as `74, 316..318, 326, 865..867, 872..874, 892..893, 934` compute damage thresholds via `65535 - hp`, so `MaxHp` is capped at **`55000u`** instead of `999999u` to prevent unsigned underflow.
- **Economy & Shop Traps (`APShopScalingManager`, `APFrogManager`):**
  - `Shop 17` is an alias for `Shop 19` (Daguerreo Weaponsmith), and `Shop 7` on `Map 1414` (Fossil Roo Treasure Hunter) is remapped to canonical `Shop 40` (`BUG-027`).
  - `Vaccine` (`246`) is pinned in the base tier of `ConsumableOnly` essentials (`{236, 240, 246}`, `BUG-062`).
  - `APFrogManager.ClampIncrementForMilestones` clamps `FrogHandler.Increment()` so `frog_catching_multiplier` cannot jump past any unclaimed Quale milestone (`2, 5, 9, 15, 23, 33, 45, 99`).

---

## 8. Native Dialog & Scout Cache (`APDialogHook`, `APMoogleWarpManager`, `APEraPromptUI`)

- **Pickup Dialog Rewriting (`APDialogHook.cs`):**
  - `APLocationInterceptor` calls `APClientManager.FormatPickupDialogMessage(locationId, locationName)` (reading `_scoutCache` populated by `LocationScouts`) and passes it to `APDialogHook.SetPendingItemDialog(...)`.
  - `RewriteDialogPhraseIfPending` intercepts `Dialog.set_Phrase`:
    - Suppresses `"Env Play()"` / `"Error Env"` empty-party debug popups (`"[TIME=1][ENDN]"`).
    - Enforces a **2.0-second TTL** (`UtcNow - _pendingTimestamp > 2.0s` expires stale messages so unrelated NPC dialogs are never overwritten).
    - Skips overhead icon bubbles (`"[ICON="`) and choice menus (`"[CHOO]"`, `"{Choice}"`).
    - Wraps the replacement with `"[STRT=0,1]"` (preserving `"[CENT]"` and trailing `"[TIME=...]"`).
- **Native Choice Menus (`APMoogleWarpManager` & `APEraPromptUI`):**
  - `APMoogleWarpManager.OnDialogSetPhrase` (chained immediately after `RewriteDialogPhraseIfPending` in `PatchMoogleWarpMenus`) injects `"Exit to World Map"` on field Moogles (`Id=2`) & Memoria Save Spheres (`Id=7`), and `"Return to Start"` on World Map Moguo (`Id=5`).
  - `APEraPromptUI.TryOpenNativeEraDialog` allocates a dialog from `DialogManager` with `IsETbDialog = true` and `Id = 9` so Memoria's `NGUIText.Align` preserves `[CHOO]` cursor indentation.

---

## 9. World Map Vehicle & User-Control Locks

- **Boarding/Landing Clipping (`BUG-012`, `APEngineTracer.cs`):**
  - Overriding `ff9.GetUserControl()` unconditionally to `true` broke Chocobo, Blue Narciss, Hilda Garde 3, and Invincible mount/dismount/takeoff/landing animations.
  - `HasActiveWorldMapScriptLock()` checks `mapvars[30, 32, 35, 37, 41]`, and `ShouldGrantWorldUserControl()` honors script locks for **`1.5s`** (`WorldControlLockGraceSeconds`) before treating a lock as stuck and granting recovery control.
- **Airship Persistence Across Saves/Exits (`BUG-021`, `BUG-067`):**
  - `APSaveState` persists `_trackedVehicleAbsPos` and `_trackedVehicleWasAirship` so Game Over / Continue never resets the airship far away from the player.
  - `ResolveAerialDungeonReturnTransport()` and `UpdateWorldReturnPosition()` preserve active/saved flying transports (`9` on `9008`, `8` on `9007`, `6` on `9003`) at hover altitude when exiting Terra or Memoria after a mid-dungeon save/reload.
