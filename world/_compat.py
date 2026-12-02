"""
Compatibility shims allowing `world` modules to be imported, linted, and unit-tested
standalone outside a full Archipelago installation.
"""

from __future__ import annotations

try:
    from BaseClasses import Entrance, Item, ItemClassification, Location, LocationProgressType, Region, Tutorial
    from Options import OptionError, OptionGroup
    from worlds.AutoWorld import WebWorld, World
except ImportError:
    from enum import IntFlag

    class ItemClassification(IntFlag):
        filler = 0
        progression = 1
        useful = 2
        trap = 4
        skip_balancing = 8
        deprioritized = 16
        progression_skip_balancing = 9
        progression_deprioritized = 17
        progression_deprioritized_skip_balancing = 25

    class LocationProgressType:
        DEFAULT = 1
        PRIORITY = 0
        EXCLUDED = 2

    class OptionError(Exception):
        pass

    class OptionGroup:
        def __init__(self, name: str, options: list, start_collapsed: bool = False):
            self.name = name
            self.options = options
            self.start_collapsed = start_collapsed

    class Tutorial:
        def __init__(
            self,
            tutorial_name: str,
            description: str,
            language: str,
            file_name: str,
            link: str,
            authors: list[str],
        ):
            self.tutorial_name = tutorial_name
            self.description = description
            self.language = language
            self.file_name = file_name
            self.link = link
            self.authors = authors

    class WebWorld:
        options_page: bool | str = True
        game_info_languages: list[str] = ["en"]
        tutorials: list[Tutorial] = []
        theme: str = "grass"
        bug_report_page: str | None = None
        options_presets: dict[str, dict] = {}
        option_groups: list[OptionGroup] = []
        rich_text_options_doc: bool = False
        location_descriptions: dict[str, str] = {}
        item_descriptions: dict[str, str] = {}

    class Item:
        def __init__(self, name: str, classification, code: int | None, player: int):
            self.name = name
            self.classification = classification
            self.code = code
            self.player = player

    class Location:
        def __init__(self, player: int, name: str, code: int | None = None, parent=None):
            self.player = player
            self.name = name
            self.code = code
            self.address = code
            self.parent_region = parent
            self.item = None
            self.access_rule = lambda state: True
            self.item_rule = lambda item: True
            self.progress_type = LocationProgressType.DEFAULT

        def place_locked_item(self, item: Item):
            self.item = item
            item.location = self

    class Region:
        def __init__(self, name: str, player: int = 1, multiworld=None):
            self.name = name
            self.player = player
            self.multiworld = multiworld
            self.locations = []
            self.exits = []

        def can_reach(self, state):
            return True

    class Entrance:
        def __init__(self, player: int, name: str, parent: Region):
            self.player = player
            self.name = name
            self.parent_region = parent
            self.connected_region = None
            self.access_rule = lambda state: True

        def connect(self, region: Region):
            self.connected_region = region
            region.entrances = getattr(region, "entrances", [])
            region.entrances.append(self)

    class World:
        def __init__(self, multiworld, player: int):
            self.multiworld = multiworld
            self.player = player

        def get_filler_item_name(self) -> str:
            return "Potion"

        def create_filler(self) -> Item:
            return self.create_item(self.get_filler_item_name())

try:
    from worlds.generic.Rules import add_item_rule, add_rule, set_rule
except ImportError:
    def set_rule(spot, rule):
        spot.access_rule = rule

    def add_rule(spot, rule, combine="and"):
        old_rule = getattr(spot, "access_rule", None)
        if old_rule is None:
            spot.access_rule = rule
        elif combine == "and":
            spot.access_rule = lambda state: old_rule(state) and rule(state)
        else:
            spot.access_rule = lambda state: old_rule(state) or rule(state)

    def add_item_rule(spot, rule, combine="and"):
        old_rule = getattr(spot, "item_rule", None)
        if old_rule is None:
            spot.item_rule = rule
        elif combine == "and":
            spot.item_rule = lambda item: old_rule(item) and rule(item)
        else:
            spot.item_rule = lambda item: old_rule(item) or rule(item)
