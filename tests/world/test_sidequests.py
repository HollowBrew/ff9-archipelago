import dataclasses
import os
import re
import unittest

from tests.world._helpers import FFIXWorldTestCase, MockMultiworld, MockState, REPO_ROOT, make_options
from world import (
    FFIXWorld,
    LocationProgressType,
    _MOGNET_QUEST_LOCATIONS,
    _MOGNET_RELAY_KUPO_NUT_LOCATIONS,
    _is_active_mognet_quest_location,
    _is_dead_kupo_nut_location,
)
from world.items import ItemClassification, item_table
from world.locations import location_table
from world.options import (
    CardTournamentSideQuest,
    ChocoboPointsMultiplier,
    CoffeeSideQuest,
    ExcaliburIISideQuest,
    ExcaliburSideQuest,
    FFIXOptions,
    FrogCatchingMultiplier,
    FrogCatchingSideQuest,
    HippaulRacingSideQuest,
    JumpRopeSideQuest,
    MognetSideQuest,
    ProtectRingSideQuest,
    RandomizeCardPickups,
    RandomizeGilRewards,
    RandomizeHiddenChests,
    RandomizeItems,
    RankSSideQuest,
    StellazzioSideQuest,
    StiltzkinSideQuest,
    SuperbossChecks,
)


