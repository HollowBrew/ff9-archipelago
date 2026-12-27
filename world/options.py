from __future__ import annotations

from dataclasses import dataclass
from typing import Any

try:
    from Options import (
        Choice,
        DefaultOnToggle,
        OptionGroup,
        PerGameCommonOptions,
        Range,
        StartInventory,
        Toggle,
    )
except ImportError:
    # Standalone fallback when running outside a full Archipelago installation
    class Choice:
        default = 0

        def __init__(self, value=None):
            self.value = self.default if value is None else value

    class Toggle:
        def __init__(self, value=0):
            self.value = value

    class DefaultOnToggle(Toggle):
        def __init__(self, value=1):
            super().__init__(value)

    class Range:
        range_start = 0
        range_end = 100
        default = 0

        def __init__(self, value=None):
            if value is None:
                value = self.default
            self.value = max(self.range_start, min(self.range_end, int(value)))

    class OptionGroup:
        def __init__(self, name: str, options: list, start_collapsed: bool = False):
            self.name = name
            self.options = options
            self.start_collapsed = start_collapsed

    class StartInventory:
        default: dict[str, int] = {}

        def __init__(self, value=None):
            self.value = dict(self.default if value is None else value)

    class PerGameCommonOptions:
        def as_dict(
            self,
            *option_names: str,
            casing: str = "snake",
            toggles_as_bools: bool = False,
        ) -> dict[str, Any]:
            result: dict[str, Any] = {}
            for name in option_names:
                opt = getattr(self, name)
                val = getattr(opt, "value", opt)
                if toggles_as_bools and isinstance(opt, Toggle):
                    val = bool(val)
                result[name] = val
            return result


class Goal(Choice):
    """Determines the victory condition for completing the multiworld.

    - **Defeat Necron:** Defeat the final boss in the Crystal World.
    - **Defeat Ozma and Necron:** Defeat Ozma in Chocobo's Air Garden to unlock Crystal World, then defeat Necron.
    """

    display_name = "Goal"
    option_defeat_necron = 0
    option_defeat_ozma_and_necron = 1
    default = 0


class EarlyAirship(Toggle):
    """Places the Hilda Garde 3 airship earlier in the progression sphere."""

    display_name = "Early Airship"


class AllPasses(Toggle):
    """Start with all town and dungeon passes, bells, gate keys, and the 4 Elemental Mirrors pre-collected,
    while keeping vehicles, character unlocks, and Memoria Shard shuffled.
    """

    display_name = "All Passes"


class StartingGateKeys(Range):
    """Number of random town/dungeon gate keys to start with pre-collected (0 = none, 3 = default, up to 21 — all distinct non-Terra gate keys).
    Prioritizes passes immediately usable on foot in your starting_zone so the opening feels
    smoother without disabling dungeon/shop scaling like all_passes does.
    Ignored when all_passes is enabled.
    """

    display_name = "Starting Gate Keys"
    range_start = 0
    range_end = 21
    default = 3


class ChocoboSideQuest(Toggle):
    """Include the 24 World Map Chocograph dig chests (unlocked via 24x Progressive Chocograph),
    the 8 Dead Pepper mountain crack & ocean dive treasures, Mene's Hot & Cold Prize Shop,
    Chocobo's Air Garden rewards, and Chocobo's Paradise rewards in progression.

    When disabled (default), sanctuary locations, Progressive Chocograph items, the 24 World Map
    dig checks, and the 8 Dead Pepper checks are omitted from the multiworld and remain vanilla in-game.
    """

    display_name = "Chocobo Paradise Side Quest"


class StellazzioSideQuest(Toggle):
    """Include 13x Progressive Stellazzio coins and Queen Stella's turn-in reward locations in progression.

    When disabled (default), Queen Stella's rewards, Ophiuchus, and the 13x Progressive Stellazzio coins
    are omitted from the multiworld and remain vanilla in-game.
    """

    display_name = "Stellazzio Coins Side Quest"


