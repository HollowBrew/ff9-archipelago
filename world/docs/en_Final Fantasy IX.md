# Final Fantasy IX

## What does randomization do to this game?

Final Fantasy IX for Archipelago transforms the Steam PC (Memoria) release into an open-world Disc 4 multiworld randomizer inspired by *Free Enterprise*.

Instead of playing through a linear story script, you begin on the Gaia World Map at your chosen starting continent/island with Zidane in your party and can immediately explore open towns, dungeons, and World Map regions as you unlock passes, vehicles, and party members from across the multiworld.

## What is randomized?

- **Field Checks:** Important key item pickups are always included; standard treasure chests, NPC/event item rewards, hidden `!` ground treasures, Tetra Master card pickups (`randomize_card_pickups`), and field Gil pickups are configurable via `randomize_*` options.
- **Card Sanity (`card_sanity`):** Optional mode adding 100 one-time checks (one per unique Tetra Master card species). Stacks collecting all 100 unique cards on top of the 4 Elemental Mirrors to unlock Crystal World, enables Disc 4 Treno Card Masters, adds Namingway to Memoria Phantoms, and enables `boosted_card_drops` (100% battle card drops, default ON). Cannot be combined with `randomize_card_pickups`.
- **Shop Sanity:** Equipment shops and Mogshops become one-time Archipelago checks with pricing scaled by item classification and logical sphere tier (consumable-only shops and Synthesis shops remain repeatable).
- **Boss Sanity & Superboss Checks:** Story bosses across Discs 1–4 and optional superbosses (Zaghnol, Tantarian, Hades, Ozma, Quale, and Treno Weapon Shop Beasts) can award one-time Archipelago checks.
- **Equipment, Gems, and Consumables:** All 224 weapons, armor pieces, robes, hats, and accessories, plus Eidolon gems, Gil packs, and consumables are shuffled into the multiworld item pool.
- **Side Quests:** Optional toggles for Chocobo Hot & Cold / 24 World Map Chocographs / 8 Dead Pepper treasure spots / Paradise, Stellazzio Coins, Morrid's Rare Coffee, Mognet Central, Jump Rope, Hippaul Racing, Frog Catching, Stiltzkin's Travels, Excalibur, Rank S Medal, Excalibur II, Card Tournament, and the Lindblum Protect Ring chest.

## What are the progression items?

- **Town & Dungeon Passes / Keys:** Progressive passes for multi-era towns (`Progressive Alexandria Pass`, `Progressive Lindblum Pass`, `Progressive Dali Pass`, `Progressive Treno Crest`, `Progressive Black Mage Pass`) and keys/bells for dungeons (`Evil Forest Pass`, `Gizamaluke Bell`, `Protection Bell`, `Continental Gate Key`, `Conde Petie Pass`, `Madain Sari Pass`, `Iifa Tree Spores`, `Desert Palace Key`, `Gulug Stone`, `Esto Gaza Pass`, `Ipsen Mirror`, `Daguerreo Token`, `Mayor's Key`, `Shimmering Pearl`, `Memoria Shard`).
- **Vehicles & Chocobo Abilities:** `Blue Narciss`, `Progressive Airship` (Hilda Garde 3 -> Invincible), `Progressive Chocobo` (Field -> Reef -> Mountain -> Sea -> Sky), and `Progressive Chocograph` (24× when `chocobo_side_quest` is enabled).
- **Party Members:** `Unlock Vivi`, `Unlock Garnet`, `Unlock Steiner`, `Unlock Freya`, `Unlock Quina`, `Unlock Eiko`, `Unlock Amarant`, and `Unlock Beatrix` (plus optional guest unlocks `Unlock Cinna`, `Unlock Marcus`, and `Unlock Blank`).
- **Elemental Mirrors:** `Earth Mirror` (Earth Shrine), `Fire Mirror` (Mount Gulug), `Water Mirror` (Ice Cavern), and `Wind Mirror` (Cleyra) — also required to enter Crystal World.

## What is the goal?

- **Defeat Necron (Default):** Collect the `Memoria Shard` to enter Memoria (using the Invincible or Sky Chocobo), collect all four Elemental Mirrors to unlock Crystal World, and defeat Necron.
- **Defeat Ozma and Necron (`defeat_ozma_and_necron`):** Unlock Sky Chocobo (`5× Progressive Chocobo`) to enter Chocobo's Air Garden and defeat Ozma, then collect the `Memoria Shard` and all four Elemental Mirrors to unlock Crystal World and defeat Necron.

## Enemy & Shop Scaling

When `scale_enemies` and `scale_shops` are enabled, dungeons, cities, and shops dynamically scale according to each region's logical sphere depth (`region_tiers` / `region_target_levels`), while World Map encounters scale to your active party's average level.
