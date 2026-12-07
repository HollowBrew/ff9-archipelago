# Final Fantasy IX Archipelago — Player Guide

Welcome to the **Final Fantasy IX Archipelago Multiworld Randomizer** (`v1.8.0`). Instead of playing through a linear 40-hour story, you begin directly on the **Disc 4 Open-World Gaia Map** with solo **Zidane**, ready to explore towns, dungeons, and side quests across all four continents as you unlock passes, keys, vehicles, and party members from across the multiworld.

---

## Chapters in This Guide

| Guide | What You'll Find Inside |
| :--- | :--- |
| [**01. Key Items, Vehicles & Progression**](01-key-items-and-progression.md) | What every Key Item, Pass, Bell, Mirror, Vehicle, Chocobo tier, and Character Unlock opens — including exact multi-era town tiers and special entry rules. |
| [**02. World Regions & Locations**](02-world-regions-and-locations.md) | Continent-by-continent breakdown of every town, dungeon, and overworld area, check counts by type, and tricky/consolidated checks to watch out for. |
| [**03. Side Quests & Associated Items**](03-side-quests-guide.md) | Complete guide to every optional side quest (`Chocographs & Dead Peppers`, `Stellazzio`, `Morrid's Coffee`, `Mognet`, `Frog Catching`, `Card Sanity`, `Stiltzkin`, `Excalibur`, `Rank S`, and minigames), what items they need, and where to complete them. |
| [**04. Bosses, Superbosses & Shop Sanity**](04-bosses-and-shops.md) | Every Story Boss (`41`), Superboss (`9`), and Shop Sanity shop (`22` shops / `537` slots), plus how shop pricing and color-coding work. |

*(For installation and Archipelago Launcher connection steps, see [`world/docs/setup_en.md`](../../world/docs/setup_en.md) and [`world/docs/en_Final Fantasy IX.md`](../../world/docs/en_Final%20Fantasy%20IX.md).)*

---

## Quick Controls & Navigation

| Action | How to Use It |
| :--- | :--- |
| **Connect / Re-sync Checks** | Press **`F5`** (with Launcher Client running, syncs immediately; without it, connects via `archipelago.ini`). |
| **Swap Party Members** | Press **`F11`** on the Field or World Map to open the Party Setting menu cleanly (even with fewer than 4 characters). |
| **Exit a Town / Dungeon Back to World Map** | Talk to any **Field Save Moogle** or **Memoria Save Sphere** and choose **`"Exit to World Map"`** — or click the **`Exit to World`** button in the top-right HUD when inside an early-disc town era. |
| **Unstuck / Return to Starting Zone** | Talk to **Moguo** on the World Map (summon with **`Select` / Flute** or `Menu -> Call Moogle` depending on bindings) and choose **`"Return to Start"`** to reset Zidane and your vehicles to your starting spawn. |
| **Choose a Town Era** | When you hold multiple tiers of a progressive town pass (e.g., `Progressive Alexandria Pass`), stepping into that town on the World Map opens a native choice menu letting you pick which Disc/Era to visit. |

---

## Starting Zones & Starting Gear

Depending on your `starting_zone` YAML setting, you spawn on the World Map with **Zidane** (default Level `5`), **1,500 Gil** (default `starting_gil`), **50 Gysahl Greens**, **50 Dead Peppers**, **Choco already awakened**, and **5 automatic Starting Inventory checks** (`Potion`, `Hi-Potion`, `Phoenix Down`, `Tent`, `Moonstone` — sent right as New Game loads):

| `starting_zone` | Continent / Island | Spawn Spot | Local Early Escape Item (if non-Mist) |
| :--- | :--- | :--- | :--- |
| `mist_continent` *(default)* | Mist Continent (`Eunorus Plains`) | Outside Lindblum | None needed |
| `outer_continent` | Outer Continent (`Donna Plains`) | Outside Conde Petie | `Blue Narciss` |
| `forgotten_continent` | Forgotten Continent (`Seaways Canyon`) | Outside Oeilvert | `Progressive Airship` *(no beaches here!)* |
| `lost_continent` | Lost Continent (`Gulug Mountains`) | Outside Esto Gaza | `Blue Narciss` |
| `salvage_archipelago` | Salvage Archipelago (`Palmnell Island`) | Outside Chocobo's Lagoon | `Blue Narciss` |

---

## Victory Goals

1. **Defeat Necron (`goal: defeat_necron`, default):**
   - Get **`Memoria Shard`** + **`2× Progressive Airship` (`Invincible`)** *or* **`5× Progressive Chocobo` (`Sky Chocobo`)** to enter **Memoria** above the Iifa Tree.
   - Collect all **4 Elemental Mirrors** (`Earth Mirror`, `Fire Mirror`, `Water Mirror`, `Wind Mirror`) to pass through the **Gate to Crystal World** inside Memoria.
   - *(If **`card_sanity`** is enabled, you must also collect all **100 unique Tetra Master cards** to open Crystal World.)*
   - Defeat **Necron** in Crystal World!
2. **Defeat Ozma and Necron (`goal: defeat_ozma_and_necron`):**
   - Unlock **`5× Progressive Chocobo` (`Sky Chocobo`)** to fly up to **Chocobo's Air Garden** (using a Dead Pepper on a swirling shadow on the World Map) and defeat **Ozma** before defeating **Necron**.