class CoffeeSideQuest(Toggle):
    """Include 3x Progressive Rare Coffee and Morrid's Observatory Mountain turn-in reward
    (Mini-Prima Vista) in progression.

    When disabled (default), Morrid's turn-in reward and Progressive Rare Coffee items are omitted
    from the multiworld and remain vanilla in-game.
    """

    display_name = "Morrid's Coffee Side Quest"


class MognetSideQuest(Toggle):
    """Include Mognet letter-delivery Kupo Nut checks, Gizamaluke's Grotto Kupo Nut turn-in
    rewards, Ruby's Superslick, and Mognet Central's Protect Ring in progression.

    When disabled (default), those locations and items are omitted from the multiworld and remain vanilla in-game.
    """

    display_name = "Mognet Side Quest"


class JumpRopeSideQuest(Toggle):
    """Include Alexandria Disc 1 Jump Rope minigame milestone rewards (10 Gil, 4 cards, King of Jump Rope)
    in progression.

    When disabled (default), those locations are omitted from the multiworld and remain vanilla in-game.
    """

    display_name = "Jump Rope Side Quest"


class HippaulRacingSideQuest(Toggle):
    """Include Alexandria Disc 3 Hippaul Racing minigame rewards (7 cards + Athlete Queen at Level 80)
    in progression.

    When disabled (default), those locations are omitted from the multiworld and remain vanilla in-game.
    """

    display_name = "Hippaul Racing Side Quest"


class FrogCatchingSideQuest(Toggle):
    """Include Qu's Marsh Frog Catching milestone rewards (2, 5, 9, 15, 23, 33, 45, and 99 frogs)
    in progression.

    When disabled (default), those locations are omitted from the multiworld and remain vanilla in-game.
    """

    display_name = "Frog Catching Side Quest"


class FrogCatchingMultiplier(Range):
    """Multiplier applied to each frog caught in Qu's Marsh (1 = vanilla, 5 = 5x default).
    Each frog counts as N frogs toward Quale's milestones (2, 5, 9, 15, 23, 33, 45, 99) and
    Frog Drop damage, while clamping at each milestone so no Quale reward or boss fight is skipped.
    """

    display_name = "Frog Catching Multiplier"
    range_start = 1
    range_end = 99
    default = 5


class ChocoboPointsMultiplier(Range):
    """Multiplier applied to points earned in Chocobo Hot & Cold across Chocobo's Forest,
    Lagoon, and Air Garden for Mene's Prize Shop (1 = vanilla, 10 = 10x default; capped at 99,999).
    """

    display_name = "Chocobo Hot & Cold Points Multiplier"
    range_start = 1
    range_end = 50
    default = 10


class StiltzkinSideQuest(Toggle):
    """Include Stiltzkin's 8 item bundle shops across Discs 1-4 and his final Disc 4 Ribbon reward
    in progression.

    When disabled (default), those locations are omitted from the multiworld and remain vanilla in-game.
    """

    display_name = "Stiltzkin's Travels Side Quest"


class ExcaliburSideQuest(Toggle):
    """Include Daguerreo's Excalibur turn-in (Magical Fingertip from Treno Auction House)
    in progression.

    When disabled (default), that location is omitted from the multiworld and remains vanilla in-game.
    """

    display_name = "Excalibur Auction Side Quest"


class RankSSideQuest(Toggle):
    """Include Daguerreo's Treasure Hunter Rank S Medal reward in progression.

    When disabled (default), that location is omitted from the multiworld and remains vanilla in-game.
    """

    display_name = "Treasure Hunter Rank S Side Quest"


class ExcaliburIISideQuest(Toggle):
    """Include Memoria's Excalibur II hidden pickup (<12-hour speedrun check) in progression.

    When disabled (default), that location is omitted from the multiworld and remains vanilla in-game.
    """

    display_name = "Excalibur II Side Quest"


