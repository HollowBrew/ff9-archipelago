# 04. Bosses, Superbosses & Shop Sanity Reference

---

## 1. Story Boss Checks (`boss_sanity` — 41 Checks)

When **`boss_sanity`** is enabled (Default: **ON**), defeating each Story Boss awards a one-time Archipelago check. Fights that end via scripted cutscene (`interruption` or `enemy_flee`, such as Beatrix rounds, Zorn & Thorn, Kuja, and Trance Kuja) still count as completed checks! *(Defeating **Necron** in Crystal World remains the Victory goal event.)*

### Disc 1 Story Bosses (`11` Checks)

| Boss | Region | How to Trigger / Notes |
| :--- | :--- | :--- |
| **King Leo** | Alexandria (Disc 1) | Prima Vista stage fight (`1× Progressive Alexandria Pass`). |
| **Steiner & Pluto Knights** | Alexandria (Disc 1) | Prima Vista / Castle escape sequence (`enemy_flee` counts). |
| **Bomb** | Alexandria (Disc 1) | Prima Vista stage fight. |
| **Prison Cage** | Evil Forest | Evil Forest (`Evil Forest Pass`). |
| **Baku** | Evil Forest | Prima Vista Cabin/Meeting Room fight (`Evil Forest Pass`). |
| **Plant Brain** | Evil Forest | Deepest Evil Forest boss (`Evil Forest Pass`). |
| **Black Waltz No. 1 & Sealion** | Ice Cavern | Ice Cavern exit (`Water Mirror`). |
| **Black Waltz No. 2** | Dali (Disc 1) | Dali Village field after Underground (`1× Progressive Dali Pass`). |
| **Black Waltz No. 3** | Dali (Disc 1) | Cargo Ship fight (`1× Progressive Dali Pass`; scripted `interruption` counts). |
| **Gizamaluke** | Gizamaluke Grotto | Main hall (`Gizamaluke Bell`). |
| **Beatrix (Round 1)** | Burmecia | Burmecia Palace (`Protection Bell`; scripted `interruption` counts). |

### Disc 2 Story Bosses (`11` Checks)

| Boss | Region | How to Trigger / Notes |
| :--- | :--- | :--- |
| **Black Waltz No. 3 (Rematch)** | Bohden Heights | Inside **South Gate Summit Station** (`Continental Gate Key`; enter via `Map 801 -> 810 -> 811`). |
| **Ralvurahva** | Treno (Disc 2) | Gargan Roo tunnel from Treno (`1× Progressive Treno Crest`; `enemy_flee` counts). |
| **Antlion** | Cleyra | Cleyra Town sandpit (`Wind Mirror`). |
| **Beatrix (Round 2)** | Cleyra | Cleyra Cathedral (`Wind Mirror`; scripted `interruption` counts). |
| **Zorn & Thorn** | Alexandria (Disc 2) | Alexandria Castle (`2× Progressive Alexandria Pass`; `enemy_flee` counts). |
| **Beatrix (Round 3)** | Alexandria (Disc 2) | Alexandria Castle Chapel (`2× Progressive Alexandria Pass`; `interruption` counts). |
| **Ralvuimago** | Alexandria (Disc 2) | Gargan Roo escape (`2× Progressive Alexandria Pass`). |
| **Lani** | Fossil Roo | Fossil Roo Passage (`Continental Gate Key`). |
| **Hilgigars** | Conde Petie | Conde Petie Mountain Path (`Conde Petie Pass`). |
| **Soulcage** | Iifa Tree | Bottom of Iifa Tree roots (`Iifa Tree Spores`). |
| **Scarlet Hair** | Madain Sari | Madain Sari Eidolon Wall (`Madain Sari Pass`). |

### Disc 3 Story Bosses (`12` Checks)

