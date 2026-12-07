import dataclasses
import json
import os
import unittest
import zipfile

from tests.world._helpers import FFIXWorldTestCase, MockMultiworld, MockState, REPO_ROOT, make_options
from world import FFIXWebWorld, FFIXWorld, LocationProgressType
from world._compat import OptionError
from world.items import ITEM_BASE_ID, ItemClassification, item_table
from world.locations import LOCATION_BASE_ID, location_table
from world.options import (
    Choice,
    DisabledAreas,
    FFIXOptions,
    FFIX_OPTION_GROUPS,
    FFIX_OPTION_PRESETS,
    RandomizeChests,
    RandomizeItems,
    Range,
    ShopSanity,
    StartingLevel,
    StartingZone,
    Toggle,
)


class TestFFIXGeneration(FFIXWorldTestCase):
    def test_item_table_uniqueness(self):
        """Verify all item codes are unique and adhere to the base ID offset."""
        seen_codes = set()
        for name, data in item_table.items():
            if data.code is not None:
                self.assertNotIn(data.code, seen_codes, f"Duplicate item code detected for {name}: {data.code}")
                seen_codes.add(data.code)
                self.assertGreaterEqual(data.code, ITEM_BASE_ID, f"Item code below base ID for {name}")

    def test_location_table_uniqueness(self):
        """Verify all location codes are unique and match APLocationMapper conventions."""
        seen_codes = set()
        for name, data in location_table.items():
            if data.code is not None:
                self.assertNotIn(data.code, seen_codes, f"Duplicate location code for {name}: {data.code}")
                seen_codes.add(data.code)
                self.assertGreaterEqual(data.code, LOCATION_BASE_ID, f"Location code below base ID for {name}")

    def test_world_generation_lifecycle(self):
        """Verify full world initialization, region graph, and itempool parity."""
        self.world.generate_early()
        self.world.create_regions()
        self.world.create_items()
        self.world.set_rules()

        self.assertGreater(len(self.world._regions_dict), 5)
        self.assertIn("Alexandria (Disc 1)", self.world._regions_dict)
        self.assertIn("Alexandria (Disc 4)", self.world._regions_dict)
        for split_region in (
            "Lindblum (Disc 1)", "Lindblum (Disc 2)", "Lindblum (Disc 4)",
            "Dali (Disc 1)", "Dali (Disc 4)",
            "Treno (Disc 2)", "Treno (Disc 3)",
            "Black Mage Village (Disc 2)", "Black Mage Village (Disc 4)",
        ):
            self.assertIn(split_region, self.world._regions_dict)
        for legacy_region in ("Lindblum", "Dali", "Treno", "Black Mage Village"):
            self.assertNotIn(legacy_region, self.world._regions_dict)
        self.assertIn("Memoria", self.world._regions_dict)
        self.assertIn("Crystal World", self.world._regions_dict)

        open_locations = [
            loc for region in self.world._regions_dict.values()
            for loc in region.locations
            if loc.code is not None and loc.item is None
        ]
        self.assertEqual(
            len(self.world._generated_itempool),
            len(open_locations),
            "Itempool count must exactly equal open location check count",
        )

        non_excluded_slots = sum(
            1 for loc in open_locations if loc.progress_type != LocationProgressType.EXCLUDED
        )
        non_filler_items = sum(
            1 for it in self.world._generated_itempool
            if (ItemClassification.progression in it.classification or ItemClassification.useful in it.classification)
        )
        self.assertLessEqual(non_filler_items, non_excluded_slots)

        victory_loc = self.world.get_location("Crystal World - Defeat Necron")
        self.assertIsNotNone(victory_loc.item)
        self.assertEqual(victory_loc.item.name, "Victory")

    def test_slot_data_structure(self):
        """Verify slot_data contains the expected keys for client/trackers without legacy bloat."""
        self.world.create_regions()
        slot_data = self.world.fill_slot_data()
        for required_key in (
            "goal",
            "all_passes",
            "chocobo_side_quest",
            "stellazzio_side_quest",
            "coffee_side_quest",
            "mognet_side_quest",
            "protect_ring_side_quest",
            "jump_rope_side_quest",
            "hippaul_racing_side_quest",
            "frog_catching_side_quest",
            "stiltzkin_side_quest",
            "excalibur_side_quest",
            "rank_s_side_quest",
            "excalibur_ii_side_quest",
            "card_tournament_side_quest",
            "disabled_areas",
            "starting_level",
            "starting_gil",
            "starting_zone",
            "shop_sanity",
            "boss_sanity",
            "superboss_checks",
            "dungeon_scaling_enabled",
            "shop_scaling_enabled",
            "region_tiers",
            "region_target_levels",
        ):
            self.assertIn(required_key, slot_data)

        self.assertEqual(slot_data["disabled_areas"], [])
        self.assertTrue(json.dumps(slot_data))

        w_disabled = FFIXWorld(MockMultiworld(), player=1)
        w_disabled.options = make_options(disabled_areas=DisabledAreas({"Memoria", "Alexandria"}))
        w_disabled.create_regions()
        sd_disabled = w_disabled.fill_slot_data()
        self.assertEqual(sd_disabled["disabled_areas"], ["Alexandria", "Memoria"])
        self.assertTrue(json.dumps(sd_disabled))

        for removed_key in (
            "game",
            "awaken_chocobo",
            "version",
            "death_link",
            "early_airship",
            "base_location_id",
            "base_item_id",
            "region_spheres",
        ):
            self.assertNotIn(removed_key, slot_data)

    def test_starting_zone_options(self):
        """Verify each StartingZone option connects Menu -> Start Game to the matching continent/island."""
        expected = {
            0: "Eunorus Plains",
            1: "Donna Plains",
            2: "Seaways Canyon",
            3: "Gulug Mountains",
            4: "Palmnell Island",
        }
        for zone_val, region_name in expected.items():
            w = FFIXWorld(MockMultiworld(), player=1)
            w.options = make_options(starting_zone=StartingZone(zone_val))
            w.create_regions()
            w.set_rules()
            start_ent = w.get_entrance("Start Game")
            self.assertEqual(start_ent.connected_region.name, region_name)
            self.assertEqual(w.fill_slot_data()["starting_zone"], zone_val)

    def test_starting_level_and_starting_inventory_checks(self):
        """Verify starting_level defaults to 5, exports in slot_data, and Starting Inventory checks are Sphere 0."""
        self.assertEqual(self.world.options.starting_level.value, 5)
        slot_data = self.world.fill_slot_data()
        self.assertEqual(slot_data["starting_level"], 5)

        self.assertEqual(StartingLevel(0).value, 1)
        self.assertEqual(StartingLevel(120).value, 99)
        self.assertEqual(StartingLevel(25).value, 25)

        self.world.create_regions()
        self.world.set_rules()
        empty_state = MockState()

        starting_checks = [
            "Starting Inventory - Potion",
            "Starting Inventory - Hi-Potion",
            "Starting Inventory - Phoenix Down",
            "Starting Inventory - Tent",
            "Starting Inventory - Moonstone",
        ]
        for loc_name in starting_checks:
            loc = self.world.get_location(loc_name)
            self.assertEqual(loc.parent_region.name, "Menu")
            self.assertIsNotNone(loc.code)
            self.assertTrue(loc.access_rule(empty_state), f"{loc_name} should have no prerequisites")

    def test_full_equipment_catalog_and_gil_packs(self):
        """Verify all 224 FF9 equipment items, Band 0-1 filler pricing, tight-pool sampling, and Shop Sanity Gil exclusion."""
        from collections import Counter
        from types import SimpleNamespace
        from world.items import (
            EQUIPMENT_GAME_ID_MAX,
            EARLY_SYNTH_INGREDIENT_GAME_IDS,
            GIL_PACK_ITEMS,
        )

        equip_entries = [
            (name, data) for name, data in item_table.items()
            if data.code is not None and 0 <= data.game_id <= EQUIPMENT_GAME_ID_MAX
        ]
        self.assertEqual(len(equip_entries), 224)
        self.assertEqual({data.game_id for _, data in equip_entries}, set(range(224)))
        self.assertEqual({data.code for _, data in equip_entries}, {ITEM_BASE_ID + i for i in range(224)})
        self.assertEqual(len(FFIXWorld.item_name_groups["Weapons"]), 88)
        self.assertIn("Mythril Spear", FFIXWorld.item_name_groups["Weapons"])
        self.assertIn("Dragon's Hair", FFIXWorld.item_name_groups["Weapons"])
        self.assertIn("Excalibur II", FFIXWorld.item_name_groups["Weapons"])

        for early_name in ("Dagger", "Javelin", "Leather Hat", "Mythril Spear", "Gladius", "Silk Robe"):
            self.assertEqual(item_table[early_name].classification, ItemClassification.filler, early_name)
        for late_name in ("The Ogre", "Ultima Weapon", "Excalibur II", "Robe of Lords", "Ribbon", "Genji Armor"):
            self.assertEqual(item_table[late_name].classification, ItemClassification.useful, late_name)

        w_shops = FFIXWorld(MockMultiworld(), player=1)
        w_shops.options = make_options(shop_sanity=ShopSanity(1))
        w_shops.create_regions()
        w_shops.create_items()
        w_shops.set_rules()

        shop_pool_names = {it.name for it in w_shops._generated_itempool}
        for name, _ in equip_entries:
            self.assertIn(name, shop_pool_names, f"Missing equipment {name} from shop_sanity=1 pool")
        non_equip_useful = [
            name for name, data in item_table.items()
            if data.code is not None and data.classification == ItemClassification.useful and data.game_id > EQUIPMENT_GAME_ID_MAX
        ]
        self.assertEqual(len(non_equip_useful), 16)
        for name in non_equip_useful:
            self.assertIn(name, shop_pool_names, f"Missing useful item {name} from shop_sanity=1 pool")

        gil_packs_in_pool = [it for it in w_shops._generated_itempool if it.name in GIL_PACK_ITEMS]
        self.assertGreater(len(gil_packs_in_pool), 0)
        self.assertLessEqual(len(gil_packs_in_pool), 60)

        self.assertEqual(len(EARLY_SYNTH_INGREDIENT_GAME_IDS), 52)
        shop_counts = Counter(it.name for it in w_shops._generated_itempool)
        for name, data in equip_entries:
            if data.game_id in EARLY_SYNTH_INGREDIENT_GAME_IDS:
                self.assertEqual(data.classification, ItemClassification.filler, name)
                self.assertEqual(shop_counts[name], 2, f"Expected 2 copies of synth ingredient {name} in shop_sanity=1")
            else:
                self.assertEqual(shop_counts[name], 1, f"Expected 1 copy of non-synth equipment {name} in shop_sanity=1")

        w_noshops = FFIXWorld(MockMultiworld(), player=1)
        w_noshops.options = make_options(shop_sanity=ShopSanity(0))
        w_noshops.create_regions()
        w_noshops.create_items()
        w_noshops.set_rules()

        open_noshops = [
            loc for r in w_noshops._regions_dict.values()
            for loc in r.locations if loc.code is not None and loc.item is None
        ]
        self.assertEqual(len(w_noshops._generated_itempool), len(open_noshops))
        non_excluded_noshops = sum(
            1 for loc in open_noshops if loc.progress_type != LocationProgressType.EXCLUDED
        )
        non_filler_noshops = sum(
            1 for it in w_noshops._generated_itempool
            if (ItemClassification.progression in it.classification or ItemClassification.useful in it.classification)
        )
        self.assertLessEqual(non_filler_noshops, non_excluded_noshops)

        noshop_names = {it.name for it in w_noshops._generated_itempool}
        for name in non_equip_useful:
            self.assertIn(name, noshop_names, f"Non-equip useful item {name} was truncated in shop_sanity=0 pool")
        consumable_count = sum(1 for it in w_noshops._generated_itempool if it.name in FFIXWorld.item_name_groups["Consumables"])
        self.assertGreater(consumable_count, 0)
        equip_count_noshop = sum(1 for it in w_noshops._generated_itempool if 0 <= item_table[it.name].game_id <= EQUIPMENT_GAME_ID_MAX)
        self.assertGreater(equip_count_noshop, 150)
        noshop_counts = Counter(it.name for it in w_noshops._generated_itempool)
        for name, _ in equip_entries:
            self.assertLessEqual(noshop_counts[name], 1, f"Equipment {name} should not be doubled when shop_sanity=0")

        shop_loc = w_shops.get_location("Dali Weapon Shop (Shop 0) - Slot 1")
        for gil_name in GIL_PACK_ITEMS:
            self.assertFalse(shop_loc.item_rule(SimpleNamespace(name=gil_name, player=1)))
            self.assertTrue(shop_loc.item_rule(SimpleNamespace(name=gil_name, player=2)))
        self.assertTrue(shop_loc.item_rule(SimpleNamespace(name="Ultima Weapon", player=1)))
        self.assertTrue(shop_loc.item_rule(SimpleNamespace(name="Potion", player=1)))

        chest_loc = w_shops.get_location("Ice Cavern/Ice Path (Map 304) - ChestA [16] (Leather Wrist)")
        self.assertTrue(chest_loc.item_rule(SimpleNamespace(name="1,000 Gil", player=1)))

    def test_webworld_docs_and_manifest(self):
        """Verify FFIXWebWorld, world/docs/*.md, source archipelago.json, and absence of data_version."""
        self.assertIsInstance(FFIXWorld.web, FFIXWebWorld)
        self.assertTrue(FFIXWorld.web.rich_text_options_doc)
        self.assertEqual(len(FFIXWorld.web.tutorials), 1)
        self.assertFalse(hasattr(FFIXWorld, "data_version"))

        self.assertTrue(os.path.isfile(os.path.join(REPO_ROOT, "world", "docs", "en_Final Fantasy IX.md")))
        self.assertTrue(os.path.isfile(os.path.join(REPO_ROOT, "world", "docs", "setup_en.md")))

        with open(os.path.join(REPO_ROOT, "world", "archipelago.json"), "r", encoding="utf-8") as mf:
            manifest = json.load(mf)
        self.assertEqual(manifest["game"], "Final Fantasy IX")
        self.assertIn("world_version", manifest)
        self.assertIn("minimum_ap_version", manifest)
        self.assertIsInstance(manifest.get("authors"), list)
        self.assertNotIn("manifest_version", manifest)
        self.assertNotIn("version", manifest)
        self.assertNotIn("compatible_version", manifest)

    def test_get_filler_item_name_and_location_name_groups(self):
        """Verify get_filler_item_name returns only filler items and location_name_groups omits dead checks."""
        for _ in range(50):
            name = self.world.get_filler_item_name()
            self.assertIn(name, item_table)
            self.assertEqual(item_table[name].classification, ItemClassification.filler)

        groups = FFIXWorld.location_name_groups
        for group_name in ("Story Bosses", "Superbosses", "Shops", "Alexandria", "Lindblum", "Dali", "Treno", "Black Mage Village"):
            self.assertIn(group_name, groups)
            self.assertGreater(len(groups[group_name]), 0)

        all_grouped_locs = set().union(*groups.values())
        self.assertNotIn("Hilda Garde 3/Deck (Map 2853) - Region8 [8] (Tent)", all_grouped_locs)
        self.assertNotIn("Prima Vista/Cargo Room (Map 51) - Code8 [8] (Potion)", all_grouped_locs)

    def test_option_groups_and_presets(self):
        """Verify every option belongs to an OptionGroup and presets use valid non-aliased values."""
        grouped_classes = {opt for grp in FFIX_OPTION_GROUPS for opt in grp.options}
        from world import options as options_mod
        import typing
        hints = typing.get_type_hints(FFIXOptions, globalns=vars(options_mod))
        option_classes = set(hints.values())
        self.assertEqual(grouped_classes, option_classes)

        for preset_name, preset_vals in FFIX_OPTION_PRESETS.items():
            for key, val in preset_vals.items():
                self.assertIn(key, hints, f"Unknown option '{key}' in preset '{preset_name}'")
                opt_cls = hints[key]
                if issubclass(opt_cls, Toggle):
                    self.assertIsInstance(val, bool, f"{preset_name}.{key} must be bool")
                elif issubclass(opt_cls, Choice):
                    self.assertIsInstance(val, str, f"{preset_name}.{key} must be str")
                    self.assertTrue(val == "random" or hasattr(opt_cls, f"option_{val}"), f"Invalid Choice value {val}")
                elif issubclass(opt_cls, Range):
                    self.assertIsInstance(val, int, f"{preset_name}.{key} must be int")
                    self.assertGreaterEqual(val, opt_cls.range_start)
                    self.assertLessEqual(val, opt_cls.range_end)

    def test_generate_early_validation_and_local_early_items(self):
        """Verify generate_early raises OptionError on unfillable starts and sets local_early_items."""
        w_bad_zone = FFIXWorld(MockMultiworld(), player=1)
        w_bad_zone.options = make_options(starting_zone=StartingZone(2), randomize_items=RandomizeItems(0))
        with self.assertRaises(OptionError):
            w_bad_zone.generate_early()

        self.assertFalse(hasattr(FFIXOptions, "randomize_important_key_items"))

        w_always_key_items = FFIXWorld(MockMultiworld(), player=1)
        w_always_key_items.options = make_options(
            starting_zone=StartingZone(0),
            randomize_items=RandomizeItems(0),
            randomize_chests=RandomizeChests(0),
        )
        self.assertIn("important_key_items", w_always_key_items._get_enabled_location_types())

        w_too_few = FFIXWorld(MockMultiworld(), player=1)
        w_too_few.options = make_options(
            shop_sanity=ShopSanity(0),
            disabled_areas=DisabledAreas(set(DisabledAreas.valid_keys)),
        )
        with self.assertRaises(OptionError):
            w_too_few.generate_early()

        mw_outer = MockMultiworld()
        w_outer = FFIXWorld(mw_outer, player=1)
        w_outer.options = make_options(starting_zone=StartingZone(1))
        w_outer.generate_early()
        self.assertEqual(mw_outer.local_early_items[1].get("Blue Narciss"), 1)

        mw_forgotten = MockMultiworld()
        w_forgotten = FFIXWorld(mw_forgotten, player=1)
        w_forgotten.options = make_options(starting_zone=StartingZone(2))
        w_forgotten.generate_early()
        self.assertEqual(mw_forgotten.local_early_items[1].get("Progressive Airship"), 1)

    def test_package_apworld_manifest_and_exclusions(self):
        """Verify scripts/package_apworld.py injects version/compatible_version=7, packs docs, and skips test/."""
        from scripts.package_apworld import package_apworld
        package_apworld()
        apworld_path = os.path.join(REPO_ROOT, "dist", "ff9.apworld")
        self.assertTrue(os.path.isfile(apworld_path))
        with zipfile.ZipFile(apworld_path, "r") as zf:
            names = set(zf.namelist())
            self.assertIn("ff9/archipelago.json", names)
            self.assertIn("ff9/docs/en_Final Fantasy IX.md", names)
            self.assertIn("ff9/docs/setup_en.md", names)
            self.assertFalse(any(n.startswith("ff9/test/") for n in names))
            zipped_manifest = json.loads(zf.read("ff9/archipelago.json").decode("utf-8"))
            self.assertEqual(zipped_manifest["version"], 7)
            self.assertEqual(zipped_manifest["compatible_version"], 7)
            self.assertNotIn("manifest_version", zipped_manifest)


if __name__ == "__main__":
    unittest.main()
