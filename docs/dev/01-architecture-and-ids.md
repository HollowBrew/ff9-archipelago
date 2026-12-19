# 01. High-Level Architecture & ID Allocation Map

This chapter explains the end-to-end runtime architecture across Unity Doorstop, `Mono.Cecil` IL patching, the C# Memoria mod (`Memoria.Archipelago.dll`), the local TCP Bridge / Archipelago Launcher client, and the Python `.apworld`, followed by the complete **ID Allocation Map**.

---

## 1. End-to-End Runtime Layers

### 1.1 Bootstrapper: Unity Doorstop (`tools/Doorstop/`)

Final Fantasy IX (Steam PC) runs on Unity 5 / Mono (`x64\FF9.exe`) extended by **Memoria**. Instead of requiring a separate launcher to inject code after startup, the mod uses **Unity Doorstop v4.6.0** (`tools/Doorstop/x64/version.dll`, `tools/Doorstop/x64/winhttp.dll`, `tools/Doorstop/x86/winhttp.dll`):

1. When `FF9.exe` launches, Windows resolves the proxy DLL (`version.dll` packaged by `scripts/build_mod_package.py` alongside `x64/doorstop_config.ini`).
2. `doorstop_config.ini` sets:
   ```ini
   [General]
   enabled=true
   target_assembly=FF9_Data\Managed\Memoria.Archipelago.dll
   ```
3. Before Unity initializes game types or JIT-compiles `Assembly-CSharp.dll`, Doorstop loads `Memoria.Archipelago.dll` into the Mono domain and invokes `Doorstop.Entrypoint.Start()` (defined in [`client/Core/APBootstrap.cs`](../../client/Core/APBootstrap.cs)).
4. `Doorstop.Entrypoint.Start()` executes three steps in strict order:
   - Calls `APBootstrap.SetupPaths()` to resolve `GameDirectory`, `ManagedDirectory` (`x64\FF9_Data\Managed` or `FF9_Data\Managed`), `ModDirectory` (`Archipelago`), `LogsDirectory` (`ap_logs`), and `ConfigFilePath` (`archipelago.ini`).
   - Calls `APAutoPatcher.EnsurePatched(gameDir, managedDir)` so `Assembly-CSharp.dll` contains every required IL detour **before** Unity loads it.
   - Calls `APBootstrap.Initialize()`, which initializes `APEngineSafety`, creates a persistent `GameObject("Memoria.Archipelago.Bootstrap")` marked `DontDestroyOnLoad`, subscribes `OnGameLoopUpdate` to `Memoria.Prime.GameLoopManager.Update`, hooks `APLocationInterceptor.Initialize()`, starts `APBridgeClient.Instance.Start()`, and optionally starts direct `APClientManager.Instance.ConnectAsync(...)` if `AutoConnect=1` in `archipelago.ini`.

> [!NOTE]
> `APBootstrap` also carries `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] public static void RuntimeInit()` as a secondary initialization entry point (for example, if `Memoria.Prime.dll` was patched directly by `Patcher.exe --patch` to call `APBootstrap.Initialize()` in `GameLoopManager.RaiseStartEvent()`). `APBootstrap._initialized` + `_initLock` make `Initialize()` idempotent.

---

### 1.2 Non-Destructive IL Patching (`Mono.Cecil`)

This repository **does not use Harmony**. All game detours are static IL injections performed via **`Mono.Cecil`** (`0.10.4` in `client/Memoria.Archipelago.csproj` for `.NET 3.5` / Unity Mono compatibility; `0.11.5` in `tools/Patcher/Patcher.csproj` for `.NET 4.7.2` / `.NET 8.0`).

Why `Mono.Cecil` local patching instead of distributing a modified `Assembly-CSharp.dll`?
- **Copyright & Licensing:** `Assembly-CSharp.dll` contains Square Enix's compiled game logic. Redistributing it would violate Square Enix's copyright and the project's MIT license. Patching locally on the user's machine keeps the repository 100% clean of copyrighted game binaries.
- **Memoria & Mod Compatibility:** If a player updates Memoria or installs another mod that modifies `Assembly-CSharp.dll`, `APAutoPatcher` detects missing hooks on boot, saves a clean backup (`Assembly-CSharp.dll.archipelago_backup`, adopting legacy `Assembly-CSharp.original.bak` if present), and re-injects all Archipelago hooks in-process.
- **Single Source of Truth:** [`tools/Patcher/Patcher.csproj`](../../tools/Patcher/Patcher.csproj) compiles `..\..\client\Patching\APCecilPatcher*.cs` directly via MSBuild linked `<Compile Include=...>` items, so both in-process `APAutoPatcher` and standalone CLI `Patcher.exe` apply the exact same 25 patch methods.

