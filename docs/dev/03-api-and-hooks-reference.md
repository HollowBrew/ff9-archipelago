# 03. Function, Method & Hook Reference

This chapter documents the `Mono.Cecil` IL hooks, core C# manager APIs, Python `.apworld` modules, concurrency/recursion guardrails, and verbatim code examples from the live codebase.

---

## 1. Complete `Mono.Cecil` Hook Registry (`APCecilPatcher`)

`APCecilPatcher.ApplyAllPatches(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)` ([`client/Patching/APCecilPatcher.cs`](../../client/Patching/APCecilPatcher.cs)) executes **25 idempotent patch methods** across 5 partial files, injecting detours into 40+ target engine methods. *(Note: the XML doc comment in `APCecilPatcher.cs` still says "21", while the implementation runs 25 patch methods.)*

| Patch Method (`APCecilPatcher.*.cs`) | Target `Type.Method` in `Assembly-CSharp.dll` | Hook Target in `Memoria.Archipelago.*` | Injection Style & Purpose |
| :--- | :--- | :--- | :--- |
| `PatchFF9ItemAddGeneric` (`ItemsAndShops`) | `ff9item.FF9Item_Add_Generic(int, int)` | `APLocationInterceptor.Detour_FF9Item_Add_Generic(int, int)` | Full entry detour (`ldarg.0, ldarg.1, call, ret`): intercepts item grants for location checks & inbound delivery. |
| `PatchImportantItemText` (`ItemsAndShops`) | `FF9TextTool.ImportantItemName(int)` / `ImportantItemHelpDescription(int)` | `APEntranceManager.GetCustomImportantItemName(int)` / `GetCustomImportantItemHelp(int)` | Prefix override: returns AP pass name/description if non-null, else falls through. |
| `PatchDialogPhrase` (`ItemsAndShops`) | `Dialog.set_Phrase(string)` | `APDialogHook.RewriteDialogPhraseIfPending(string)` | Entry prefix rewriting `arg1`: replaces pickup dialog text with scouted AP item text. |
| `PatchMoogleWarpMenus` (`ItemsAndShops`) | `Dialog.set_Phrase(string)` | `APMoogleWarpManager.OnDialogSetPhrase(Dialog, string)` | Inserted right after `RewriteDialogPhraseIfPending`: injects Moogle warp menu choices. |
| `PatchMoogleWarpMenus` (`ItemsAndShops`) | `ETb.GetChoose()` | `APMoogleWarpManager.OnAfterGetChoose(int)` | Postfix before every `ret`: intercepts Moogle warp menu selection. |
| `PatchEventEngineAddGil` (`ItemsAndShops`) | `EventEngine.DoEventCode` | `APLocationInterceptor.Detour_AddGil(uint)` | Inserted right after `call EventEngine::getv3u()` + `add`: intercepts field Gil grants. |
| `PatchShopUIInitializeData` (`ItemsAndShops`) | `ShopUI`: `InitializeData()`, `DisplayItem()`, `DisplayWeapon()`, `DisplayItemDetail(...)`, `DisplayWeaponDetail(...)`, `StartCountItem()`, `DisplayConfirmDialog(ShopType)`, `OnKeyConfirm(GameObject)`, `DisplayCharacterInfo()` | `APShopScalingManager`: `OnBeforeShopInitializeData`, `OnAfterShopDisplayList`, `OnAfterShopDisplayItemDetail`, `OnAfterShopStartCountItem`, `OnAfterShopDisplayConfirmDialog`, `OnBeforeShopKeyConfirm`, `OnBeforeShopDisplayCharacterInfo` | Prefix/postfix hooks implementing shop tier scaling and ShopSanity UI/purchase interception. |
| `PatchTitleUINewGame` (`SaveTitleAndSystem`) | Dynamic `ldftn` target inside `TitleUI.OnNewGameButtonClick` (fallback: `<OnNewGameButtonClick>b__` prefix or substring match) | `APSpawnManager.OnNewGameClicked()` | Replaces IL range from `ReInitStateSystem` through `Replace`: spawns directly into Disc 4 Open World across Memoria builds. |
| `PatchTitleUILoadGuard` (`SaveTitleAndSystem`) | `TitleUI.OnNewGameButtonClick`, `OnContinueButtonClick`, `OnLoadGameButtonClick`, `LoadAutosave`, `Update()` | `APSaveManager.CheckTitleNewGameAllowed`, `CheckTitleLoadAllowed`, `OnTitleUIUpdate` | Prefix guards (`brtrue_s first; ret`) & `Update` prefix blocking New Game/Load until AP sync completes. |
| `PatchActorSafety` (`SaveTitleAndSystem`) | `AnimationFactory.AddAnimWithAnimatioName`, `AddAnimToGameObject`, `EventEngineUtils.GetCharAnimFrame`, `FF9StateGlobal.FF9GetCharPtr`, `ff9shadow.FF9ShadowOffField`/`OnField` | Inline null checks + `APBootstrap.SafeAddAnimationClip`, `SafeGetCharPtr`, `SafeShadowOffField`, `SafeShadowOnField` | Null/key-safe wrappers preventing `KeyNotFoundException` and missing actor crashes. |
| `PatchSaveLoadSerializer` (`SaveTitleAndSystem`) | `WinIosAndrSharedDataSerializer`: `OnDataSaveFinish`, `OnDataAutosaveFinish`, `OnDataLoadFinish`, `OnDataAutoloadFinish` | `APSaveManager.OnSaveCompleted`, `OnAutosaveCompleted` (prefix); `OnLoadCompleted`, `OnAutoloadCompleted` (postfix) | Saves and restores `APSaveState` sidecar JSON alongside FF9 saves. |
| `PatchEventEngineChangeMap` (`WorldAndEntrances`) | `EventEngine.FF9ChangeMap` *(legacy cleanup)*; `EventEngine.SetNextMap(int)` | `APEntranceManager.Detour_SetNextMap(EventEngine, int)` | Strips legacy `Detour_FF9ChangeMap`; detours `SetNextMap` for gate/era/warp routing. |
| `PatchWorldFrameMainRoutine` (`WorldAndEntrances`) | `ff9.w_frameMainRoutine()` | `APEntranceManager.FilterFrameResult(int)` | Postfix before last `ret`: filters World Map frame jump results (`4`/`5`) and runs dungeon proximity checks. |
| `PatchEngineCallTracing` (`WorldAndEntrances`) | `ff9.GetUserControl()` | `APEngineTracer.CheckUserControl()` | Full entry detour: traces and prevents stuck World Map user-control locks. |
| `PatchChocoboCheck` (`WorldAndEntrances`) | `ff9.w_frameChocoboCheck()` | `APChocoboManager.Detour_w_frameChocoboCheck()` | Full entry detour: overrides Chocobo terrain/ability checks. |
| `PatchServiceEventsResult` (`WorldAndEntrances`) | `EventEngine.ServiceEvents()` | `APEntranceManager.FilterServiceEventsResult(int)` | Postfix before last `ret`: filters EventEngine tick result. |
| `PatchWMWorldInitialize` (`WorldAndEntrances`) | `WMWorld.Initialize()` | `APEntranceManager.OnWorldMapInitialize()` | Entry prefix: initializes World Map vehicles, Disc 1 unblocked terrain, and Mognet Central flags. |
| `PatchFrogCatchingMultiplier` (`WorldAndEntrances`) | `FF9StateGlobal/FrogHandler.Increment()` | `APFrogManager.GetEffectiveFrogIncrement(int, int)` | Inserted after `get_FrogCatchingIncrement`: scales frog count while respecting Quale milestones. |
| `PatchChocoboHotColdPoints` (`WorldAndEntrances`) | `EBin.SetVariableValueInternal(byte[], int, int, int, int)` | `APChocoboManager.AdjustEventVariableWrite(byte[], int, int, int, int)` | Entry prefix rewriting `arg4`: multiplies Hot & Cold points written to `ofs == 112`. |
| `PatchFF9PlayParty` (`BattleAndParty`) | `ff9play.FF9Play_SetParty`, `FF9Play_Add`, `FF9Play_Delete`, `EventEngine.SetupPartyUID`, `GetObjByUID`, `requestAcceptable` | `APPartyManager.Detour_FF9Play_*`, `OnPostSetupPartyUID`, `OnBeforeGetObjByUID`, `ShouldBypassEmptyPartySlotRequest` | Enforces recruited roster, prevents party cloning/hijacking, and prevents empty slot UID `251..254` deadlocks. |
| `PatchBattleInitGuard` (`BattleAndParty`) | `btl_init.InitBattle`, `battle.InitBattle`, `HonoluluBattleMain.CreateBattleData`, `btl_init.InitPlayerData` | `APPartyManager.EnsureBattlePartyReady()` | Entry prefix: guarantees a valid active party before battle setup. |
| `PatchBattleEndBossChecks` (`BattleAndParty`) | `FF9.btl_sys.ManageBattleEnd(FF9StateBattleSystem)` | `APBossManager.OnBattleEnd(...)` | Postfix before all `ret`: dispatches Bossanity / Superboss / Goal checks and EXP/AP multipliers. |
| `PatchBattleTargetHelp` (`BattleAndParty`) | `BattleHUD.SetTargetHelp()`, `BattleHUD.UpdateTargetStates()` | `APEnemyScalingManager.OnAfterSetTargetHelp`, `OnAfterUpdateTargetStates` | Postfixes before all `ret`: displays scaled enemy level, HP (minus +10k buffer), and MP. |
| `PatchPartySettingUI` (`BattleAndParty`) | `PartySettingUI.Show(...)`, `PartySettingUI.FF9Party_Check()` | `APPartyManager.OnBeforePartySettingShow(PartySettingUI)` | Injected after `TryHackPartyInfo` in `Show` and at entry of `FF9Party_Check`: strips unrecruited members & clamps party counts. |
| `PatchBattleExpectedCharacters` (`BattleAndParty`) | `btl_scrp.CheckForExpectedCharacters(int, out int)` | `APPartyManager.ShouldSuppressBattleCharacterSpoof()` | Prefix guard: sets `out` param to `255` and returns `false` on suppressed scripted battles (`303, 155, 160, 163`). |
| `PatchCardSanityHooks` (`Cards`) | `QuadMistDatabase.MiniGame_SetCard`, `QuadMistDatabase.Add`, `FF9.btl_sys.SetBonus`, `EnemyData.Load` | `APCardManager.OnQuadMistSetCard`, `OnQuadMistAddCard`, `OnBeforeBattleSetBonus`, `OnAfterEnemyDataLoad` | Tracks Card Sanity pickups, enforces 100% boosted card drops, and adds Namingway (`97`) to Memoria decks. |