class CardTournamentSideQuest(Toggle):
    """Include Treno Disc 3 Card Stadium tournament winner reward (Rebirth Ring) in progression.

    When disabled (default), that location is omitted from the multiworld and remains vanilla in-game.
    """

    display_name = "Card Tournament Side Quest"


class StartingLevel(Range):
    """Sets Zidane's starting level when beginning a New Game."""

    display_name = "Starting Level"
    range_start = 1
    range_end = 99
    default = 15


class StartingGil(Range):
    """Sets the party's starting Gil when beginning a New Game."""

    display_name = "Starting Gil"
    range_start = 0
    range_end = 50000
    default = 1500


class FFIXStartInventory(StartInventory):
    """Start with these items in your inventory. Defaults to 1 Mythril Dagger to help Zidane's early game."""

    default = {"Mythril Dagger": 1}


class StartingZone(Choice):
    """Sets the starting continent/island on the Gaia World Map when beginning a New Game.

    Supports ``random`` (set ``starting_zone: random`` or add ``random: 50``) as well as custom
    weights across multiple zones to pick randomly among them.
    """

    display_name = "Starting Zone"
    option_mist_continent = 0
    option_outer_continent = 1
    option_forgotten_continent = 2
    option_lost_continent = 3
    option_salvage_archipelago = 4
    default = 0


class RandomizeItems(DefaultOnToggle):
    """Include non-chest NPC/event item rewards as randomized Archipelago checks."""

    display_name = "Randomize Items"


class RandomizeChests(DefaultOnToggle):
    """Include standard field treasure chests as randomized Archipelago checks."""

    display_name = "Randomize Chests"


class RandomizeHiddenChests(Toggle):
    """Include hidden field pickups (! ground treasures) as randomized Archipelago checks."""

    display_name = "Randomize Hidden Chests"


class RandomizeCardPickups(Toggle):
    """Include fixed field/NPC Tetra Master card pickups as randomized Archipelago checks.

    Cannot be combined with Card Sanity.
    """

    display_name = "Randomize Card Pickups"


class CardSanity(Toggle):
    """Add 100 one-time Archipelago checks (one per unique Tetra Master card species 0..99).

    Unlocks Disc 4 Treno Card Masters and adds Namingway to Memoria Phantoms.
    Cannot be combined with Randomize Card Pickups.
    """

    display_name = "Card Sanity"


class BoostedCardDrops(DefaultOnToggle):
    """When Card Sanity is enabled, increases monster battle card drop rates from 12.5% to 100%
    and prioritizes uncollected cards in multi-enemy battles.
    """

    display_name = "Boosted Card Drops"


class RandomizeGilRewards(Toggle):
    """Include field gil rewards as randomized Archipelago checks."""

    display_name = "Randomize Gil Rewards"


class ScaleEnemies(DefaultOnToggle):
    """Scale enemy stats, XP, and Gil dynamically on the World Map to the active party's
    average level, and scale dungeons/cities based on logical sphere accessibility.

    When All Passes is enabled, dungeon/city scaling stays vanilla while World Map scaling remains active.
    """

    display_name = "Scale Enemies"


class WorldMapBossScaling(Choice):
    """Controls how World Map "boss" encounters (Grand Dragon and hostile Yan) are scaled
    when Scale Enemies is enabled.

    - **Vanilla:** Keep Grand Dragon and Yan at their original vanilla stats and rewards.
    - **Party Plus Offset:** Scale Grand Dragon to max(party_level + 15, 35) and Yan to max(party_level + 25, 50).
    - **Scale Like Normal:** Scale them to the active party's average level like regular World Map monsters.
    """

    display_name = "World Map Bosses"
    option_vanilla = 0
    option_party_plus_offset = 1
    option_scale_like_normal = 2
    default = 1


