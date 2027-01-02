# Final Fantasy IX PC Archipelago Randomizer — Developer Guide

**Version:** `2.1.1` | **Target Archipelago:** `0.6.7` | **Target Game:** Final Fantasy IX (Steam PC + Memoria)

This repository implements an **unofficial Archipelago multiworld randomizer** ([`world/`](../world/)) and a **C# / .NET 3.5 Memoria client mod** ([`client/`](../client/)) for **Final Fantasy IX (Steam PC)**. Because the codebase spans ~115 active source files across `Mono.Cecil` IL patching, TCP/WebSocket networking, open-world Disc 4 state management, and Python `.apworld` generation logic, the developer documentation is organized as a modular handbook under [`docs/dev/`](dev/README.md).

---

## Prequisites and setup

1. **Prerequisites:** Python 3.10+ (for `.apworld` tests and packaging), .NET SDK (builds `net35` via `Microsoft.NETFramework.ReferenceAssemblies.net35`, `net472` for tests, and `net8.0;net472` for `Patcher`), and a local Steam installation of **Final Fantasy IX** with **Memoria** installed (referenced by [`client/Memoria.Archipelago.csproj`](../client/Memoria.Archipelago.csproj)).
2. **Understand the architecture:** Start with [Chapter 1: High-Level Architecture & ID Allocation Map](dev/01-architecture-and-ids.md) — notably, this project uses **non-destructive `Mono.Cecil` IL patching** ([`APCecilPatcher.cs`](../client/Patching/APCecilPatcher.cs) & [`tools/Patcher/Program.cs`](../tools/Patcher/Program.cs)) applied by `Install_Mod.bat` (patching `Memoria.Prime.dll` and `Assembly-CSharp.dll`), not Harmony or Unity Doorstop.
3. **Run the automated suites** before making any change:
   ```powershell
   python -m unittest discover -s tests/world -p "test_*.py" -v
   dotnet build client/Memoria.Archipelago.csproj -c Release --no-restore
   dotnet build tests/Memoria.Archipelago.Tests.csproj -c Debug --no-restore
   .\tests\bin\Debug\net472\Memoria.Archipelago.Tests.exe
   ```
4. **Package & verify locally:**
   ```powershell
   python scripts/package_apworld.py
   python scripts/build_mod_package.py
   python scripts/verify_package.py
   ```

---

## Documentation Chapters

| Chapter | Contents |
| :--- | :--- |
| [**`docs/dev/README.md`**](dev/README.md) | Master documentation index, quick-reference architecture facts, and links to supplementary design docs |
| [**01. Architecture & ID Allocation Map**](dev/01-architecture-and-ids.md) | `Patcher.exe` / `Memoria.Prime.dll` bootstrapper, `Mono.Cecil` IL patching, ASCII outbound/inbound pipeline, `.apworld` lifecycle, and complete Location & Item ID tables |
| [**02. Complete File-by-File Inventory**](dev/02-file-inventory.md) | Every active file across `client/`, `world/`, `tests/`, `tools/`, `scripts/`, `Archipelago/`, `templates/`, and `docs/` with purpose, consumers, and key state |
| [**03. Function, Method & Hook Reference**](dev/03-api-and-hooks-reference.md) | Complete 25-patch `Mono.Cecil` hook table, C# & Python API reference with guardrails, and 5 verbatim code examples |
| [**04. FFIX Engine Quirks & "Gotchas"**](dev/04-ff9-engine-gotchas.md) | `NoInlining` test isolation, Disc 4 hybrid state, multi-era warps, key-item slot collisions, party hijacking, save anti-duplication, enemy/shop scaling traps, and native dialogs |
| [**05. Maintenance & Contributor Playbook**](dev/05-maintenance-playbooks.md) | Step-by-step recipes for adding locations, items/gates, Cecil hooks, Hades Workshop scrapes, Memoria updates, and building/releasing |
| [**06. Debugging, Logging & Automated Auditors**](dev/06-debugging-and-auditors.md) | Live hotkeys (`F5`, `F11`), Moogle warp menus, removed legacy hotkeys, `[FieldAuditor]` / `[BattleAuditor]`, and `Archipelago.log` triage commands |