---

## 2. Core C# Class & Method Reference

### 2.1 Core & Patching (`client/Core/`, `client/Patching/`)

- **`APBootstrap` (`client/Core/APBootstrap.cs`)**
  - `public static void Initialize()`: Idempotent (`_initLock`); invoked via `Memoria.Prime.GameLoopManager.RaiseStartEvent()` (patched by `Patcher.exe`) or `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)] RuntimeInit()`. Calls `SetupPaths()`, resets session log, runs `APAutoPatcher.VerifyPatchedAssembly(ManagedDirectory)` (logging any missing hooks), initializes `APEngineSafety.SafeInitBattleIcons()` and `SafePatchDictionaries()`, spawns `DontDestroyOnLoad` `APBootstrap` object, hooks `GameLoopManager.Update += OnGameLoopUpdate`, initializes `APLocationInterceptor`, starts `APBridgeClient`, and triggers `APClientManager.ConnectAsync` if `AutoConnect` is enabled.
  - `public static int ResolveActiveMapId(byte mode, short fldMapNo, short wldMapNo)`: Returns `fldMapNo` (`mode == 1`), `wldMapNo` (`mode == 3`), else `0`.
  - `OnGameLoopUpdate()` (private): Polls `APHotkeys.CheckDebugHotkey()` first (outside `try/catch` so runtime errors never disable hotkeys), then updates `APReceiver`, `APSpawnManager`, `APMoogleWarpManager`, `APEntranceManager`, `APEngineTracer`, `APChocoboManager`, `APGoalManager`, `APPartyManager`, `APEnemyScalingManager`, and `APClientManager.Instance.SendCurrentMap(mapId)`.
