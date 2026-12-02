# Final Fantasy IX Archipelago — Logic & Sub-Continent Map

This document describes the sub-continent region graph, starting zones, terrain barriers, entrance gates, and location-level rules implemented in [`world/regions.py`](../world/regions.py), [`world/rules.py`](../world/rules.py), [`world/__init__.py`](../world/__init__.py), and [`client/APSpawnManager.cs`](../client/APSpawnManager.cs).

---

## 1. World Sub-Continent Graph

```mermaid
flowchart LR
    Menu["Menu (5 Starting Inventory checks)"] -.->|"Start Game (starting_zone)"| Eunorus["Eunorus Plains"]
    Menu -.->|"or Start Game"| Donna["Donna Plains"]
    Menu -.->|"or Start Game"| Seaways["Seaways Canyon"]
    Menu -.->|"or Start Game"| GulugMtn["Gulug Mountains"]
    Menu -.->|"or Start Game"| Palmnell["Palmnell Island"]

    subgraph Mist["Mist Continent"]
        Tuhanda["Tuhanda Shores (Coast)"] <--> Eunorus["Eunorus Plains (Lindblum, Gizamaluke)"]
        Tuhanda <--> Lachenta["Lachenta Wetlands (Qu's Marsh 656)"]
        Eunorus <--> Lachenta
        Eunorus <--> KingEd["King Ed Plains (Chocobo's Forest, S. Gate 850/854)"]
        KingEd <-.->|"Mountain(3) / Air"| Bohden["Bohden Heights (S. Gate 801/802/805/808/810)"]
        Eunorus <-.->|"Mountain(3) / Air"| Poppo["Poppo Heights"]
        Eunorus <-.->|"Gate Key or Mountain(3)/Air"| Bentini["Bentini Heights (Treno, Quan's)"]
        Bentini <--> Zamo["Zamo Basin (853)"]
        KingEd <-.->|"Gate Key or Mountain(3)/Air"| Nolrich["Nolrich Heights (Dali, Ice Cavern)"]
        Eunorus <-.->|"Mountain(3) / Air"| Nolrich
        Nolrich <-.->|"Ice Cavern Pass or Mountain(3)/Air"| Gunitas["Gunitas Basin (Evil Forest)"]
        Gunitas <--> AlexPlat["Alexandria Plateau (Alexandria 1-4)"]
        Eunorus <-.->|"Mountain(3) / Air"| Daines["Daines-Horse Basin (Burmecia)"]
        Eunorus -->|"Gizamaluke Bell"| Gizam["Gizamaluke Grotto"] -->|"Protection Bell"| Burm["Burmecia"]
        Daines <-.->|"Mountain(3) / Air"| Vube["Vube Desert (Cleyra)"]
        Vube <--> Eesistern["Eesistern Coast (Coast)"]
    end

    subgraph Outer["Outer Continent"]
        Donna["Donna Plains (Conde Petie, Qu's Marsh 657)"] <--> Gegalrich["Gegalrich Shores (Coast)"] <--> Magdalene["Magdalene Forest (BMV)"]
        Donna <--> Dyshnose["Dyshnose Shores (Coast)"]
        Donna <-.->|"Conde Petie Pass or Mountain(3)/Air"| Pualei["Pualei Plains (Iifa Tree)"]
        Donna <-.->|"Conde Petie Pass or Mountain(3)/Air"| Lucid["Lucid Plains (Madain Sari)"]
        Pualei <-.->|"Conde Petie Pass or Mountain(3)/Air"| Lucid
        Lucid <--> Banyano["Banyano Shores (Coast)"]
        Donna <-.->|"Mountain(3) / Air"| Kiera["Kiera Desert (Desert Palace)"]
        Lucid <-.->|"Mountain(3) / Air"| Kiera
        Kiera <--> Shengalasta["Shengalasta Shores (Coast)"]
        Kiera <--> Falstead["Falstead Coast (Coast)"]
        Kiera <--> Triquai["Triquai Plains (Earth Shrine)"]
        Shengalasta <-.->|"Reef Chocobo(2)"| Commure["Commure Shores (Coast)"] <--> Cazedil["Cazedil Plains"]
    end

    subgraph Forgotten["Forgotten Continent (No Shores)"]
        Seaways["Seaways Canyon (Oeilvert)"] <--> Blair["Blairsurpass Plains (Qu's Marsh 658)"]
        Blair <-.->|"Mountain(3) / Air"| Hadres["Hadres Basin (Ipsen's Castle)"]
        Blair <-.->|"Mountain(3) / Air"| Gusty["Gusty Valley (Wind Shrine)"]
    end

    subgraph Lost["Lost Continent"]
        Quelmiera["Quelmiera Shores (Coast)"] <--> GulugMtn["Gulug Mountains (Esto Gaza -> Mt. Gulug)"]
        Quelmiera <--> Ryuki["Ryuki Shores (Coast)"]
        Ryuki <-.->|"Mountain(3) / Air"| FireArea["Fire Shrine Area"]
        Shimmering["Shimmering Island (Air/Sky only)"] --> Terra["Terra"]
    end

    subgraph Islands["Salvage Archipelago & Sky"]
        Palmnell["Palmnell Island (Coast, Chocobo's Lagoon)"]
        Lanar["Lanar Island (Coast, Qu's Marsh 659)"]
        Sacrobless["Sacrobless Island (Air/Sky only -> Daguerreo)"]
    end

    Eunorus <-->|"Continental Gate Key (Fossil Roo)"| Donna

    Ocean["Open Ocean (Blue Narciss / Sea Chocobo 4 / Airship)"]
    Tuhanda & Eesistern & Gegalrich & Dyshnose & Banyano & Shengalasta & Falstead & Commure & Quelmiera & Ryuki & Palmnell & Lanar <-.->|"Ocean / Air"| Ocean

    Air["Airship Travel (Airship >= 1 or Sky Chocobo 5)"]
    Mist & Outer & Forgotten & Lost & Islands <-.->|"Air / Sky"| Air
    Air -->|"4 Mirrors + Shard + (Invincible[2] or Sky[5])"| Mem["Memoria"] --> CW["Crystal World (Necron)"]
```

