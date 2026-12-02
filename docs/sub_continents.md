# Final Fantasy IX — Sub-Continent Terrain & Connection Mapping

Use this sheet to record the exact terrain and connections for each World Map sub-region.
Once filled in, we can wire these directly into `world/regions.py`, `world/rules.py`, and the Mermaid map in `docs/logic_and_regions.md`.

**Legend for `Terrain Available`:**
- `Walkable` — Connected on foot to adjacent area(s)
- `Coast` — Has a beach for `Blue Narciss` / `Sea Chocobo (4)`
- `Reef` — Shallow water accessible by `Reef Chocobo (2)`
- `Mountain` — Requires `Mountain Chocobo (3)` (or `Airship` / `Sky Chocobo (5)`) to cross
- `Cliff-locked` — No beach or foot path; requires `Mountain Chocobo (3)` from neighbor, `Airship`, or `Sky Chocobo (5)`
- `Air / Sky` — Requires `Progressive Airship >= 1` or `Sky Chocobo (5)`

> **Reminder:** Once all continents are mapped, revisit which `Coast` / `Shores` connect via shallow water for **Light Blue (`Reef`, Tier 2) Chocobo** logic.

---

## 1. Mist Continent
| Sub-Region | Terrain Available | Cities / Dungeons / Checks | Connecting Areas |
| :--- | :--- | :--- | :--- |
| **Tuhanda Shores** | Coast | N/A | Eunorus Plains, Lachenta Wetlands |
| **Eunorus Plains** | Mountain | Lindblum, Gizamaluke Grotto | Lachenta Wetlands, King Ed Plains, Tuhanda Shores |
| **King Ed Plains** | Mountain | Chocobo's Forest, S. Gate/Bohden Arch | Eunorus Plains |
| **Lachenta Wetlands** | N/A | Qu's Marsh (`656`) | Tuhanda Shores, Eunorus Plains |
| **Bohden Heights** | Mountain | S. Gate/Bohden Gate (`800/801/802/850/854`) | |
| **Bentini Heights** | Mountain | Treno, Quan's Cave (`1950/1952`), S. Gate/Treno Gate | |
| **Nolrich Heights** | Mountain | S. Gate/Dali Gate, Dali, Ice Cavern, Observatory Mountain | |
| **Zamo Basin** | Mountain | S. Gate/Treno Arch (`853`) | |
| **Gunitas Basin** | Mountain | Ice Cavern, Evil Forest, N. Gate/Melda Arch (`852/856`) | |
| **Alexandria Plateau** | Mountain | Alexandria | |
| **Lindblum Plateau** | Mountain | Pinnacle Rocks, Lindblum | |
| **Daines-Horse Basin** | Mountain | Burmecia, N. Gate/Burm. Arch (`851/855`) | Vube Desert |
| **Poppo Heights** | Mountain-locked | Gizamaluke's Grotto (`706` Moogle room, still requires `Gizamaluke Bell`) | Eunorus Plains *(Mountain Chocobo 3)* |
| **Vube Desert** | Mountain | Cleyra | Daines-Horse Basin, Eesistern Coast |
| **Eesistern Coast** | Coast | N/A | Vube Desert |

---

