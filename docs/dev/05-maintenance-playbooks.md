# 05. Maintenance & Contributor Playbook ("How-To" Guides)

Step-by-step recipes and PowerShell commands for the most common maintainer tasks.

---

## Playbook 1: Adding a New Location Check

Python (`world/locations.py`) and C# (`client/Locations/APLocationMapper.Data.cs`) **must maintain 1:1 parity** on location IDs, names, and canonical `item_type` (`items`, `chests`, `hidden_chests`, `cards`, `gil_rewards`, `important_key_items`, `shops`, `bosses`, `superbosses`, `card_sanity`, `chocographs`, `dead_peppers`).

1. **Compute the canonical Location ID:**
   - Primary pickup on `(map_id, entity_sid)`: `19000000 + (map_id * 1000) + entity_sid`.
   - Duplicate `(map_id, entity_sid)` reward (`k`-th additional check, `k >= 1`): `19000000 + (100000000 * k) + (map_id * 1000) + entity_sid`.
   - For Gil rewards, C# uses `defaultItemId = 1000 + gilAmount` (for `0 < amount <= 1000000`).
2. **Register in [`world/locations.py`](../../world/locations.py):**
   ```python
   "ExampleArea/Room (Map 1234) - ChestA [5] (Elixir)": FFIXLocationData(
       LOCATION_BASE_ID + 1234005, "Example Region", "chests"
   ),
   ```
   *(Make sure `"Example Region"` matches an existing region in [`world/regions.py`](../../world/regions.py).)*
3. **Add access rules (if gated) in [`world/rules.py`](../../world/rules.py):**
   ```python
   try:
       loc = world.get_location("ExampleArea/Room (Map 1234) - ChestA [5] (Elixir)")
       set_rule(loc, lambda state: state.has("Example Pass", player))
   except KeyError:
       pass
   ```
   *(Always wrap optional/excluded-category `world.get_location(...)` lookups in `try/except KeyError:` because disabled categories omit those locations in `create_regions()`.)*
4. **Register in [`client/Locations/APLocationMapper.Data.cs`](../../client/Locations/APLocationMapper.Data.cs):**
   Inside `RegisterWellKnownLocations()`:
   ```csharp
   RegisterLocation(1234, 5, BaseLocationId + 1234005, "ExampleArea/Room (Map 1234) - ChestA [5] (Elixir)", 239, "Example Zone", "chests");
   ```
5. **Verify 1:1 parity and tests:**
   ```powershell
   python -m unittest tests.world.test_locations_and_parity -v
   dotnet build tests/Memoria.Archipelago.Tests.csproj -c Debug
   .\tests\bin\Debug\net472\Memoria.Archipelago.Tests.exe --filter "LocationAndDialogTests"
   ```

---

## Playbook 2: Adding a New Item or Progression Gate

1. **Add the item to [`world/items.py`](../../world/items.py):**
   - Pick an unused `game_id` (`256..288` for AP key items/passes, or `1000+` for virtual items) and map `code = ITEM_BASE_ID + game_id`:
     ```python
     "Example Pass": FFIXItemData(ITEM_BASE_ID + 286, ItemClassification.progression, 286),
     ```
2. **Add to item pool / options in [`world/__init__.py`](../../world/__init__.py):**
   - Include in `create_items()` (and handle `all_passes` precollection if it is a pass/gate item).
   - If the item belongs to an optional feature, gate its progression status in `create_item(name)` and check non-excluded location counts in `generate_early()`.
3. **Wire region/entrance logic in [`world/rules.py`](../../world/rules.py):**
   ```python
   set_rule(world.get_entrance("Enter Example Dungeon"), has("Example Pass"))
   ```
4. **Handle inbound delivery in [`client/Network/APReceiver.cs`](../../client/Network/APReceiver.cs):**
   - For standard `256..288` key items, `DeliverItem()` sets `IsInboundDelivery = true`, grants the important item bit (`MapAPItemIdToGameId` -> `286`), and calls `APEntranceManager.UnlockItem(itemName)` (for progressive/virtual items like `191020..191023`, add explicit `Unlock*` handling).
5. **Register the entrance gate in [`client/Entrances/APEntranceManager.Gates.cs`](../../client/Entrances/APEntranceManager.Gates.cs):**
   - Add `ImportantItem` custom name/help strings for ID `game_id - 256` in `GetCustomImportantItemName` / `GetCustomImportantItemHelp`.
   - Call `RegisterGateInternal(mapId, "Example Dungeon", "Example Pass", 286, 190286);` inside `InitializeGates()`.
   - If the dungeon is blocked on Disc 4 or requires multiple eras, also update `APEntranceManager.WorldDungeons.cs` or `APEntranceManager.MultiEra.cs`.