- **`APHotkeys` (`client/Core/APHotkeys.cs`)**
  - `public static void CheckDebugHotkey()`: Handles `F5` (sync/reconnect) and `F11` (sanitized Party Setting menu) with per-frame `Time.frameCount` deduplication.
  - `public static void OpenPartyMenu()`: Wraps `[NoInlining] OpenPartyMenuInternal()`, gating on `UIManager.State` (`FieldHUD` or `WorldHUD`), calling `APPartyManager.SanitizePartySettingInfo`, and opening `EventService.OpenPartyMenu(info)`.
- **`APAutoPatcher` (`client/Patching/APAutoPatcher.cs`)**
  - `public static bool TryGetMissingPatchSymbols(string assemblyPath, out string[] missingSymbols)`: Fast ASCII scan (up to 10 MB) returning any missing strings from the 51-entry `RequiredPatchSymbols`.
  - `public static string[] VerifyPatchedAssembly(string managedDir)`: Scans `Assembly-CSharp.dll` and updates `MissingRequiredPatchSymbols` / `HasMissingRequiredPatches` / `IsPatchSymbolMissing(string)`.
  - `public static bool IsAlreadyPatched(string assemblyPath)`: Returns `true` when `TryGetMissingPatchSymbols` succeeds with zero missing symbols.
  - `public static bool EnsurePatched(string gameDir, string managedDir)`: Calls `IsAlreadyPatched(targetDll)`; if missing symbols, runs `PatchAssemblyCSharpDirect` (creating `.archipelago_backup`) or falls back to `Patcher.exe --patch`, then calls `VerifyPatchedAssembly(managedDir)`.

