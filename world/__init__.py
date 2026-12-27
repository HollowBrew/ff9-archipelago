from __future__ import annotations

import random
from typing import Any

from ._compat import Item, Location, LocationProgressType, OptionError, Tutorial, WebWorld, World

try:
    from worlds.LauncherComponents import Component, Type, components, launch_subprocess

    def launch_client(*args):
        from .client import launch
        launch_subprocess(launch, name="FF9Client", args=args)

    components.append(Component(
        "Final Fantasy IX Client",
        func=launch_client,
        component_type=Type.CLIENT,
        game_name="Final Fantasy IX",
        supports_uri=True,
        description="Archipelago Client for Final Fantasy IX (Steam PC Memoria Engine)",
    ))
except ImportError:
    pass

from .items import (
    item_table, FFIXItemData, ITEM_BASE_ID, ItemClassification,
    EQUIPMENT_GAME_ID_MAX, EARLY_SYNTH_INGREDIENT_GAME_IDS, GIL_PACK_ITEMS,
)
from .locations import location_table, FFIXLocationData, LOCATION_BASE_ID
from .options import FFIXOptions, FFIX_OPTION_GROUPS, FFIX_OPTION_PRESETS
from .regions import create_regions, Region, Entrance
from .rules import set_rules
from .scaling import collect_state_items, compute_region_accessibility as _compute_region_accessibility


class FFIXItem(Item):
    game: str = "Final Fantasy IX"


class FFIXLocation(Location):
    game: str = "Final Fantasy IX"


_CHOCOBO_SANCTUARY_PREFIXES = (
    "Chocobo\u2019s Forest", "Chocobo's Forest",
    "Chocobo\u2019s Lagoon", "Chocobo's Lagoon",
    "Chocobo\u2019s Air Garden", "Chocobo's Air Garden",
    "Chocobo\u2019s Paradise", "Chocobo's Paradise",
)

_STELLAZZIO_QUEST_LOCATIONS = (
    "Queen’s House (Map 911)",
    "Queen's House (Map 911)",
    "Quan’s/Cave (Map 1950) - Region7 [7] (Ophiuchus)",
    "Quan's/Cave (Map 1950) - Region7 [7] (Ophiuchus)",
)

_COFFEE_SIDE_QUEST_LOCATION = "Mountain/Shack (Map 457) - Morrid [4] (Mini-Prima Vista)"

_MOGNET_ITEMS = {
    "Kupo Nut",
    "Superslick",
}

# The 6 reachable Disc 4 Mognet Central letter-relay Kupo Nut deliveries (ScenarioCounter >= 11100).
# All other 53 copy-pasted Moogle "(Kupo Nut)" entries are unreachable/dead scripts and are omitted.
_MOGNET_RELAY_KUPO_NUT_LOCATIONS = {
    "Burmecia/Vault (Map 764) - Moogle Male [4] (Kupo Nut)",
    "Mage Village/Water Mil (Map 3057) - Moogle Male [4] (Kupo Nut)",
    "I. Castle/Small Room (Map 2504) - Moogle Male [15] (Kupo Nut)",
    "Marsh/Thicket (Map 662) - Moogle Male [6] (Kupo Nut)",
    "Daguerreo/Right Hall (Map 2801) - Moogle Male [19] (Kupo Nut)",
    "Alexandria/Steeple (Map 2456) - Moogle Male [7] (Kupo Nut)",
}

_MOGNET_QUEST_LOCATIONS = (
    "(Kupo Nut)",
    "Gizamaluke/Cavern (Map 706) - Moogle Male [8]",
    "Alexandria/Mini-Theate (Map 2457) - Ruby [3] (Superslick)",
    "Mognet Central (Map 3100)",
)

_FILLER_ITEM_NAMES = (
    "Potion", "Hi-Potion", "Ether", "Phoenix Down", "Echo Screen",
    "Soft", "Eye Drops", "Antidote", "Magic Tag", "Remedy",
    "Gysahl Greens", "Tent", "Ore",
)


def _is_dead_kupo_nut_location(loc_name: str) -> bool:
    """Returns True for the 53 non-relay Moogle/ATE (Kupo Nut) checks that are permanently omitted."""
    return "(Kupo Nut)" in loc_name and loc_name not in _MOGNET_RELAY_KUPO_NUT_LOCATIONS


def _is_active_mognet_quest_location(loc_name: str) -> bool:
    """Returns True for the 15 completable Mognet Side Quest checks governed by mognet_side_quest."""
    return (
        loc_name in _MOGNET_RELAY_KUPO_NUT_LOCATIONS
        or "Gizamaluke/Cavern (Map 706) - Moogle Male [8]" in loc_name
        or "Alexandria/Mini-Theate (Map 2457) - Ruby [3] (Superslick)" in loc_name
        or "Mognet Central (Map 3100)" in loc_name
    )


# Hilda Garde 3 becomes permanently replaced once the player receives 2x Progressive Airship (Invincible).
# Permanently omitted from generation so progression items and trackers never reference missable checks.
_HILDA_GARDE_3_PREFIX = "Hilda Garde 3/"

# Disc 1 Festival of the Hunt rewards (L. Castle/Royal Cham. Map 600 - Main [0]):
# 4 mutually-exclusive/missable outcomes depending on who wins the hunt; permanently omitted.
_FESTIVAL_HUNT_PREFIX = "L. Castle/Royal Cham. (Map 600) - Main [0]"