## 2. Outer Continent
| Sub-Region | Terrain Available | Cities / Dungeons / Checks | Connecting Areas |
| :--- | :--- | :--- | :--- |
| **Magdalene Forest** | Walkable | Black Mage Village (`1450/3050`) | Gegalrich Shores |
| **Gegalrich Shores** | Coast | N/A | Magdalene Forest, Donna Plains |
| **Dyshnose Shores** | Coast | N/A | Donna Plains |
| **Donna Plains** | Walkable | Conde Petie (`1500`), Fossil Roo (`1425`), Qu's Marsh (`657`) | Gegalrich Shores, Dyshnose Shores, Mountain Path (`Conde Petie Pass` -> Pualei Plains / Lucid Plains) *(Mountain: Pualei, Lucid, Kiera)* |
| **Pualei Plains** | Walkable | Iifa Tree (`1650/1757`) | Mountain Path (`Conde Petie Pass` -> Donna Plains / Lucid Plains) *(Mountain: Donna, Lucid, Kiera)* |
| **Banyano Shores** | Coast | N/A | Lucid Plains |
| **Lucid Plains** | Walkable | Mountain Path (`1555/1557`), Madain Sari (`1600/1700`) | Banyano Shores, Mountain Path (`Conde Petie Pass` -> Donna Plains / Pualei Plains) *(Mountain: Donna, Pualei, Kiera)* |
| **Shengalasta Shores** | Coast | N/A | Kiera Desert *(Reef Chocobo 2: Commure Shores)* |
| **Falstead Coast** | Coast | N/A | Kiera Desert |
| **Kiera Desert** | Walkable | Desert Palace (`2200/2212`) | Shengalasta Shores, Falstead Coast, Triquai Plains *(Mountain: Donna, Pualei, Lucid)* |
| **Triquai Plains** | Walkable | Earth Shrine (`2550`) | Kiera Desert |
| **Commure Shores** | Coast | N/A | Cazedil Plains *(Reef Chocobo 2: Shengalasta Shores)* |
| **Cazedil Plains** | Cliff-locked / Crack | Mognet Central (`3100`) *(requires Airship / Sky Chocobo + Dead Pepper)* | Commure Shores *(no Mountain Chocobo bridge from mainland)* |

---

## 3. Forgotten Continent
*(No shores/beaches on this continent — requires `Progressive Airship >= 1` or `Sky Chocobo (5)` to reach/leave)*

| Sub-Region | Terrain Available | Cities / Dungeons / Checks | Connecting Areas |
| :--- | :--- | :--- | :--- |
| **Blairsurpass Plains** | Walkable | Qu's Marsh (`658`) | Seaways Canyon *(Mountain: Hadres Basin, Gusty Valley)* |
| **Seaways Canyon** | Walkable | Oeilvert (`2250`) | Blairsurpass Plains *(Mountain: Hadres Basin, Gusty Valley)* |
| **Hadres Basin** | Mountain-locked | Ipsen's Castle (`2500/2501`) | Blairsurpass Plains, Seaways Canyon *(Mountain Chocobo 3)* |
| **Gusty Valley** | Mountain-locked | Wind Shrine | Blairsurpass Plains, Seaways Canyon *(Mountain Chocobo 3)* |
| **Western Ocean** | Deep Water (Boat / Sea / Air) | Water Shrine | Ocean |

---

## 4. Lost Continent
| Sub-Region | Terrain Available | Cities / Dungeons / Checks | Connecting Areas |
| :--- | :--- | :--- | :--- |
| **Quelmiera Shores** | Coast | N/A | Gulug Mountains, Ryuki Shores |
| **Ryuki Shores** | Coast | N/A | Quelmiera Shores *(Mountain: Fire Shrine)* |
| **Gulug Mountains** | Walkable | Esto Gaza (`2300`), Mount Gulug (`2350`) | Quelmiera Shores |
| **Fire Shrine Area** | Mountain-locked | Fire Shrine | Ryuki Shores *(Mountain Chocobo 3 / Airship / Sky)* |
| **Shimmering Island** | Air / Sky only | Terra (`2600`) | Flying only (`Progressive Airship >= 1` or `Sky Chocobo 5`) |

---

## 5. Salvage Archipelago & Islands
| Sub-Region | Terrain Available | Cities / Dungeons / Checks | Connecting Areas |
| :--- | :--- | :--- | :--- |
| **Palmnell Island** | Coast / Reef | Chocobo's Lagoon (`2951`, Reef Chocobo 2) | Ocean / Reef |
| **Lanar Island** | Coast | Qu's Marsh (`659`) | Ocean |
| **Sacrobless Island** | Air / Sky only | Daguerreo (`2800`) | Flying only (`Progressive Airship >= 1` or `Sky Chocobo 5`) |
| **Northwest Island** *(Chocobo's Paradise)* | Sky Chocobo (5) *(+ Dead Pepper)* | Chocobo's Paradise (`2955`) | Sky Chocobo (5) |
| **Sky** *(Random Shadow)* | Sky Chocobo (5) *(+ Dead Pepper)* | Chocobo's Air Garden (`2952`) | Anywhere (`Sky Chocobo 5`) |