### 2.2 Networking & Delivery (`client/Network/`)

- **`APBridgeClient` (`client/Network/APBridgeClient.cs`)**
  - `public void Start()` / `Stop()`: Manages background thread `APBridgeClientWorker` connecting to `127.0.0.1:28929` (1s connect timeout, 3s retry).
  - `public void SendLocation(long locationId)` / `SendLocations(IEnumerable<long>)` / `SendGoal()` / `SendDeathLink(string source, string cause)` / `SendMapUpdate(int mapId)`: Thread-safe (`_lock`) newline-delimited JSON writers to `world/client.py`.
  - `public List<string> GetItemNamesUpTo(int endExclusive)` / `ReplayItemsFrom(int startIndex)`: Thread-safe (`_bridgeItemsLock`) sparse item history access used by `APSaveManager` on save load.
- **`APClientManager` (`client/Network/APClientManager.cs`)**
  - `public void ConnectAsync(string host, int port, string slotName, string password)` / `Disconnect()`: Direct WebSocket connection via `Archipelago.MultiClient.Net` with exponential backoff (`ComputeReconnectDelayMs`: 3s..30s).
  - `public bool IsInitialSyncComplete`: True when connected and either `HasReceivedInitialItems` / `_receivedItems.Count > 0` or `>= 1.0s` has elapsed since `_connectedUtc`.
  - `public void NotifyBridgeConnected(int slot, string slotName, int team, string seedName, Dictionary<string, object> slotData)`: Called by `APBridgeClient`; shares the exact same `SlotData` fan-out across 12 managers as direct WebSocket connect.
  - `public void SendLocations(IEnumerable<long>)` / `SendGoalCompletion()` / `SendCurrentMap(int mapId)`: Routes through `APBridgeClient` when connected, else direct WebSocket (`ff9_map_{team}_{slot}` DataStorage key).
  - `public static string FormatPickupDialogMessage(long locationId, string fallbackLocationName)`: Reads `_scoutCache` (`_scoutLock`) to format `[C8B040]{ItemName}[383838]` pickup text.
- **`APReceiver` (`client/Network/APReceiver.cs`)**
  - `public void EnqueueAPItem(int index, ItemInfo item)` / `EnqueueBridgeItem(...)`: Guarded by `_queueLock` and `APSaveManager.CurrentState.LastReceivedIndex`; drops stale indices `< LastReceivedIndex` and deduplicates against `_queue` + `_inFlightItemIndex`.
  - `public void Update()`: Called on Unity main thread from `APBootstrap.OnGameLoopUpdate()`. Aborts unless `IsSafeToDeliver()` passes (`FieldMap`/`WorldMap`, safe `UIManager.State`, non-battle `EventEngine.gMode`, non-zero map ID). Dequeues one item per frame and calls `DeliverItem(nextItem)`.
  - **Guardrail:** `DeliverItem` wraps `DeliverItemInternal`, `SyncKupoNutImportantItemInternal`, and `SyncImportantItemBitInternal` in `try { APLocationInterceptor.IsInboundDelivery = true; ... } finally { APLocationInterceptor.IsInboundDelivery = false; }` (`[ThreadStatic]`).

### 2.3 Locations & Dialogs (`client/Locations/`)

- **`APLocationInterceptor` (`client/Locations/APLocationInterceptor.cs`)**
  - `public static int Detour_FF9Item_Add_Generic(int id, int count)`: Cecil detour. Bypasses straight to `InvokeOriginalAdd` if `IsBattleAuditRunning`, `IsInboundDelivery`, `IsInBattle()`, or `IsPrologueOrStartingItem(id)`; else intercepts via `HandleFieldItemIntercept`.
  - `public static uint Detour_AddGil(uint amount)`: Cecil detour for `EventEngine.DoEventCode` `ADD_GIL`. Encodes Gil as `1000 + (int)amount` and returns `0u` when mapped & `RandomizeGilRewardsEnabled` is true.
  - `public static void TriggerExplicitCheck(long locationId, int mapId = 0, bool playSfx = true)`: Direct dispatch path for Bossanity, ShopSanity, CardSanity, Chocographs, Dead Peppers, and Morrid.
  - `public static void SyncFromSlotData(Dictionary<string, object> slotData)`: Updates the 5 `Randomize*Enabled` toggles (forcing `RandomizeCardsEnabled = false` when `card_sanity != 0`).