Boot-time verification flow in [`client/Patching/APAutoPatcher.cs`](../../client/Patching/APAutoPatcher.cs):
1. `IsAlreadyPatched(targetDll)` opens `Assembly-CSharp.dll` with `FileShare.ReadWrite`, reads up to 10 MB as ASCII, and verifies that **all 50 strings** in `RequiredPatchSymbols` are present. This avoids full Cecil metadata parsing on normal boots.
2. If any symbol is missing, `PatchAssemblyCSharpDirect()` backs up `Assembly-CSharp.dll` to `Assembly-CSharp.dll.archipelago_backup` (if not already backed up), reads the assembly in memory via `DefaultAssemblyResolver`, ensures an `AssemblyNameReference` to `Memoria.Archipelago`, calls `APCecilPatcher.ApplyAllPatches(assembly, apAsmRef)`, writes `Assembly-CSharp.dll.tmp`, and deploys via `APCecilPatcher.SafeDeployFile(...)`.
3. If in-process patching throws an exception, `APAutoPatcher` searches 5 candidate directories for `Patcher.exe` and runs `Patcher.exe --patch "<gameDir>"` (30s timeout).
4. `scripts/Uninstall.bat` restores `Assembly-CSharp.dll` and `Memoria.Prime.dll` from `.archipelago_backup` (or legacy `.original.bak`).

---

### 1.3 Outbound & Inbound Data Flow

The client supports two transport modes managed transparently by [`APClientManager`](../../client/Network/APClientManager.cs) and [`APBridgeClient`](../../client/Network/APBridgeClient.cs):
- **Primary (Archipelago Launcher Bridge):** `APBridgeClient` connects over loopback TCP (`127.0.0.1:28929`, newline-delimited UTF-8 JSON) to the Python client (`world/client.py`) running inside the Archipelago Launcher. Players only connect once in the Launcher — no manual `archipelago.ini` host/port/slot editing required.
- **Fallback (Direct WebSocket):** `APClientManager` connects directly to the Archipelago server using `Archipelago.MultiClient.Net` (`0.6.7` protocol, `ItemsHandlingFlags.AllItems`, `tags: ["AP"]`) configured via `archipelago.ini` and `F5`.

```text
================================================================================
                          OUTBOUND PIPELINE (Checks & State)
================================================================================

  In-Game Trigger
   |- Field Item / Key Item ------> ff9item.FF9Item_Add_Generic (Cecil detour)
   |- Field Gil Reward -----------> EventEngine.DoEventCode ADD_GIL (Cecil detour)
   |- Boss / Superboss / Goal ----> FF9.btl_sys.ManageBattleEnd (Cecil postfix)
   |- Shop Sanity Purchase -------> ShopUI.OnKeyConfirm (Cecil prefix)
   |- Card Sanity Pickup ---------> QuadMistDatabase.Add / MiniGame_SetCard
   '- Chocograph / Dead Pepper ---> APChocoboManager polling + World Map intercept
          |
          v
  Subsystem Interceptor / Manager
   |- APLocationInterceptor (filters disabled item_types, IsInboundDelivery guard)
   |- APBossManager / APGoalManager / APShopScalingManager / APCardManager / APChocoboManager
          |
          v  (mapId, entitySid, lookupItemId)
  APLocationMapper
   '- Resolves canonical AP locationId + name; triggers APDialogHook.SetPendingItemDialog()
          |
          v
  APClientManager
   |- [If Bridge Connected] --> APBridgeClient (TCP 127.0.0.1:28929 JSON) --> world/client.py
   '- [Else Direct WS] -------> Archipelago.MultiClient.Net WebSocket
                                       |
                                       v
                              Archipelago Server

================================================================================
                          INBOUND PIPELINE (Items & SlotData)
================================================================================

  Archipelago Server
   |--> world/client.py (TCP 28929) --> APBridgeClient
   '--> Direct WebSocket -------------> APClientManager
                                             |
          +----------------------------------+----------------------------------+
          | (On Connected / SlotData)                                           | (On ReceivedItems)
          v                                                                     v
  SyncFromSlotData() to 12 Managers:                                   APReceiver.EnqueueAPItem()
   - APSpawnManager, APEnemyScalingManager, APShopScalingManager,       - Dedups via APSaveState.LastReceivedIndex
     APBossManager, APGoalManager, APChocoboManager, APFrogManager,       & _inFlightItemIndex
     APStellazzioManager, APCoffeeManager, APCardManager,              - Stores in _queue (_queueLock)
     APLocationInterceptor, APEntranceManager                                   |
                                                                                v (Unity Main Thread)
                                                                       APBootstrap.OnGameLoopUpdate()
                                                                        -> APReceiver.Update()
                                                                        -> IsSafeToDeliver()
                                                                           (FieldMap/WorldMap only,
                                                                            safe UIManager.State,
                                                                            not in battle/ending)
                                                                                |
                                                                                v
                                                                       APReceiver.DeliverItem()
                                                                        |- Sets IsInboundDelivery = true
                                                                        |- Grants item / Gil / Character /
                                                                        |  Chocobo / Pass / Quest item
                                                                        |- Increments LastReceivedIndex
                                                                        '- Pushes APNotificationOverlay banner
```