# Lindblum Hideout Zenero/Benero Protect Ring side quest chest (Map 2112 ChestA [10]):
# Requires 9 separate ScenarioCounter-advancing visits in vanilla and is permanently omitted.
_PROTECT_RING_SIDE_QUEST_LOCATION = "Lindblum/Hideout (Map 2112) - ChestA [10] (Protect Ring)"

# Optional sidequest / minigame checks (all default OFF -> excluded from progression and filled with filler):
_JUMP_ROPE_PREFIX = "Alexandria/Square (Map 103) - Alexandrian GirlB [8]"
_HIPPAUL_RACING_PREFIX = "Alexandria/Main Street (Map 1850) - Hippolady [7]"
_FROG_CATCHING_PREFIX = "Marsh/Pond (Map 656) - Main [0]"
_STILTZKIN_MARKER = " - Stiltzkin ["
_EXCALIBUR_SIDE_QUEST_LOCATION = "Daguerreo/2nd Floor (Map 2803) - GrandpaC [23] (Excalibur)"
_RANK_S_SIDE_QUEST_LOCATION = "Daguerreo/Entrance (Map 2800) - Main [0] (Rank S Medal)"
_EXCALIBUR_II_SIDE_QUEST_LOCATION = "Memoria/Gate to Space (Map 2919) - Code3 [3] (Excalibur II)"
_CARD_TOURNAMENT_LOCATION = "Treno/Card Stadium (Map 1903) - Main [0] (Rebirth Ring)"

# Treno Weapon Shop beast fight prize drops (governed by superboss_checks, default OFF):
_TRENO_WEAPON_SHOP_BEAST_LOCATIONS = {
    "Treno/Knight\u2019s House (Map 910) - Main [0] (Item_557)",
    "Treno/Knight\u2019s House (Map 1910) - Main [0] (15000 Gil)",
    "Treno/Knight\u2019s House (Map 1916) - Main [0] (Running Shoes)",
    "Treno/Knight\u2019s House (Map 1917) - Main [0] (Circlet)",
}

# Doctor Tot's Disc 3 "< 5 cards" handout is permanently missable once holding >= 5 cards; permanently omitted.
_DOCTOR_TOT_MISSABLE_CARDS_PREFIX = "Treno/Tot Residence (Map 1914) - Doctor Tot [6]"

# Prima Vista/Cargo Room (Map 51) Code8 (Potion) and Code9 (47 Gil) are unreachable from Alexandria Disc 1; omitted.
_PRIMA_VISTA_CARGO_ROOM_PREFIX = "Prima Vista/Cargo Room (Map 51)"


def _is_permanently_omitted_location(loc_name: str) -> bool:
    """Returns True for permanently unreachable or missable checks that are never generated."""
    return (
        _HILDA_GARDE_3_PREFIX in loc_name
        or _FESTIVAL_HUNT_PREFIX in loc_name
        or _DOCTOR_TOT_MISSABLE_CARDS_PREFIX in loc_name
        or _PRIMA_VISTA_CARGO_ROOM_PREFIX in loc_name
        or loc_name == _PROTECT_RING_SIDE_QUEST_LOCATION
        or _is_dead_kupo_nut_location(loc_name)
    )


_TOWN_AND_DUNGEON_PASSES = {
    "Protection Bell", "Gizamaluke Bell", "Continental Gate Key", "Gulug Stone",
    "Progressive Alexandria Pass", "Evil Forest Pass",
    "Progressive Lindblum Pass", "Progressive Dali Pass", "Conde Petie Pass", "Progressive Black Mage Pass",
    "Madain Sari Pass", "Iifa Tree Spores", "Desert Palace Key",
    "Esto Gaza Pass", "Ipsen Mirror", "Daguerreo Token", "Progressive Treno Crest", "Shimmering Pearl",
    "Earth Mirror", "Fire Mirror", "Water Mirror", "Wind Mirror",
}

_PROGRESSIVE_PASS_COPIES = {
    "Progressive Alexandria Pass": 4,
    "Progressive Lindblum Pass": 3,
    "Progressive Dali Pass": 2,
    "Progressive Treno Crest": 2,
    "Progressive Black Mage Pass": 2,
}

# Prioritized gate-key pools for starting_gate_keys, favoring keys usable immediately on foot
# from each starting_zone without disabling dungeon/shop scaling (unlike all_passes).
_STARTING_ZONE_PRIMARY_KEYS: dict[int, tuple[str, ...]] = {
    0: ("Progressive Lindblum Pass", "Gizamaluke Bell", "Continental Gate Key"),
    1: ("Conde Petie Pass", "Progressive Black Mage Pass"),
    2: ("Gulug Stone",),
    3: ("Esto Gaza Pass",),
    4: ("Progressive Lindblum Pass", "Conde Petie Pass", "Esto Gaza Pass", "Progressive Black Mage Pass", "Gizamaluke Bell"),
}