- **`APLocationMapper` (`client/Locations/APLocationMapper.cs` & `.Data.cs`)**
  - `public static bool TryGetLocationIdForPickup(int mapId, int entitySid, int defaultItemId, ICollection<long> alreadyChecked, out long locationId)`: Enforces exact `(mapId, entitySid, itemId)` on Chocobo sanctuaries (`2950..2952`), prefers exact unchecked `(mapId, entitySid, itemId)`, then falls back to sequential unchecked candidate in `_mapItemToLocations[mapId][itemId]` (including Gizamaluke Map `706` Kupo Nut cycle).
  - `public static long GetShopLocationId(int shopId, int slotIndex)` (`69000000L + shopId * 100L + slotIndex`).
- **`APDialogHook` (`client/Locations/APDialogHook.cs`)**
  - `public static string RewriteDialogPhraseIfPending(string originalPhrase)`: Cecil prefix on `Dialog.set_Phrase`. Suppresses `"Env Play()"` / `"Error Env"` debug popups (`[TIME=1][ENDN]`), enforces **2.0-second TTL** (`UtcNow - _pendingTimestamp`), skips `[ICON=` / `[CHOO]` / `{Choice}`, and wraps replacements with `[STRT=0,1]` while preserving `[CENT]` and trailing `[TIME=...]`.

### 2.4 Entrances, Gameplay, Scaling & UI

- **`APEntranceManager` (`client/Entrances/APEntranceManager*.cs`)**:
  - `FilterFrameResult(int result)` / `Detour_SetNextMap(EventEngine self, int mapNo)`: Intercepts World Map & field transitions, executes multi-era prompts (`APEraPromptUI`), blocks `ShouldInterceptCrossRegionStoryWarp` warps, and triggers Disc 4 custom dungeon entrances (`WorldDungeons.cs`).
  - `HasAccess(int mapNo)` / `UnlockItem(string itemName)`: Evaluates progressive pass tiers (`_progressiveAlexandriaCount`, `_progressiveLindblumCount`, etc.), key items, and `BypassGates`.
  - `ResolveWorldMapExit(int mapNo, string callerName)`: Returns cleanly to `9003` (`Blue Narciss`), `9007` (`Hilda Garde 3`), or `9008` (`Invincible`) restoring Disc 4 `ScenarioCounter` (`>= 11090` / `>= 11100`).
- **`APPartyManager` (`client/Gameplay/APPartyManager*.cs`)**:
  - `Detour_FF9Play_SetParty`, `Detour_FF9Play_Add`, `Detour_FF9Play_Delete`, `EnforceCleanPartyState()`, `EnsureBattlePartyReady()`, `SanitizePartySettingInfo(...)`, `ShouldSuppressBattleCharacterSpoof()`.
- **`APSaveManager` (`client/Gameplay/APSaveManager.cs`)**:
  - `OnSaveCompleted` / `OnAutosaveCompleted` / `OnLoadCompleted` / `OnAutoloadCompleted`: Saves/loads `Slot{slotId}_{saveId}_ap.json` / `Autosave_ap.json` and calls `ReplayMissingItems()`.
  - `CheckTitleNewGameAllowed(bool)` / `CheckTitleLoadAllowed(bool)`: Gates Title buttons on `APClientManager.Instance.IsInitialSyncComplete`.
- **`APSpawnManager` (`client/Gameplay/APSpawnManager.cs`)**:
  - `OnNewGameClicked()` -> `SetupDisc4State()`: Spawns solo Zidane (`StartingLevel`, `StartingGil`, 50 Gysahl Greens, 50 Dead Peppers, pre-awakened Choco) at `starting_zone` (`0..4`) and sends Sphere-0 checks `19000001..19000005`.
- **`APBossManager` / `APGoalManager` / `APChocoboManager` / `APCardManager` / `APCoffeeManager` / `APFrogManager` / `APStellazzioManager` / `APMoogleWarpManager`**:
  - Each exposes `SyncFromSlotData(Dictionary<string, object>)` (with `[NoInlining]` `*Internal()` wrappers around any Unity/Memoria engine calls) and deterministic save-sync/polling methods driven by `APBootstrap.OnGameLoopUpdate()` or Cecil hooks.
- **`APEnemyScalingManager` & `APShopScalingManager` (`client/Scaling/`)**:
  - `APEnemyScalingManager.ApplyBattleScalingIfNeeded()` / `ApplyBattleRewardMultipliersIfNeeded()` / `IsTenThousandHpBufferActiveForParty(...)` / `OnAfterSetTargetHelp(BattleHUD)`.
  - `APShopScalingManager.OnBeforeShopInitializeData(ShopUI)` and `OnAfterShop*` / `OnBeforeShopKeyConfirm(ShopUI)` ShopSanity hooks.

