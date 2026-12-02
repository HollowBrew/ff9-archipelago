from collections import defaultdict
import dataclasses
import os
import sys
import typing
import unittest

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
if REPO_ROOT not in sys.path:
    sys.path.insert(0, REPO_ROOT)

from world import FFIXWorld
from world import options as options_mod
from world.options import FFIXOptions


def make_options(**overrides) -> FFIXOptions:
    """Constructs FFIXOptions with default values for any option not explicitly overridden."""
    hints = typing.get_type_hints(FFIXOptions, globalns=vars(options_mod))
    kwargs = {}
    for field in dataclasses.fields(FFIXOptions):
        if field.name in overrides:
            kwargs[field.name] = overrides[field.name]
        else:
            opt_cls = hints[field.name]
            kwargs[field.name] = opt_cls()
    return FFIXOptions(**kwargs)


class MockState:
    """Simulates an Archipelago CollectionState for logic rule testing."""

    def __init__(self, player: int = 1):
        self.player = player
        self.items = {}

    def has(self, item_name: str, player: int = 1, count: int = 1) -> bool:
        return self.items.get(item_name, 0) >= count

    def collect(self, item_name: str, count: int = 1):
        self.items[item_name] = self.items.get(item_name, 0) + count

    def can_reach(self, spot_name: str, spot_type: str = "Region", player: int = 1) -> bool:
        return True


class MockMultiworld:
    def __init__(self):
        self.regions = []
        self.itempool = []
        self.completion_condition = {}
        self.early_items = defaultdict(dict)
        self.local_early_items = defaultdict(dict)
        self.precollected_items = []

    def push_precollected(self, item):
        self.precollected_items.append(item)


class FFIXWorldTestCase(unittest.TestCase):
    def setUp(self):
        self.multiworld = MockMultiworld()
        self.world = FFIXWorld(self.multiworld, player=1)
        self.world.options = make_options()
