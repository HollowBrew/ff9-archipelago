# Final Fantasy IX Archipelago Mod - Architecture & Open-World Design (Disc 4 "Free Enterprise" Model)

## 1. Executive Summary & Design Vision

Rather than forcing the player through Final Fantasy IX's 40-hour linear narrative with unskippable cutscenes, scripted sequence locks, and destroyed towns, this Archipelago implementation adopts an **Open-World "Free Enterprise" Randomizer Model** starting on **Disc 4**.

On Disc 4:
- The entire planet of Gaia is fully populated in its endgame state.
- All four continents are physically accessible on the World Map.
- The endgame dungeon (Memoria / Crystal World) is present and serves as the ultimate goal.
- Towns, dungeons, and side quests are gated by **Key Items / Passes**, **Transport Tiers**, and **Character Unlocks** distributed throughout the multiworld.
- Player spawns on the **Mist Continent** outside Lindblum/Alexandria with Level 1 solo Zidane, basic equipment, and a clean inventory.

> **Developer Note — Offline Test Isolation (`NoInlining` `*Internal()` Pattern):**  
> Many C# manager methods wrap Unity/Memoria engine calls in a `[MethodImpl(MethodImplOptions.NoInlining)] private static void FooInternal()` helper inside a `try/catch`. This prevents the .NET JIT compiler from eagerly resolving Unity/Memoria native/ECall types when running `Memoria.Archipelago.Tests.exe` outside the Unity player. Keep that isolation intact when refactoring methods called by offline tests.

---

## 2. World Structure & Progression Hierarchy

```mermaid
flowchart TD
    Start["World Map Start (Disc 4 - Mist Continent Outside Lindblum)"] --> Transport{"Transport Tiers"}
    
    subgraph Transport Tiers
        T1["Tier 1: Foot / Yellow Chocobo<br/>(Mist Continent Only - Lv 1-5 Encounters)"]
        T2["Tier 2: Blue Narciss (Sea Ship)<br/>(Coastal Access to Outer & Lost Continents)"]
        T3["Tier 3: Hilda Garde 3 / Invincible<br/>(Full Global Flight & High Plateaus)"]
        T4["Tier 4: Chocobo Evolutions (Reef/Mountain/Sea/Sky)<br/>(Cracks, Dive Spots & Chocobo Paradise)"]
    end
    
    Transport --> T1
    Transport --> T2
    Transport --> T3
    Transport --> T4

    subgraph Key Item Gates
        K1["Alexandria Pass --> Alexandria Town & Steeple"]
        K2["Lindblum Pass --> Lindblum Castle & Districts"]
        K3["Treno Crest --> Treno (Auction House & Stella Checks)"]
        K4["Gizamaluke Bell --> Gizamaluke's Grotto"]
        K5["Protection Bell --> Burmecia Palace"]
        K6["Continental Key --> South Gate & Fossil Roo"]
        K7["4 Elemental Mirrors --> Oeilvert, Desert Palace & Memoria"]
        K8["Gulug Stone --> Mount Gulug"]
    end

    subgraph Character Roster
        C1["Starting Character: Zidane (Solo Lv 1)"]
        C2["Multiworld Unlocks: Vivi, Garnet, Steiner, Freya, Quina, Eiko, Amarant, Beatrix"]
    end

    subgraph Victory Goals
        G1["Goal: Defeat Necron (Crystal World)"]
        G2["Goal: 4 Chaos Guardians (Memoria)"]
        G3["Goal: Superbosses (Ozma & Hades)"]
    end

    T1 --> K1
    T1 --> K2
    T1 --> K3
    T1 --> K4
    T1 --> K5
    T1 --> K6
    T2 --> K8
    T3 --> K7
    K7 --> G1
```

---

## 3. Core Gameplay Systems & Technical Detours

### A. Spawning & Save Lifecycle (`APSpawnManager` & `TitleUI.<OnNewGameButtonClick>b__134_0`)
- **Direct New Game Injection**:
  - In vanilla FF9, `TitleUI.<OnNewGameButtonClick>b__134_0` calls `SceneDirector.Replace("FieldMap")` targeting `fldMapNo = 70` (Alexandria Cargo Room cutscene).
  - In Memoria Archipelago, `TitleUI.<OnNewGameButtonClick>b__134_0` is detoured directly to `APSpawnManager.OnNewGameClicked()`:
    1. Sets Disc 4 scenario counter & environment: `ff9.w_frameScenePtr = 11090` and `ff9.w_frameDisc = 4`.
    2. Sets `FF9StateSystem.Common.FF9.wldMapNo = 9000` (Gaia Mist Continent World Map, mapping to `EVT_WORLD_WORLD00.eb`).
    3. Sets `FF9StateSystem.Common.FF9.wldLocNo = 68` (Gaia World Map location text ID in `eventIDToMESID`).
    4. Sets `FF9StateSystem.Instance.mode = 3` (`modeWorld`) and `FF9StateSystem.World.FF9World.map.nextMode = 3`, `nextMapNo = 9000`.
    5. Initializes event engine world context via `EventEngine.Instance.InitializeFlags()` and `EventEngine.Instance.InitEvents(3)`.
    6. Signals world session state constructor via `ff9.w_frameNewSession()`.
    7. Initializes solo Zidane at Level 1 with base Dagger and 500 gil via `InitializeSoloZidane()`.
    8. Dispatches `SceneDirector.Replace("WorldMap", SceneTransition.FadeOutToBlack_FadeIn, true)`.
  - **Result**: Clicking "New Game" in the main menu immediately transitions directly into the Disc 4 Mist Continent world map with solo Level 1 Zidane, 0 story cutscenes, and full world mesh/actor initialization.