---

### 1.4 Python `.apworld` Architecture (`world/`)

The Archipelago multiworld package lives in [`world/`](../../world/) and packages into `dist/ff9.apworld` (container version `7` injected by `scripts/package_apworld.py`).

- **Generator Lifecycle (`world/__init__.py` -> `FFIXWorld`):**
  1. `generate_early()`: Validates mutually incompatible option combinations (`card_sanity` vs. `randomize_card_pickups`; non-Mist `starting_zone` requiring `randomize_items`; enough non-excluded locations for required progression items after accounting for disabled side quests and standard `exclude_locations`) and invokes `_apply_early_items()` for non-Mist starting zones (`Progressive Airship` for Forgotten Continent, `Blue Narciss` for Outer/Lost/Archipelago).
  2. `create_regions()`: Delegates to [`world/regions.py`](../../world/regions.py) (`create_regions(self)`) to instantiate 70 regions and wire entrances, filters `location_table` via `_get_enabled_location_types()`, `_is_permanently_omitted_location()`, and `_is_location_disabled_by_options()` (omitting disabled side-quest and Treno beast drop checks so they stay vanilla), and locks `"Victory"` onto `"Crystal World - Defeat Necron"`.
  3. `set_rules()`: Delegates to [`world/rules.py`](../../world/rules.py) (`set_rules(self)`) to attach terrain/key-item/character access lambdas, Shop Sanity `GIL_PACK_ITEMS` item rules, and the completion condition (`Victory`, plus Ozma defeat flag when `goal == defeat_ozma_and_necron`).
  4. `create_items()`: Builds the item pool respecting `all_passes` (precollected via `multiworld.push_precollected`), active side quests (`mognet_side_quest`, `chocobo_side_quest`, `stellazzio_side_quest`, `coffee_side_quest`), `useful` item slot budgets, deterministic equipment catalog sizing, doubled `EARLY_SYNTH_INGREDIENT_GAME_IDS` when `shop_sanity=1`, Gil packs, and consumable filler padding.
  5. `fill_slot_data()`: Exports 34 YAML options from `FFIXOptions`, `dungeon_scaling_enabled` (`scale_enemies and not all_passes`), `shop_scaling_enabled` (`scale_shops and not all_passes`), plus `region_tiers` and `region_target_levels` computed by `compute_region_accessibility(self)` in [`world/scaling.py`](../../world/scaling.py).
- **Standalone / Launcher Client (`world/client.py`):**
  - Registers `"Final Fantasy IX Client"` with `worlds.LauncherComponents`.
  - Runs `FFIXContext(CommonContext)` and hosts the async TCP bridge server on `127.0.0.1:28929`.
  - Automatically detects the Steam FF9 install via Windows Registry (`Steam App 377840`) or standard library paths and synchronizes fallback `archipelago.ini` (`AutoConnect = 0` so the Launcher bridge remains primary).
  - Relays `RoomInfo`, `Connected`, `ReceivedItems`, `ScoutCache`, `PrintJSON`, `Bounced`, `Resync`, and `Status` to the C# mod, and translates `LocationChecks`, `Goal`, `DeathLink`, `MapUpdate` (updates DataStorage key `ff9_map_{team}_{slot}` for PopTracker), and `Sync` back to the AP server.

---

## 2. Complete ID Allocation Map

### 2.1 Location IDs (`world/locations.py` — 1,259 Total Entries)