class TestFFIXSidequests(FFIXWorldTestCase):
    def test_stellazzio_coins_and_queen_stella_rules(self):
        """Verify Progressive Stellazzio default-off exclusion, slot_data, and enabled Queen Stella / Ophiuchus rules."""
        from world.items import ITEM_BASE_ID

        legacy_coins = (
            "Aries", "Taurus", "Gemini", "Cancer", "Leo", "Virgo",
            "Libra", "Scorpio", "Sagittarius", "Capricorn", "Aquarius", "Pisces", "Ophiuchus",
        )
        for coin in legacy_coins:
            self.assertNotIn(coin, item_table)

        self.assertIn("Progressive Stellazzio", item_table)
        self.assertEqual(item_table["Progressive Stellazzio"].code, ITEM_BASE_ID + 1022)
        self.assertEqual(
            item_table["Progressive Stellazzio"].classification,
            ItemClassification.progression_deprioritized_skip_balancing,
        )

        # 1. Default OFF (stellazzio_side_quest=0): Progressive Stellazzio omitted from pool, Queen Stella + Ophiuchus EXCLUDED
        self.assertEqual(self.world.options.stellazzio_side_quest.value, 0)
        self.world.create_regions()
        self.world.create_items()
        self.world.set_rules()

        default_pool_names = [item.name for item in self.world._generated_itempool]
        self.assertNotIn("Progressive Stellazzio", default_pool_names)
        self.assertEqual(self.world.create_item("Progressive Stellazzio").classification, ItemClassification.filler)
        self.assertEqual(self.world.fill_slot_data()["stellazzio_side_quest"], 0)

        for loc_name in (
            "Treno/Queen’s House (Map 911) - Queen Stella [3] (Phoenix Pinion)",
            "Treno/Queen’s House (Map 911) - Queen Stella [3] (Robe of Lords)",
            "Treno/Queen’s House (Map 911) - Queen Stella [3] (Hammer)",
            "Quan’s/Cave (Map 1950) - Region7 [7] (Ophiuchus)",
        ):
            loc = self.world.get_location(loc_name)
            self.assertEqual(loc.progress_type, LocationProgressType.EXCLUDED)
            self.assertIsNone(loc.item)

        # 2. Enabled (stellazzio_side_quest=1): 13x Progressive Stellazzio in pool, loan-backs omitted, and rules enforced
        w_stella = FFIXWorld(MockMultiworld(), player=1)
        w_stella.options = make_options(stellazzio_side_quest=StellazzioSideQuest(1))
        w_stella.create_regions()
        w_stella.create_items()
        w_stella.set_rules()

        pool_names = [item.name for item in w_stella._generated_itempool]
        self.assertEqual(pool_names.count("Progressive Stellazzio"), 13)
        self.assertEqual(
            w_stella.create_item("Progressive Stellazzio").classification,
            ItemClassification.progression_deprioritized_skip_balancing,
        )
        self.assertEqual(w_stella.fill_slot_data()["stellazzio_side_quest"], 1)

        for coin in legacy_coins:
            self.assertNotIn(f"Treno/Queen’s House (Map 911) - Main [0] ({coin})", location_table)
        self.assertNotIn("Treno/Queen’s House (Map 1911) - Queen Stella [3] (Hammer)", location_table)
        self.assertNotIn("Treno/Queen’s House (Map 1911) - Main [0] (Aries)", location_table)

        state = MockState(player=1)
        pinion_loc = w_stella.get_location("Treno/Queen’s House (Map 911) - Queen Stella [3] (Phoenix Pinion)")
        blood_loc = w_stella.get_location("Treno/Queen’s House (Map 911) - Queen Stella [3] (Blood Sword)")
        elixir_loc = w_stella.get_location("Treno/Queen’s House (Map 911) - Queen Stella [3] (Elixir)")
        belt_loc = w_stella.get_location("Treno/Queen’s House (Map 911) - Queen Stella [3] (Black Belt)")
        ring_loc = w_stella.get_location("Treno/Queen’s House (Map 911) - Queen Stella [3] (Rosetta Ring)")
        robe_loc = w_stella.get_location("Treno/Queen’s House (Map 911) - Queen Stella [3] (Robe of Lords)")
        hammer_loc = w_stella.get_location("Treno/Queen’s House (Map 911) - Queen Stella [3] (Hammer)")
        quans_ophiuchus = w_stella.get_location("Quan’s/Cave (Map 1950) - Region7 [7] (Ophiuchus)")

        self.assertFalse(pinion_loc.access_rule(state))
        state.collect("Progressive Stellazzio")
        self.assertFalse(pinion_loc.access_rule(state))
        state.collect("Progressive Stellazzio")
        self.assertTrue(pinion_loc.access_rule(state))
        self.assertFalse(blood_loc.access_rule(state))

        for _ in range(2):
            state.collect("Progressive Stellazzio")
        self.assertTrue(blood_loc.access_rule(state))
        self.assertFalse(elixir_loc.access_rule(state))

        for _ in range(2):
            state.collect("Progressive Stellazzio")
        self.assertTrue(elixir_loc.access_rule(state))
        self.assertFalse(belt_loc.access_rule(state))

        for _ in range(2):
            state.collect("Progressive Stellazzio")
        self.assertTrue(belt_loc.access_rule(state))
        self.assertFalse(ring_loc.access_rule(state))

        for _ in range(2):
            state.collect("Progressive Stellazzio")
        self.assertTrue(ring_loc.access_rule(state))
        self.assertFalse(robe_loc.access_rule(state))

        for _ in range(2):
            state.collect("Progressive Stellazzio")
        self.assertTrue(robe_loc.access_rule(state))
        self.assertTrue(quans_ophiuchus.access_rule(state))
        self.assertFalse(hammer_loc.access_rule(state))

        state.collect("Progressive Stellazzio")
        self.assertTrue(hammer_loc.access_rule(state))

    def test_coffee_side_quest_option(self):
        """Verify Progressive Rare Coffee default-off exclusion, slot_data, and enabled Morrid turn-in rule."""
        from world.items import ITEM_BASE_ID
        from world.locations import LOCATION_BASE_ID

        self.assertIn("Progressive Rare Coffee", item_table)
        self.assertEqual(item_table["Progressive Rare Coffee"].code, ITEM_BASE_ID + 1023)
        self.assertEqual(
            item_table["Progressive Rare Coffee"].classification,
            ItemClassification.progression_deprioritized_skip_balancing,
        )

        morrid_loc_name = "Mountain/Shack (Map 457) - Morrid [4] (Mini-Prima Vista)"
        self.assertIn(morrid_loc_name, location_table)
        self.assertEqual(location_table[morrid_loc_name].code, LOCATION_BASE_ID + 457004)
        self.assertEqual(location_table[morrid_loc_name].region, "Nolrich Heights")
        self.assertEqual(location_table[morrid_loc_name].item_type, "important_key_items")

        # 1. Default OFF (coffee_side_quest=0): Progressive Rare Coffee omitted from pool, Morrid EXCLUDED
        self.assertEqual(self.world.options.coffee_side_quest.value, 0)
        self.world.create_regions()
        self.world.create_items()
        self.world.set_rules()

        default_pool_names = [item.name for item in self.world._generated_itempool]
        self.assertNotIn("Progressive Rare Coffee", default_pool_names)
        self.assertEqual(self.world.create_item("Progressive Rare Coffee").classification, ItemClassification.filler)
        self.assertEqual(self.world.fill_slot_data()["coffee_side_quest"], 0)

        loc_off = self.world.get_location(morrid_loc_name)
        self.assertEqual(loc_off.progress_type, LocationProgressType.EXCLUDED)
        self.assertIsNone(loc_off.item)

        # 2. Enabled (coffee_side_quest=1): 3x Progressive Rare Coffee in pool, Morrid open, rule requires 3 copies
        w_coffee = FFIXWorld(MockMultiworld(), player=1)
        w_coffee.options = make_options(coffee_side_quest=CoffeeSideQuest(1))
        w_coffee.create_regions()
        w_coffee.create_items()
        w_coffee.set_rules()

        pool_names = [item.name for item in w_coffee._generated_itempool]
        self.assertEqual(pool_names.count("Progressive Rare Coffee"), 3)
        self.assertEqual(
            w_coffee.create_item("Progressive Rare Coffee").classification,
            ItemClassification.progression_deprioritized_skip_balancing,
        )
        self.assertEqual(w_coffee.fill_slot_data()["coffee_side_quest"], 1)

        loc_on = w_coffee.get_location(morrid_loc_name)
        self.assertNotEqual(loc_on.progress_type, LocationProgressType.EXCLUDED)
        self.assertIsNone(loc_on.item)

        state = MockState(player=1)
        self.assertFalse(loc_on.access_rule(state))
        state.collect("Progressive Rare Coffee", 2)
        self.assertFalse(loc_on.access_rule(state))
        state.collect("Progressive Rare Coffee", 1)
        self.assertTrue(loc_on.access_rule(state))

    def test_mognet_side_quest_option(self):
        """Verify mognet_side_quest default OFF exclusion, ON items/open locations, dead Kupo Nut omission, and rules."""
        self.assertIn("Kupo Nut", item_table)
        self.assertEqual(
            item_table["Kupo Nut"].classification,
            ItemClassification.progression_deprioritized_skip_balancing,
        )
        self.assertEqual(item_table["Kupo Nut"].game_id, 294)
        self.assertIn("Superslick", item_table)
        self.assertEqual(item_table["Superslick"].classification, ItemClassification.progression)
        self.assertEqual(item_table["Superslick"].game_id, 324)

        all_mognet_locs = [
            name for name, data in location_table.items()
            if data.code is not None and any(marker in name for marker in _MOGNET_QUEST_LOCATIONS)
        ]
        active_mognet_locs = [name for name in all_mognet_locs if _is_active_mognet_quest_location(name)]
        dead_kupo_locs = [name for name in all_mognet_locs if _is_dead_kupo_nut_location(name)]
        self.assertEqual(len(all_mognet_locs), 68)
        self.assertEqual(len(active_mognet_locs), 15)
        self.assertEqual(len(dead_kupo_locs), 53)
        self.assertEqual(len(_MOGNET_RELAY_KUPO_NUT_LOCATIONS), 6)

        # 1. Default OFF (mognet_side_quest=0): 15 active locations EXCLUDED (unfilled); 53 dead omitted; items omitted
        self.assertEqual(self.world.options.mognet_side_quest.value, 0)
        self.world.create_regions()
        self.world.create_items()
        self.world.set_rules()

        default_pool_names = [item.name for item in self.world._generated_itempool]
        self.assertNotIn("Kupo Nut", default_pool_names)
        self.assertNotIn("Superslick", default_pool_names)
        self.assertEqual(self.world.create_item("Kupo Nut").classification, ItemClassification.filler)
        self.assertEqual(self.world.create_item("Superslick").classification, ItemClassification.filler)
        self.assertEqual(self.world.fill_slot_data()["mognet_side_quest"], 0)

        for loc_name in active_mognet_locs:
            loc = self.world.get_location(loc_name)
            self.assertEqual(loc.progress_type, LocationProgressType.EXCLUDED, f"{loc_name} should be EXCLUDED when OFF")
            self.assertIsNone(loc.item, f"{loc_name} should stay unfilled when mognet_side_quest=0")
        for loc_name in dead_kupo_locs:
            with self.assertRaises(KeyError):
                self.world.get_location(loc_name)

        # 2. Enabled (mognet_side_quest=1): 6x Kupo Nut + 1x Superslick in pool; 15 active open; 53 dead omitted
        w_mognet = FFIXWorld(MockMultiworld(), player=1)
        w_mognet.options = make_options(mognet_side_quest=MognetSideQuest(1))
        w_mognet.create_regions()
        w_mognet.create_items()
        w_mognet.set_rules()

        pool_names = [item.name for item in w_mognet._generated_itempool]
        self.assertEqual(pool_names.count("Kupo Nut"), 6)
        self.assertEqual(pool_names.count("Superslick"), 1)
        self.assertEqual(
            w_mognet.create_item("Kupo Nut").classification,
            ItemClassification.progression_deprioritized_skip_balancing,
        )
        self.assertEqual(w_mognet.create_item("Superslick").classification, ItemClassification.progression)
        self.assertEqual(w_mognet.fill_slot_data()["mognet_side_quest"], 1)

        for loc_name in active_mognet_locs:
            loc = w_mognet.get_location(loc_name)
            self.assertNotEqual(loc.progress_type, LocationProgressType.EXCLUDED, f"{loc_name} should be open when ON")
            self.assertIsNone(loc.item, f"{loc_name} should remain open in randomized pool when ON")

        for loc_name in dead_kupo_locs:
            with self.assertRaises(KeyError):
                w_mognet.get_location(loc_name)

        # 3. Verify softlock-free Gizamaluke Kupo Nut turn-in rules
        empty_state = MockState(player=1)
        holy_bell = w_mognet.get_location("Gizamaluke/Cavern (Map 706) - Moogle Male [8] (Holy Bell)")
        elixir = w_mognet.get_location("Gizamaluke/Cavern (Map 706) - Moogle Male [8] (Elixir)")
        ether = w_mognet.get_location("Gizamaluke/Cavern (Map 706) - Moogle Male [8] (Ether)")

        self.assertTrue(holy_bell.access_rule(empty_state))
        self.assertFalse(elixir.access_rule(empty_state))
        empty_state.collect("Kupo Nut", 5)
        self.assertFalse(elixir.access_rule(empty_state))
        self.assertFalse(ether.access_rule(empty_state))
        empty_state.collect("Kupo Nut", 1)
        self.assertTrue(elixir.access_rule(empty_state))
        self.assertTrue(ether.access_rule(empty_state))

        # 4. Verify Mognet Central Protect Ring requires Superslick
        artemicion = w_mognet.get_location("Mognet Central (Map 3100) - Artemicion [2] (Protect Ring)")
        self.assertFalse(artemicion.access_rule(empty_state))
        empty_state.collect("Superslick", 1)
        self.assertTrue(artemicion.access_rule(empty_state))

        # 5. Verify progressive can_reach chain across Disc 4 Mognet Central relay and Ruby Superslick
        class RegionMockState(MockState):
            def __init__(self, reachable):
                super().__init__(player=1)
                self.reachable = set(reachable)

            def can_reach(self, spot_name: str, spot_type: str = "Region", player: int = 1) -> bool:
                return spot_name in self.reachable

        atla_loc = w_mognet.get_location("Burmecia/Vault (Map 764) - Moogle Male [4] (Kupo Nut)")
        mois_loc = w_mognet.get_location("Marsh/Thicket (Map 662) - Moogle Male [6] (Kupo Nut)")
        ruby_loc = w_mognet.get_location("Alexandria/Mini-Theate (Map 2457) - Ruby [3] (Superslick)")

        self.assertFalse(atla_loc.access_rule(RegionMockState(set())))
        self.assertTrue(atla_loc.access_rule(RegionMockState({"Alexandria (Disc 4)"})))
        self.assertFalse(mois_loc.access_rule(RegionMockState({"Alexandria (Disc 4)", "Burmecia", "Black Mage Village (Disc 4)"})))
        self.assertTrue(mois_loc.access_rule(RegionMockState({"Alexandria (Disc 4)", "Burmecia", "Black Mage Village (Disc 4)", "Ipsen Castle"})))
        self.assertFalse(ruby_loc.access_rule(RegionMockState({"Alexandria (Disc 4)", "Burmecia", "Black Mage Village (Disc 4)", "Ipsen Castle", "Lachenta Wetlands"})))
        self.assertTrue(ruby_loc.access_rule(RegionMockState({"Alexandria (Disc 4)", "Burmecia", "Black Mage Village (Disc 4)", "Ipsen Castle", "Lachenta Wetlands", "Daguerreo"})))

    def test_protect_ring_side_quest_option(self):
        """Verify protect_ring_side_quest defaults to OFF (EXCLUDED, unfilled) and opens when ON."""
        loc_name = "Lindblum/Hideout (Map 2112) - ChestA [10] (Protect Ring)"

        self.world.create_regions()
        self.world.create_items()
        self.world.set_rules()
        self.assertEqual(self.world.options.protect_ring_side_quest.value, 0)
        self.assertEqual(self.world.fill_slot_data()["protect_ring_side_quest"], 0)
        loc_off = self.world.get_location(loc_name)
        self.assertEqual(loc_off.progress_type, LocationProgressType.EXCLUDED)
        self.assertIsNone(loc_off.item)

        w_on = FFIXWorld(MockMultiworld(), player=1)
        w_on.options = make_options(protect_ring_side_quest=ProtectRingSideQuest(1))
        w_on.create_regions()
        w_on.create_items()
        w_on.set_rules()
        self.assertEqual(w_on.fill_slot_data()["protect_ring_side_quest"], 1)

        loc_on = w_on.get_location(loc_name)
        self.assertNotEqual(loc_on.progress_type, LocationProgressType.EXCLUDED)
        self.assertIsNone(loc_on.item)

    def test_new_side_quest_options_rules_and_yaml_sync(self):
        """Verify all 8 new sidequest options default OFF->EXCLUDED, open when ON, enforce rules, and match FF9_Player.yaml."""
        w_off = FFIXWorld(MockMultiworld(), player=1)
        w_off.options = make_options(
            randomize_items=RandomizeItems(1),
            randomize_hidden_chests=RandomizeHiddenChests(1),
            randomize_card_pickups=RandomizeCardPickups(1),
            randomize_gil_rewards=RandomizeGilRewards(1),
            superboss_checks=SuperbossChecks(0),
        )
        w_off.create_regions()
        w_off.create_items()
        w_off.set_rules()

        new_opt_keys = (
            "jump_rope_side_quest",
            "hippaul_racing_side_quest",
            "frog_catching_side_quest",
            "stiltzkin_side_quest",
            "excalibur_side_quest",
            "rank_s_side_quest",
            "excalibur_ii_side_quest",
            "card_tournament_side_quest",
        )
        sd_off = w_off.fill_slot_data()
        for key in new_opt_keys:
            self.assertEqual(getattr(w_off.options, key).value, 0)
            self.assertEqual(sd_off[key], 0)

        sample_excluded = (
            "Alexandria/Square (Map 103) - Alexandrian GirlB [8] (10 Gil)",
            "Alexandria/Square (Map 103) - Alexandrian GirlB [8] (King of Jump Rope)",
            "Alexandria/Main Street (Map 1850) - Hippolady [7] (Item_524)",
            "Alexandria/Main Street (Map 1850) - Hippolady [7] (Athlete Queen)",
            "Marsh/Pond (Map 656) - Main [0] (Ore)",
            "Marsh/Pond (Map 656) - Main [0] (Battle Boots)",
            "Marsh/Pond (Map 656) - Main [0] (Gastro Fork)",
            "Burmecia/Vault (Map 764) - Stiltzkin [9] (Soft)",
            "Alexandria/Steeple (Map 2456) - Stiltzkin [12] (Ribbon)",
            "Daguerreo/2nd Floor (Map 2803) - GrandpaC [23] (Excalibur)",
            "Daguerreo/Entrance (Map 2800) - Main [0] (Rank S Medal)",
            "Memoria/Gate to Space (Map 2919) - Code3 [3] (Excalibur II)",
            "Treno/Card Stadium (Map 1903) - Main [0] (Rebirth Ring)",
            "Treno/Knight\u2019s House (Map 910) - Main [0] (Item_557)",
            "Treno/Knight\u2019s House (Map 1910) - Main [0] (15000 Gil)",
            "Treno/Knight\u2019s House (Map 1916) - Main [0] (Running Shoes)",
            "Treno/Knight\u2019s House (Map 1917) - Main [0] (Circlet)",
        )
        for loc_name in sample_excluded:
            loc = w_off.get_location(loc_name)
            self.assertEqual(loc.progress_type, LocationProgressType.EXCLUDED, f"{loc_name} should be EXCLUDED when OFF")
            self.assertIsNone(loc.item, f"{loc_name} should remain unfilled when OFF")

        with self.assertRaises(KeyError):
            w_off.get_location("Treno/Tot Residence (Map 1914) - Doctor Tot [6] (Item_531)")

        # 2. All ON (including superboss_checks=1): sidequests & Treno beast drops open; Doctor Tot remains omitted
        w_on = FFIXWorld(MockMultiworld(), player=1)
        w_on.options = make_options(
            randomize_items=RandomizeItems(1),
            randomize_hidden_chests=RandomizeHiddenChests(1),
            randomize_card_pickups=RandomizeCardPickups(1),
            randomize_gil_rewards=RandomizeGilRewards(1),
            jump_rope_side_quest=JumpRopeSideQuest(1),
            hippaul_racing_side_quest=HippaulRacingSideQuest(1),
            frog_catching_side_quest=FrogCatchingSideQuest(1),
            stiltzkin_side_quest=StiltzkinSideQuest(1),
            excalibur_side_quest=ExcaliburSideQuest(1),
            rank_s_side_quest=RankSSideQuest(1),
            excalibur_ii_side_quest=ExcaliburIISideQuest(1),
            card_tournament_side_quest=CardTournamentSideQuest(1),
            superboss_checks=SuperbossChecks(1),
        )
        w_on.create_regions()
        w_on.create_items()
        w_on.set_rules()

        sd_on = w_on.fill_slot_data()
        for key in new_opt_keys:
            self.assertEqual(sd_on[key], 1)

        for loc_name in sample_excluded:
            loc = w_on.get_location(loc_name)
            self.assertNotEqual(loc.progress_type, LocationProgressType.EXCLUDED, f"{loc_name} should be open when ON")
            self.assertIsNone(loc.item, f"{loc_name} should be open in pool when ON")

        with self.assertRaises(KeyError):
            w_on.get_location("Treno/Tot Residence (Map 1914) - Doctor Tot [6] (Item_531)")

        # 3. Verify sidequest access rules
        class RegionMockState(MockState):
            def __init__(self, reachable=()):
                super().__init__(player=1)
                self.reachable = set(reachable)

            def can_reach(self, spot_name: str, spot_type: str = "Region", player: int = 1) -> bool:
                return spot_name in self.reachable

        empty_state = RegionMockState()
        quina_only = RegionMockState()
        quina_only.collect("Unlock Quina")
        quina_ocean = RegionMockState()
        quina_ocean.collect("Unlock Quina")
        quina_ocean.collect("Blue Narciss")
        quina_air = RegionMockState()
        quina_air.collect("Unlock Quina")
        quina_air.collect("Progressive Airship")

        for reward in ("Ore", "Ether", "Silk Robe"):
            frog_loc = w_on.get_location(f"Marsh/Pond (Map 656) - Main [0] ({reward})")
            self.assertFalse(frog_loc.access_rule(empty_state))
            self.assertTrue(frog_loc.access_rule(quina_only))

        for reward in ("Elixir", "Silver Fork"):
            frog_loc = w_on.get_location(f"Marsh/Pond (Map 656) - Main [0] ({reward})")
            self.assertFalse(frog_loc.access_rule(quina_only))
            self.assertTrue(frog_loc.access_rule(quina_ocean))
            self.assertTrue(frog_loc.access_rule(quina_air))

        for reward in ("Bistro Fork", "Battle Boots", "Gastro Fork"):
            frog_loc = w_on.get_location(f"Marsh/Pond (Map 656) - Main [0] ({reward})")
            self.assertFalse(frog_loc.access_rule(quina_only))
            self.assertFalse(frog_loc.access_rule(quina_ocean))
            self.assertTrue(frog_loc.access_rule(quina_air))

        stiltzkin_ribbon = w_on.get_location("Alexandria/Steeple (Map 2456) - Stiltzkin [12] (Ribbon)")
        stiltzkin_regs = ("Burmecia", "Cleyra", "Fossil Roo", "Conde Petie", "Alexandria (Disc 3)", "Oeilvert", "Terra")
        self.assertFalse(stiltzkin_ribbon.access_rule(RegionMockState(stiltzkin_regs[:-1])))
        self.assertTrue(stiltzkin_ribbon.access_rule(RegionMockState(stiltzkin_regs)))

        excal_loc = w_on.get_location("Daguerreo/2nd Floor (Map 2803) - GrandpaC [23] (Excalibur)")
        self.assertFalse(excal_loc.access_rule(RegionMockState()))
        self.assertTrue(excal_loc.access_rule(RegionMockState(["Treno (Disc 3)"])))

        rank_s_loc = w_on.get_location("Daguerreo/Entrance (Map 2800) - Main [0] (Rank S Medal)")
        self.assertFalse(rank_s_loc.access_rule(empty_state))
        sky_only = RegionMockState()
        sky_only.collect("Progressive Chocobo", 5)
        self.assertFalse(rank_s_loc.access_rule(sky_only))
        sky_only.collect("Progressive Airship", 1)
        self.assertTrue(rank_s_loc.access_rule(sky_only))

        # 4. templates/FF9_Player.yaml keys must match FFIXOptions 1:1
        yaml_path = os.path.join(REPO_ROOT, "templates", "FF9_Player.yaml")
        with open(yaml_path, "r", encoding="utf-8") as yf:
            yaml_keys = set(re.findall(r"^\s{2}([a-z0-9_]+):", yf.read(), re.M))
        opt_keys = {f.name for f in dataclasses.fields(FFIXOptions)}
        self.assertEqual(yaml_keys, opt_keys)

    def test_prima_vista_cargo_room_map_51_permanently_omitted(self):
        """Prima Vista/Cargo Room (Map 51) Code8 and Code9 are unreachable and must never be generated."""
        w = FFIXWorld(MockMultiworld(), player=1)
        w.options = make_options(
            randomize_hidden_chests=RandomizeHiddenChests(1),
            randomize_gil_rewards=RandomizeGilRewards(1),
        )
        w.create_regions()
        w.create_items()
        w.set_rules()

        for loc_name in (
            "Prima Vista/Cargo Room (Map 51) - Code8 [8] (Potion)",
            "Prima Vista/Cargo Room (Map 51) - Code9 [9] (47 Gil)",
        ):
            with self.assertRaises(KeyError):
                w.get_location(loc_name)

    def test_frog_catching_and_chocobo_points_multiplier_options(self):
        """Verify frog_catching_multiplier (default 5, [1, 99]) and chocobo_points_multiplier (default 10, [1, 50]) export in slot_data."""
        self.assertEqual(self.world.options.frog_catching_multiplier.value, 5)
        self.assertEqual(self.world.options.chocobo_points_multiplier.value, 10)
        default_sd = self.world.fill_slot_data()
        self.assertEqual(default_sd["frog_catching_multiplier"], 5)
        self.assertEqual(default_sd["chocobo_points_multiplier"], 10)

        self.assertEqual(FrogCatchingMultiplier(0).value, 1)
        self.assertEqual(FrogCatchingMultiplier(200).value, 99)
        self.assertEqual(ChocoboPointsMultiplier(0).value, 1)
        self.assertEqual(ChocoboPointsMultiplier(200).value, 50)

        w_custom = FFIXWorld(MockMultiworld(), player=1)
        w_custom.options = make_options(
            frog_catching_multiplier=FrogCatchingMultiplier(99),
            chocobo_points_multiplier=ChocoboPointsMultiplier(50),
        )
        sd_custom = w_custom.fill_slot_data()
        self.assertEqual(sd_custom["frog_catching_multiplier"], 99)
        self.assertEqual(sd_custom["chocobo_points_multiplier"], 50)

        w_vanilla = FFIXWorld(MockMultiworld(), player=1)
        w_vanilla.options = make_options(
            frog_catching_multiplier=FrogCatchingMultiplier(1),
            chocobo_points_multiplier=ChocoboPointsMultiplier(1),
        )
        sd_vanilla = w_vanilla.fill_slot_data()
        self.assertEqual(sd_vanilla["frog_catching_multiplier"], 1)
        self.assertEqual(sd_vanilla["chocobo_points_multiplier"], 1)


if __name__ == "__main__":
    unittest.main()