- **Dual Support (Method B / Manual Saves)**:
  - In addition to the direct New Game injection, a clean template starter save slot (`Save01.dat`) is packaged in `dist/` for players who prefer loading a pre-configured save.

---

### B. Key Item Gating & Entrance Interception (`APEntranceManager` & `EventEngine.FF9ChangeMap`)
- **Dual Hook Points**:
  1. `EventEngine.FF9ChangeMap(int mapNo)`: detoured to `APEntranceManager.Detour_FF9ChangeMap` (intercepts both World Map and Field Map transitions).
  2. `ff9.w_frameMainRoutine()`: detoured before return to `APEntranceManager.FilterFrameResult(int result)` (intercepts 20 FPS world map event routine).
- **Behavior**:
  - When the player is on the World Map (`mode == 3`) and steps into a city/dungeon entrance trigger, the engine bytecode executes `MAPJUMP` / `MAPCHANGE` opcode `24ED`, setting `nextMapNo` and `w_frameResult = 4`.
  - `APEntranceManager` checks whether `nextMapNo` is gated and whether the player has satisfied the key item requirement (via memory unlocked set, `APReceiver` multiworld delivery history, or `ff9item.FF9Item_GetCount_Generic`):
    - **Alexandria** (`Map 100`, `1850`, `2050`, `2450`) $\rightarrow$ `Alexandria Pass` (Alt: `Cargo Ship Ticket`)
    - **Lindblum** (`Map 550`, `1300`, `2100`) $\rightarrow$ `Lindblum Pass`
    - **Dali Village** (`Map 350`, `359`) $\rightarrow$ `Dali Pass`
    - **Gizamaluke's Grotto** (`Map 700`, `701`, `702`) $\rightarrow$ `Gizamaluke Bell`
    - **Burmecia** (`Map 750`) $\rightarrow$ `Protection Bell`
    - **South Gate / North Gate** (`Map 800`, `803`, `813`, `850`) $\rightarrow$ `Continental Gate Key` (Alt: `Blue Narciss`)
    - **Fossil Roo** (`Map 1422`) $\rightarrow$ `Continental Gate Key` (Alt: `Blue Narciss`)
    - **Conde Petie & Mountain Path** (`Map 1500`, `1550`) $\rightarrow$ `Conde Petie Pass`
    - **Black Mage Village** (`Map 1450`, `3050`) $\rightarrow$ `Black Mage Pass`
    - **Madain Sari** (`Map 1600`, `1700`) $\rightarrow$ `Madain Sari Pass`
    - **Iifa Tree** (`Map 1650`, `1757`) $\rightarrow$ `Iifa Tree Spores`
    - **Oeilvert** (`Map 2250`, `2251`) $\rightarrow$ `Gulug Stone`
    - **Desert Palace** (`Map 2200`, `2206`) $\rightarrow$ `Desert Palace Key` (Alt: `Sand Pearl`, `Desert Star`)
    - **Mount Gulug** (`Map 2350`) $\rightarrow$ `Gulug Crest`
    - **Esto Gaza** (`Map 2300`) $\rightarrow$ `Esto Gaza Pass`
    - **Ipsen's Castle** (`Map 2500`, `2502`) $\rightarrow$ `Ipsen Mirror`
    - **Daguerreo** (`Map 2800`) $\rightarrow$ `Daguerreo Token`
    - **Memoria** (`Map 2900`) $\rightarrow$ `Memoria Shard` (Alt: `4 Elemental Mirrors`)
    - **Treno** (`Map 900`, `908`, `1908`) $\rightarrow$ `Treno Crest`
  - **If Player possesses the item**:
    - `FilterFrameResult` returns `4` (passthrough).
    - `WMScriptDirector.HonoUpdate20FPS` performs smooth scene transition `SceneDirector.Replace("FieldMap", FadeOutToBlack_FadeIn)`.
  - **If Player lacks the item**:
    - `CancelWorldMapTransition()` resets `ff9.w_frameResult = 0` and restores `nextMapNo = 9000`.
    - `NudgePlayerBackward()` steps the player 20 units backward along `-transform.forward` so they step off the trigger polygon.
    - `PlayRejectionSnd()` plays the buzzer cancellation SE (`SoundLib` / `FF9Snd` 103).
    - Yellow HUD banner displays: `Sealed: Requires [Key Item Name]!`.
    - `FilterFrameResult` returns `0`. `WMScriptDirector` does NOT replace the scene; player remains smoothly on the World Map in full control.

---

### C. Character Unlock System & Party Management
- Player begins with **1 starter** (default: Zidane, solo Lv 1).
- Party members are unlocked via Archipelago items:
  - `Unlock Vivi` (Game ID: `270`, `CharacterId.Vivi` = 1)
  - `Unlock Garnet` (Game ID: `271`, `CharacterId.Garnet` = 2)
  - `Unlock Steiner` (Game ID: `272`, `CharacterId.Steiner` = 3)
  - `Unlock Freya` (Game ID: `273`, `CharacterId.Freya` = 4)
  - `Unlock Quina` (Game ID: `274`, `CharacterId.Quina` = 5)
  - `Unlock Eiko` (Game ID: `275`, `CharacterId.Eiko` = 6)
  - `Unlock Amarant` (Game ID: `276`, `CharacterId.Amarant` = 7)
  - `Unlock Beatrix` (Game ID: `277`, `CharacterId.Beatrix` = 11)