_STARTING_ZONE_SECONDARY_KEYS: dict[int, tuple[str, ...]] = {
    0: ("Protection Bell", "Wind Mirror", "Progressive Alexandria Pass", "Progressive Dali Pass", "Progressive Treno Crest", "Evil Forest Pass", "Water Mirror"),
    1: ("Madain Sari Pass", "Iifa Tree Spores", "Desert Palace Key", "Earth Mirror"),
    2: ("Ipsen Mirror", "Progressive Lindblum Pass", "Conde Petie Pass", "Gizamaluke Bell"),
    3: ("Fire Mirror", "Progressive Lindblum Pass", "Conde Petie Pass", "Gizamaluke Bell"),
    4: ("Continental Gate Key", "Protection Bell", "Progressive Alexandria Pass", "Progressive Dali Pass", "Progressive Treno Crest"),
}

# Excludes Shimmering Pearl so Terra's endgame key is never granted by starting_gate_keys.
_STARTING_GATE_KEY_FALLBACK_POOL: tuple[str, ...] = tuple(
    sorted(name for name in _TOWN_AND_DUNGEON_PASSES if name != "Shimmering Pearl")
)

_MULTI_ERA_TOWN_GROUPS = {
    "Alexandria": (
        "Alexandria (Disc 1)",
        "Alexandria (Disc 2)",
        "Alexandria (Disc 3)",
        "Alexandria (Disc 4)",
    ),
    "Lindblum": (
        "Lindblum (Disc 1)",
        "Lindblum (Disc 2)",
        "Lindblum (Disc 4)",
    ),
    "Dali": (
        "Dali (Disc 1)",
        "Dali (Disc 4)",
    ),
    "Treno": (
        "Treno (Disc 2)",
        "Treno (Disc 3)",
    ),
    "Black Mage Village": (
        "Black Mage Village (Disc 2)",
        "Black Mage Village (Disc 4)",
    ),
}

_REGION_TO_TOWN_GROUP: dict[str, str] = {
    era_region: town_name
    for town_name, era_regions in _MULTI_ERA_TOWN_GROUPS.items()
    for era_region in era_regions
}


def _build_location_name_groups() -> dict[str, set[str]]:
    """Builds location_name_groups for WebHost hints, exclude_locations, and trackers."""
    groups: dict[str, set[str]] = {
        "Story Bosses": set(),
        "Superbosses": set(),
        "Shops": set(),
        "Cards": set(),
        "Chocographs": set(),
        "Dead Peppers": set(),
    }
    for loc_name, loc_data in location_table.items():
        if loc_data.code is None or _is_permanently_omitted_location(loc_name):
            continue
        groups.setdefault(loc_data.region, set()).add(loc_name)
        town_group = _REGION_TO_TOWN_GROUP.get(loc_data.region)
        if town_group is not None:
            groups.setdefault(town_group, set()).add(loc_name)
        if loc_data.item_type == "bosses":
            groups["Story Bosses"].add(loc_name)
        elif loc_data.item_type == "superbosses":
            groups["Superbosses"].add(loc_name)
        elif loc_data.item_type == "shops":
            groups["Shops"].add(loc_name)
        elif loc_data.item_type == "card_sanity":
            groups["Cards"].add(loc_name)
        elif loc_data.item_type == "chocographs":
            groups["Chocographs"].add(loc_name)
        elif loc_data.item_type == "dead_peppers":
            groups["Dead Peppers"].add(loc_name)
    return groups


class FFIXWebWorld(WebWorld):
    """WebHost metadata, documentation, option groups, and presets for Final Fantasy IX."""

    theme = "stone"
    rich_text_options_doc = True
    # Add GitHub Issues URL once published.
    bug_report_page = None
    tutorials = [
        Tutorial(
            "Multiworld Setup Guide",
            "A guide to setting up Final Fantasy IX (Memoria) for Archipelago.",
            "English",
            "setup_en.md",
            "setup/en",
            ["Hollow"],
        )
    ]
    option_groups = FFIX_OPTION_GROUPS
    options_presets = FFIX_OPTION_PRESETS