class EnemyAbilityScaling(Choice):
    """Controls how enemy abilities scale when Scale Enemies is enabled.

    - **Vanilla:** Keep enemy ability Power, MaxMP, and spell tiers/VFX vanilla (only stats, HP, and rewards scale).
    - **Scaled:** Dynamically scale ability Power and MaxMP and bidirectionally promote/demote elemental
      and Cure spell tiers with matching VFX (Lv 1-19 Tier 1, Lv 20-30 Tier 2, Lv 31+ Tier 3).
    """

    display_name = "Enemy Ability Scaling"
    option_vanilla = 0
    option_scaled = 1
    default = 1


class ExpMultiplier(Range):
    """Multiplier applied to EXP earned from battles (1 = vanilla, 3 = 3x default).
    Stacks with enemy scaling and support abilities such as Level Up.
    """

    display_name = "EXP Multiplier"
    range_start = 1
    range_end = 20
    default = 3


class ApMultiplier(Range):
    """Multiplier applied to AP earned from battles (1 = vanilla, 3 = 3x default).
    Stacks with support abilities such as Ability Up.
    """

    display_name = "AP Multiplier"
    range_start = 1
    range_end = 20
    default = 3


class GilMultiplier(Range):
    """Multiplier applied to Gil earned from battles (1 = vanilla, 3 = 3x default).
    Helps fund randomized Shop Sanity purchases alongside scaled enemy Gil rewards.
    """

    display_name = "Gil Multiplier"
    range_start = 1
    range_end = 20
    default = 3


class ScaleShops(DefaultOnToggle):
    """Dynamically weight Item Shops, Equipment/Mogshops, and Synthesis Shops based on
    logical sphere accessibility (region_tiers).

    When All Passes is enabled, shops stay at their vanilla inventory and synthesis recipes.
    """

    display_name = "Scale Shops"


class ShopSanity(DefaultOnToggle):
    """Randomize all Equipment Shops and Mogshops into one-time Archipelago multiworld checks
    with hybrid pricing scaled by classification (Filler, Useful, Progression) and region tier.

    Consumable-only shops (Potions, Phoenix Downs, Softs, Tents) and Synthesis shops remain normal.
    """

    display_name = "Shop Sanity"


class BossSanity(DefaultOnToggle):
    """Add one-time Archipelago location checks for defeating all reachable story bosses across Discs 1-4
    (including scripted-end encounters such as Beatrix Rounds 1-3 and Pandemonium Kuja).
    """

    display_name = "Boss Sanity"


class SuperbossChecks(Toggle):
    """Add one-time Archipelago location checks for optional bosses and superbosses
    (Zaghnol, Tantarian, Hades, Ozma, Quale, and the Treno Weapon Shop Beasts).
    """

    display_name = "Superboss Checks"


@dataclass
class FFIXOptions(PerGameCommonOptions):
    goal: Goal
    early_airship: EarlyAirship
    all_passes: AllPasses
    starting_gate_keys: StartingGateKeys
    starting_zone: StartingZone
    starting_level: StartingLevel
    starting_gil: StartingGil
    start_inventory: FFIXStartInventory
    randomize_items: RandomizeItems
    randomize_chests: RandomizeChests
    randomize_hidden_chests: RandomizeHiddenChests
    randomize_card_pickups: RandomizeCardPickups
    randomize_gil_rewards: RandomizeGilRewards
    card_sanity: CardSanity
    boosted_card_drops: BoostedCardDrops
    shop_sanity: ShopSanity
    boss_sanity: BossSanity
    superboss_checks: SuperbossChecks
    chocobo_side_quest: ChocoboSideQuest
    stellazzio_side_quest: StellazzioSideQuest
    coffee_side_quest: CoffeeSideQuest
    mognet_side_quest: MognetSideQuest
    jump_rope_side_quest: JumpRopeSideQuest
    hippaul_racing_side_quest: HippaulRacingSideQuest
    frog_catching_side_quest: FrogCatchingSideQuest
    frog_catching_multiplier: FrogCatchingMultiplier
    chocobo_points_multiplier: ChocoboPointsMultiplier
    stiltzkin_side_quest: StiltzkinSideQuest
    excalibur_side_quest: ExcaliburSideQuest
    rank_s_side_quest: RankSSideQuest
    excalibur_ii_side_quest: ExcaliburIISideQuest
    card_tournament_side_quest: CardTournamentSideQuest
    scale_enemies: ScaleEnemies
    scale_shops: ScaleShops
    world_map_boss_scaling: WorldMapBossScaling
    enemy_ability_scaling: EnemyAbilityScaling
    exp_multiplier: ExpMultiplier
    ap_multiplier: ApMultiplier
    gil_multiplier: GilMultiplier