---

## 2. Dynamic Starting Zones

Configured via `starting_zone` in [`world/options.py`](../world/options.py) and spawned on World Map `9003` in [`client/APSpawnManager.cs`](../client/APSpawnManager.cs).

| `starting_zone` | Sub-Continent Region | Spawn Location | Gaia World Map `(x, y, z)` | Early Escape Item |
| :---: | :--- | :--- | :--- | :--- |
| `0` *(default)* | `Eunorus Plains` *(Mist)* | Outside Lindblum | `(945.1, 3.9, -992.8)` | None needed |
| `1` | `Donna Plains` *(Outer)* | Outside Conde Petie | `(913.1, 9.8, -354.9)` | `Blue Narciss` |
| `2` | `Seaways Canyon` *(Forgotten)* | Outside Oeilvert | `(408.5, 3.0, -799.5)` | `Progressive Airship` *(no shores)* |
| `3` | `Gulug Mountains` *(Lost)* | Outside Esto Gaza | `(385.3, 5.5, -239.8)` | `Blue Narciss` |
| `4` | `Palmnell Island` *(Archipelago)* | Outside Chocobo's Lagoon | `(596.3, 3.9, -1137.9)` | `Blue Narciss` |

---

## 3. Location-Level Rules & Victory

* **Chocobo's Forest (`Map 2950`, King Ed Plains):** `chocobo_active(1)` (Field Chocobo).
* **Chocobo's Lagoon (`Map 2951`, Palmnell Island):** `chocobo_active(2)` (Reef Chocobo).
* **Chocobo's Air Garden (`Map 2952`, Airship Travel):** `chocobo_active(5)` (Sky Chocobo).
* **Chocobo's Paradise (`Map 2955`, Airship Travel):** `chocobo_active(5)` (Sky Chocobo).
* **Hilda Garde 3/Deck (`Map 2853`, Airship Travel):** `Progressive Airship >= 1`.
* **Invincible/Core (`Map 2753`, Pisces):** `Progressive Airship >= 2`.
* **South Gate Interior (`Maps 801, 802, 805, 808, 810`, Bohden Heights) & Misty Arches (`Maps 850, 851, 852`):** `Continental Gate Key`. *(Clear-sky Disc 4 Arches `854, 855, 856` remain open on foot.)*
* **Qu's Marsh `Gastro Fork` (`Maps 656–659`):** `Unlock Quina`.
* **Ice Cavern Frozen Chests (`Map 303 [17, 19]`, `Map 304 [16]`):** `Unlock Vivi`.
* **Goals:** `goal = 0` → `Crystal World - Defeat Necron`; `goal = 1` → Collect all 4 Elemental Mirrors.