---

## 3. Python `.apworld` Module Reference (`world/`)

| Module | Key Symbols & Responsibilities |
| :--- | :--- |
| [`world/_compat.py`](../../world/_compat.py) | Imports Archipelago `BaseClasses`, `Options`, `AutoWorld`, `Rules` with standalone stub fallbacks for offline `unittest` runs. |
| [`world/__init__.py`](../../world/__init__.py) | `launch_client()`, `FFIXWebWorld`, `FFIXWorld` (`generate_early()`, `create_regions()`, `set_rules()`, `create_items()`, `fill_slot_data()`, `create_item()`, `get_filler_item_name()`). |
| [`world/items.py`](../../world/items.py) | `FFIXItemData`, `ITEM_BASE_ID = 190000`, `EQUIPMENT_GAME_ID_MAX = 223`, `EARLY_SYNTH_INGREDIENT_GAME_IDS`, `GIL_PACK_ITEMS`, `item_table` (299 entries). |
| [`world/locations.py`](../../world/locations.py) | `FFIXLocationData`, `LOCATION_BASE_ID = 19000000`, `SHOP_LOCATION_BASE_ID`, `BOSS_LOCATION_BASE_ID`, `CARD_LOCATION_BASE_ID`, `CHOCOGRAPH_LOCATION_BASE_ID`, `DEAD_PEPPER_LOCATION_BASE_ID`, helper ID functions (`get_shop_location_id`, `get_boss_location_id`, `get_card_location_id`, `get_chocograph_location_id`, `get_dead_pepper_location_id`), `location_table` (1,259 entries). |
| [`world/options.py`](../../world/options.py) | `FFIXOptions` dataclass (37 options), `FFIX_OPTION_GROUPS`, `FFIX_OPTION_PRESETS` (`Standard`, `Quick`, `Completionist`). |
| [`world/regions.py`](../../world/regions.py) | `STARTING_ZONE_REGIONS`, `COASTAL_SUBCONTINENTS`, `AIRSHIP_LANDING_ZONES`, `create_regions(world)` (creates 70 regions and connects overworld, towns, dungeons, `Open Ocean`, `Airship Travel`, `Memoria`, `Crystal World`). |
| [`world/rules.py`](../../world/rules.py) | `set_rules(world)`: attaches entrance & location access lambdas, `chocobo_active(state, tier)`, `add_item_rule` keeping `GIL_PACK_ITEMS` out of Shop Sanity slots, and `multiworld.completion_condition[player]`. |
| [`world/scaling.py`](../../world/scaling.py) | `collect_state_items(player, state, items)` and `compute_region_accessibility(world)` returning `(region_spheres, region_tiers, region_target_levels)` via BFS hops (25%) + 3-pass sphere sweep (75%), endgame tier floors, and `tier ** 1.60` curve. |
| [`world/client.py`](../../world/client.py) | `BRIDGE_PORT = 28929`, `FFIXCommandProcessor` (`/resync`, `/ff9`), `FFIXContext(CommonContext)` (async TCP bridge server, `sync_archipelago_ini`, `ff9_map_{team}_{slot}` DataStorage updates), `launch(*launch_args)`. |

---

## 4. Verbatim Code Examples

### Example 1: Writing & Verifying a `Mono.Cecil` IL Detour

From [`client/Patching/APCecilPatcher.ItemsAndShops.cs`](../../client/Patching/APCecilPatcher.ItemsAndShops.cs):

```csharp
private static bool PatchFF9ItemAddGeneric(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
{
    var type = assembly.MainModule.GetType("ff9item");
    if (type == null) return false;
    var method = type.Methods.FirstOrDefault(m => m.Name == "FF9Item_Add_Generic");
    if (method == null) return false;

    bool alreadyPatched = method.Body.Instructions.Any(ins =>
        ins.OpCode == OpCodes.Call &&
        ins.Operand is MethodReference mr &&
        mr.DeclaringType.FullName == "Memoria.Archipelago.APLocationInterceptor" &&
        mr.Name == "Detour_FF9Item_Add_Generic");
    if (alreadyPatched) return false;

    var interceptorType = new TypeReference("Memoria.Archipelago", "APLocationInterceptor", assembly.MainModule, apAsmRef);
    var detourMethodRef = new MethodReference("Detour_FF9Item_Add_Generic", assembly.MainModule.TypeSystem.Int32, interceptorType)
    {
        HasThis = false, ExplicitThis = false, CallingConvention = MethodCallingConvention.Default
    };
    detourMethodRef.Parameters.Add(new ParameterDefinition(assembly.MainModule.TypeSystem.Int32));
    detourMethodRef.Parameters.Add(new ParameterDefinition(assembly.MainModule.TypeSystem.Int32));

    var il = method.Body.GetILProcessor();
    var firstInstruction = method.Body.Instructions[0];
    il.InsertBefore(firstInstruction, il.Create(OpCodes.Ldarg_0));
    il.InsertBefore(firstInstruction, il.Create(OpCodes.Ldarg_1));
    il.InsertBefore(firstInstruction, il.Create(OpCodes.Call, detourMethodRef));
    il.InsertBefore(firstInstruction, il.Create(OpCodes.Ret));
    return true;
}
```