6. **Run rules & entrance tests:**
   ```powershell
   python -m unittest tests.world.test_rules tests.world.test_generation -v
   dotnet build tests/Memoria.Archipelago.Tests.csproj -c Debug
   .\tests\bin\Debug\net472\Memoria.Archipelago.Tests.exe --filter "EntranceAndWorldMapTests"
   ```

---

## Playbook 3: Adding a New `Mono.Cecil` Hook

1. **Inspect target IL before writing any patch:**
   ```powershell
   dotnet build tools/Patcher/Patcher.csproj -c Release
   .\tools\Patcher\bin\Release\net472\Patcher.exe --inspect-method "Namespace.TypeName" "MethodName"
   ```
   *(Or use `--list-methods "TypeName"` / `--find-callers "TypeName" "MethodName"`.)*
2. **Add the public static detour target in `client/`:**
   - Remember `.NET 3.5` (`net35`) constraints and keep any Unity/Memoria references inside `[MethodImpl(MethodImplOptions.NoInlining)]` helpers if offline unit tests call the enclosing class.
3. **Write an idempotent patch method in the matching `client/Patching/APCecilPatcher.*.cs` partial file:**
   - Scan `method.Body.Instructions` first to verify your target method is not already called; return `false` if already patched.
   - If inserting before `ret` instructions in a method with branches or exception handlers, use `APCecilPatcher.TryInjectHookBeforeAllReturns(...)` (which updates branch targets and `TryEnd`/`HandlerEnd`).
4. **Register the patch in [`client/Patching/APCecilPatcher.cs`](../../client/Patching/APCecilPatcher.cs):**
   ```csharp
   if (PatchMyNewFeature(assembly, apAsmRef)) modified = true;
   ```
5. **Register the hook symbol in [`client/Patching/APAutoPatcher.cs`](../../client/Patching/APAutoPatcher.cs):**
   - Add `"MyDetourMethodName"` to `RequiredPatchSymbols` so `IsAlreadyPatched()` triggers in-process self-healing when an older patched `Assembly-CSharp.dll` lacks the new hook.
6. **Test against a clean backup:**
   - Restore `Assembly-CSharp.dll` from `Assembly-CSharp.dll.archipelago_backup`, rebuild `client` and `Patcher`, run `Patcher.exe --patch` (or launch `FF9.exe` via Doorstop), and verify `CoreAndNetworkTests` (`APCecilPatcher` tests).

---

## Playbook 4: Re-scraping Hades Workshop & Memoria Data

When auditing field pickups or refreshing generated mappings from Hades Workshop script dumps (`docs/ff9 item locations/ff9_all_field_scripts.txt`):

1. **Run the raw field chest/pickup scraper:**
   ```powershell
   python "docs/ff9 item locations/parse_field_chests.py"
   ```
   Outputs raw artifacts to `docs/ff9 item locations/generated_mappings/` (`extracted_locations.json`, `APLocationMapper_Generated.cs`, `locations_generated.py`).
2. **Regenerate deterministic IDs and target files (use carefully — review git diff!):**
   ```powershell
   python scripts/generate_all_mappings.py
   ```
   > [!WARNING]
   > `generate_all_mappings.py` rewrites `world/locations.py` and `RegisterWellKnownLocations()` in `client/Locations/APLocationMapper.Data.cs`. Always inspect `git diff` afterward so hand-curated fixes (such as `Queen Brahne` consolidation on `Map 151`, `Burmecia Map 757` Protection Bell, `Lindblum Map 2111/2114` potions, `ShopSanityShops`, Boss/Superboss/Card/Chocograph tables) are preserved.
3. **Regenerate the JSON ID cross-reference (`docs/mappings.json`):**
   ```powershell
   python scripts/generate_mappings_doc.py
   ```
4. **Targeted script lookup without full re-scrape:**
   ```powershell
   python scripts/find_map.py 2100 --entrances
   python scripts/find_map.py --var 190
   ```
5. **Memoria CSV updates (`ShopItems.csv` / `Synthesis.csv`):**
   - Cross-check any modified shop slot counts or recipe ingredients against `ShopSanityShops` in [`client/Locations/APLocationMapper.cs`](../../client/Locations/APLocationMapper.cs), `SHOP_SANITY_SHOPS` in [`world/locations.py`](../../world/locations.py), and `RecipeIngredients` / `CumulativeSynthTiers` in [`client/Scaling/APShopScalingManager.Data.cs`](../../client/Scaling/APShopScalingManager.Data.cs).

---

## Playbook 5: Handling a Memoria Engine Update

When Memoria updates `Assembly-CSharp.dll` or `Memoria.Prime.dll`:

1. **Restore pristine backups before updating/testing:**
   - Run `Uninstall.bat` in your FF9 directory (or manually restore `Assembly-CSharp.dll.archipelago_backup` and `Memoria.Prime.original.bak`), then install the new Memoria release.
2. **Audit changed method signatures & map tables:**
   ```powershell
   dotnet build tools/Patcher/Patcher.csproj -c Release
   .\tools\Patcher\bin\Release\net472\Patcher.exe --list-methods "TitleUI"
   .\tools\Patcher\bin\Release\net472\Patcher.exe --inspect-method "TitleUI" "<OnNewGameButtonClick>b__134_0"
   .\tools\Patcher\bin\Release\net472\Patcher.exe --find-missing-maps
   ```
   Pay special attention to `ShopUI` private field names reflected by `APShopScalingManager.ShopSanityUI.cs`, `TitleUI` method signatures (`PatchTitleUINewGame` resolves the New Game callback dynamically via `ldftn`), and Memoria adding optional parameters to existing methods (for example, Canary `2026-12-12` changed `ff9play.FF9Play_Update(PLAYER)` to `(PLAYER, bool isPreview = false)`, handled via cached reflection in `APSpawnManager.SafeFF9PlayUpdate`).
3. **Update Cecil patches if needed:**
   - Adjust target method lookups or IL instruction anchors in `client/Patching/APCecilPatcher.*.cs`.
   - Keep `APAutoPatcher.RequiredPatchSymbols` in sync.
4. **Rebuild & test everything:**
   ```powershell
   python -m unittest discover -s tests/world -p "test_*.py" -v
   dotnet build client/Memoria.Archipelago.csproj -c Release
   dotnet build tools/Patcher/Patcher.csproj -c Release
   dotnet build tests/Memoria.Archipelago.Tests.csproj -c Debug
   .\tests\bin\Debug\net472\Memoria.Archipelago.Tests.exe
   ```

---

## Playbook 6: Building, Testing, Deploying & Packaging a Release

### 6.1 Pre-Release Version Checklist
Update the version string consistently across all 4 files before packaging:
1. [`VERSION`](../../VERSION) (e.g., `1.7.7`) — read automatically by `client/Memoria.Archipelago.csproj` and `build_mod_package.py`.
2. [`world/archipelago.json`](../../world/archipelago.json) (`"world_version": "1.7.7"`).
3. [`Archipelago/ModDescription.xml`](../../Archipelago/ModDescription.xml) (`<Version>` and `<ReleaseDate>`).
4. [`CHANGELOG.md`](../../CHANGELOG.md).

### 6.2 Build & Test Commands (PowerShell)

```powershell
# 1. Python APWorld unit tests (53 tests, runs without Archipelago installed via world/_compat.py)
python -m unittest discover -s tests/world -p "test_*.py" -v

# 2. Build C# mod (Debug for quick iteration, Release for packaging)
dotnet build client/Memoria.Archipelago.csproj -c Release --no-restore

# 3. Build standalone Patcher CLI
dotnet build tools/Patcher/Patcher.csproj -c Release --no-restore

# 4. Build & run C# offline test suite (83 tests; requires Steam FF9 + Memoria DLLs)
dotnet build tests/Memoria.Archipelago.Tests.csproj -c Debug --no-restore
.\tests\bin\Debug\net472\Memoria.Archipelago.Tests.exe
# Optional filter:
.\tests\bin\Debug\net472\Memoria.Archipelago.Tests.exe --filter "ScalingAndShopTests"
```

### 6.3 Fast Local Game Deployment

```powershell
# Build Debug DLL and copy to Steam FF9 Managed directory
dotnet build client/Memoria.Archipelago.csproj -c Debug
.\scripts\deploy_to_game.ps1

# Or override target path:
.\scripts\deploy_to_game.ps1 -GameManagedDir "D:\Games\FINAL FANTASY IX\x64\FF9_Data\Managed"
```

### 6.4 One-Command Packaging & Verification

```powershell
# Full pipeline (builds Release client & Patcher, runs all tests, packages & verifies dist/):
.\scripts\dev.ps1

# Full pipeline + deploy apworld to Archipelago custom_worlds and mod DLLs to Steam FF9:
.\scripts\dev.ps1 -Deploy

# Or run packaging & verification individually:
python scripts/package_apworld.py
python scripts/build_mod_package.py
python scripts/verify_package.py
```

Outputs in `dist/`:
- `dist/ff9.apworld` (validated to contain `version: 7` manifest, `launch()`, and **no** `ff9/test/` files).
- `dist/FF9_Archipelago_Memoria_Mod_v<VERSION>.zip` (validated to match Release `Memoria.Archipelago.dll` SHA-256 and **never** contain copyrighted Square Enix binaries such as `Assembly-CSharp.dll` or `Memoria.Prime.dll`).