- **Delivery Mechanics (`APReceiver.UnlockCharacter`)**:
  1. Checks if character already exists in roster (`FF9Play_GetPrev`).
  2. If new:
     - Initializes character using `ff9play.FF9Play_New(charId)`.
     - Automatically matches their level to the party's current average level via `ff9play.FF9Play_ChangeLevel()`.
     - Equips default starter equipment via `ff9play.FF9Play_SetDefEquips()`.
     - Registers character in global party roster with `ff9play.FF9Play_Add()`.
     - If party has an empty slot (< 4 members), automatically assigns character into active slot with `ff9play.FF9Play_SetParty()`.
  3. Displays green HUD banner: `[Character Name] joined the party!`.
  4. Party swapping is unlocked at Save Moogles on Disc 4.

---

### D. Transportation Tiers & Vehicle Progression
- **Tier 1 (Foot / Yellow Chocobo)**: Mist Continent exploration only.
- **Tier 2 (Blue Narciss - Sea Ship)**:
  - Boarding vehicle requires AP item `Blue Narciss`.
  - Enables docking on beaches across Outer, Forgotten, and Lost Continents.
- **Tier 3 (Hilda Garde 3 / Invincible - Airship)**:
  - Boarding/summoning airship requires AP item `Hilda Garde 3` or `Invincible`.
  - Enables worldwide flight and high-plateau landings.
- **Tier 4 (Chocobo Evolutions)**:
  - Upgraded via `Reef Chocobo`, `Mountain Chocobo`, `Sea Chocobo`, `Sky Chocobo` items.
  - Unlocks ocean dive spots, mountain cracks, and Chocobo Paradise.

---

### E. Encounter Scaling & Swapping Architecture (`APEncounterManager`)
- **Mist Continent Baseline**:
  - Starting on the Mist Continent provides native early-game encounter balance (Level 1–5 enemies: Goblins, Fangs, Pythons, Skeletons).
- **Extensible Architecture for Outer Continents**:
  - To prevent immediate player wipeouts when venturing across continents or entering high-level zones, `APEncounterManager` introduces an encounter filter hook:
    - **Mode 1: Encounter Zone Remapping**: Swaps out dangerous endgame formation IDs (e.g. Stroper/Ochu) for scaled mid-level formations (e.g. Goblin/Vice/Bandit) if party average level is below threshold.
    - **Mode 2: Dynamic Enemy Stat Scaling**: Modifies `BTL_DATA.max_hp` and base attack power in battle initialization based on current party level.
  - Controlled by configurable setting in `archipelago.ini`:
    ```ini
    [Progression]
    EncounterScaling = 1 ; 0 = Vanilla levels, 1 = Dynamic level scaling
    ```

---

## 4. Code Injection & Modding Philosophy

### A. Zero `.eb` Script or Copyrighted Asset Edits
The mod never modifies or redistributes Final Fantasy IX's compiled `.eb` field/world scripts or `p0data*.bin` archives. Instead, all gameplay changes are applied **non-destructively in C#** by intercepting engine boundaries in `Assembly-CSharp.dll` via **Mono.Cecil** IL injection and driving `FF9StateSystem`, `EventEngine`, `Dialog`, `ETb`, `ShopUI`, and `BattleHUD` at runtime.

### B. Bootstrapping & Self-Healing IL Patching (`Doorstop` -> `APAutoPatcher` -> `APCecilPatcher`)
1. **Unity Doorstop (`tools/Doorstop/`)**: `winhttp.dll` / `version.dll` loads `Memoria.Archipelago.dll` via `Doorstop.Entrypoint.Start()` *before* Unity initializes `Assembly-CSharp.dll`.
2. **Fast Integrity Check (`APAutoPatcher.IsAlreadyPatched`)**: Scans `Assembly-CSharp.dll` for all **42 required detour symbols** (`RequiredPatchSymbols`). If Memoria updates or another mod overwrites `Assembly-CSharp.dll`, `APAutoPatcher` detects the missing symbols immediately on boot.
3. **Non-Destructive Backup & Patching**: `APAutoPatcher.PatchAssemblyCSharpDirect()` saves a pristine `Assembly-CSharp.dll.archipelago_backup` (if not already present) and invokes `APCecilPatcher.ApplyAllPatches()` in-process (falling back to `Patcher.exe --patch` if needed).
4. **Shared IL Patcher (`APCecilPatcher`)**: Both `APAutoPatcher` and the standalone CLI `tools/Patcher/Patcher.exe` call the exact same `APCecilPatcher` partial classes, guaranteeing 100% parity between automatic boot patching and manual CLI patching. Every patch method is idempotent.
5. **Hook Loop (`APBootstrap`)**: `APBootstrap` attaches a persistent Unity `MonoBehaviour` and subscribes to `Memoria.Prime.GameLoopManager.Update` to drive network polling, spawn/world-return settling, Moogle warp deferral, Chocobo/party/goal updates, and debug hotkeys.