Base constant: `LOCATION_BASE_ID = 19,000,000` (C# `APLocationMapper.BaseLocationId = 19000000L`).

| Category (`item_type`) | Count | Formula | Exact Numeric Range | Notes & C# Owner |
| :--- | :---: | :--- | :--- | :--- |
| **Starting Inventory** (`items`, region `Menu`) | 5 | `19,000,000 + (1..5)` | `19,000,001` – `19,000,005` | Potion (`19000001`), Hi-Potion (`19000002`), Phoenix Down (`19000003`), Tent (`19000004`), Moonstone (`19000005`). Dispatched by `APSpawnManager` (`mapId = -1`). |
| **Field Locations** (`items`, `chests`, `hidden_chests`, `cards`, `gil_rewards`, `important_key_items`) | 534 *(539 incl. 5 Start Inv.)* | Primary: `19,000,000 + (map_id * 1000) + entity_sid`<br>Multi-reward occurrence `k >= 1` on same `(map_id, entity_sid)`: `19,000,000 + (100,000,000 * k) + (map_id * 1000) + entity_sid` | `19,051,008` – `1,421,955,009`<br>• `items` (113 incl. Start): `19,000,001` – `721,950,009`<br>• `chests` (155): `19,057,005` – `21,714,020`<br>• `hidden_chests` (56): `19,051,008` – `21,919,003`<br>• `cards` (60): `19,101,012` – `1,421,955,009`<br>• `gil_rewards` (47): `19,051,009` – `21,712,017`<br>• `important_key_items` (108): `19,115,002` – `921,952,009` | Must match `APLocationMapper.Data.cs` 1:1 (enforced by `tests/world/test_locations_and_parity.py`). Note: `Prima Vista/Cargo Room (Map 51)` (`19051008`, `19051009`) and 53 dead Kupo Nut entries are omitted at `create_regions()` time. |
| **Shop Sanity** (`shops`) | 537 *(22 shops)* | `SHOP_LOCATION_BASE_ID + (shop_id * 100) + slot_index`<br>`SHOP_LOCATION_BASE_ID = 69,000,000` | `69,000,000` – `69,004,021` | Shop IDs `0..16, 18..20, 22, 40`. Excludes pre-flag Disc 3 variants (`17`, `21`), repeatable consumable-only shops (`25..31`), and synthesis shops (`32..39`). Handled by `APShopScalingManager.ShopSanityUI.cs`. |
| **Story Bosses** (`bosses`) | 41 | `BOSS_LOCATION_BASE_ID + primary_battle_id`<br>`BOSS_LOCATION_BASE_ID = 79,000,000` | `79,000,000` – `79,000,937` | `11` Disc 1, `11` Disc 2, `12` Disc 3, `7` Disc 4. Result modes: `victory`, `interruption`, `enemy_flee`. Handled by `APBossManager.cs`. |
| **Superbosses** (`superbosses`) | 9 | `79,000,000 + primary_battle_id` | `79,000,014` – `79,000,930` | Zaghnol (`14`), Ozma (`211`, alt `57`), Hades (`191`), Quale (`330`), Behemoth (`339`), Catoblepas (`340`), Amdusias (`341`), Griffin (`342`), Tantarian (`930`). Handled by `APBossManager.cs`. |
| **Card Sanity** (`card_sanity`, region `Menu`) | 100 | `CARD_LOCATION_BASE_ID + card_id`<br>`CARD_LOCATION_BASE_ID = 89,000,000` | `89,000,000` – `89,000,099` | One check per Tetra Master card species (`0..99`). Handled by `APCardManager.cs`. |
| **Chocograph Digs** (`chocographs`) | 24 | `CHOCOGRAPH_LOCATION_BASE_ID + chocograph_id`<br>`CHOCOGRAPH_LOCATION_BASE_ID = 99,000,000` | `99,000,001` – `99,000,024` | Chocographs `1..24`. Handled by `APChocoboManager.cs`. |
| **Dead Pepper Spots** (`dead_peppers`) | 8 | `DEAD_PEPPER_LOCATION_BASE_ID + pepper_id`<br>`DEAD_PEPPER_LOCATION_BASE_ID = 99,000,100` | `99,000,101` – `99,000,108` | `3` mountain cracks + `5` ocean dive spots (`1..8`). Handled by `APChocoboManager.cs`. |
| **Goal Event** (`goal`) | 1 | `None` *(event location)* | `None` | `"Crystal World - Defeat Necron"` in region `"Crystal World"`; locked with `"Victory"`. |

---

### 2.2 Item IDs (`world/items.py` — 299 Total Entries)

Base constant: `ITEM_BASE_ID = 190,000`. Formula: `ap_item_id = 190,000 + game_id` (decoded by `APReceiver.MapAPItemIdToGameId` in [`client/Network/APReceiver.cs`](../../client/Network/APReceiver.cs)).

| Category | Count | `game_id` Range | Exact AP ID Range | Classification & Delivery Behavior |
| :--- | :---: | :--- | :--- | :--- |
| **Weapons** | 88 | `0` – `87` | `190,000` – `190,087` | Band 0–1 early gear = `filler`; Band 2–4 / rare = `useful`. |
| **Armlets & Gloves** | 24 | `88` – `111` | `190,088` – `190,111` | Band 0–1 = `filler`; Band 2–4 = `useful`. |
| **Hats & Helms** | 36 | `112` – `147` | `190,112` – `190,147` | Band 0–1 = `filler`; Band 2–4 = `useful`. |
| **Armor & Robes** | 44 | `148` – `191` | `190,148` – `190,191` | Band 0–1 = `filler`; Band 2–4 = `useful`. |
| **Accessories** | 32 | `192` – `223` | `190,192` – `190,223` | Band 0–1 = `filler`; Band 2–4 = `useful`. *(Total equipment `0..223` = 224 items; 52 `EARLY_SYNTH_INGREDIENT_GAME_IDS` are doubled when `shop_sanity=1` and slots allow.)* |
| **Jewels / Eidolon Gems** | 10 | `225` – `235` *(no `232`)* | `190,225` – `190,235` | `useful` (`Amethyst` through `Lapis Lazuli`). |
| **Consumables** | 16 | `236` – `254` | `190,236` – `190,254` | `3` `useful` (`Elixir` `239`, `Phoenix Pinion` `249`, `Dead Pepper` `252`), `13` `filler` (`Potion` `236`, etc.). |
| **Key Items, Vehicles, Passes & Mognet** | 28 | `256` – `324` | `190,256` – `190,324` | `progression` (`Kupo Nut` `294` uses `progression_deprioritized_skip_balancing`). Includes `Progressive Airship` (`256`, x2), `Blue Narciss` (`257`), Bells/Keys/Mirrors (`259..266`), Passes/Crests/Pearl (`270..285, 288`), `Kupo Nut` (`294`, x6), `Superslick` (`324`, x1). |
| **Tetra Master Card (Item)** | 1 | `512` | `190,512` | `Zombie Card` (`filler`). *(IDs `512..611` -> `190,512..190,611` are reserved for card item rewards.)* |
| **Character Unlocks** | 11 | `1001` – `1011` | `191,001` – `191,011` | `8` `progression`: Vivi (`1001`), Garnet (`1002`), Steiner (`1003`), Freya (`1004`), Quina (`1005`), Eiko (`1006`), Amarant (`1007`), Beatrix (`1011`). `3` `useful`: Cinna (`1008`), Marcus (`1009`), Blank (`1010`). *(Zidane `1000` starts recruited.)* |
| **Progressive Chocobo & Sidequests** | 4 | `1020` – `1023` | `191,020` – `191,023` | `Progressive Chocobo` (`1020`, x5, `progression`), `Progressive Chocograph` (`1021`, x24 when enabled, `progression`), `Progressive Stellazzio` (`1022`, x13 when enabled, `progression_deprioritized_skip_balancing`), `Progressive Rare Coffee` (`1023`, x3 when enabled, `progression_deprioritized_skip_balancing`). |
| **Gil Packs** | 4 | `2001` – `2004` | `192,001` – `192,004` | `500 Gil` (`2001`), `1,000 Gil` (`2002`), `2,500 Gil` (`2003`), `5,000 Gil` (`2004`) (`filler`; excluded from Shop Sanity slots). |
| **Event Item** | 1 | `0` (`code=None`) | `None` | `"Victory"` (`progression`). |

#### Progressive Pass & Vehicle Tiers

| Item Name | AP ID (`game_id`) | Pool Copies | Unlocks by Tier |
| :--- | :---: | :---: | :--- |
| `Progressive Airship` | `190,256` (`256`) | `2` | 1: `Hilda Garde 3` (`wldMapNo = 9007`); 2: `Invincible` (`wldMapNo = 9008`, Memoria flight) |
| `Progressive Chocobo` | `191,020` (`1020`) | `5` | 1: Field (Yellow); 2: Reef (Light Blue); 3: Mountain (Red); 4: Sea (Dark Blue); 5: Sky (Gold) |
| `Progressive Alexandria Pass` | `190,270` (`270`) | `4` | 1: Disc 1; 2: Disc 2; 3: Disc 3; 4: Disc 4 |
| `Progressive Lindblum Pass` | `190,271` (`271`) | `3` | 1: Disc 1; 2: Disc 2; 3: Disc 3 (`Cid's Potion Quest`) |
| `Progressive Dali Pass` | `190,272` (`272`) | `2` | 1: Disc 1; 2: Disc 4 |
| `Progressive Treno Crest` | `190,283` (`283`) | `2` | 1: Disc 2; 2: Disc 3 |
| `Progressive Black Mage Pass` | `190,274` (`274`) | `2` | 1: Disc 2; 2: Disc 4 |
