# 06. Debugging, Logging & Automated Auditors

This chapter documents the live hotkeys, native warp menus, programmatic diagnostic entry points, automated Field/Battle auditors, and PowerShell log triage commands.

---

## 1. Active Hotkeys & Navigation UI

Hotkeys are polled every frame by [`APHotkeys.CheckDebugHotkey()`](../../client/Core/APHotkeys.cs#L28-L58) (called from `APBootstrap.OnGameLoopUpdate()` before the main subsystem try/catch so runtime exceptions never disable hotkeys, with per-frame `Time.frameCount` deduplication).

### 1.1 Active Keyboard Hotkeys

| Hotkey | Handler (`APHotkeys.cs`) | Exact Behavior |
| :---: | :--- | :--- |
| **`F5`** | `CheckDebugHotkey()` | If `APBridgeClient.Instance.IsConnected`, displays green notification `"Launcher Client Active: Synced!"` and calls `APLocationInterceptor.FlushCheckedLocations()`. Otherwise reloads `archipelago.ini`, shows cyan notification, and calls `APClientManager.Instance.ConnectAsync(...)`. |
| **`F11`** | `OpenPartyMenu()` -> `OpenPartyMenuInternal()` | Only allowed when `UIManager.Instance.State` is `FieldHUD` or `WorldHUD`. Fetches `Memoria.UISceneHelper.GetCurrentPartyForMenu()`, sanitizes unrecruited slots & counts via `APPartyManager.SanitizePartySettingInfo(info)`, and opens the screen cleanly via `EventService.OpenPartyMenu(info)`. |

### 1.2 Native Moogle & Era Navigation UI

Player-facing warps that used to be hotkeys are now native in-game menus:
- **Field Save Moogles & Memoria Save Spheres ([`APMoogleWarpManager.cs`](../../client/Gameplay/APMoogleWarpManager.cs)):** Injects `"Exit to World Map"` into Field Save Moogles (`mode == 1, CapType == Mognet, Id == 2, TextId 3|4`) and Memoria Save Spheres (`mode == 1, Id == 7, TextId 454|455`, maps `2900..2934`).
- **World Map Moguo:** Injects `"Return to Start"` into World Map Moguo (`mode == 3, Id == 5, TextId 42`), resetting player and vehicle coordinates to `starting_zone`.
- **Early-Disc Field HUD ([`APEraPromptUI.cs`](../../client/UI/APEraPromptUI.cs)):** Displays a top-right `"<ActiveEraLabel> | Exit to World"` IMGUI button whenever `ScenarioCounter < 11090` inside an early-disc town era (plus `"Enter Fossil Roo Entrance (Map 1422)"` on `Map 1425`).

### 1.3 Removed Legacy Hotkeys & Programmatic Diagnostic Entry Points

> [!IMPORTANT]
> Previous development builds bound `F6`, `Shift+F6`, `F7`, `F8`, and `Shift+F10` in `APBootstrap.cs`. In the live codebase (`v1.8.0`), **`F8` was replaced by `APMoogleWarpManager`** and the developer debug hotkeys were removed from `APHotkeys.cs` so players do not trigger them accidentally.

To invoke those diagnostics during development (or temporarily re-bind them in `APHotkeys.CheckDebugHotkey()`), use these exact C# entry points:

| Former Hotkey | Live C# Entry Point | File | Purpose |
| :---: | :--- | :--- | :--- |
| *(`F6`)* | `APEngineTracer.RunAutomatedFieldAudit()` | [`APEngineTracer.FieldAuditor.cs`](../../client/Diagnostics/APEngineTracer.FieldAuditor.cs) | Cycles all 817 field maps (skipping 22 FMVs) logging errors/null refs. (`RequestCancelFieldAudit()` stops it.) |
| *(`Shift+F6`)* | `APEngineTracer.RunAutomatedBattleAudit()` | [`APEngineTracer.BattleAuditor.cs`](../../client/Diagnostics/APEngineTracer.BattleAuditor.cs) | Cycles all 965 battle scenes (`0..964`) verifying spawns & capturing exceptions. (`RequestCancelBattleAudit()` stops it.) |
| *(`F7`)* | `APEngineTracer.DumpEngineSnapshot()` / `ForceUnfreeze()` | [`APEngineTracer.Diagnostics.cs`](../../client/Diagnostics/APEngineTracer.Diagnostics.cs) | Dumps full World/Field/Actor/Vehicle snapshot and clears stuck movement/script locks (`mapvars[37]`/`[41]`). |
| *(`F8`)* | `APEntranceManager.TriggerExitFieldToWorld()` | [`APEntranceManager.cs`](../../client/Entrances/APEntranceManager.cs) | Replaced by native Moogle `"Exit to World Map"` (`APMoogleWarpManager`). |
| *(`Shift+F10`)* | `APEntranceManager.BypassGates = true/false` | [`APEntranceManager.Gates.cs`](../../client/Entrances/APEntranceManager.Gates.cs) | Bypasses all pass/key entrance checks during testing. |
| *(Trace toggle)* | `APEngineTracer.VerboseTracingEnabled = true` | [`APEngineTracer.cs`](../../client/Diagnostics/APEngineTracer.cs) | Enables `[EngineTrace]` logging on `w_frameSetParameter`, `w_movementChange`, `w_cameraChange`, `FF9FItem_Vegetable`, and state deltas. |

---

## 2. Automated Auditors (`client/Diagnostics/`)

### 2.1 Field Map Auditor (`[FieldAuditor]`)

Implemented in [`client/Diagnostics/APEngineTracer.FieldAuditor.cs`](../../client/Diagnostics/APEngineTracer.FieldAuditor.cs) via `RunAutomatedFieldAudit()` (Unity coroutine):
- Iterates all **817** unique field map IDs from `APLocationMapper.GetAllUniqueMapIds()`.
- Skips **22** blacklisted pure FMV/ending maps (`_blacklistedFmvMapIds`: `70, 209, 1660..1662, 2929..2930, 2933..2934, 3000..3012`).
- Temporarily mutes audio, enables fast-forward, and sets `APEntranceManager.BypassGates = true`.
- Waits up to `MaxAuditFramesPerMap = 30` frames per map (`MinSettleFramesAfterLoad = 3`), hooks `Application.logMessageReceived` to catch `NullReferenceException` and Unity `Error`/`Exception` logs, inspects `EventEngine`, actors, camera, and script offsets, logs `CRITICAL` / `WARNING` summary lines tagged `[FieldAuditor]`, and restores World Map state on completion.

### 2.2 Battle Scene Auditor (`[BattleAuditor]`)

Implemented in [`client/Diagnostics/APEngineTracer.BattleAuditor.cs`](../../client/Diagnostics/APEngineTracer.BattleAuditor.cs) via `RunAutomatedBattleAudit()` (Unity coroutine):
- Iterates canonical battle scenes from `FF9BattleDB.SceneData` (or fallback range `0..964`, `MaxBattleAuditId = 964`).
- Snapshots and restores player Gil, EXP, and Levels (`CaptureBattleAuditSaveState` / `RestoreBattleAuditSaveState`).
- Bounces through `BattleBounceFieldMapNo = 50` between scenes, waits up to `MaxBattleAuditFrames = 60` (`MinBattleSettleFrames = 15`), verifies player slots `0..3` and enemy spawns, and captures Unity exceptions via `OnBattleAuditLogMessageReceived`.
- Sets `APEngineTracer.IsBattleAuditRunning = true`, which tells `APLocationInterceptor`, `APDialogHook`, and `APBossManager` to suppress check dispatches, item drops, and dialog replacements during the audit.

---

## 3. Reading Logs & PowerShell Triage Commands

### 3.1 Log File Locations

| Log File | Written By | Behavior |
| :--- | :--- | :--- |
| `<FF9>\ap_logs\Archipelago.log` | [`APLogger.cs`](../../client/Core/APLogger.cs) | Pre-connection / default session log (capped at 2 MB). |
| `<FF9>\ap_logs\Archipelago_<sanitizedSeed>.log` | [`APLogger.cs`](../../client/Core/APLogger.cs) | Created once `SeedName` is received; migrates pre-seed `Archipelago.log` lines into the seed log and deletes the default file. |
| `<FF9>\ap_logs\Archipelago_Doorstop_Error.log` | [`APBootstrap.cs`](../../client/Core/APBootstrap.cs) | Emergency fallback written if `Doorstop.Entrypoint.Start()` throws during early mono boot. |
| `<FF9>\Memoria.log` | Memoria Engine | Native Memoria engine log (also receives `[Archipelago]` messages echoed via `Memoria.Prime.Log.Message`). |

### 3.2 PowerShell Triage Commands

Run these from your `<FF9>` game folder (or point `-Path` to `<FF9>\ap_logs\Archipelago*.log`):

```powershell
# Triage Field Auditor findings (CRITICAL / WARNING)
Select-String -Path .\ap_logs\Archipelago*.log -Pattern "\[FieldAuditor\]" | Select-Object -Last 100

# Triage Battle Auditor failures or stalled battles
Select-String -Path .\ap_logs\Archipelago*.log -Pattern "\[BattleAuditor\]" | Select-Object -Last 100

# Inspect verbose EngineTrace movement / camera / state deltas
Select-String -Path .\ap_logs\Archipelago*.log -Pattern "\[EngineTrace\]" | Select-Object -Last 100

# Find unmapped item pickups, suppressed keys, or skipped disabled categories
Select-String -Path .\ap_logs\Archipelago*.log -Pattern "\[APLocationInterceptor\].*(Unmapped|Skipping|Intercepted)"

# Diagnose entrance gate blocks, multi-era choices, or cross-region story warp interceptions
Select-String -Path .\ap_logs\Archipelago*.log -Pattern "\[APEntranceManager\]" | Select-Object -Last 100

# Inspect APReceiver queue / delivery / Kupo Nut / character recruitment events
Select-String -Path .\ap_logs\Archipelago*.log -Pattern "\[APReceiver\]" | Select-Object -Last 100

# Check Memoria.log for Unity NullReferenceException or native script crashes
Select-String -Path .\Memoria.log -Pattern "Exception|Error|Archipelago" | Select-Object -Last 80
```

### 3.3 Repository CLI Diagnostic Tools

- **Tail or extract engine snapshots (`scripts/last_snapshot.py`):**
  ```powershell
  python scripts/last_snapshot.py
  python scripts/last_snapshot.py --tail 100
  python scripts/last_snapshot.py --grep "APEnemyScaling|APBossManager"
  ```
- **Inspect Hades Workshop field scripts (`scripts/find_map.py`):**
  ```powershell
  python scripts/find_map.py 2510 --entrances
  python scripts/find_map.py --var 190
  ```
- **Inspect `Assembly-CSharp.dll` IL (`tools/Patcher/Program.cs`):**
  ```powershell
  dotnet build tools/Patcher/Patcher.csproj -c Release
  .\tools\Patcher\bin\Release\net472\Patcher.exe --inspect-method "EventEngine" "SetNextMap"
  .\tools\Patcher\bin\Release\net472\Patcher.exe --find-callers "ff9item" "FF9Item_Add_Generic"
  .\tools\Patcher\bin\Release\net472\Patcher.exe --find-missing-maps
  ```