### C. Runtime State Manipulation Patterns
- **Multi-Era Town Routing & `ScenarioCounter` Pinning**: Towns with missable or mutually exclusive states (Alexandria, Lindblum, Dali, Treno, Black Mage Village, Madain Sari, Burmecia, Ipsen's Castle, South Gate, etc.) present an era selector (`APEraPromptUI`) when entered from the World Map and pin/restore `EventState.ScenarioCounter` and `gEventGlobal` bits across room transitions (including targeted per-room overrides like `Map 450` Dali Field and `Map 1909` Treno Auction House).
- **Dialog & Choice Hijacking (`APDialogHook` & `APMoogleWarpManager`)**: `Dialog.set_Phrase` and `ETb.GetChoose` are hooked to (1) replace vanilla item-pickup popups with scouted AP messages, (2) fire dialog-only checks like South Gate's `Gate Pass`, and (3) repurpose/inject `"Exit to World Map"` / `"Return to Start"` options into Save Moogles, Memoria Save Spheres, and World Map Moguo without touching `.eb` scripts.
- **Offline Test Isolation (`NoInlining` `*Internal()` Pattern) & `.NET 3.5` Target**: `Memoria.Archipelago.csproj` targets `net35` for Unity 5 / legacy Mono compatibility. Methods that touch Unity/Memoria types isolate those calls inside `[MethodImpl(MethodImplOptions.NoInlining)] private static void FooInternal()` helpers so `tests/Memoria.Archipelago.Tests.exe` can exercise pure C# logic offline without triggering JIT `TypeLoadException`s.

---

## 5. Repository File Reference

### Client Mod (`client/`)

| Subfolder / File | Role |
|---|---|
| `client/Memoria.Archipelago.csproj` | .NET 3.5 SDK project building `Memoria.Archipelago.dll` against game `Assembly-CSharp`, `Memoria.Prime`, and `UnityEngine` references. |
| **Core** | |
| [`client/Core/APBootstrap.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Core/APBootstrap.cs) | Doorstop entry point (`Doorstop.Entrypoint.Start`), `GameLoopManager.Update` loop, manager initialization, and `ActiveMapId` tracking. |
| [`client/Core/APConfig.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Core/APConfig.cs) | Reads/writes `archipelago.ini` (host, port, slot, password, auto-connect, trace/audit flags). |
| [`client/Core/APEngineSafety.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Core/APEngineSafety.cs) | Null-safe guards for `FF9GetCharPtr`, `FF9ShadowOffField`/`OnField`, `Animation.AddClip`, and battle icon dictionaries. |
| [`client/Core/APHotkeys.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Core/APHotkeys.cs) | Polls convenience/debug hotkeys (`F5` connect/sync, `F6` audits, `F7` snapshot/unfreeze, `F8` exit/unstuck/chocobo, `F10` gate bypass/recruit, `F11` party menu). |
| [`client/Core/APLogger.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Core/APLogger.cs) | Thread-safe file logger (`Archipelago_<seed>.log`) and Memoria console bridge. |
| [`client/Core/FF9RegionMap.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Core/FF9RegionMap.cs) | Maps FF9 field/world map IDs and `ScenarioCounter` ranges to logical AP region names (`world/regions.py` parity). |
| [`client/Core/SlotDataParser.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Core/SlotDataParser.cs) | Parses Archipelago `slot_data` booleans, ints, and JSON scaling/shop maps without modern runtime dependencies. |
| **Network** | |
| [`client/Network/APBridgeClient.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Network/APBridgeClient.cs) | Local TCP JSON bridge (`127.0.0.1:28929`) connecting the game mod to the Archipelago Launcher client (`world/client.py`). |
| [`client/Network/APClientManager.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Network/APClientManager.cs) | Direct `Archipelago.MultiClient.Net` WebSocket session manager, scout cache, and pickup dialog formatter. |
| [`client/Network/APReceiver.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Network/APReceiver.cs) | Queues and delivers inbound AP items, Gil packs, character unlocks, key items, Kupo Nut/Lindblum potion masking, and HUD notifications. |
| **Patching** | |
| [`client/Patching/APAutoPatcher.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Patching/APAutoPatcher.cs) | Boot-time self-healing patcher: checks `RequiredPatchSymbols` (42 hooks), backs up `Assembly-CSharp.dll`, and runs `APCecilPatcher`. |
| [`client/Patching/APCecilPatcher.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Patching/APCecilPatcher.cs) | Entry point (`ApplyAllPatches`) and shared IL injection helpers (`TryInjectHook`, `TryInjectHookBeforeAllReturns`, `SafeDeployFile`). |
| [`client/Patching/APCecilPatcher.BattleAndParty.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Patching/APCecilPatcher.BattleAndParty.cs) | Patches `ff9play`, `EventEngine.SetupPartyUID`, `btl_scrp.CheckForExpectedCharacters`, `PartySettingUI`, `BattleHUD`, and `btl_sys.ManageBattleEnd`. |
| [`client/Patching/APCecilPatcher.ItemsAndShops.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Patching/APCecilPatcher.ItemsAndShops.cs) | Patches `ff9item.FF9Item_Add_Generic`, `EventEngine.DoEventCode` (`ADD_GIL`), `FF9TextTool` key item names, `ShopUI`, `Dialog.set_Phrase`, and `ETb.GetChoose`. |
| [`client/Patching/APCecilPatcher.SaveTitleAndSystem.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Patching/APCecilPatcher.SaveTitleAndSystem.cs) | Patches `TitleUI` New Game / load guards, `WinIosAndrSharedDataSerializer` save/load hooks, `AnimationFactory`, and `ff9shadow`. |
| [`client/Patching/APCecilPatcher.WorldAndEntrances.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Patching/APCecilPatcher.WorldAndEntrances.cs) | Patches `EventEngine.FF9ChangeMap`, `ff9.w_frameMainRoutine`, `EventEngine.GetUserControl`, `ff9.w_frameChocoboCheck`, `EventEngine.ServiceEvents`, and `WMWorld`. |
| **Entrances** | |
| [`client/Entrances/APEntranceManager.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Entrances/APEntranceManager.cs) | Core entrance state, `PrepareExitFieldToWorldState`, and `TriggerExitFieldToWorld`. |
| [`client/Entrances/APEntranceManager.Gates.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Entrances/APEntranceManager.Gates.cs) | Key-item gate definitions (`IsGated`, `HasItem`, `BypassGates`) and progression checks. |
| [`client/Entrances/APEntranceManager.MapRules.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Entrances/APEntranceManager.MapRules.cs) | Maps field/world IDs to gate rules and entrance labels. |
| [`client/Entrances/APEntranceManager.MultiEra.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Entrances/APEntranceManager.MultiEra.cs) | Era selection configs (`TryGetMultiEraTownConfig`) for Alexandria, Lindblum, Dali, Treno, South Gate, BMV, Madain Sari, Burmecia, Ipsen, etc. |
| [`client/Entrances/APEntranceManager.QuMarshAndFossilRoo.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Entrances/APEntranceManager.QuMarshAndFossilRoo.cs) | Qu's Marsh / Gargan Roo / Fossil Roo reverse-entrance and exit tunnel handling. |
| [`client/Entrances/APEntranceManager.Routing.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Entrances/APEntranceManager.Routing.cs) | `Detour_SetNextMap` & `FilterFrameResult` entrance interception, input/fade restoration (`CancelWorldMapTransition`), and per-map SC adjustments. |
| [`client/Entrances/APEntranceManager.StoryWorkarounds.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Entrances/APEntranceManager.StoryWorkarounds.cs) | Custom key-item text, story-warp redirects, and `ScenarioCounter`/`gEventGlobal` workarounds (Oeilvert, Dali `450`, Treno, Cleyra, Lani, Mognet Central, etc.). |
| [`client/Entrances/APEntranceManager.Vehicles.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Entrances/APEntranceManager.Vehicles.cs) | Blue Narciss / Hilda Garde 3 / Invincible boarding gates and vehicle world-map persistence. |
| [`client/Entrances/APEntranceManager.WorldDungeons.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Entrances/APEntranceManager.WorldDungeons.cs) | World-map proximity triggers and session tracking for Evil Forest, Cleyra, Desert Palace, Earth Shrine, Esto Gaza/Gulug, Terra, and Memoria. |
| [`client/Entrances/APEntranceManager.WorldExit.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Entrances/APEntranceManager.WorldExit.cs) | `ResolveWorldMapExit` and `FilterServiceEventsResult` for field-to-world exits and mid-event redirects. |
| [`client/Entrances/APEntranceManager.WorldReturn.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Entrances/APEntranceManager.WorldReturn.cs) | World-map actor/vehicle coordinate restoration (`UpdateWorldReturnPosition`) with drift-guard protection. |
| [`client/Entrances/EntranceModels.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Entrances/EntranceModels.cs) | Data structs/classes (`GateInfo`, `TownEraOption`, `AlexandriaEra`, `WorldDungeonSession`). |
| **Gameplay** | |
| [`client/Gameplay/APBossManager.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Gameplay/APBossManager.cs) | Tracks boss/superboss battles (`OnBattleEnd`), victory/flee/interruption modes, and dispatches boss checks. |
| [`client/Gameplay/APChocoboManager.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Gameplay/APChocoboManager.cs) | Progressive Chocobo tiers (Yellow -> Reef -> Mountain -> Sea -> Sky), pre-awakening, mount toggling, and `w_frameChocoboCheck`. |
| [`client/Gameplay/APGoalManager.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Gameplay/APGoalManager.cs) | Evaluates goal completion (Necron, 4 Chaos Guardians, Ozma/Hades) and sends `Victory` to Archipelago. |
| [`client/Gameplay/APMoogleWarpManager.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Gameplay/APMoogleWarpManager.cs) | Adds `"Exit to World Map"` / `"Return to Start"` to Field Moogles, Memoria Save Spheres, and World Map Moguo; triggers Map 801 `Gate Pass` check. |
| [`client/Gameplay/APPartyManager.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Gameplay/APPartyManager.cs) | Enforces recruited-character roster, prevents duplicate clones, sanitizes `PartySettingUI`, and protects Battle `303`/`155`/`163` Zidane visibility. |
| [`client/Gameplay/APPartyManager.StoryWorkarounds.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Gameplay/APPartyManager.StoryWorkarounds.cs) | Desert Palace solo-leader swap/restore and Alexandria Disc 1 stage-play preset restoration. |
| [`client/Gameplay/APSaveManager.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Gameplay/APSaveManager.cs) | Sidecar `*_ap.json` persistence (checked locations, received index, recruited roster, Chocobo tier) and Title UI save/seed mismatch guards. |
| [`client/Gameplay/APSpawnManager.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Gameplay/APSpawnManager.cs) | Disc 4 New Game initialization, starting zone/level/gil/inventory setup, starting-inventory checks, and World Map spawn/vehicle reset. |
| **Locations** | |
| [`client/Locations/APDialogHook.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Locations/APDialogHook.cs) | One-shot pickup dialog text replacement and `Error Env Play()` debug popup suppression. |
| [`client/Locations/APLocationInterceptor.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Locations/APLocationInterceptor.cs) | Intercepts `FF9Item_Add_Generic` and `ADD_GIL`, deduplicates checks, suppresses vanilla drops, and dispatches locations. |
| [`client/Locations/APLocationMapper.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Locations/APLocationMapper.cs) | Resolves `(mapId, entitySid, itemId)` pickups (including shared-flag aliases and zone disambiguation) to Archipelago location IDs. |
| [`client/Locations/APLocationMapper.Data.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Locations/APLocationMapper.Data.cs) | Static lookup table of all coded field/gil/key-item/card locations matching `world/locations.py`. |
| **Scaling** | |
| [`client/Scaling/APEnemyScalingManager.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Scaling/APEnemyScalingManager.cs) | Scales enemy HP/ATK/MAG/stats by region tier + party size, strips phantom `+10,000` cutscene HP buffers, and applies EXP/AP multipliers. |
| [`client/Scaling/APEnemyScalingManager.TargetHelpUI.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Scaling/APEnemyScalingManager.TargetHelpUI.cs) | Injects enemy name, scaled level, and effective HP/MP into the in-battle target `HELP` box. |
| [`client/Scaling/APShopScalingManager.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Scaling/APShopScalingManager.cs) | Scales shop inventories/tiers by region progression and synthesis ingredient availability. |
| [`client/Scaling/APShopScalingManager.Data.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Scaling/APShopScalingManager.Data.cs) | Shop-to-region and item-tier/price tables. |
| [`client/Scaling/APShopScalingManager.ShopSanityUI.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Scaling/APShopScalingManager.ShopSanityUI.cs) | Renders scouted Archipelago item names/players/prices inside `ShopUI` and intercepts `OnKeyConfirm` for Shop Sanity purchases. |
| **UI & Diagnostics** | |
| [`client/UI/APEraPromptUI.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/UI/APEraPromptUI.cs) | IMGUI overlay for multi-era town selection, World Map dungeon prompts, and early-disc exit/Fossil Roo HUD buttons. |
| [`client/UI/APNotificationOverlay.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/UI/APNotificationOverlay.cs) | Top-screen toast notification banner queue. |
| [`client/UI/APTitleSyncBannerUI.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/UI/APTitleSyncBannerUI.cs) | Title-screen connection/sync status banner. |
| [`client/Diagnostics/APEngineTracer.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Diagnostics/APEngineTracer.cs) | Logs engine state deltas (`gEventGlobal`, `ScenarioCounter`, user control, movement) and provides `ForceUnfreeze()`. |
| [`client/Diagnostics/APEngineTracer.BattleAuditor.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Diagnostics/APEngineTracer.BattleAuditor.cs) | Automated `Shift+F6` battle audit coroutine checking battle spawn/model/HP health across formations. |
| [`client/Diagnostics/APEngineTracer.FieldAuditor.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Diagnostics/APEngineTracer.FieldAuditor.cs) | Automated `F6` field audit coroutine warping across field maps to detect softlocks/errors. |
| [`client/Diagnostics/APEngineTracer.Diagnostics.cs`](file:///d:/google%20cloud%20projects/AP%20ff9%20project/client/Diagnostics/APEngineTracer.Diagnostics.cs) | Engine snapshot dumper (`F7`) and debug helpers (e.g. `GiveGysahlGreens`). |

### Archipelago World (`world/`), Tools (`tools/`), Tests (`tests/`), Scripts (`scripts/`) & Docs (`docs/`)

| File | Role |
|---|---|
| `world/__init__.py` | `FFIXWorld` `World` subclass: item/location creation, pre-filled/excluded side quests, goal setup, and `fill_slot_data()`. |
| `world/_compat.py` | Safe compatibility shims for Archipelago `CommonClient` / `BaseClasses` imports across AP versions. |
| `world/archipelago.json` | APWorld manifest (game name `"Final Fantasy IX"`, minimum AP version, authors). |
| `world/client.py` | Archipelago Launcher `CommonClient` & local TCP bridge server (`127.0.0.1:28929`) + `archipelago.ini` sync. |
| `world/items.py` | Item table (equipment `0..223`, consumables, key items, passes, characters, Chocobo tiers, Kupo Nuts, Gil packs) and `item_name_groups`. |
| `world/locations.py` | Complete location table (field chests/pickups, bosses, superbosses, shop sanity slots) with region and category tags. |
| `world/options.py` | `FFIXOptions` dataclass (goal, starting zone/level/gil, boss/shop sanity, scaling, EXP/AP multipliers, side-quest toggles). |
| `world/regions.py` | Multi-continent region graph and entrance definitions connecting Mist/Outer/Lost/Forgotten continents, towns, and dungeons. |
| `world/rules.py` | Access rules for passes, vehicles, Chocobo tiers, character unlocks, Mirrors, and side-quest chains. |
| `world/scaling.py` | Computes `region_spheres`, `region_tiers`, and `region_target_levels` from world accessibility for C# enemy/shop scaling. |
| `tools/Patcher/Program.cs` | Standalone CLI IL patcher (`--patch`, `--restore`) and inspection dispatcher sharing `APCecilPatcher`. |
| `tools/Patcher/ILInspector.cs` | CLI IL/type/method/caller/enum inspection helpers for reverse-engineering `Assembly-CSharp.dll`. |
| `tests/Program.cs` & `tests/TestFramework.cs` | Offline C# test runner (`--filter` support) executing 10 modular suites under `tests/Suites/` (`BossAndMognetTests`, `ChocoboAndSpawnTests`, `CoreAndNetworkTests`, `EntranceAndWorldMapTests`, `LocationAndDialogTests`, `PartyTests`, `ReceiverAndRecruitmentTests`, `RegressionTests`, `SaveAndTitleTests`, `ScalingAndShopTests`). |
| `tests/world/` | Python `unittest` suites (`test_bosses.py`, `test_client.py`, `test_generation.py`, `test_locations_and_parity.py`, `test_rules.py`, `test_scaling_and_shops.py`, `test_sidequests.py`) verifying APWorld generation and C#/Python parity. |
| `scripts/build_mod_package.py` & `scripts/package_apworld.py` | Release builders for `FF9_Archipelago_Memoria_Mod_v*.zip` and `ff9.apworld` (plus `verify_package.py`, `deploy_to_game.ps1`, `dev.ps1`, `Install_Mod.bat`, `Uninstall.bat`). |
| `scripts/generate_all_mappings.py`, `generate_mappings_doc.py`, `find_map.py`, `last_snapshot.py`, `compile_memoria_scripts.ps1` | Developer utilities for script/location mapping extraction, map search, log inspection, and Memoria script compilation. |
| `docs/BUGS.md`, `docs/TODO.md`, `docs/logic_and_regions.md`, `docs/sub_continents.md`, `docs/mappings.json` | Bug tracker, remaining task list, region/logic documentation, and raw location mapping data. |

---

## 6. Original Implementation Roadmap

```mermaid
flowchart TD
    subgraph Phase 1: Core Foundation & Spawning
        P1_1["1.1: APSpawnManager & NewGame Detour<br/>(Clean Level 1 Solo Zidane on Mist Continent)"]
        P1_2["1.2: Starter Save Template & Mod Packaging<br/>(Method B Memoria Mod Zip)"]
    end

    subgraph Phase 2: Key Item Gating & Vehicle Interception
        P2_1["2.1: EventEngine.FF9ChangeMap Detour<br/>(City & Dungeon Gate Interception)"]
        P2_2["2.2: Vehicle Boarding Gating<br/>(Blue Narciss & Airship Boarding Checks)"]
    end

    subgraph Phase 3: Character Unlocks & Roster Expansion
        P3_1["3.1: Character Unlock Items & Items Table<br/>(IDs 190270 - 190277)"]
        P3_2["3.2: APReceiver.UnlockCharacter Handler<br/>(FF9Play_Add & Dynamic Party Management)"]
    end

    subgraph Phase 4: Encounter Balancing & Future Scaling
        P4_1["4.1: Mist Continent Encounter Verification"]
        P4_2["4.2: APEncounterManager Architecture & Scaling Hook"]
    end

    subgraph Phase 5: Archipelago World Expansion & Verification
        P5_1["5.1: Full World Logic (Regions, Entrances & Rules)"]
        P5_2["5.2: Expanded Location Pool (All Continents)"]
        P5_3["5.3: ArchipelagoGenerate & Solvability Verification"]
    end

    subgraph Phase 6: End-to-End Testing & Local AP Server
        P6_1["6.1: Local ArchipelagoServer Setup & Execution"]
        P6_2["6.2: Full End-to-End Playtest Verification"]
    end

    Phase 1 --> Phase 2
    Phase 2 --> Phase 3
    Phase 3 --> Phase 4
    Phase 4 --> Phase 5
    Phase 5 --> Phase 6
```

### Detailed Phase Breakdown

#### Phase 1: Core Foundation & Disc 4 Spawning
- **Tasks**:
  1. Create `client/APSpawnManager.cs` to handle game start configuration.
  2. Inject IL detour on `EventEngine.NewGame()` via `tools/Patcher/Program.cs` to redirect initial map loading directly to the Mist Continent World Map (`wldMapNo = 1`, `disc = 4`).
  3. Initialize player party: Solo Zidane, Level 1, base Dagger, 0 Gil, empty inventory.
  4. Build and package clean starter save template into `dist/FF9_Archipelago_Memoria_Mod_v0.1.0.zip`.
- **Acceptance Criteria**: Launching "New Game" in FF9 starts the player directly on the World Map outside Lindblum/Alexandria with Level 1 stats and no story cutscenes.

#### Phase 2: Key Item City & Dungeon Entrance Gating
- **Tasks**:
  1. Add destination gating registry table to `APLocationInterceptor.cs` / `APEntranceManager.cs` mapping `mapNo` $\rightarrow$ required Key Item (`Alexandria Pass`, `Lindblum Pass`, `Treno Crest`, `Gizamaluke Bell`, `Protection Bell`, `Continental Gate Key`, `Gulug Stone`, etc.).
  2. Inject IL detour on `EventEngine.FF9ChangeMap(int mapNo)` via `tools/Patcher/Program.cs`.
  3. If required key item is missing when transitioning from World Map (`mode == 3`), suppress `wld.map.nextMapNo`, display `Sealed: Requires [Key Item Name]!` in yellow HUD banner, play buzzer SFX, and keep player on world map.
  4. Ensure collision threshold safety via `RestoreSafePosition()` using `WMActor.lastx/y/z` and incoming direction buffers to avoid mesh penetration or displacement onto mountain geometry (e.g. Popos Heights).
  5. Restore player input state in `CancelWorldMapTransition()`:
     - Set `EventEngine.Instance.SetUserControl(true)` to satisfy `ff9.GetUserControl()`.
     - Clear and unwind Object 0's active entrance event thread via `EventEngine.Return(obj0)`.
     - Set `HonoInputManager.Instance.IgnoreCheckingDirectionSources = true` (standard World Map setting).
     - Reset `w_frameMenuon`, `w_cameraInter`, and `w_blockReady` flags in `ff9`.
  6. Implement vehicle boarding gate: Intercept `WMScriptDirector` to prevent boarding `Blue Narciss` or `Hilda Garde 3` without the corresponding item.
- **Acceptance Criteria**: Walking into Lindblum without `Lindblum Pass` bounces the player with a yellow notification banner and buzzer; screen stays on World Map and Zidane retains full movement controls. Receiving the pass allows immediate entry. Attempting to board the Blue Narciss without its item is blocked.

#### Phase 3: Character Unlock System & Party Management
- **Tasks**:
  1. Define Character Unlock items (`Unlock Vivi`, `Unlock Garnet`, `Unlock Steiner`, `Unlock Freya`, `Unlock Quina`, `Unlock Eiko`, `Unlock Amarant`, `Unlock Beatrix`) in `world/items.py` with IDs `190270`–`190277`.
  2. Implement `APReceiver.UnlockCharacter(CharacterId charId)`:
     - Check if character is already in roster.
     - Call `ff9play.FF9Play_New(charId)`, sync level to party average with `FF9Play_ChangeLevel()`, equip base equipment with `FF9Play_SetDefEquips()`.
     - Add to party roster with `ff9play.FF9Play_Add()`.
     - If party has an empty slot (< 4 members), call `ff9play.FF9Play_SetParty(emptySlot, charId)`.
     - Display HUD banner: `[Character] joined the party!` (green text).
  3. Enable party swapping at Save Moogles on Disc 4.
- **Acceptance Criteria**: Receiving `Unlock Vivi` via F9 debug key or server immediately adds Vivi to the roster, assigns him to an empty battle slot, and displays the on-screen banner.

#### Phase 4: Encounter Balancing & Scaling Architecture
- **Tasks**:
  1. Verify native Mist Continent encounter tables (Lv 1–5 encounters) for solo Zidane starting progression.
  2. Create `client/APEncounterManager.cs` providing abstraction hooks for:
     - Swapping high-level encounter IDs on outer continents down to early-level IDs dynamically based on party level.
     - Scaling enemy base HP/attack if under-leveled.
  3. Expose `EncounterScaling = 0 / 1` in `archipelago.ini`.
- **Acceptance Criteria**: Encounters on Mist Continent remain fair and accessible at Level 1; framework is ready for scaling higher-level zones.

#### Phase 5: Archipelago World Generation Expansion
- **Tasks**:
  1. Expand `world/items.py` with all Passes, Keys, Character Unlocks, Vehicles, and Chocobo abilities.
  2. Expand `world/locations.py` with chests, pickups, and boss victory locations across all four continents.
  3. Update `world/regions.py` and `world/rules.py` with the full Disc 4 multi-continent graph:
     - Mist Continent (Foot/Chocobo) $\rightarrow$ Sea (Blue Narciss) $\rightarrow$ Outer/Lost Continents $\rightarrow$ Air (Hilda Garde 3) $\rightarrow$ High Plateaus $\rightarrow$ Memoria $\rightarrow$ Necron.
  4. Run `ArchipelagoGenerate.exe` and verify zero errors with 100% solvable playthroughs across all goal conditions.
- **Acceptance Criteria**: Seed generates cleanly with Archipelago 0.6.7, creating a verified `.zip` output with logical item placements.

#### Phase 6: End-to-End Testing & Local AP Server Verification
- **Tasks**:
  1. Start local `ArchipelagoServer.exe` hosting the generated seed.
  2. Configure `archipelago.ini` with local server port and player slot.
  3. Launch game, verify automatic connection to server.
  4. Test full gameplay loop:
     - Pick up chest $\rightarrow$ Outbound check sent to AP server $\rightarrow$ Server confirms check.
     - Inbound item from server $\rightarrow$ Delivered to player inventory/roster $\rightarrow$ Banner displayed.
     - Key item received $\rightarrow$ City gate unlocks and allows entry.
     - Character unlock received $\rightarrow$ Party member joins active team.
- **Acceptance Criteria**: Complete end-to-end multiworld session verified working in real-time.
