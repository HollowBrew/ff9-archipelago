# Final Fantasy IX — Archipelago Multiworld

An **unofficial Archipelago multiworld randomizer** ([`ff9.apworld`](world/)) and **Memoria** client mod ([`Memoria.Archipelago`](client/)) for **Final Fantasy IX (Steam PC)**, tested with **Archipelago 0.6.7**.

> **Project Status & Maintenance Notice:**  
> This is an unofficial standalone `.apworld` and Memoria mod (not affiliated with or submitted to core Archipelago). After initial development stabilizes, I do not plan on acting as an active long-term maintainer. Because everything here is licensed under the [MIT License](LICENSE), community forks, bug fixes, Archipelago compatibility updates, and adoption by new maintainers are welcome.

> **AI-Assisted Development Notice:**  
> Portions of this codebase (Python world logic, C# Memoria hooks, tooling scripts, and documentation) were written with AI-assisted coding tools under human direction, testing, and review. Please keep this in mind when reviewing code style, opening issues, or submitting pull requests.

---

## Overview

- **APWorld (`world/`)**: Implements Final Fantasy IX regions, items, locations, logic rules, boss sanity, superboss checks, shop sanity, enemy/shop scaling, and Chocobo/Stellazzio/Mognet progression for Archipelago.
- **Memoria Client Mod (`client/` & `Archipelago/`)**: C#/.NET 3.5 mod targeting the Memoria engine for Final Fantasy IX (Steam), connecting via the Archipelago Launcher local bridge (or `Archipelago.MultiClient.Net` fallback) and handling check interception, item receiving, boss tracking, scaling, and open-world progression.

For full game details and setup instructions, see:
- [Game & Option Guide](world/docs/en_Final%20Fantasy%20IX.md)
- [Setup & Troubleshooting Guide](world/docs/setup_en.md)

---

## Installation (Players)

Download the latest release assets from the **[Releases](https://github.com/HollowBrew/ff9-archipelago/releases)** page:

1. **Install the APWorld**:
   - Download `ff9.apworld` and double-click it (or copy it into your Archipelago `custom_worlds/` folder).
   - Use [`templates/FF9_Player.yaml`](templates/FF9_Player.yaml) as a starting point for your player YAML options.
2. **Install the Memoria Client Mod**:
   - Ensure you have **Final Fantasy IX (Steam)** with **[Memoria](https://github.com/Albeoris/Memoria/releases)** installed (latest release, `2026-11-09` or newer recommended).
   - Extract `FF9_Archipelago_Memoria_Mod_v*.zip` directly into your `FINAL FANTASY IX` folder and run `Install_Mod.bat` (make sure Final Fantasy IX is closed while patching; re-run `Install_Mod.bat` if you update Memoria later).
   - Open `FF9_Launcher.exe` -> **Mod Manager** and enable **Archipelago Multiworld** so the World Map environment override loads cleanly.
3. **Connect & Play**:
   - Launch the **Final Fantasy IX Client** from the Archipelago Launcher, connect to your multiworld room, and start Final Fantasy IX via Steam / Memoria — the game connects to the Launcher Client automatically over the local bridge.
   - **In-game hotkeys**: `F5` reconnects/syncs directly using `archipelago.ini`, and `F11` opens the Party Setting menu.

---

## Repository Structure

| Path | Description |
| :--- | :--- |
| `world/` | Archipelago APWorld Python source (`__init__.py`, `_compat.py`, `archipelago.json`, `client.py`, `items.py`, `locations.py`, `options.py`, `regions.py`, `rules.py`, `scaling.py`, `docs/`, `test/`) |
| `client/` | C# Memoria mod source (`Memoria.Archipelago.csproj`), organized into `Core/`, `Network/`, `Patching/`, `Entrances/`, `Gameplay/`, `Scaling/`, `Locations/`, `UI/`, and `Diagnostics/` |
| `Archipelago/` | Memoria mod staging assets (`ModDescription.xml`, `StreamingAssets/`) |
| `tools/` | Standalone CLI IL patcher/inspector (`tools/Patcher/`) |
| `templates/` | Sample Archipelago player YAML (`FF9_Player.yaml`) |
| `scripts/` | Build, packaging (`package_apworld.py`, `build_mod_package.py`, `verify_package.py`), and installer scripts (`Install_Mod.bat`, `Uninstall.bat`) |
| `tests/` | Automated C# (`tests/Suites/`) and Python APWorld (`tests/world/`) test suites |
| `docs/` | Internal architecture notes, logic/region docs, and bug tracking |
| `VERSION` / `CHANGELOG.md` / `LICENSE` | Current version, release notes, and MIT license |

---

## Building from Source (Developers)

- **Prerequisites**:
  - Python 3.10+ (for APWorld packaging & tests)
  - .NET SDK (targets `net35` via `Microsoft.NETFramework.ReferenceAssemblies.net35`)
  - Final Fantasy IX (Steam) + Memoria installed (referenced by `client/Memoria.Archipelago.csproj`)
- **Build & Run Automated Tests**:
  ```powershell
  python -m unittest discover -s tests/world -p "test_*.py" -v
  dotnet build client/Memoria.Archipelago.csproj -c Release --no-restore
  dotnet build tests/Memoria.Archipelago.Tests.csproj --no-restore
  .\tests\bin\Debug\net472\Memoria.Archipelago.Tests.exe
  ```
- **Package & Verify Release Assets**:
  ```powershell
  python scripts/package_apworld.py
  python scripts/build_mod_package.py
  python scripts/verify_package.py
  ```

---

## Acknowledgments & Credits

This project builds on the work of several open-source projects and community resources:

- **[Archipelago](https://archipelago.gg/)** — The multiworld randomizer framework and community.
- **[Archipelago.MultiClient.Net](https://github.com/ArchipelagoMW/Archipelago.MultiClient.Net)** — .NET client library used by the C# mod to communicate with Archipelago servers.
- **[Memoria](https://github.com/Albeoris/Memoria)** — The open-source Final Fantasy IX engine/modding framework that makes Steam PC modding possible.
- **[Mono.Cecil](https://github.com/jbevain/cecil)** — IL inspection and assembly patching library used for non-destructive runtime hooks.
- **Final Fantasy IX Modding & Speedrunning Community** — For public documentation, map/event ID references, and game mechanics research (including Memoria/Hades Workshop resources and community wikis).

---

## License / Fair Use

Released under the [MIT License](LICENSE). Final Fantasy IX is copyright © Square Enix. This repository contains original randomizer logic and mod code only and does not include any copyrighted game assets.
