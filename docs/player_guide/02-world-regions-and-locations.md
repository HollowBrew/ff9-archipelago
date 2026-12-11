# 02. World Regions & Where to Find Checks

This guide lists every continent, sub-continent, town, and dungeon on Gaia along with **what you need to reach it** and **how many checks exist there** (grouped by randomization category).

---

## Understanding Check Categories

Whether a check is randomized depends on your player YAML options:
- **Key Items (`important_key_items`):** **Always randomized.** Includes story key items, Chocograph Pieces, Stiltzkin bundles (when enabled), Stellazzio coins, and Mognet relay deliveries.
- **Chests (`chests`):** Controlled by `randomize_chests` (Default: **ON**). Visible treasure chests.
- **NPC / Event Items (`items`):** Controlled by `randomize_items` (Default: **ON**). NPC gifts, floor items, and **5 automatic Starting Inventory checks** when starting a New Game (`Menu`: Potion, Hi-Potion, Phoenix Down, Tent, Moonstone).
- **Hidden Treasures (`hidden_chests`):** Controlled by `randomize_hidden_chests` (Default: **OFF**). Invisible `!` ground/wall field pickups.
- **Card Pickups (`cards`):** Controlled by `randomize_card_pickups` (Default: **OFF**; disabled if `card_sanity` is ON). Tetra Master cards found in fields/NPCs.
- **Gil Pickups (`gil_rewards`):** Controlled by `randomize_gil_rewards` (Default: **OFF**). Field chests/spots that normally award Gil.
- **Shops (`shops`), Story Bosses (`bosses`), Superbosses (`superbosses`), Chocographs (`chocographs`), Dead Peppers (`dead_peppers`), and Card Sanity (`card_sanity`):** Covered in detail in [Chapter 03](03-side-quests-guide.md) and [Chapter 04](04-bosses-and-shops.md).

---

## World Map Connectivity Graph

The diagram below shows how every sub-continent, ocean beach, mountain barrier, town, and endgame dungeon connects in `v1.8.0`:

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
        KingEd <-.->|"Mountain(3) / Air"| Bohden["Bohden Heights (S. Gate 801/802/805/810)"]
        Eunorus <-.->|"Mountain(3) / Air"| Poppo["Poppo Heights"]
        Eunorus <-.->|"Gate Key or Mountain(3)/Air"| Bentini["Bentini Heights (Treno, Quan's)"]
        Bentini <--> Zamo["Zamo Basin (853)"]
        KingEd <-.->|"Gate Key or Mountain(3)/Air"| Nolrich["Nolrich Heights (Dali, Ice Cavern)"]
        Eunorus <-.->|"Mountain(3) / Air"| Nolrich
        Nolrich <-.->|"Water Mirror or Mountain(3)/Air"| Gunitas["Gunitas Basin (Evil Forest)"]
        Gunitas <--> AlexPlat["Alexandria Plateau (Alexandria 1-4)"]
        Eunorus <-.->|"Mountain(3) / Air"| Daines["Daines-Horse Basin (Burmecia)"]
        Eunorus -->|"Gizamaluke Bell"| Gizam["Gizamaluke Grotto"] -->|"Protection Bell"| Burm["Burmecia"]
        Daines <-.->|"Mountain(3) / Air"| Vube["Vube Desert (Cleyra - Wind Mirror)"]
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
        Kiera <--> Triquai["Triquai Plains (Earth Shrine - Earth Mirror)"]
        Shengalasta <-.->|"Reef Chocobo(2)"| Commure["Commure Shores (Coast)"] <--> Cazedil["Cazedil Plains (Mognet Central)"]
    end

    subgraph Forgotten["Forgotten Continent (No Shores)"]
        Seaways["Seaways Canyon (Oeilvert)"] <--> Blair["Blairsurpass Plains (Qu's Marsh 658)"]
        Blair <-.->|"Mountain(3) / Air"| Hadres["Hadres Basin (Ipsen's Castle)"]
        Blair <-.->|"Mountain(3) / Air"| Gusty["Gusty Valley"]
    end

    subgraph Lost["Lost Continent"]
        Quelmiera["Quelmiera Shores (Coast)"] <--> GulugMtn["Gulug Mountains (Esto Gaza -> Mt. Gulug - Fire Mirror)"]
        Quelmiera <--> Ryuki["Ryuki Shores (Coast)"]
        Shimmering["Shimmering Island (Pearl + Air/Sky + 2+ Party)"] --> Terra["Terra"]
    end

    subgraph Islands["Salvage Archipelago & Sky"]
        Palmnell["Palmnell Island (Coast, Chocobo's Lagoon)"]
        Lanar["Lanar Island (Coast, Qu's Marsh 659)"]
        Sacrobless["Sacrobless Island (Air/Sky only -> Daguerreo)"]
    end

    Eunorus -->|"Continental Gate Key (Fossil Roo)"| Donna

    Ocean["Open Ocean (Blue Narciss / Sea Chocobo 4 / Airship)"]
    Tuhanda & Eesistern & Gegalrich & Dyshnose & Banyano & Shengalasta & Falstead & Commure & Quelmiera & Ryuki & Palmnell & Lanar <-.->|"Ocean / Air"| Ocean

    Air["Airship Travel (Airship >= 1 or Sky Chocobo 5)"]
    Mist & Outer & Forgotten & Lost & Islands <-.->|"Air / Sky"| Air
    Air -->|"Memoria Shard + (Invincible[2] or Sky[5])"| Mem["Memoria"] -->|"4 Mirrors (+ Ozma if enabled)"| CW["Crystal World (Necron)"]