| Boss | Region | How to Trigger / Notes |
| :--- | :--- | :--- |
| **Ark** | Oeilvert | Oeilvert Star Display elevator (`Gulug Stone`). |
| **Valia Pira** | Desert Palace | Desert Palace upper hall (`Desert Palace Key`). |
| **Red Dragon ×2** | Mount Gulug | Mount Gulug descent (`Esto Gaza Pass` + `Fire Mirror`). |
| **Meltigemini** | Mount Gulug | Mount Gulug chamber (`Esto Gaza Pass` + `Fire Mirror`). |
| **Taharka** | Ipsen Castle | Ipsen's Castle Mural Room (`Ipsen Mirror`; spawns automatically even if mirrors are already held). |
| **Earth Guardian** | Triquai Plains | **Earth Shrine** on Outer Continent (`Earth Mirror`). |
| **Amdusias** | Terra | Pandemonium gauntlet (`Shimmering Pearl` + Flight + 2+ party members). |
| **Abadon** | Terra | Pandemonium gauntlet. |
| **Shell Dragon** | Terra | Pandemonium gauntlet. |
| **Silver Dragon** | Terra | Pandemonium upper chamber. |
| **Garland** | Terra | Pandemonium Throne. |
| **Kuja** | Terra | Pandemonium post-Garland fight (`interruption` counts). |

### Disc 4 Story Bosses (`7` Checks)

| Boss | Region | How to Trigger / Notes |
| :--- | :--- | :--- |
| **Nova Dragon** | Memoria | Triggers upon flying into Memoria (`Memoria Shard` + `Invincible` / `Sky Chocobo 5`). |
| **Maliris** | Memoria | Fire Guardian (`Memoria Shard` + Flight). |
| **Tiamat** | Memoria | Wind Guardian (`Memoria Shard` + Flight). |
| **Kraken** | Memoria | Water Guardian (`Memoria Shard` + Flight). |
| **Lich** | Memoria | Earth Guardian (`Memoria Shard` + Flight). |
| **Deathguise** | Crystal World | Requires all **4 Elemental Mirrors** *(+ 100 cards if `card_sanity`; + Ozma if `defeat_ozma_and_necron`)*. |
| **Trance Kuja** | Crystal World | Pre-Necron boss (`interruption` counts). |

---

## 2. Optional & Superboss Checks (`superboss_checks` — 9 Checks)

When **`superboss_checks`** is enabled (Default: **OFF**), defeating these 9 optional bosses awards Archipelago checks *(and the 4 Treno Weapon Shop Beast item drops also become checks)*:

| Superboss | Region / Era | How to Reach & Trigger |
| :--- | :--- | :--- |
| **Zaghnol** | Lindblum (Disc 1) | Enter **Festival of the Hunt** (`1× Progressive Lindblum Pass`). The timer fast-forwards to `04:29` when entering `Map 559` so Zaghnol spawns quickly without a 7.5-minute wait! |
| **Tantarian** | Alexandria (Disc 2 / Disc 3) | Inspect the **Library monster book (`Map 1216` in Disc 2, or `Map 1808` in Disc 3 Bahamut Attack)** (`2×` or `3× Progressive Alexandria Pass`). |
| **Griffin** | Treno (Disc 2) | Fight the caged monster inside **Treno Weapon Shop (`Map 910`)** (`1× Progressive Treno Crest`). *(Also drops the `Tonberry Card` check if `randomize_card_pickups` is ON.)* |
| **Catoblepas** | Treno (Disc 3) | Fight the **1st** monster inside **Treno Weapon Shop (`Map 1910`)** (`2× Progressive Treno Crest`). |
| **Amdusias** | Treno (Disc 3) | Fight the **2nd** monster inside **Treno Weapon Shop (`Map 1916`)** (after defeating Catoblepas). |
| **Behemoth** | Treno (Disc 3) | Fight the **3rd** monster inside **Treno Weapon Shop (`Map 1917`)** (after defeating Amdusias). |
| **Quale** | Lachenta Wetlands (`Qu's Marsh`) | Catch **99 frogs** across Qu's Marshes (`Unlock Quina` + `Airship / Sky Chocobo 5`). |
| **Hades** | Memoria | Secret boss behind the coral reef in **Memoria (`The Past`)** (`Memoria Shard` + Flight). |
| **Ozma** | Airship Travel (`Chocobo's Air Garden`) | Fly to **Chocobo's Air Garden** with **`5× Progressive Chocobo` (`Sky`)** + Dead Pepper on a swirling shadow and inspect the monolith! *(Also required for the `defeat_ozma_and_necron` goal.)* |

