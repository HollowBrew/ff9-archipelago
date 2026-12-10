# 03. Side Quests, Associated Items & Check Locations

Every major Final Fantasy IX side quest is **optional** and controlled by its own YAML toggle (most default to **OFF**, turning their rewards into excluded filler unless enabled). This guide explains what each quest adds to the multiworld pool, which items you need, and where to finish every step.

---

## 1. Chocobo Side Quest (`chocobo_side_quest` & `chocobo_points_multiplier`)

- **YAML Options:** `chocobo_side_quest` (default `false`), `chocobo_points_multiplier` (`1–50`, default `10x`).
- **Items Added to Multiworld:** `24× Progressive Chocograph` (always paired with the `5× Progressive Chocobo` progression items).
- **Check Locations (`32` World Map Checks + Mene's Prize Shop):**
  - **24 Chocograph World Map Digs:** Each dig requires owning **`Progressive Chocograph` `#k`** *and* the matching **Chocobo Tier** (you dig with `Square` / Confirm while riding Choco at the World Map spot).
  - **8 Dead Pepper Treasures:** `3` Mountain Cracks (`Mountain Chocobo 3`) and `5` Ocean Dive Spots (`Sea Chocobo 4` + Dead Peppers).
  - **Mene's Hot & Cold Prize Shop (`Chocobo's Forest`, `Map 2950`):** 8 canonical prize checks (aliased across Forest/Lagoon/Air Garden — you only buy each slot once at any sanctuary!).
  - **Chocobo's Paradise (`Map 2955`):** Completing all 24 Chocographs, all 8 Dead Pepper treasures, and visiting Chocobo's Air Garden unlocks Fat Chocobo's `Item_601` check **and** opens his 14-card bonus `"Choose a card."` menus (with `< 100` cards held, those 14 rare Tetra Master cards pass straight into your card deck and also credit `card_sanity`!).

### All 24 Chocograph Dig Locations

| # | Chocograph Name | World Map Region / Continent | Chocobo Tier Needed |
| :---: | :--- | :--- | :--- |
| `1` | Streamside | King Ed Plains (Mist) | `1` — Field (Yellow) |
| `2` | Between Mountains | Tuhanda Shores (Mist SW) | `1` — Field (Yellow) |
| `3` | Uncultivated Land | Bentini Heights (Mist SE) | `1` — Field (Yellow) |
| `4` | Healing Shore | Eesistern Coast (Mist North) | `1` — Field (Yellow) |
| `5` | Abandoned Beach | Gegalrich Shores (Outer SW) | `1` — Field (Yellow) |
| `6` | Cold Field | Quelmiera Shores (Lost NW) | `1` — Field (Yellow) |
| `7` | Forgotten Lagoon | Open Ocean (Forgotten SW reef) | `2` — Reef (Light Blue) |
| `8` | Faraway Lagoon | Open Ocean (Salvage SE reef) | `2` — Reef (Light Blue) |
| `9` | Abandoned Lagoon | Banyano Shores (Outer E) | `2` — Reef (Light Blue) |
| `10` | Bird's-Eye Lagoon | Tuhanda Shores (Mist SW reef) | `2` — Reef (Light Blue) |
| `11` | Small Beach | Open Ocean (Outer NW reef) | `2` — Reef (Light Blue) |
| `12` | Dawn Lagoon | Open Ocean (Mist SE reef) | `2` — Reef (Light Blue) |
| `13` | Forbidden Forest | Nolrich Heights (Mist NE) | `3` — Mountain (Red) |
| `14` | Green Plains | Alexandria Plateau (Mist E) | `3` — Mountain (Red) |
| `15` | Dusk Plains | Seaways Canyon (Forgotten) | `3` — Mountain (Red) |
| `16` | Forgotten Plains | Hadres Basin (Forgotten N) | `3` — Mountain (Red) |
| `17` | Sea at Dusk | Open Ocean (Forgotten NW) | `4` — Sea (Dark Blue) |
| `18` | Ocean | Open Ocean (Between Mist/Outer) | `4` — Sea (Dark Blue) |
| `19` | Cold Lagoon | Open Ocean (Lost NW) | `4` — Sea (Dark Blue) |
| `20` | Mist Ocean | Open Ocean (Mist S) | `4` — Sea (Dark Blue) |
| `21` | Outer Island | Airship Travel (Outer N island) | `5` — Sky (Gold) |
| `22` | Outer Island 2 | Airship Travel (Outer N island 2) | `5` — Sky (Gold) |
| `23` | Fairy Island | Airship Travel (Forgotten W island) | `5` — Sky (Gold) |
| `24` | Forgotten Island | Airship Travel (Forgotten N island) | `5` — Sky (Gold) |

### All 8 Dead Pepper Treasure Locations

| # | Check Name | Region | Requirement |
| :---: | :--- | :--- | :--- |
| `1` | Dead Pepper Crack: Forgotten Continent NE | Seaways Canyon | `3` — Mountain + Dead Pepper |
| `2` | Dead Pepper Crack: Forgotten Continent NW | Seaways Canyon | `3` — Mountain + Dead Pepper |
| `3` | Dead Pepper Crack: Lost Continent North | Gulug Mountains | `3` — Mountain + Dead Pepper |
| `4` | Dead Pepper Dive: Shimmering Island | Open Ocean | `4` — Sea + Dead Pepper *(moved to open water just south of Shimmering Island so it's always reachable!)* |
| `5` | Dead Pepper Dive: Southern Ocean | Open Ocean | `4` — Sea + Dead Pepper |
| `6` | Dead Pepper Dive: Quan's Dwelling | Bentini Heights | `4` — Sea (enter `Map 1953` cliff dive spot) |
| `7` | Dead Pepper Dive: Eastern Ocean | Open Ocean | `4` — Sea + Dead Pepper |
| `8` | Dead Pepper Dive: Northern Ocean | Open Ocean | `4` — Sea + Dead Pepper |

---

## 2. Stellazzio Coin Side Quest (`stellazzio_side_quest`)

- **YAML Option:** `stellazzio_side_quest` (default `false`).
- **Items Added to Multiworld:** `13× Progressive Stellazzio`.
- **Where to Turn In:** **Queen Stella's House in Treno** (works identically in **both Disc 2 and Disc 3 Treno**!).
- **Milestone Checks (Queen Stella & Quan's Cave):**
  - Turn in coins at Queen Stella's House for checks at **2, 4, 6, 8, 10, and 12 coins** (`Phoenix Pinion`, `Blood Sword`, `Elixir`, `Black Belt`, `Rosetta Ring`, `Robe of Lords`).
  - After turning in **12 coins**, visit **Quan's Cave (`Map 1950`, `Bentini Heights`)** to collect the **Ophiuchus (`Region7 [7]`)** check, then return to Queen Stella with all **13 coins** for the final **`Hammer`** check!
  - *(Anti-Skip Safety: The mod automatically holds back the 13th coin `Ophiuchus` from your in-game inventory until you've claimed `Robe of Lords` and Quan's Cave `Ophiuchus`, preventing an accidental early turn-in skip.)*

---

## 3. Morrid's Rare Coffee Side Quest (`coffee_side_quest`)

- **YAML Option:** `coffee_side_quest` (default `false`).
- **Items Added to Multiworld:** `3× Progressive Rare Coffee` (`Moccha`, `Kirman`, `Burman`).
- **Where to Complete:** **Observatory Mountain / Shack (`Map 457`, `Nolrich Heights`)** on the Mist Continent.
- **Check:** Talk to Morrid once you hold all **3× Progressive Rare Coffee** to claim the **`Mini-Prima Vista`** check. *(Even though Moccha Coffee shares slot ID `285` with `Evil Forest Pass`, the mod automatically swaps them only while you are on Observatory Mountain and restores `Evil Forest Pass` afterward.)*

---

## 4. Mognet Central Side Quest (`mognet_side_quest`)

- **YAML Option:** `mognet_side_quest` (default `false`).
- **Items Added to Multiworld:** `6× Kupo Nut` + `1× Superslick`.
- **Where to Complete (3 Parts, `15` Active Checks):**
  1. **Gizamaluke's Grotto (`Map 706`):** Rescuing Moguta gives the `Holy Bell` check for free (`0` Kupo Nuts). Giving Moguta all `6× Kupo Nut` items unlocks the **6 repeat Kupo Nut rewards**.
  2. **Disc 4 Mognet Letter Relay (6 Moogles -> Ruby):** Requires **`ScenarioCounter >= 11100`** (Disc 4 town eras). Deliver letters in order:
     - **Kupo** (`Alexandria Disc 4`) → **Atla** (`Burmecia`, `Map 764`) → **Mogryo** (`Black Mage Village Disc 4`, `Map 3057`) → **Kumool** (`Ipsen's Castle`, `Map 2504`) → **Mois** (`Qu's Marsh`, `Map 662`) → **Noggy** (`Daguerreo`, `Map 2801`) → **Kupo** (`Alexandria Disc 4`, `Map 2456`) → **Ruby** (`Alexandria Mini-Theater`, `Map 2457`) for **`Superslick`**.
  3. **Mognet Central (`Map 3100`, `Cazedil Plains`):** Fly (or Reef Chocobo) to Cazedil Plains — the mountain crack is pre-opened! Deliver **`Superslick`** to **Artemicion** for the final **`Protect Ring`** check.

---

## 5. Frog Catching Side Quest (`frog_catching_side_quest` & `frog_catching_multiplier`)

- **YAML Options:** `frog_catching_side_quest` (default `false`), `frog_catching_multiplier` (`1–99`, default `5x`).
- **Required Character:** **`Unlock Quina`** (all 8 frog rewards are consolidated on `Qu's Marsh`, `Map 656`, and work across all 4 marshes).
- **Milestones & Logic:**
  - `2, 5, 9 frogs` (`Ore`, `Ether`, `Silk Robe`): `Unlock Quina`.
  - `15, 23 frogs` (`Elixir`, `Silver Fork`): `Unlock Quina` + **Ocean or Air travel** (2nd marsh).
  - `33, 45, 99 frogs` (`Bistro Fork`, `Battle Boots`, `Gastro Fork` + **Superboss: Quale**): `Unlock Quina` + **Airship or Sky Chocobo** (all 4 marshes).
  - *(The multiplier automatically clamps at each unreached milestone so you never overshoot Quale or a reward!)*

---

## 6. Card Sanity (`card_sanity` & `boosted_card_drops`)

- **YAML Options:** `card_sanity` (default `false`), `boosted_card_drops` (default `true`; cannot be combined with `randomize_card_pickups` or disabling `Treno`, `Daguerreo`, or `Memoria`).
- **How It Works:** Adds **100 checks** (`Card Collected: Goblin` through `Card Collected: Airship`), one for each unique Tetra Master card species (`0..99`).
- **Where to Farm:**
  - **Monsters in Battle:** With `boosted_card_drops` ON, every monster drops its card at **100%** rate and prioritizes cards you haven't collected yet.
  - **Treno Disc 4 Card Masters:** Unlocked by **`2× Progressive Treno Crest`**.
  - **Namingway (`97`):** Added directly to **Rare Phantom** and **Dark Phantom** card decks in **Memoria**!
  - **Chocobo's Paradise (`Map 2955`):** Fat Chocobo's card challenges (`Sky Chocobo 5`).
- **Endgame Effect:** Adds all 100 unique cards to the check pool without gating **Crystal World** (only the **4 Elemental Mirrors** are required).

---

## 7. Individual Side Quest & Minigame Toggles

*(All default to `false`; when disabled, their locations become excluded filler.)*

| YAML Option | Associated Item / Prereq | Exact Check Location & What To Do |
| :--- | :--- | :--- |
| `protect_ring_side_quest` | `3× Progressive Lindblum Pass` | **Lindblum/Hideout (`Map 2112`):** Open `ChestA [10]` (Zenero/Benero Protect Ring chest) in Disc 4 Lindblum. |
| `jump_rope_side_quest` | `1× Progressive Alexandria Pass` | **Alexandria/Square (`Map 103`):** Play Jump Rope with the girls (`20, 50, 100, 200, 300, 1,000` jumps -> 4 cards + `10 Gil` + `King of Jump Rope`). |
| `hippaul_racing_side_quest` | `3× Progressive Alexandria Pass` | **Alexandria/Main Street (`Map 1850`, Disc 3 Royal):** Race Hippaul up through Lv. 80 (`Wyerd`, `Carrion Worm`, `Armstrong`, `Ribbon` cards + `Athlete Queen`). |
| `stiltzkin_side_quest` | Reach all **7 prior stops** + `Alexandria Disc 4` | Buy Stiltzkin's bundle at **Burmecia (`Map 764`)**, **Cleyra (`1106`)**, **Fossil Roo (`1418`)**, **Conde Petie Path (`1553`)**, **Alexandria Disc 3 (`1865`)**, **Oeilvert (`2259`)**, and **Bran Bal/Terra (`2655`)**, then visit **Alexandria/Steeple (`Map 2456`, Disc 4)** for his final `Ribbon` bundle! |
| `excalibur_side_quest` | `2× Progressive Treno Crest` + `Daguerreo Token` + `Flight` | Buy **`Magical Fingertip`** at the **Treno Disc 3 Auction House (`Map 1909`)**, then talk to the old man on **Daguerreo 2F (`Map 2803`)** for the **`Excalibur`** check. |
| `rank_s_side_quest` | `Daguerreo Token` + `Airship` + `Sky Chocobo (5)` | Visit **Daguerreo/Entrance (`Map 2800`)** and speak to the **Four-Armed Man** after reaching Rank S treasure-hunter status for the **`Rank S Medal`** check. |
| `excalibur_ii_side_quest` | `Memoria Shard` + (`2× Airship` or `Sky Chocobo 5`) | **Memoria/Gate to Space (`Map 2919`):** Inspect the hidden `!` spot (`Code3 [3]`) on the right pillar before Lich/Crystal World for **`Excalibur II`**. |
| `card_tournament_side_quest` | `2× Progressive Treno Crest` | **Treno/Card Stadium (`Map 1903`, Disc 3):** Win the Treno Tetra Master Tournament for the **`Rebirth Ring`** check. |