```

---

## 1. Mist Continent

*(Default starting continent: `Eunorus Plains` outside Lindblum.)*

| Region / Area | How to Reach / Unlock | Key Items | Chests | Items | Hidden `!` | Cards | Gil | Shops | Boss / Super |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **Lindblum (Disc 1)** | `1× Progressive Lindblum Pass` | `3` | `7` | `—` | `5` | `2` | `5` | `16` | `1` *(Zaghnol)* |
| **Lindblum (Disc 2)** | `2× Progressive Lindblum Pass` | `1` | `4` | `—` | `—` | `1` | `4` | `50` | `—` |
| **Lindblum (Disc 4)** *(Disc 3 Rebuilt)* | `3× Progressive Lindblum Pass` | `4` | `7` | `—` | `—` | `—` | `3` | `32` | `—` |
| **Alexandria (Disc 1)** | `1× Progressive Alexandria Pass` | `1` | `2` | `2` | `12` | `17` | `9` | `—` | `3` |
| **Alexandria (Disc 2)** | `2× Progressive Alexandria Pass` | `—` | `7` | `1` | `—` | `—` | `—` | `—` | `3` + `1` *(Tantarian)* |
| **Alexandria (Disc 3)** | `3× Progressive Alexandria Pass` | `6` | `—` | `7` | `5` | `9` | `2` | `32` | `—` |
| **Alexandria (Disc 4)** | `4× Progressive Alexandria Pass` | `2` | `—` | `4` | `9` | `1` | `2` | `—` | `—` |
| **Alexandria Plateau** *(Overworld)* | Through Ice Cavern / `Mountain (3)` / `Air` | `—` | `—` | `—` | `—` | `—` | `—` | `—` | *(1 Chocograph)* |
| **Evil Forest** | `Evil Forest Pass` + (`Water Mirror` / `Mountain (3)` / `Air` from Mist) | `4` | `7` | `—` | `2` | `—` | `1` | `—` | `3` |
| **Ice Cavern** | `Water Mirror` + (`Continental Gate Key` / `Mountain (3)` / `Air`) | `—` | `8` *(3 need Vivi)* | `—` | `—` | `—` | `—` | `—` | `1` |
| **Dali (Disc 1)** | `1× Progressive Dali Pass` + (`Continental Gate Key` / `Mountain (3)` / `Air`) | `1` | `11` | `—` | `—` | `—` | `3` | `16` | `2` |
| **Dali (Disc 4)** | `2× Progressive Dali Pass` + `Mayor's Key` for Windmill back room | `3` | `3` | `—` | `—` | `—` | `1` | `—` | `—` |
| **Nolrich Heights** *(Observatory Mtn)* | `Continental Gate Key` / `Mountain (3)` / `Air` | `1` | `1` | `—` | `—` | `—` | `1` | `—` | *(1 Chocograph)* |
| **Gizamaluke's Grotto** | `Gizamaluke Bell` | `5` | `—` | `6` | `3` | `—` | `—` | `—` | `1` |
| **Burmecia** | `Protection Bell` + (`Gizamaluke Bell` / `Mountain (3)` / `Air`) | `3` | `8` | `4` | `—` | `—` | `—` | `16` | `1` |
| **Cleyra** | `Wind Mirror` + (`Mountain (3)` / `Air`, or `Blue Narciss` on Eesistern Coast) | `5` | `17` | `9` | `13` | `2` | `3` | `18` | `2` |
| **Daines-Horse / Gunitas Basins** | `Mountain (3)` / `Air` (or `Ice Cavern` / `Gizamaluke`) | `—` | `4` | `—` | `—` | `—` | `—` | `—` | `—` |
| **King Ed Plains** *(Chocobo's Forest)* | Walkable from Eunorus (`1× Chocobo` for Forest) | `1` | `1` | `7` | `—` | `1` | `—` | `—` | *(1 Chocograph)* |
| **Lachenta Wetlands** *(Qu's Marsh)* | Walkable from Eunorus (`Unlock Quina` for Frogs/Quale) | `1` | `—` | `8` | `—` | `—` | `—` | `—` | `1` *(Quale)* |
| **Bohden Heights** *(South Gate)* | `Mountain (3)` / `Air` (`Continental Gate Key` for interior/Shop 3/BW3) | `1` | `3` | `—` | `—` | `1` | `1` | `20` | `1` |
| **Zamo Basin** *(Treno Arch)* | `Continental Gate Key` / `Mountain (3)` / `Air` | `—` | `2` | `—` | `—` | `—` | `1` | `—` | `—` |
| **Bentini Heights** *(Quan's Dwelling)* | `Continental Gate Key` / `Mountain (3)` / `Air` | `2` | `2` | `1` | `—` | `—` | `—` | `—` | *(1 Choco + 1 Pepper)* |
| **Treno (Disc 2)** | `1× Progressive Treno Crest` | `3` | `3` | `9` | `—` | `2` | `2` | `25` | `1` + `1` *(Griffin)* |
| **Treno (Disc 3)** | `2× Progressive Treno Crest` | `—` | `—` | `4` | `—` | `—` | `1` | `29` | `3` *(Beasts)* |

*(Note: `Tuhanda Shores` and `Eesistern Coast` also hold 2 and 1 Chocograph dig spots respectively when `chocobo_side_quest` is ON.)*

---

## 2. Outer Continent

*(Reachable via `Blue Narciss`, `Sea Chocobo (4)`, `Airship / Sky Chocobo (5)`, or through `Fossil Roo` with `Continental Gate Key`.)*

| Region / Area | How to Reach / Unlock | Key Items | Chests | Items | Hidden `!` | Cards | Gil | Shops | Boss / Super |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **Fossil Roo** | `Continental Gate Key` (accessible from Mist Continent via Qu's Marsh) | `—` | `3` | `5` | `—` | `—` | `—` | `22` | `1` *(Lani)* |
| **Conde Petie** *(Town + Path)* | `Conde Petie Pass` | `—` | `3` | `5` | `—` | `1` | `2` | `14` | `1` *(Hilgigars)* |
| **Black Mage Village (Disc 2)** | `1× Progressive Black Mage Pass` | `1` | `—` | `4` | `—` | `—` | `2` | `32` | `—` |
| **Black Mage Village (Disc 4)** | `2× Progressive Black Mage Pass` | `1` | `—` | `—` | `—` | `—` | `—` | `6` | `—` |
| **Iifa Tree** | `Iifa Tree Spores` + (`Conde Petie Pass` / `Mountain (3)` / `Air`) | `—` | `8` | `2` | `—` | `—` | `—` | `—` | `1` *(Soulcage)* |
| **Madain Sari** | `Madain Sari Pass` + (`Conde Petie Pass` / `Mountain (3)` / `Air` / `Blue Narciss` on Banyano) | `3` | `7` | `—` | `—` | `—` | `—` | `23` | `1` *(Scarlet Hair)* |
| **Desert Palace** | `Desert Palace Key` + (`Mountain (3)` / `Air` / `Blue Narciss` on Shengalasta or Falstead) | `—` | `1` | `6` | `—` | `—` | `—` | `30` | `1` *(Valia Pira)* |
| **Earth Shrine** *(Triquai Plains)* | `Earth Mirror` + (`Mountain (3)` / `Air` / `Blue Narciss` to Kiera Desert) | `—` | `—` | `—` | `—` | `—` | `—` | `—` | `1` *(Earth Guardian)* |
| **Mognet Central** *(Cazedil Plains)* | `Airship / Sky Chocobo (5)` (or `Reef Chocobo (2)` from Shengalasta) | `—` | `—` | `1` *(Protect Ring)* | `—` | `—` | `—` | `—` | *(listed under Airship Travel)* |

*(Outer Continent beaches `Gegalrich Shores` and `Banyano Shores` also hold 1 Chocograph dig spot each.)*

---

## 3. Forgotten Continent

*(Has **no beaches** — requires **`Progressive Airship >= 1`** or **`Sky Chocobo (5)`** to reach or leave!)*

| Region / Area | How to Reach / Unlock | Key Items | Chests | Items | Hidden `!` | Cards | Gil | Shops | Boss / Super |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **Oeilvert** | `Gulug Stone` + (`Flight`, or spawn in Forgotten Continent) | `—` | `8` | `3` | `—` | `—` | `—` | `31` | `1` *(Ark)* |
| **Ipsen's Castle** | `Ipsen Mirror` + (`Mountain (3)` / `Air`) | `2` | `11` | `1` | `—` | `—` | `—` | `32` | `1` *(Taharka)* |
| **Seaways Canyon / Hadres Basin** | Overworld (`Hadres` requires `Mountain (3)` / `Air`) | `—` | `—` | `—` | `—` | `—` | `—` | `—` | *(2 Choco + 2 Peppers)* |

---

## 4. Lost Continent

*(Reachable via `Blue Narciss`, `Sea Chocobo (4)`, or `Airship / Sky Chocobo (5)`.)*

| Region / Area | How to Reach / Unlock | Key Items | Chests | Items | Hidden `!` | Cards | Gil | Shops | Boss / Super |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **Esto Gaza** | `Esto Gaza Pass` | `—` | `—` | `1` | `—` | `—` | `—` | `32` | `—` |
| **Mount Gulug** | `Esto Gaza Pass` + `Fire Mirror` | `—` | `3` | `5` | `—` | `—` | `1` | `—` | `2` *(Red Dragons, Meltigemini)* |
| **Terra** *(Shimmering Island)* | `Shimmering Pearl` + `Flight` + **2+ Party Members** | `—` | `13` | `6` | `—` | `—` | `1` | `31` | `6` *(Amdusias..Kuja)* |
| **Gulug Mountains / Quelmiera** | Overworld | `—` | `—` | `—` | `—` | `—` | `—` | `—` | *(1 Choco + 1 Pepper)* |

---

## 5. Salvage Archipelago, Open Ocean & Sky Endgame

| Region / Area | How to Reach / Unlock | Key Items | Chests | Items | Hidden `!` | Cards | Gil | Shops | Boss / Super |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **Daguerreo** *(Sacrobless Island)* | `Daguerreo Token` + `Flight` (`Airship` / `Sky Chocobo 5`) | `3` | `—` | `3` | `—` | `1` | `—` | `30` | `—` |
| **Chocobo's Lagoon** *(Palmnell)* | `Blue Narciss` / `Sea` / `Air` + `2× Chocobo (Reef)` | — *(shares Mene Prize Shop w/ Forest)* | — | — | — | — | — | — | — |
| **Open Ocean** | `Blue Narciss` / `Sea Chocobo (4)` / `Airship` | `—` | `—` | `—` | `—` | `—` | `—` | `—` | *(8 Choco + 4 Peppers)* |
| **Airship Travel** *(Invincible, Air Garden, Paradise, Mognet Central)* | `Airship (1)` / `Sky Chocobo (5)` *(+ `2× Airship` for Invincible `Pisces`; `Sky 5` for Air Garden/Paradise)* | `2` | `—` | `2` | `—` | `2` | `—` | `—` | `1` *(Ozma)* + *(4 Choco)* |
| **Memoria** | `Memoria Shard` + (`2× Airship` or `Sky Chocobo 5`) | `—` | `—` | `—` | `6` | `—` | `—` | `—` | `5` + `1` *(Hades)* |
| **Crystal World** | All **4 Elemental Mirrors** *(+ Ozma if `defeat_ozma_and_necron`)* | `—` | `—` | `—` | `—` | `—` | `—` | `—` | `2` + **Goal (Necron)** |

---

## Tricky & Special Checks to Watch Out For

- **South Gate Bohden Gate Pass (`Map 801`):** Talk to the NPC/ticket gate inside Bohden Gate (`South Gate`) — picking up the Gate Pass grants the Archipelago check directly without needing vanilla's cutscene.
- **Dali Windmill Back Room (`Map 358`):** Needs **`2× Progressive Dali Pass`** (Disc 4) **and** **`Mayor's Key`** to unlock the door to the `30,000 Gil` chest and `Burman Coffee`.
- **Cleyra Sandpit Ledge Chests (`Map 1005`):** Normally missed if you skipped Qu's Marsh in Disc 1 — the mod automatically keeps the Sandpit state open until you collect both ledge chests (`Magician Shoes` and `Silk Robe`).
- **Lindblum Disc 3 Cid's 3 Potions & Rebuilt Lindblum (`Maps 2107, 2111, 2114`):** **`3× Progressive Lindblum Pass`** opens **`"Disc 3: Cid's Potion Quest"`** to collect `Beautiful Potion`, `Strange Potion`, and `Unusual Potion` as well as all rebuilt-Lindblum chests and Armory Shop 13.
- **Consolidated Multi-Outcome Checks:** You only need to complete **one** run for **Queen Brahne (`Map 151` Disc 1)** and **Beatrix Pluto Knights (`Map 1807` Disc 3)** — any score grants the single canonical check!
- **Permanently Omitted (Never Randomized):** Unreachable `Prima Vista/Cargo Room (Map 51)`, missable `Hilda Garde 3` pickups, `Festival of the Hunt` prizes (`Map 600`), `Doctor Tot <5 cards` (`Map 1914`), the Nero Brothers `Protect Ring` chest (`Map 2112`), and 53 copy-pasted dead `Kupo Nut` scripts are completely omitted so you can never miss them.