---

## 3. Shop Sanity (`shop_sanity` — 22 Shops / 537 Checks)

When **`shop_sanity`** is enabled (Default: **ON**), **all 22 reachable Equipment Shops & Mogshops** turn every slot into a **one-time Archipelago check**.

### How Shop Sanity Works In-Game
- **Full Scouting & Color Coding:** Shop rows show the **actual Archipelago item name and recipient** (e.g., `Progressive Airship (Zidane)`), colored by importance:
  - **Gold:** Progression item
  - **Light Blue:** Useful item
  - **White:** Filler item
  - **Gray (`SOLD`):** Already purchased!
- **Hybrid Gil Pricing:** Prices scale smoothly by item importance and how deep the shop's region is (`region_tiers`):
  - **Filler:** `100 – 500 Gil`
  - **Useful:** `500 – 4,000 Gil`
  - **Progression:** `1,500 – 10,000 Gil`
  - *(Note: Local `500–5,000 Gil` packs are excluded from spawning inside Shop Sanity slots.)*
- **What Is NOT Randomized:** **Consumable-only Item Shops** (`Shops 25..31`) and **Synthesis Shops** (`Shops 32..39`, including Hades) stay **repeatable**, dynamically scaling their stock to match your progression (`scale_shops`).

### All 22 Shop Sanity Shops

| Shop ID | Shop Name | Region / Era | Slots |
| :---: | :--- | :--- | :---: |
| `0` | Dali Weapon Shop | Dali (Disc 1) | `16` |
| `1` | Lindblum Armory (Disc 1) | Lindblum (Disc 1) | `16` |
| `2` | Burmecia Atla Mogshop | Burmecia | `16` |
| `3` | South Gate Summit Station Shop | Bohden Heights *(requires `Continental Gate Key`)* | `20` |
| `4` | Treno Armory (Disc 2) | Treno (Disc 2) | `25` |
| `5` | Cleyra Soldier Dan Shop | Cleyra | `18` |
| `6` | Lindblum Armory (Disc 2) | Lindblum (Disc 2) | `28` |
| `7` | Lindblum Dragon Gate Mogshop | Lindblum (Disc 2) | `22` |
| `8` | Conde Petie Weapons Stall | Conde Petie | `14` |
| `9` | Black Mage Village Armory (Disc 2) | Black Mage Village (Disc 2) | `32` |
| `10` | Madain Sari Morrison Mogshop | Madain Sari | `23` |
| `11` | Alexandria Weapons Shop | Alexandria (Disc 3) | `32` |
| `12` | Treno Armory (Disc 3) | Treno (Disc 3) | `29` |
| `13` | Lindblum Armory (Disc 4) | Lindblum (Disc 4) | `32` |
| `14` | Oeilvert Mimoza Mogshop | Oeilvert | `31` |
| `15` | Esto Gaza Shop | Esto Gaza | `32` |
| `16` | Ipsen Castle Mogshop | Ipsen Castle | `32` |
| `18` | Bran Bal Moorock Mogshop | Terra | `31` |
| `19` | Daguerreo Weaponsmith | Daguerreo | `30` |
| `20` | Black Mage Village Equipment Shop (Disc 4) | Black Mage Village (Disc 4) | `6` |
| `22` | Desert Palace Mojito Mogshop | Desert Palace | `30` |
| `40` | Fossil Roo Treasure Hunter Shop | Fossil Roo | `22` |