Verified on every boot by [`APAutoPatcher.IsAlreadyPatched()`](../../client/Patching/APAutoPatcher.cs#L138-L160):

```csharp
public static bool IsAlreadyPatched(string assemblyPath)
{
    try
    {
        // Fast binary scan for the detour method signature
        using (var fs = new FileStream(assemblyPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            byte[] buffer = new byte[Math.Min(fs.Length, 10 * 1024 * 1024)];
            int read = fs.Read(buffer, 0, buffer.Length);
            string content = Encoding.ASCII.GetString(buffer, 0, read);
            foreach (string symbol in RequiredPatchSymbols)
            {
                if (!content.Contains(symbol))
                    return false;
            }
            return true;
        }
    }
    catch
    {
        return false;
    }
}
```

### Example 2: Outbound Location Interception, Mapping & Dispatch

From [`client/Locations/APLocationInterceptor.cs`](../../client/Locations/APLocationInterceptor.cs#L328-L368):

```csharp
private static bool TryRecordAndDispatchLocation(int currentMapId, int lookupItemId, string sourceLabel, out long locationId, out bool skippedDisabledCategory)
{
    skippedDisabledCategory = false;
    int entitySid = GetCurrentEntitySidSafe();
    string locationName;
    bool isNewCheck;

    lock (_lock)
    {
        if (!APLocationMapper.TryGetLocationIdForPickup(currentMapId, entitySid, lookupItemId, _checkedLocations, out locationId))
            return false;

        locationName = APLocationMapper.GetLocationName(locationId);
        string itemType = APLocationMapper.GetLocationItemType(locationId);
        if (!IsItemTypeEnabled(itemType))
        {
            APBootstrap.Log($"[APLocationInterceptor] [Map {currentMapId}] Skipping {sourceLabel} -> Location {locationId} ('{locationName}') because category '{itemType}' is disabled (vanilla passthrough).");
            locationId = 0;
            skippedDisabledCategory = true;
            return false;
        }

        isNewCheck = _checkedLocations.Add(locationId);
    }

    if (isNewCheck)
    {
        APBootstrap.Log($"[APLocationInterceptor] [Map {currentMapId}] Intercepted {sourceLabel} -> Location {locationId} ('{locationName}')");
        if (currentMapId == APReceiver.GizamalukeCavernMapId &&
            lookupItemId != 270 &&
            locationId != 19706008L &&
            !string.IsNullOrEmpty(locationName) &&
            locationName.StartsWith("Gizamaluke/Cavern (Map 706) - Moogle Male [8]", StringComparison.Ordinal))
        {
            APReceiver.OnGizamalukeKupoNutRedeemed();
        }
        string dialogMsg = APClientManager.FormatPickupDialogMessage(locationId, locationName);
        APDialogHook.SetPendingItemDialog(dialogMsg);
        APClientManager.Instance.SendLocation(locationId);
        OnLocationChecked?.Invoke(locationId, locationName);
    }
```

### Example 3: Inbound Item Queueing & Safe Field Delivery

From [`client/Network/APReceiver.cs`](../../client/Network/APReceiver.cs#L450-L488) and [`L562-L596`](../../client/Network/APReceiver.cs#L562-L596):

```csharp
public void EnqueueAPItem(int index, ItemInfo item)
{
    if (item == null) return;
    int lastIdx = APSaveManager.CurrentState.LastReceivedIndex;
    if (index >= 0 && index < lastIdx) return;

    var queued = new QueuedItem {
        APItemId = item.ItemId, GameItemId = MapAPItemIdToGameId(item.ItemId),
        ItemName = GetSafeItemDisplayName(item),
        PlayerName = item.Player != null ? item.Player.Name : "Server",
        Count = 1, ItemIndex = index
    };
    lock (_queueLock)
    {
        if (index >= 0 && IsIndexQueued(index)) return;
        _queue.Enqueue(queued);
    }
}

// Inside APReceiver.Update() on the main Unity thread:
if (!IsSafeToDeliver()) return;
QueuedItem nextItem = null;
lock (_queueLock)
{
    while (_queue.Count > 0)
    {
        var candidate = _queue.Dequeue();
        if (candidate.ItemIndex >= 0 && candidate.ItemIndex < APSaveManager.CurrentState.LastReceivedIndex)
            continue;
        nextItem = candidate;
        _inFlightItemIndex = candidate.ItemIndex;
        break;
    }
}
if (nextItem != null)
{
    try { DeliverItem(nextItem); }
    finally { lock (_queueLock) { _inFlightItemIndex = -1; } }
}
```

Inside `DeliverItem`, normal inventory writes set `IsInboundDelivery = true` inside a `try/finally`:

```csharp
try
{
    APLocationInterceptor.IsInboundDelivery = true;
    DeliverItemInternal(item.GameItemId, item.Count); // -> APLocationInterceptor.InvokeOriginalAdd
}
finally
{
    APLocationInterceptor.IsInboundDelivery = false;
}
```

### Example 4: Entrance Gate & Multi-Era Town Option Registration

From [`client/Entrances/APEntranceManager.Gates.cs`](../../client/Entrances/APEntranceManager.Gates.cs#L118-L122):

```csharp
int[] alexMaps = new int[] { 100, 107, 1850, 1856, 2050, 2054, 2400, 2403, 2404, 2450, 2458 };
foreach (int m in alexMaps)
{
    RegisterGateInternal(m, "Alexandria", "Progressive Alexandria Pass", 270, 190270, "Alexandria Disc 1", "Alexandria Disc 2", "Alexandria Disc 3", "Alexandria Disc 4");
}
```

From [`client/Entrances/APEntranceManager.MultiEra.cs`](../../client/Entrances/APEntranceManager.MultiEra.cs#L272-L288):

```csharp
if (hasDisc1)
{
    list.Add(new TownEraOption("Disc 1: Alexandria Kingdom", "Vivi Opening / Steeple / Castle / Rooftops", 100, 100));
}
if (hasDisc2)
{
    list.Add(new TownEraOption("Disc 2: Castle Rescue", "Library Tantarian / Rescue Garnet / Beatrix / Escape", 1212, 5050, 334));
}
if (hasDisc3)
{
    list.Add(new TownEraOption("Disc 3: Royal Alexandria", "Hippaul Racing / Doctor Tot / Stiltzkin Steeple", 1850, 6900));
    list.Add(new TownEraOption("Disc 3: Bahamut Attack", "Pluto Knights / Mistodons / Library Tantarian", 1807, 8000));
}
if (hasDisc4)
{
    list.Add(new TownEraOption("Disc 4: Rebuilt Alexandria", "Endgame Streets / Castle Courtyard / Stiltzkin / Mognet", 2450, Math.Max(disc4Counter, 11100)));
}
```

### Example 5: Region, Location & Access Rule Definitions (`world/`)

From [`world/regions.py`](../../world/regions.py):

```python
source_region = regions[source_name]
target_region = regions[target_name]
entrance = Entrance(player, entrance_name, source_region)
entrance.connect(target_region)
source_region.exits.append(entrance)
```

From [`world/locations.py`](../../world/locations.py):

```python
class FFIXLocationData(NamedTuple):
    code: Optional[int]
    region: str
    item_type: str = "items"


LOCATION_BASE_ID = 19000000

location_table: Dict[str, FFIXLocationData] = {
    "Invincible/Core (Map 2753) - Chest TerranA [17] (Pisces)": FFIXLocationData(
        LOCATION_BASE_ID + 2753017, "Airship Travel", "important_key_items"
    ),
    "Crystal World - Defeat Necron": FFIXLocationData(None, "Crystal World", "goal"),
}
```

From [`world/rules.py`](../../world/rules.py#L204-L210) & [`L496-L506`](../../world/rules.py#L496-L506):

```python
set_rule(
    world.get_entrance("Enter Terra"),
    lambda state: (
        state.has("Shimmering Pearl", player)
        and has_air_or_sky(state)
        and has_second_party_member(state)
    ),
)

# Shop Sanity: keep local Gil packs out of Shop Sanity slots so shops never sell Gil for Gil.
for region in world._regions_dict.values():
    for loc in region.locations:
        loc_data = location_table.get(loc.name)
        if loc_data is not None and getattr(loc_data, "item_type", "") == "shops":
            add_item_rule(
                loc,
                lambda item, p=player: not (
                    getattr(item, "player", p) == p
                    and getattr(item, "name", "") in GIL_PACK_ITEMS
                ),
            )
```