FFIX_OPTION_GROUPS: list[OptionGroup] = [
    OptionGroup(
        "Progression & Goal",
        [
            Goal,
            EarlyAirship,
            AllPasses,
            StartingGateKeys,
            StartingZone,
        ],
    ),
    OptionGroup(
        "Randomization & Sanity",
        [
            RandomizeItems,
            RandomizeChests,
            RandomizeHiddenChests,
            RandomizeCardPickups,
            RandomizeGilRewards,
            CardSanity,
            BoostedCardDrops,
            ShopSanity,
            BossSanity,
            SuperbossChecks,
        ],
    ),
    OptionGroup(
        "Side Quests",
        [
            ChocoboSideQuest,
            StellazzioSideQuest,
            CoffeeSideQuest,
            MognetSideQuest,
            JumpRopeSideQuest,
            HippaulRacingSideQuest,
            FrogCatchingSideQuest,
            FrogCatchingMultiplier,
            ChocoboPointsMultiplier,
            StiltzkinSideQuest,
            ExcaliburSideQuest,
            RankSSideQuest,
            ExcaliburIISideQuest,
            CardTournamentSideQuest,
        ],
        start_collapsed=True,
    ),
    OptionGroup(
        "Scaling & Party",
        [
            StartingLevel,
            StartingGil,
            FFIXStartInventory,
            ScaleEnemies,
            ScaleShops,
            WorldMapBossScaling,
            EnemyAbilityScaling,
            ExpMultiplier,
            ApMultiplier,
            GilMultiplier,
        ],
    ),
]


FFIX_OPTION_PRESETS: dict[str, dict[str, Any]] = {
    "Standard": {
        "goal": "defeat_necron",
        "early_airship": False,
        "all_passes": False,
        "starting_zone": "mist_continent",
        "shop_sanity": True,
        "boss_sanity": True,
        "superboss_checks": False,
        "scale_enemies": True,
        "scale_shops": True,
    },
    "Quick": {
        "goal": "defeat_necron",
        "early_airship": True,
        "all_passes": True,
        "starting_zone": "random",
        "shop_sanity": False,
        "boss_sanity": True,
        "superboss_checks": False,
        "exp_multiplier": 5,
        "ap_multiplier": 5,
    },
    "Completionist": {
        "goal": "defeat_necron",
        "early_airship": False,
        "all_passes": False,
        "randomize_items": True,
        "randomize_chests": True,
        "randomize_hidden_chests": True,
        "randomize_card_pickups": True,
        "randomize_gil_rewards": True,
        "shop_sanity": True,
        "boss_sanity": True,
        "superboss_checks": True,
        "chocobo_side_quest": True,
        "stellazzio_side_quest": True,
        "coffee_side_quest": True,
        "mognet_side_quest": True,
        "jump_rope_side_quest": True,
        "hippaul_racing_side_quest": True,
        "frog_catching_side_quest": True,
        "stiltzkin_side_quest": True,
        "excalibur_side_quest": True,
        "rank_s_side_quest": True,
        "excalibur_ii_side_quest": True,
        "card_tournament_side_quest": True,
    },
}
