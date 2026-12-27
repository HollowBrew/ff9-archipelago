import os
import re
import unittest

from tests.world._helpers import FFIXWorldTestCase, MockMultiworld, MockState, make_options
from world import FFIXWorld, LocationProgressType
from world.options import (
    AllPasses,
    ApMultiplier,
    BossSanity,
    CardTournamentSideQuest,
    ChocoboSideQuest,
    CoffeeSideQuest,
    EnemyAbilityScaling,
    ExcaliburIISideQuest,
    ExcaliburSideQuest,
    ExpMultiplier,
    FrogCatchingSideQuest,
    GilMultiplier,
    HippaulRacingSideQuest,
    JumpRopeSideQuest,
    MognetSideQuest,
    RandomizeCardPickups,
    RandomizeGilRewards,
    RandomizeHiddenChests,
    RankSSideQuest,
    ScaleEnemies,
    ScaleShops,
    ShopSanity,
    StartingGateKeys,
    StartingGil,
    StartingLevel,
    StartingZone,
    StellazzioSideQuest,
    StiltzkinSideQuest,
    WorldMapBossScaling,
)


class TestFFIXScalingAndShops(FFIXWorldTestCase):
    def test_enemy_scaling_options_and_region_accessibility(self):
        """Verify enemy and shop scaling options, all_passes vanilla behavior, and region sphere/tier/target_level exports."""
        w = FFIXWorld(MockMultiworld(), player=1)
        w.options = make_options(
            starting_level=StartingLevel(5),
            starting_zone=StartingZone(0),
            scale_enemies=ScaleEnemies(1),
            scale_shops=ScaleShops(1),
            world_map_boss_scaling=WorldMapBossScaling(1),
        )
        w.create_regions()
        w.create_items()
        w.set_rules()
        spheres, _, _ = w.compute_region_accessibility()
        slot_data = w.fill_slot_data()

        self.assertEqual(slot_data["scale_enemies"], 1)
        self.assertEqual(slot_data["scale_shops"], 1)
        self.assertEqual(slot_data["dungeon_scaling_enabled"], 1)
        self.assertEqual(slot_data["shop_scaling_enabled"], 1)
        self.assertEqual(slot_data["world_map_boss_scaling"], 1)
        self.assertEqual(self.world.options.enemy_ability_scaling.value, 1)
        self.assertEqual(slot_data["enemy_ability_scaling"], 1)

        w_vanilla_abilities = FFIXWorld(MockMultiworld(), player=1)
        w_vanilla_abilities.options = make_options(enemy_ability_scaling=EnemyAbilityScaling(0))
        w_vanilla_abilities.create_regions()
        w_vanilla_abilities.create_items()
        w_vanilla_abilities.set_rules()
        self.assertEqual(w_vanilla_abilities.fill_slot_data()["enemy_ability_scaling"], 0)

        tiers = slot_data["region_tiers"]
        levels = slot_data["region_target_levels"]

        self.assertEqual(spheres["Eunorus Plains"], 0)
        self.assertEqual(tiers["Eunorus Plains"], 0.0)
        self.assertEqual(levels["Eunorus Plains"], 5)

        for era_pair_list in (
            ("Alexandria (Disc 1)", "Alexandria (Disc 2)", "Alexandria (Disc 3)", "Alexandria (Disc 4)"),
            ("Lindblum (Disc 1)", "Lindblum (Disc 2)", "Lindblum (Disc 4)"),
            ("Dali (Disc 1)", "Dali (Disc 4)"),
            ("Treno (Disc 2)", "Treno (Disc 3)"),
            ("Black Mage Village (Disc 2)", "Black Mage Village (Disc 4)"),
        ):
            for r1, r2 in zip(era_pair_list, era_pair_list[1:]):
                self.assertLessEqual(spheres[r1], spheres[r2])
                self.assertLessEqual(tiers[r1], tiers[r2])
                self.assertLessEqual(levels[r1], levels[r2])

        self.assertGreaterEqual(tiers["Terra"], 0.75)
        self.assertGreaterEqual(tiers["Memoria"], 0.88)
        self.assertGreaterEqual(tiers["Airship Travel"], 0.90)
        self.assertGreaterEqual(tiers["Crystal World"], 0.95)
        self.assertGreaterEqual(levels["Crystal World"], 50)

        w_all_passes = FFIXWorld(MockMultiworld(), player=1)
        w_all_passes.options = make_options(
            all_passes=AllPasses(1),
            scale_enemies=ScaleEnemies(1),
            scale_shops=ScaleShops(1),
        )
        w_all_passes.create_regions()
        w_all_passes.create_items()
        w_all_passes.set_rules()
        sd_all_passes = w_all_passes.fill_slot_data()
        self.assertEqual(sd_all_passes["scale_enemies"], 1)
        self.assertEqual(sd_all_passes["scale_shops"], 1)
        self.assertEqual(sd_all_passes["dungeon_scaling_enabled"], 0)
        self.assertEqual(sd_all_passes["shop_scaling_enabled"], 0)

        w_no_shop_scale = FFIXWorld(MockMultiworld(), player=1)
        w_no_shop_scale.options = make_options(scale_shops=ScaleShops(0))
        w_no_shop_scale.create_regions()
        w_no_shop_scale.create_items()
        w_no_shop_scale.set_rules()
        sd_no_shop = w_no_shop_scale.fill_slot_data()
        self.assertEqual(sd_no_shop["scale_shops"], 0)
        self.assertEqual(sd_no_shop["shop_scaling_enabled"], 0)

        w_lost = FFIXWorld(MockMultiworld(), player=1)
        w_lost.options = make_options(starting_level=StartingLevel(5), starting_zone=StartingZone(3))
        w_lost.create_regions()
        w_lost.create_items()
        w_lost.set_rules()
        spheres_lost, _, _ = w_lost.compute_region_accessibility()
        sd_lost = w_lost.fill_slot_data()
        self.assertEqual(spheres_lost["Gulug Mountains"], 0)
        self.assertEqual(sd_lost["region_target_levels"]["Gulug Mountains"], 5)

    def test_starting_gil_and_shop_sanity(self):
        """Verify starting_gil range/export, shop_sanity Option A locations, rules, and IsUseful scout cache."""
        from world.locations import SHOP_SANITY_SHOPS, SHOP_LOCATION_BASE_ID, get_shop_location_id
        from world import client as client_mod

        self.assertEqual(self.world.options.starting_gil.value, 1500)
        self.assertEqual(StartingGil(-50).value, 0)
        self.assertEqual(StartingGil(99999).value, 50000)
        self.assertEqual(StartingGil(3500).value, 3500)
        sd_default = self.world.fill_slot_data()
        self.assertEqual(sd_default["starting_gil"], 1500)
        self.assertEqual(sd_default["shop_sanity"], 1)

        self.world.create_regions()
        default_shop_locs = [
            loc for r in self.world._regions_dict.values()
            for loc in r.locations if "(Shop " in loc.name
        ]
        self.assertEqual(len(default_shop_locs), 537)

        w_no_shops = FFIXWorld(MockMultiworld(), player=1)
        w_no_shops.options = make_options(shop_sanity=ShopSanity(0))
        w_no_shops.create_regions()
        off_shop_locs = [
            loc for r in w_no_shops._regions_dict.values()
            for loc in r.locations if "(Shop " in loc.name
        ]
        self.assertEqual(len(off_shop_locs), 0)

        expected_shop_slots = sum(slot_count for _, _, _, slot_count in SHOP_SANITY_SHOPS)
        self.assertEqual(len(SHOP_SANITY_SHOPS), 22)
        self.assertEqual(expected_shop_slots, 537)
        shop_ids = {sid for sid, _, _, _ in SHOP_SANITY_SHOPS}
        self.assertNotIn(17, shop_ids)
        self.assertNotIn(21, shop_ids)
        for consumable_id in range(25, 32):
            self.assertNotIn(consumable_id, shop_ids)

        w_shops = FFIXWorld(MockMultiworld(), player=1)
        w_shops.options = make_options(
            randomize_hidden_chests=RandomizeHiddenChests(1),
            randomize_card_pickups=RandomizeCardPickups(1),
            randomize_gil_rewards=RandomizeGilRewards(1),
            chocobo_side_quest=ChocoboSideQuest(1),
            stellazzio_side_quest=StellazzioSideQuest(1),
            coffee_side_quest=CoffeeSideQuest(1),
            mognet_side_quest=MognetSideQuest(1),
            jump_rope_side_quest=JumpRopeSideQuest(1),
            hippaul_racing_side_quest=HippaulRacingSideQuest(1),
            frog_catching_side_quest=FrogCatchingSideQuest(1),
            stiltzkin_side_quest=StiltzkinSideQuest(1),
            excalibur_side_quest=ExcaliburSideQuest(1),
            rank_s_side_quest=RankSSideQuest(1),
            excalibur_ii_side_quest=ExcaliburIISideQuest(1),
            card_tournament_side_quest=CardTournamentSideQuest(1),
            starting_gil=StartingGil(2500),
            shop_sanity=ShopSanity(1),
            boss_sanity=BossSanity(0),
        )
        w_shops.create_regions()
        w_shops.create_items()
        w_shops.set_rules()

        shop_locs = [
            loc for r in w_shops._regions_dict.values()
            for loc in r.locations if "(Shop " in loc.name
        ]
        self.assertEqual(len(shop_locs), expected_shop_slots)
        self.assertEqual(len(w_shops._generated_itempool), 486 + expected_shop_slots)

        sd_shops = w_shops.fill_slot_data()
        self.assertEqual(sd_shops["starting_gil"], 2500)
        self.assertEqual(sd_shops["shop_sanity"], 1)

        esto_slot1 = w_shops.get_location("Esto Gaza Shop (Shop 15) - Slot 1")
        self.assertEqual(esto_slot1.parent_region.name, "Esto Gaza")
        self.assertEqual(esto_slot1.code, get_shop_location_id(15, 0))
        self.assertEqual(esto_slot1.code, SHOP_LOCATION_BASE_ID + 1500)

        sg_slot1 = w_shops.get_location("South Gate Summit Station Shop (Shop 3) - Slot 1")
        self.assertEqual(sg_slot1.parent_region.name, "Bohden Heights")
        empty_state = MockState()
        self.assertFalse(sg_slot1.access_rule(empty_state))
        key_state = MockState()
        key_state.collect("Continental Gate Key")
        self.assertTrue(sg_slot1.access_rule(key_state))

        # 4. Shop locations belong to their region location_name_groups for exclude_locations
        esto_group = FFIXWorld.location_name_groups["Esto Gaza"]
        esto_shop_names = [n for n in esto_group if "(Shop 15)" in n]
        self.assertEqual(len(esto_shop_names), 32)

        # 5. client.py LocationInfo forwards IsUseful and Flags in ScoutCache
        ctx = client_mod.FFIXContext(None, None)
        sent = []
        ctx.broadcast_to_game = lambda payload: sent.append(payload)
        ctx.slot = 1
        ctx.on_package("LocationInfo", {
            "locations": [
                {"item": 190001, "player": 2, "location": get_shop_location_id(15, 0), "flags": 0b010},
                {"item": 190279, "player": 1, "location": get_shop_location_id(15, 1), "flags": 0b001},
            ]
        })
        self.assertEqual(len(sent), 1)
        locs_payload = sent[0]["Locations"]
        entry0 = locs_payload[str(get_shop_location_id(15, 0))]
        self.assertFalse(entry0["IsLocal"])
        self.assertFalse(entry0["IsProgression"])
        self.assertTrue(entry0["IsUseful"])
        self.assertEqual(entry0["Flags"], 2)
        entry1 = locs_payload[str(get_shop_location_id(15, 1))]
        self.assertTrue(entry1["IsLocal"])
        self.assertTrue(entry1["IsProgression"])
        self.assertFalse(entry1["IsUseful"])
        self.assertEqual(entry1["Flags"], 1)

    def test_region_spheres_with_address_only_locations(self):
        """Verify compute_region_accessibility uses loc.address so real AP Location objects do not collapse to Sphere 0."""
        w = FFIXWorld(MockMultiworld(), player=1)
        w.options = make_options(starting_zone=StartingZone(3))
        w.create_regions()
        w.set_rules()

        w.get_location("Starting Inventory - Tent").place_locked_item(w.create_item("Blue Narciss"))
        w.get_location("S. Gate/Bohden Arch (Map 854) - Coffee [6] (Kirman Coffee)").place_locked_item(
            w.create_item("Progressive Lindblum Pass")
        )

        for region in w._regions_dict.values():
            for loc in region.locations:
                if hasattr(loc, "code"):
                    del loc.code

        spheres, tiers, levels = w.compute_region_accessibility()
        self.assertEqual(spheres["Gulug Mountains"], 0)
        self.assertGreater(spheres["Open Ocean"], 0)
        self.assertGreater(spheres["Lindblum (Disc 1)"], 0)
        self.assertGreater(max(spheres.values()), 0)

    def test_exp_and_ap_multiplier_options(self):
        """Verify exp_multiplier, ap_multiplier, and gil_multiplier default to 3, clamp to [1, 20], and export in slot_data."""
        self.assertEqual(self.world.options.exp_multiplier.value, 3)
        self.assertEqual(self.world.options.ap_multiplier.value, 3)
        self.assertEqual(self.world.options.gil_multiplier.value, 3)
        default_sd = self.world.fill_slot_data()
        self.assertEqual(default_sd["exp_multiplier"], 3)
        self.assertEqual(default_sd["ap_multiplier"], 3)
        self.assertEqual(default_sd["gil_multiplier"], 3)

        self.assertEqual(ExpMultiplier(0).value, 1)
        self.assertEqual(ExpMultiplier(99).value, 20)
        self.assertEqual(ApMultiplier(0).value, 1)
        self.assertEqual(ApMultiplier(99).value, 20)
        self.assertEqual(GilMultiplier(0).value, 1)
        self.assertEqual(GilMultiplier(99).value, 20)

        w = FFIXWorld(MockMultiworld(), player=1)
        w.options = make_options(
            exp_multiplier=ExpMultiplier(1),
            ap_multiplier=ApMultiplier(5),
            gil_multiplier=GilMultiplier(7),
        )
        sd_custom = w.fill_slot_data()
        self.assertEqual(sd_custom["exp_multiplier"], 1)
        self.assertEqual(sd_custom["ap_multiplier"], 5)
        self.assertEqual(sd_custom["gil_multiplier"], 7)

    def test_starting_gate_keys_option(self):
        """Verify starting_gate_keys defaults to 3, precollects zone-appropriate keys, preserves scaling, and ignores all_passes."""
        from collections import Counter
        from world import _STARTING_ZONE_PRIMARY_KEYS, _PROGRESSIVE_PASS_COPIES

        self.assertEqual(self.world.options.starting_gate_keys.value, 3)
        self.assertEqual(self.world.fill_slot_data()["starting_gate_keys"], 3)
        self.assertEqual(StartingGateKeys(-2).value, 0)
        self.assertEqual(StartingGateKeys(99).value, 21)

        # Mist Continent (starting_zone=0), 2 starting gate keys
        w_mist = FFIXWorld(MockMultiworld(), player=1)
        w_mist.options = make_options(starting_zone=StartingZone(0), starting_gate_keys=StartingGateKeys(2))
        w_mist.generate_early()
        w_mist.create_regions()
        w_mist.create_items()
        w_mist.set_rules()

        pre_names = [it.name for it in w_mist._precollected_items]
        self.assertEqual(len(pre_names), 2)
        self.assertEqual(len(set(pre_names)), 2)
        for name in pre_names:
            self.assertIn(name, _STARTING_ZONE_PRIMARY_KEYS[0])
            expected_remaining = _PROGRESSIVE_PASS_COPIES.get(name, 1) - 1
            actual_remaining = sum(1 for it in w_mist._generated_itempool if it.name == name)
            self.assertEqual(actual_remaining, expected_remaining)

        open_count = sum(1 for r in w_mist._regions_dict.values() for loc in r.locations if loc.code is not None)
        self.assertEqual(len(w_mist._generated_itempool), open_count)

        sd_mist = w_mist.fill_slot_data()
        self.assertEqual(sd_mist["starting_gate_keys"], 2)
        self.assertEqual(sd_mist["dungeon_scaling_enabled"], 1)
        self.assertEqual(sd_mist["shop_scaling_enabled"], 1)
        spheres_mist, _, _ = w_mist.compute_region_accessibility()
        unlocked_map = {
            "Progressive Lindblum Pass": "Lindblum (Disc 1)",
            "Gizamaluke Bell": "Gizamaluke Grotto",
            "Continental Gate Key": "Fossil Roo",
        }
        for name in pre_names:
            self.assertEqual(spheres_mist[unlocked_map[name]], 0)

        # Outer Continent (starting_zone=1), 2 starting gate keys -> exact 2 primary keys
        w_outer = FFIXWorld(MockMultiworld(), player=1)
        w_outer.options = make_options(starting_zone=StartingZone(1), starting_gate_keys=StartingGateKeys(2))
        w_outer.generate_early()
        w_outer.create_regions()
        w_outer.create_items()
        w_outer.set_rules()
        self.assertEqual(
            {it.name for it in w_outer._precollected_items},
            {"Conde Petie Pass", "Progressive Black Mage Pass"},
        )

        # Never precollect Shimmering Pearl even at max count=21
        for zone_val in range(5):
            w_max = FFIXWorld(MockMultiworld(), player=1)
            w_max.options = make_options(starting_zone=StartingZone(zone_val), starting_gate_keys=StartingGateKeys(21))
            w_max.generate_early()
            w_max.create_regions()
            w_max.create_items()
            w_max.set_rules()
            max_pre = [it.name for it in w_max._precollected_items]
            self.assertEqual(len(max_pre), 21)
            self.assertEqual(len(set(max_pre)), 21)
            self.assertNotIn("Shimmering Pearl", max_pre)
            max_open_count = sum(1 for r in w_max._regions_dict.values() for loc in r.locations if loc.code is not None)
            self.assertEqual(len(w_max._generated_itempool), max_open_count)

        # all_passes=1 ignores starting_gate_keys (no double precollection)
        w_both = FFIXWorld(MockMultiworld(), player=1)
        w_both.options = make_options(all_passes=AllPasses(1), starting_gate_keys=StartingGateKeys(3))
        w_both.generate_early()
        w_both.create_regions()
        w_both.create_items()
        w_both.set_rules()
        both_counts = Counter(it.name for it in w_both._precollected_items)
        for pass_name, expected_copies in _PROGRESSIVE_PASS_COPIES.items():
            self.assertEqual(both_counts[pass_name], expected_copies)
        self.assertEqual(both_counts["Gizamaluke Bell"], 1)


if __name__ == "__main__":
    unittest.main()
