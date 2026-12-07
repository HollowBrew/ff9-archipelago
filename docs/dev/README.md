# Final Fantasy IX Archipelago — Developer Handbook Index

**Codebase Version:** `1.8.0` (`VERSION`) | **Archipelago Target:** `0.6.7` | **License:** MIT

Welcome to the developer documentation for **Final Fantasy IX — Archipelago Multiworld**. This handbook documents the live implementation across the C# Memoria mod (`Memoria.Archipelago.dll`), the `Mono.Cecil` IL patcher (`tools/Patcher/`), Unity Doorstop (`tools/Doorstop/`), the Python `.apworld` (`world/`), and the build/test pipelines (`scripts/`, `tests/`).

---

## Chapters

1. **[High-Level Architecture & ID Allocation Map](01-architecture-and-ids.md)**
   - End-to-end layers: Unity Doorstop 4.6.0 bootstrapper, in-process & offline `Mono.Cecil` IL patching, local TCP Bridge (`127.0.0.1:28929`) vs. `Archipelago.MultiClient.Net` fallback, and Python `.apworld` generation/client lifecycle.
   - Outbound & inbound data-flow ASCII diagram.
   - Complete Location (`1,259` entries) and Item (`299` entries) ID allocation map with exact numeric ranges and formulas.
2. **[Complete File-by-File Inventory](02-file-inventory.md)**
   - Exhaustive catalog of every active file in `client/`, `world/`, `tests/`, `tools/`, `scripts/`, `Archipelago/`, `templates/`, and `docs/`.
   - Purpose, dependencies/consumers, and key static fields, caches, enums, or dictionaries for each file.
3. **[Function, Method & Hook Reference](03-api-and-hooks-reference.md)**
   - Complete table of all 25 `APCecilPatcher` IL patches across 40+ target engine methods.
   - Signatures, caller context, and concurrency/recursion guardrails for core C# classes and Python modules.
   - Verbatim example code for Cecil detours, outbound check interception, inbound delivery, gate/era registration, and Python region/location/rule definitions.
4. **[FFIX Engine Quirks & "Gotchas" Reference](04-ff9-engine-gotchas.md)**
   - `[NoInlining]` offline test isolation, Disc 4 open-world hybrid state (`ScenarioCounter`, `wldMapNo`, `w_frameDisc`), multi-era town rewinds & cross-region story warp guards, key-item slot collisions (`256..288`, `294`, `316`), party hijacking & guest/Pandemonium workarounds, save sidecar sync & title-screen guards, enemy/economy scaling traps, native dialog rewriting, and World Map vehicle locks.
5. **[Maintenance & Contributor Playbook](05-maintenance-playbooks.md)**
   - Copy-pasteable recipes for adding locations, items/gates, and `Mono.Cecil` hooks; re-scraping Hades Workshop & Memoria data; handling Memoria engine updates; and building, testing, deploying, and packaging releases.
6. **[Debugging, Logging & Automated Auditors](06-debugging-and-auditors.md)**
   - Active hotkeys (`F5`, `F11`), Moogle warp menus, and exact entry points for programmatic auditors/diagnostics (including legacy hotkeys `F6`/`F7`/`F8`/`Shift+F10` that were intentionally removed).
   - `[FieldAuditor]` (817 maps) and `[BattleAuditor]` (965 scenes) behavior and PowerShell `Select-String` log triage commands.

---

## Supplementary Repository Docs

| File | Scope |
| :--- | :--- |
| [`docs/DEVELOPER_GUIDE.md`](../DEVELOPER_GUIDE.md) | Top-level landing page for this handbook |
| [`docs/architecture_notes.md`](../architecture_notes.md) | Original Disc 4 "Free Enterprise" architectural design notes |
| [`docs/logic_and_regions.md`](../logic_and_regions.md) | Mermaid sub-continent graph and dynamic starting zone coordinates |
| [`docs/sub_continents.md`](../sub_continents.md) | Terrain, coast, reef, and mountain matrix per sub-continent |
| [`docs/BUGS.md`](../BUGS.md) | Historical bug tracker and root-cause postmortems (`BUG-012` through `BUG-067`) |
| [`docs/TODO.md`](../TODO.md) | Completed milestones and prioritized feature backlog |
| [`CHANGELOG.md`](../../CHANGELOG.md) | Release history through `v1.8.0` |
| [`world/docs/en_Final Fantasy IX.md`](../../world/docs/en_Final%20Fantasy%20IX.md) | Player-facing game and options guide |
| [`world/docs/setup_en.md`](../../world/docs/setup_en.md) | Player-facing setup and troubleshooting guide |