class FFIXWorld(World):
    """
    Final Fantasy IX (PC / Steam via Memoria Engine) multiworld randomizer.
    Shuffles weapons, armor, items, and story key progression across Gaia and Terra.
    """

    game: str = "Final Fantasy IX"
    web: FFIXWebWorld = FFIXWebWorld()
    options_dataclass = FFIXOptions
    options: FFIXOptions

    topology_present: bool = True

    item_name_to_id: dict[str, int] = {
        name: data.code for name, data in item_table.items() if data.code is not None
    }

    location_name_to_id: dict[str, int] = {
        name: data.code for name, data in location_table.items() if data.code is not None
    }

    item_name_groups: dict[str, set[str]] = {
        "Key Items": {
            "Progressive Chocobo", "Progressive Chocograph", "Progressive Airship", "Progressive Alexandria Pass",
            "Progressive Lindblum Pass", "Progressive Dali Pass", "Progressive Treno Crest",
            "Progressive Black Mage Pass", "Blue Narciss",
            "Protection Bell", "Gizamaluke Bell", "Continental Gate Key", "Gulug Stone", "Mayor's Key", "Shimmering Pearl",
            "Earth Mirror", "Fire Mirror", "Water Mirror", "Wind Mirror",
        },
        "Stellazzio Coins": {
            "Progressive Stellazzio",
        },
        "Rare Coffees": {
            "Progressive Rare Coffee",
        },
        "Mognet Items": {
            "Kupo Nut", "Superslick",
        },
        "Weapons": {
            name for name, data in item_table.items()
            if data.code is not None and 0 <= data.game_id <= 87
        },
        "Armor": {
            name for name, data in item_table.items()
            if data.code is not None and 88 <= data.game_id <= 191
        },
        "Accessories": {
            name for name, data in item_table.items()
            if data.code is not None and 192 <= data.game_id <= EQUIPMENT_GAME_ID_MAX
        },
        "Gil Packs": set(GIL_PACK_ITEMS.keys()),
        "Consumables": {
            "Potion", "Hi-Potion", "Ether", "Elixir", "Phoenix Down",
            "Eye Drops", "Antidote", "Soft", "Tent", "Phoenix Pinion",
        },
    }

    location_name_groups: dict[str, set[str]] = _build_location_name_groups()

    def __init__(self, multiworld, player: int):
        super().__init__(multiworld, player)
        self._regions_dict: dict[str, Region] = {}
        self._precollected_items: list[Item] = []
        self._generated_itempool: list[Item] = []
        self._early_items_applied: bool = False

    def get_filler_item_name(self) -> str:
        """Returns a random valid consumable filler item name."""
        rng = getattr(self, "random", None) or random.Random(0)
        return rng.choice(_FILLER_ITEM_NAMES)

    def create_item(self, name: str) -> Item:
        """Instantiates an FFIXItem from the static item_table by name."""
        data = item_table[name]
        classification = data.classification
        options = getattr(self, "options", None)
        if name == "Progressive Stellazzio" and not bool(getattr(getattr(options, "stellazzio_side_quest", None), "value", 0)):
            classification = ItemClassification.filler
        elif name == "Progressive Rare Coffee" and not bool(getattr(getattr(options, "coffee_side_quest", None), "value", 0)):
            classification = ItemClassification.filler
        elif name in _MOGNET_ITEMS and not bool(getattr(getattr(options, "mognet_side_quest", None), "value", 0)):
            classification = ItemClassification.filler
        elif name == "Progressive Chocograph" and not bool(getattr(getattr(options, "chocobo_side_quest", None), "value", 0)):
            classification = ItemClassification.filler
        return FFIXItem(name, classification, data.code, self.player)

    def _get_excluded_location_names(self) -> set[str]:
        """Resolves Archipelago's built-in exclude_locations option (expanding location_name_groups)."""
        raw_excluded = getattr(getattr(self.options, "exclude_locations", None), "value", None)
        if not raw_excluded:
            return set()
        resolved: set[str] = set()
        for entry in raw_excluded:
            group = self.location_name_groups.get(entry)
            if group:
                resolved.update(group)
            else:
                resolved.add(entry)
        return resolved

    def _get_enabled_location_types(self) -> set[str]:
        """Returns the set of location item_type categories enabled by current world options."""
        enabled_types: set[str] = {"important_key_items"}
        if getattr(getattr(self.options, "randomize_items", None), "value", 1):
            enabled_types.add("items")
        if getattr(getattr(self.options, "randomize_chests", None), "value", 1):
            enabled_types.add("chests")
        if getattr(getattr(self.options, "randomize_hidden_chests", None), "value", 0):
            enabled_types.add("hidden_chests")
        if getattr(getattr(self.options, "randomize_card_pickups", None), "value", 0):
            enabled_types.add("cards")
        if getattr(getattr(self.options, "randomize_gil_rewards", None), "value", 0):
            enabled_types.add("gil_rewards")
        if getattr(getattr(self.options, "card_sanity", None), "value", 0):
            enabled_types.add("card_sanity")
        if getattr(getattr(self.options, "shop_sanity", None), "value", 1):
            enabled_types.add("shops")
        if getattr(getattr(self.options, "boss_sanity", None), "value", 1):
            enabled_types.add("bosses")
        if getattr(getattr(self.options, "superboss_checks", None), "value", 0):
            enabled_types.add("superbosses")
        if getattr(getattr(self.options, "chocobo_side_quest", None), "value", 0):
            enabled_types.add("chocographs")
            enabled_types.add("dead_peppers")
        return enabled_types

    def _is_location_disabled_by_options(
        self,
        loc_name: str,
        loc_item_type: str,
    ) -> bool:
        """Returns True if a coded side-quest/superboss drop location is disabled by current options."""
        chocobo_side_quest = bool(getattr(getattr(self.options, "chocobo_side_quest", None), "value", 0))
        stellazzio_side_quest = bool(getattr(getattr(self.options, "stellazzio_side_quest", None), "value", 0))
        coffee_side_quest = bool(getattr(getattr(self.options, "coffee_side_quest", None), "value", 0))
        mognet_side_quest = bool(getattr(getattr(self.options, "mognet_side_quest", None), "value", 0))
        jump_rope_side_quest = bool(getattr(getattr(self.options, "jump_rope_side_quest", None), "value", 0))
        hippaul_racing_side_quest = bool(getattr(getattr(self.options, "hippaul_racing_side_quest", None), "value", 0))
        frog_catching_side_quest = bool(getattr(getattr(self.options, "frog_catching_side_quest", None), "value", 0))
        stiltzkin_side_quest = bool(getattr(getattr(self.options, "stiltzkin_side_quest", None), "value", 0))
        excalibur_side_quest = bool(getattr(getattr(self.options, "excalibur_side_quest", None), "value", 0))
        rank_s_side_quest = bool(getattr(getattr(self.options, "rank_s_side_quest", None), "value", 0))
        excalibur_ii_side_quest = bool(getattr(getattr(self.options, "excalibur_ii_side_quest", None), "value", 0))
        card_tournament_side_quest = bool(getattr(getattr(self.options, "card_tournament_side_quest", None), "value", 0))
        superboss_checks = bool(getattr(getattr(self.options, "superboss_checks", None), "value", 0))

        if not chocobo_side_quest and loc_item_type != "superbosses" and any(p in loc_name for p in _CHOCOBO_SANCTUARY_PREFIXES):
            return True
        if not stellazzio_side_quest and any(p in loc_name for p in _STELLAZZIO_QUEST_LOCATIONS):
            return True
        if not coffee_side_quest and loc_name == _COFFEE_SIDE_QUEST_LOCATION:
            return True
        if not mognet_side_quest and _is_active_mognet_quest_location(loc_name):
            return True
        if not jump_rope_side_quest and _JUMP_ROPE_PREFIX in loc_name:
            return True
        if not hippaul_racing_side_quest and _HIPPAUL_RACING_PREFIX in loc_name:
            return True
        if not frog_catching_side_quest and _FROG_CATCHING_PREFIX in loc_name:
            return True
        if not stiltzkin_side_quest and _STILTZKIN_MARKER in loc_name:
            return True
        if not excalibur_side_quest and loc_name == _EXCALIBUR_SIDE_QUEST_LOCATION:
            return True
        if not rank_s_side_quest and loc_name == _RANK_S_SIDE_QUEST_LOCATION:
            return True
        if not excalibur_ii_side_quest and loc_name == _EXCALIBUR_II_SIDE_QUEST_LOCATION:
            return True
        if not card_tournament_side_quest and loc_name == _CARD_TOURNAMENT_LOCATION:
            return True
        if not superboss_checks and loc_name in _TRENO_WEAPON_SHOP_BEAST_LOCATIONS:
            return True
        return False

    def _select_starting_gate_keys(self) -> list[str]:
        """Selects distinct zone-appropriate gate keys to precollect for starting_gate_keys."""
        all_passes = bool(getattr(getattr(self.options, "all_passes", None), "value", 0))
        if all_passes:
            return []

        raw_count = int(getattr(getattr(self.options, "starting_gate_keys", None), "value", 0))
        count = max(0, min(len(_STARTING_GATE_KEY_FALLBACK_POOL), raw_count))
        if count <= 0:
            return []

        starting_zone_val = int(getattr(getattr(self.options, "starting_zone", None), "value", 0))
        rng = getattr(self, "random", None) or getattr(self.multiworld, "random", None) or random.Random(0)

        selected: list[str] = []
        selected_set: set[str] = set()

        def _draw_from(pool: tuple[str, ...]) -> None:
            if len(selected) >= count:
                return
            candidates = [name for name in pool if name not in selected_set]
            rng.shuffle(candidates)
            for name in candidates:
                if len(selected) >= count:
                    break
                selected.append(name)
                selected_set.add(name)

        _draw_from(_STARTING_ZONE_PRIMARY_KEYS.get(starting_zone_val, ()))
        _draw_from(_STARTING_ZONE_SECONDARY_KEYS.get(starting_zone_val, ()))
        _draw_from(_STARTING_GATE_KEY_FALLBACK_POOL)
        return selected

    def _count_required_progression_items(self) -> int:
        """Counts how many progression items are required in the itempool for current options."""
        chocobo_side_quest = bool(getattr(getattr(self.options, "chocobo_side_quest", None), "value", 0))
        stellazzio_side_quest = bool(getattr(getattr(self.options, "stellazzio_side_quest", None), "value", 0))
        coffee_side_quest = bool(getattr(getattr(self.options, "coffee_side_quest", None), "value", 0))
        mognet_side_quest = bool(getattr(getattr(self.options, "mognet_side_quest", None), "value", 0))
        all_passes = bool(getattr(getattr(self.options, "all_passes", None), "value", 0))
        starting_gate_keys = max(0, min(len(_STARTING_GATE_KEY_FALLBACK_POOL), int(getattr(getattr(self.options, "starting_gate_keys", None), "value", 0))))

        count = 0
        for name, data in item_table.items():
            if data.code is not None and ItemClassification.progression in data.classification:
                if not chocobo_side_quest and name == "Progressive Chocograph":
                    continue
                if not stellazzio_side_quest and name == "Progressive Stellazzio":
                    continue
                if not coffee_side_quest and name == "Progressive Rare Coffee":
                    continue
                if not mognet_side_quest and name in _MOGNET_ITEMS:
                    continue
                if all_passes and name in _TOWN_AND_DUNGEON_PASSES:
                    continue
                if name == "Progressive Chocobo":
                    count += 5
                elif name == "Progressive Chocograph":
                    count += 24
                elif name == "Progressive Stellazzio":
                    count += 13
                elif name == "Progressive Rare Coffee":
                    count += 3
                elif name == "Progressive Airship":
                    count += 2
                elif name == "Kupo Nut":
                    count += 6
                else:
                    count += _PROGRESSIVE_PASS_COPIES.get(name, 1)
        if not all_passes and starting_gate_keys > 0:
            count = max(0, count - min(starting_gate_keys, len(_STARTING_GATE_KEY_FALLBACK_POOL)))
        return count

    def _apply_early_items(self) -> None:
        """Registers early-sphere vehicle hints (idempotent across generate_early and standalone create_items)."""
        if self._early_items_applied:
            return
        self._early_items_applied = True

        # For non-Mist starting zones (which only have Starting Inventory in Sphere 1),
        # keep an escape vehicle in local Sphere 1 so generation cannot stall across worlds.
        starting_zone_val = int(getattr(getattr(self.options, "starting_zone", None), "value", 0))
        if starting_zone_val != 0:
            escape_item = "Progressive Airship" if starting_zone_val == 2 else "Blue Narciss"
            if hasattr(self.multiworld, "local_early_items"):
                self.multiworld.local_early_items[self.player][escape_item] = 1
            elif hasattr(self.multiworld, "early_items"):
                self.multiworld.early_items[self.player][escape_item] = 1

        if getattr(getattr(self.options, "early_airship", None), "value", 0) and hasattr(self.multiworld, "early_items"):
            self.multiworld.early_items[self.player]["Progressive Airship"] = 1

    def generate_early(self) -> None:
        """Validates option combinations before region/item creation and registers early-item hints."""
        starting_zone_val = int(getattr(getattr(self.options, "starting_zone", None), "value", 0))
        enabled_types = self._get_enabled_location_types()
        excluded_names = self._get_excluded_location_names()
        card_sanity = bool(getattr(getattr(self.options, "card_sanity", None), "value", 0))

        if card_sanity and "cards" in enabled_types:
            raise OptionError(
                "Final Fantasy IX: 'card_sanity' cannot be combined with 'randomize_card_pickups'. "
                "Disable 'randomize_card_pickups' to use Card Sanity."
            )

        if starting_zone_val != 0 and "items" not in enabled_types:
            raise OptionError(
                "Final Fantasy IX: Non-Mist starting zones require 'randomize_items' to be enabled "
                "so Sphere 1 Starting Inventory checks are available."
            )

        non_excluded_count = 0
        for loc_name, loc_data in location_table.items():
            if loc_data.code is None or loc_data.item_type not in enabled_types:
                continue
            if _is_permanently_omitted_location(loc_name):
                continue
            if self._is_location_disabled_by_options(loc_name, loc_data.item_type):
                continue
            if loc_name not in excluded_names:
                non_excluded_count += 1

        required_prog = self._count_required_progression_items()
        if non_excluded_count < required_prog:
            raise OptionError(
                f"Final Fantasy IX: Only {non_excluded_count} non-excluded locations are enabled, "
                f"which is fewer than the {required_prog} required progression items. "
                "Enable more location categories or reduce 'exclude_locations'."
            )

        self._apply_early_items()

    def create_regions(self) -> None:
        """Builds the Gaia/Terra region graph, populates enabled check locations, and locks Victory."""
        self._regions_dict = create_regions(self)

        enabled_types = self._get_enabled_location_types()

        # Place enabled locations in their respective regions (omitting dead/missable and disabled side-quest checks)
        for loc_name, loc_data in location_table.items():
            loc_item_type = getattr(loc_data, "item_type", "items")
            if loc_data.code is not None:
                if (
                    loc_item_type not in enabled_types
                    or _is_permanently_omitted_location(loc_name)
                    or self._is_location_disabled_by_options(loc_name, loc_item_type)
                ):
                    continue

            region = self._regions_dict[loc_data.region]
            location = FFIXLocation(self.player, loc_name, loc_data.code, region)
            region.locations.append(location)

        # Register all regions in multiworld
        if hasattr(self.multiworld, "regions"):
            self.multiworld.regions.extend(self._regions_dict.values())

        # Place locked victory item in the goal location
        victory_loc = self.get_location("Crystal World - Defeat Necron")
        victory_item = self.create_item("Victory")
        victory_loc.place_locked_item(victory_item)

    def set_rules(self) -> None:
        """Applies entrance, vehicle, and victory access rules to the world graph."""
        set_rules(self)

    def create_items(self) -> None:
        """Builds the randomized item pool matching open locations without pre-filling excluded checks."""
        self._apply_early_items()

        itempool: list[Item] = []

        chocobo_side_quest = bool(getattr(getattr(self.options, "chocobo_side_quest", None), "value", 0))
        stellazzio_side_quest = bool(getattr(getattr(self.options, "stellazzio_side_quest", None), "value", 0))
        coffee_side_quest = bool(getattr(getattr(self.options, "coffee_side_quest", None), "value", 0))
        mognet_side_quest = bool(getattr(getattr(self.options, "mognet_side_quest", None), "value", 0))
        all_passes = bool(getattr(getattr(self.options, "all_passes", None), "value", 0))
        self._precollected_items = []

        open_locations = [
            loc for region in self._regions_dict.values()
            for loc in region.locations
            if loc.item is None
        ]
        total_slots = len(open_locations)
        excluded_names = self._get_excluded_location_names()
        non_excluded_slots = sum(
            1 for loc in open_locations
            if getattr(loc, "progress_type", LocationProgressType.DEFAULT) != LocationProgressType.EXCLUDED
            and loc.name not in excluded_names
        )
        shop_open_slots = sum(
            1 for loc in open_locations
            if getattr(location_table.get(loc.name), "item_type", "") == "shops"
        )
        non_shop_open_slots = total_slots - shop_open_slots

        # 1. Add all Progression Key Items (or precollect town/dungeon passes if all_passes / starting_gate_keys is enabled)
        selected_starting_keys = self._select_starting_gate_keys()
        precollected_gate_keys = set(selected_starting_keys)
        for key_name in selected_starting_keys:
            pre_item = self.create_item(key_name)
            self._precollected_items.append(pre_item)
            if hasattr(self.multiworld, "push_precollected"):
                self.multiworld.push_precollected(pre_item)

        for name, data in item_table.items():
            if data.code is not None and ItemClassification.progression in data.classification:
                if not chocobo_side_quest and name == "Progressive Chocograph":
                    continue
                if not stellazzio_side_quest and name == "Progressive Stellazzio":
                    continue
                if not coffee_side_quest and name == "Progressive Rare Coffee":
                    continue
                if not mognet_side_quest and name in _MOGNET_ITEMS:
                    continue
                if all_passes and name in _TOWN_AND_DUNGEON_PASSES:
                    copies = _PROGRESSIVE_PASS_COPIES.get(name, 1)
                    for _ in range(copies):
                        pre_item = self.create_item(name)
                        self._precollected_items.append(pre_item)
                        if hasattr(self.multiworld, "push_precollected"):
                            self.multiworld.push_precollected(pre_item)
                    continue
                if name == "Progressive Chocobo":
                    copies = 5
                elif name == "Progressive Chocograph":
                    copies = 24
                elif name == "Progressive Stellazzio":
                    copies = 13
                elif name == "Progressive Rare Coffee":
                    copies = 3
                elif name == "Progressive Airship":
                    copies = 2
                elif name == "Kupo Nut":
                    copies = 6
                else:
                    copies = _PROGRESSIVE_PASS_COPIES.get(name, 1)
                if name in precollected_gate_keys:
                    copies = max(0, copies - 1)
                for _ in range(copies):
                    itempool.append(self.create_item(name))

        prog_count = len(itempool)
        if prog_count > non_excluded_slots:
            raise OptionError(
                f"Final Fantasy IX: {prog_count} progression items exceed {non_excluded_slots} non-excluded locations."
            )

        # 2. Add Non-Equipment Useful Items and the FF9 Equipment Catalog,
        #    ensuring total (progression + useful) items never exceed non_excluded_slots.
        non_equip_useful_names = [
            name for name, data in item_table.items()
            if data.code is not None
            and ItemClassification.useful in data.classification
            and data.game_id > EQUIPMENT_GAME_ID_MAX
        ]
        equipment_names = [
            name for name, data in item_table.items()
            if data.code is not None and 0 <= data.game_id <= EQUIPMENT_GAME_ID_MAX
        ]
        useful_equipment_names = [
            name for name in equipment_names
            if ItemClassification.useful in item_table[name].classification
        ]
        filler_equipment_names = [
            name for name in equipment_names
            if ItemClassification.useful not in item_table[name].classification
        ]

        rng = getattr(self, "random", None) or getattr(self.multiworld, "random", None) or random.Random(0)
        remaining_after_prog = max(0, total_slots - prog_count)
        # Preserve a baseline consumable/Gil filler reserve when slots are tight (e.g. shop_sanity=0)
        # so gems, bonus characters, and consumables are never truncated off the end.
        min_filler_reserve = (
            min(remaining_after_prog, max(16, int(remaining_after_prog * 0.15)))
            if remaining_after_prog > len(non_equip_useful_names) + 16
            else 0
        )

        # Useful items cannot be placed onto EXCLUDED locations, so cap useful items to non_excluded_slots.
        non_excluded_useful_cap = max(0, non_excluded_slots - prog_count)
        max_useful_budget = min(non_excluded_useful_cap, max(0, total_slots - prog_count - min_filler_reserve))

        added_useful = 0
        for name in non_equip_useful_names:
            if added_useful >= max_useful_budget:
                break
            itempool.append(self.create_item(name))
            added_useful += 1

        useful_equip_cap = max(0, max_useful_budget - added_useful)
        equip_budget = max(0, total_slots - len(itempool) - min_filler_reserve)

        if equip_budget >= len(equipment_names) and useful_equip_cap >= len(useful_equipment_names):
            for name in equipment_names:
                itempool.append(self.create_item(name))
        elif equip_budget > 0:
            # Sample deterministically while strictly respecting useful_equip_cap for EXCLUDED safety
            target_useful = min(
                len(useful_equipment_names),
                useful_equip_cap,
                max(0, round(equip_budget * len(useful_equipment_names) / float(len(equipment_names)))),
            )
            target_filler = min(len(filler_equipment_names), equip_budget - target_useful)
            # If filler equipment is exhausted, top up remaining budget from useful equipment (within cap)
            if target_useful + target_filler < equip_budget:
                extra_useful = min(
                    len(useful_equipment_names) - target_useful,
                    useful_equip_cap - target_useful,
                    equip_budget - (target_useful + target_filler),
                )
                target_useful += max(0, extra_useful)

            chosen_set = set(rng.sample(useful_equipment_names, target_useful))
            chosen_set.update(rng.sample(filler_equipment_names, target_filler))
            for name in equipment_names:
                if name in chosen_set:
                    itempool.append(self.create_item(name))

        # 3. Fill remaining spots with Gil packs (excluded from Shop Sanity slots) and consumables
        remaining_filler = max(0, total_slots - len(itempool))
        if shop_open_slots > 0:
            # Keep total Gil packs well below non-shop capacity so shop item_rule never causes FillError
            max_safe_gil = max(0, (non_shop_open_slots - prog_count) // 2)
            gil_count = min(60, remaining_filler // 4, max_safe_gil)
        else:
            gil_count = min(40, remaining_filler // 4)

        gil_cycle = (
            "500 Gil", "1,000 Gil", "500 Gil", "2,500 Gil",
            "1,000 Gil", "500 Gil", "1,000 Gil", "2,500 Gil",
            "500 Gil", "1,000 Gil", "2,500 Gil", "5,000 Gil",
        )
        for gil_idx in range(gil_count):
            itempool.append(self.create_item(gil_cycle[gil_idx % len(gil_cycle)]))

        # When shop_sanity=1 and the full equipment catalog fits, add a second copy of Band 0-1
        # equipment that serves as synthesis ingredients so players can synth without losing abilities.
        shop_sanity_enabled = bool(getattr(getattr(self.options, "shop_sanity", None), "value", 1))
        if shop_sanity_enabled and equip_budget >= len(equipment_names) and useful_equip_cap >= len(useful_equipment_names):
            for name in equipment_names:
                if len(itempool) >= total_slots:
                    break
                if item_table[name].game_id in EARLY_SYNTH_INGREDIENT_GAME_IDS:
                    itempool.append(self.create_item(name))

        if len(itempool) < total_slots:
            itempool.extend(self.create_filler() for _ in range(total_slots - len(itempool)))

        if hasattr(self.multiworld, "itempool"):
            self.multiworld.itempool.extend(itempool)

        self._generated_itempool = itempool

    def _collect_state_items(self, state: Any, items) -> bool:
        """Adds player-owned items from an iterable into an _AccessibilityState."""
        return collect_state_items(self.player, state, items)

    def compute_region_accessibility(self) -> tuple[dict[str, int], dict[str, float], dict[str, int]]:
        """
        Runs a full region-accessibility sphere sweep and unweighted graph BFS from 'Menu'
        to compute per-region sphere depths, normalized progression tiers [0.0, 1.0],
        and target scaling levels [1, 99].
        """
        return _compute_region_accessibility(self)

    def fill_slot_data(self) -> dict[str, Any]:
        """Transmits world options and scaling metadata needed by the C# client and trackers."""
        slot_data = self.options.as_dict(
            "goal",
            "all_passes",
            "starting_gate_keys",
            "chocobo_side_quest",
            "stellazzio_side_quest",
            "coffee_side_quest",
            "mognet_side_quest",
            "jump_rope_side_quest",
            "hippaul_racing_side_quest",
            "frog_catching_side_quest",
            "stiltzkin_side_quest",
            "excalibur_side_quest",
            "rank_s_side_quest",
            "excalibur_ii_side_quest",
            "card_tournament_side_quest",
            "randomize_items",
            "randomize_chests",
            "randomize_hidden_chests",
            "randomize_card_pickups",
            "randomize_gil_rewards",
            "card_sanity",
            "boosted_card_drops",
            "starting_level",
            "starting_gil",
            "starting_zone",
            "scale_enemies",
            "scale_shops",
            "shop_sanity",
            "boss_sanity",
            "superboss_checks",
            "world_map_boss_scaling",
            "enemy_ability_scaling",
            "exp_multiplier",
            "ap_multiplier",
            "gil_multiplier",
            "frog_catching_multiplier",
            "chocobo_points_multiplier",
        )
        scale_enemies = int(slot_data["scale_enemies"])
        scale_shops = int(slot_data["scale_shops"])
        all_passes = int(slot_data["all_passes"])
        _, region_tiers, region_target_levels = self.compute_region_accessibility()

        slot_data["dungeon_scaling_enabled"] = 1 if (scale_enemies and not all_passes) else 0
        slot_data["shop_scaling_enabled"] = 1 if (scale_shops and not all_passes) else 0
        slot_data["region_tiers"] = region_tiers
        slot_data["region_target_levels"] = region_target_levels
        return slot_data

    def get_region(self, region_name: str) -> Region:
        if hasattr(self.multiworld, "get_region"):
            try:
                return self.multiworld.get_region(region_name, self.player)
            except KeyError:
                pass
        return self._regions_dict[region_name]

    def get_entrance(self, entrance_name: str) -> Entrance:
        if hasattr(self.multiworld, "get_entrance"):
            try:
                return self.multiworld.get_entrance(entrance_name, self.player)
            except KeyError:
                pass
        for region in self._regions_dict.values():
            for exit_ent in region.exits:
                if exit_ent.name == entrance_name:
                    return exit_ent
        raise KeyError(f"Entrance '{entrance_name}' not found.")

    def get_location(self, location_name: str) -> Location:
        if hasattr(self.multiworld, "get_location"):
            try:
                return self.multiworld.get_location(location_name, self.player)
            except KeyError:
                pass
        for region in self._regions_dict.values():
            for loc in region.locations:
                if loc.name == location_name:
                    return loc
        raise KeyError(f"Location '{location_name}' not found.")
