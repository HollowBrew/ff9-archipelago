import os
import re
import unittest

from tests.world._helpers import FFIXWorldTestCase, MockMultiworld, MockState, REPO_ROOT, make_options
from world import FFIXWorld, LocationProgressType
from world.items import ITEM_BASE_ID, ItemClassification, item_table
from world.locations import LOCATION_BASE_ID, location_table
from world.options import (
    AllPasses,
    BoostedCardDrops,
    CardSanity,
    CardTournamentSideQuest,
    ChocoboSideQuest,
    CoffeeSideQuest,
    DisabledAreas,
    EarlyAirship,
    ExcaliburIISideQuest,
    ExcaliburSideQuest,
    FrogCatchingSideQuest,
    Goal,
    HippaulRacingSideQuest,
    JumpRopeSideQuest,
    MognetSideQuest,
    RandomizeCardPickups,
    RandomizeChests,
    RandomizeGilRewards,
    RandomizeHiddenChests,
    RandomizeItems,
    RankSSideQuest,
    ShopSanity,
    BossSanity,
    StellazzioSideQuest,
    StiltzkinSideQuest,
)


class TestFFIXRules(FFIXWorldTestCase):
    def test_logic_rules_gizamaluke(self):
        """Verify Gizamaluke Grotto logic access."""
        self.world.create_regions()
        self.world.set_rules()

        entrance = self.world.get_entrance("Enter Gizamaluke")
        state = MockState(player=1)

        # Without bell -> blocked
        self.assertFalse(entrance.access_rule(state))

        # With Gizamaluke Bell -> allowed
        state.collect("Gizamaluke Bell")
        self.assertTrue(entrance.access_rule(state))


    def test_logic_rules_memoria_and_endgame(self):
        """Verify Memoria requires Memoria Shard + flight alone, and Crystal World requires all 4 mirrors."""
        self.world.create_regions()
        self.world.set_rules()

        enter_memoria = self.world.get_entrance("Enter Memoria")
        gate_crystal = self.world.get_entrance("Gate to Crystal World")
        state = MockState(player=1)

        # Missing Memoria Shard -> Memoria blocked even with Invincible
        state.collect("Progressive Airship", 2)
        self.assertFalse(enter_memoria.access_rule(state))

        # Memoria Shard + Invincible unlocks Memoria without Mirrors
        state.collect("Memoria Shard")
        self.assertTrue(enter_memoria.access_rule(state))

        # Crystal World still requires all 4 Mirrors
        state.collect("Earth Mirror")
        state.collect("Fire Mirror")
        state.collect("Water Mirror")
        self.assertFalse(gate_crystal.access_rule(state))
        state.collect("Wind Mirror")
        self.assertTrue(gate_crystal.access_rule(state))



    def test_logic_rules_chocobo_pre_awakened(self):
        """Verify Chocobo abilities work immediately without awaken_chocobo or Choco Awakened."""
        self.world.options.chocobo_side_quest = ChocoboSideQuest(1)
        self.world.create_regions()
        self.world.set_rules()

        self.assertNotIn("Choco Awakened", item_table)
        self.assertFalse(any("Awaken Choco" in loc.name for r in self.world._regions_dict.values() for loc in r.locations))

        reef_loc = self.world.get_location("Chocograph #10: Bird's-Eye Lagoon")
        state = MockState(player=1)
        state.collect("Blue Narciss")
        state.collect("Progressive Chocograph", 10)
        self.assertFalse(reef_loc.access_rule(state))

        # Reaching Tier 2 (+ ocean travel + Chocograph x10) is immediately sufficient without Mist Continent
        state.collect("Progressive Chocobo", 2)
        self.assertTrue(reef_loc.access_rule(state))

        # Verify Defeat Ozma standalone option is not exposed in Goal
        self.assertFalse(hasattr(Goal, "option_defeat_ozma"))


    def test_disc4_open_world_region_graph_and_gates(self):
        """Verify Disc 4 Open-World region graph starts on Mist Continent and gates towns by their Pass/Key Items."""
        self.world.create_regions()
        self.world.set_rules()

        # Menu connects directly to Mist Continent without linear prologue
        menu_region = self.world.get_region("Menu")
        exit_names = [e.name for e in menu_region.exits]
        self.assertIn("Start Game", exit_names)
        start_entrance = self.world.get_entrance("Start Game")
        self.assertEqual(start_entrance.connected_region.name, "Eunorus Plains")

        # Verify King Ed Plains (reachable on foot from Eunorus Plains) has plenty of Sphere 0 checks
        king_ed_region = self.world.get_region("King Ed Plains")
        self.assertGreaterEqual(len(king_ed_region.locations), 9)

        # Verify town/dungeon entrance gates match APEntranceManager
        gate_expectations = [
            ("Enter Alexandria (Disc 1)", ["Progressive Alexandria Pass"]),
            ("Enter Lindblum (Disc 1)", ["Progressive Lindblum Pass"]),
            ("Enter Dali (Disc 1)", ["Progressive Dali Pass"]),
            ("Enter Treno (Disc 2)", ["Progressive Treno Crest"]),
            ("Enter Evil Forest", ["Evil Forest Pass"]),
            ("Enter Ice Cavern", ["Water Mirror"]),
            ("Enter Gizamaluke", ["Gizamaluke Bell"]),
            ("Enter Burmecia", ["Protection Bell"]),
            ("Enter Cleyra", ["Wind Mirror"]),
            ("Enter Fossil Roo", ["Continental Gate Key"]),
            ("Enter Conde Petie", ["Conde Petie Pass"]),
            ("Enter Black Mage Village (Disc 2)", ["Progressive Black Mage Pass"]),
            ("Enter Madain Sari", ["Madain Sari Pass"]),
            ("Enter Iifa Tree", ["Iifa Tree Spores"]),
            ("Enter Desert Palace", ["Desert Palace Key", "Unlock Eiko"]),
            ("Enter Oeilvert", ["Gulug Stone", "Blue Narciss"]),
            ("Enter Esto Gaza", ["Esto Gaza Pass", "Blue Narciss"]),
            ("Enter Mount Gulug", ["Fire Mirror"]),
            ("Enter Ipsen Castle", ["Ipsen Mirror", "Blue Narciss"]),
        ]

        for entrance_name, required_items in gate_expectations:
            entrance = self.world.get_entrance(entrance_name)
            empty_state = MockState(player=1)
            self.assertFalse(
                entrance.access_rule(empty_state),
                f"Entrance '{entrance_name}' should be locked without {required_items}"
            )

            unlocked_state = MockState(player=1)
            for item in required_items:
                unlocked_state.collect(item)
            self.assertTrue(
                entrance.access_rule(unlocked_state),
                f"Entrance '{entrance_name}' should be unlocked with {required_items}"
            )

        # Verify one-way tunnel paths (Fossil Roo, Gizamaluke's Grotto, Ice Cavern) and bidirectional Mountain Path pass gate
        donna_exits = {e.name for e in self.world.get_region("Donna Plains").exits}
        self.assertNotIn("Enter Fossil Roo from Outer", donna_exits)
        fossil_exits = {e.name for e in self.world.get_region("Fossil Roo").exits}
        self.assertIn("Emerge onto Outer Continent", fossil_exits)
        self.assertNotIn("Emerge onto Mist Continent", fossil_exits)

        daines_exits = {e.name for e in self.world.get_region("Daines-Horse Basin").exits}
        self.assertNotIn("Enter Gizamaluke North", daines_exits)
        giz_exits = {e.name for e in self.world.get_region("Gizamaluke Grotto").exits}
        self.assertIn("Exit Gizamaluke North", giz_exits)

        pualei_exits = {e.name for e in self.world.get_region("Pualei Plains").exits}
        lucid_exits = {e.name for e in self.world.get_region("Lucid Plains").exits}
        self.assertIn("Pualei Plains -> Donna", pualei_exits)
        self.assertIn("Lucid Plains -> Donna", lucid_exits)
        for mountain_crossing in (
            "Donna -> Pualei Plains",
            "Pualei Plains -> Donna",
            "Donna -> Lucid Plains",
            "Lucid Plains -> Donna",
        ):
            ent = self.world.get_entrance(mountain_crossing)
            self.assertFalse(ent.access_rule(MockState(player=1)))
            has_pass = MockState(player=1)
            has_pass.collect("Conde Petie Pass")
            self.assertTrue(ent.access_rule(has_pass))

        gunitas_exits = {e.name for e in self.world.get_region("Gunitas Basin").exits}
        nolrich_exits = {e.name for e in self.world.get_region("Nolrich Heights").exits}
        ice_exits = {e.name for e in self.world.get_region("Ice Cavern").exits}
        self.assertIn("Enter Ice Cavern", gunitas_exits)
        self.assertNotIn("Enter Ice Cavern", nolrich_exits)
        self.assertIn("Exit Ice Cavern North", ice_exits)

        # Verify progressive multi-era town passes unlock each disc era in order
        progressive_town_tiers = [
            ("Progressive Alexandria Pass", ((1, 1), (2, 2), (3, 3), (4, 4)), "Alexandria"),
            ("Progressive Lindblum Pass", ((1, 1), (2, 2), (3, 4)), "Lindblum"),
            ("Progressive Dali Pass", ((1, 1), (2, 4)), "Dali"),
            ("Progressive Treno Crest", ((1, 2), (2, 3)), "Treno"),
            ("Progressive Black Mage Pass", ((1, 2), (2, 4)), "Black Mage Village"),
        ]
        for pass_name, tiers, town_name in progressive_town_tiers:
            for req_count, disc in tiers:
                ent = self.world.get_entrance(f"Enter {town_name} (Disc {disc})")
                insufficient = MockState(player=1)
                if req_count > 1:
                    insufficient.collect(pass_name, req_count - 1)
                self.assertFalse(ent.access_rule(insufficient), f"{ent.name} should require {req_count}x {pass_name}")
                sufficient = MockState(player=1)
                sufficient.collect(pass_name, req_count)
                self.assertTrue(ent.access_rule(sufficient), f"{ent.name} should unlock with {req_count}x {pass_name}")


    def test_disabled_areas_exclusion_and_filler(self):
        """Verify that disabling areas marks their locations EXCLUDED (unfilled) and caps non-filler items."""
        world = FFIXWorld(MockMultiworld(), player=1)
        world.options = make_options(disabled_areas=DisabledAreas({"Desert Palace", "Oeilvert"}))
        world.create_regions()

        dp_locs = [loc for loc in world.multiworld.regions if loc.name == "Desert Palace"][0].locations
        self.assertTrue(len(dp_locs) > 0)
        for loc in dp_locs:
            self.assertEqual(loc.progress_type, LocationProgressType.EXCLUDED)

        world.create_items()

        for region in world.multiworld.regions:
            if region.name in ("Desert Palace", "Oeilvert"):
                for spot in region.locations:
                    if spot.code is not None:
                        self.assertEqual(spot.progress_type, LocationProgressType.EXCLUDED)
                        self.assertIsNone(spot.item, f"EXCLUDED location {spot.name} should stay unfilled for multiworld fill")

        open_locs = [
            loc for r in world._regions_dict.values()
            for loc in r.locations if loc.code is not None and loc.item is None
        ]
        non_excl_count = sum(1 for loc in open_locs if loc.progress_type != LocationProgressType.EXCLUDED)
        non_filler_count = sum(
            1 for it in world._generated_itempool
            if (ItemClassification.progression in it.classification or ItemClassification.useful in it.classification)
        )
        self.assertEqual(len(world._generated_itempool), len(open_locs))
        self.assertLessEqual(non_filler_count, non_excl_count)

    def test_evil_forest_has_own_key_and_region(self):
        """Evil Forest (maps 200..269) needs its own pass, region, and entrance rule."""
        self.assertIn("Evil Forest Pass", item_table)
        self.assertEqual(item_table["Evil Forest Pass"].game_id, 285)
        self.assertIn("Evil Forest", DisabledAreas.valid_keys)
        for name, data in location_table.items():
            if data.item_type in ("bosses", "superbosses"):
                continue
            m = re.search(r"\(Map (\d+)\)", name)
            if m and 200 <= int(m.group(1)) <= 269:
                self.assertEqual(data.region, "Evil Forest", name)
            elif data.region == "Evil Forest":
                self.fail(f"{name} is in Evil Forest region but is outside maps 200..269")

        world = FFIXWorld(MockMultiworld(), player=1)
        world.options = make_options(disabled_areas=DisabledAreas(set()))
        world.create_regions()
        self.assertTrue(any(r.name == "Evil Forest" for r in world.multiworld.regions))

    def test_item_type_toggles(self):
        """Verify field item-type toggle defaults, omission of dead/missable checks, and category filtering."""
        from world import _is_permanently_omitted_location

        self.assertIn("important_key_items", self.world._get_enabled_location_types())
        self.assertEqual(self.world.options.randomize_items.value, 1)
        self.assertEqual(self.world.options.randomize_chests.value, 1)
        self.assertEqual(self.world.options.randomize_hidden_chests.value, 0)
        self.assertEqual(self.world.options.randomize_card_pickups.value, 0)
        self.assertEqual(self.world.options.randomize_gil_rewards.value, 0)
        self.assertEqual(self.world.options.card_sanity.value, 0)
        self.assertEqual(self.world.options.boosted_card_drops.value, 1)
        self.assertEqual(self.world.options.shop_sanity.value, 1)
        self.assertEqual(self.world.options.boss_sanity.value, 1)

        # All field categories ON (shop_sanity=0, boss_sanity=0, superboss_checks=0, side quests ON) -> 508 field locations
        w_all_field = FFIXWorld(MockMultiworld(), player=1)
        w_all_field.options = make_options(
            randomize_items=RandomizeItems(1),
            randomize_chests=RandomizeChests(1),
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
            shop_sanity=ShopSanity(0),
            boss_sanity=BossSanity(0),
        )
        w_all_field.create_regions()
        w_all_field.create_items()
        all_coded = sum(1 for r in w_all_field._regions_dict.values() for l in r.locations if l.code is not None)
        self.assertEqual(all_coded, 490)
        self.assertEqual(len(w_all_field._generated_itempool), 490)

        for omitted_loc_name in (
            "Hilda Garde 3/Deck (Map 2853) - Region8 [8] (Tent)",
            "Hilda Garde 3/Deck (Map 2853) - Code10 [10] (Elixir)",
            "L. Castle/Royal Cham. (Map 600) - Main [0] (5000 Gil)",
            "L. Castle/Royal Cham. (Map 600) - Main [0] (Master Hunter)",
            "L. Castle/Royal Cham. (Map 600) - Main [0] (Item_598)",
            "L. Castle/Royal Cham. (Map 600) - Main [0] (Coral Ring)",
            "Treno/Tot Residence (Map 1914) - Doctor Tot [6] (Item_531)",
            "Prima Vista/Cargo Room (Map 51) - Code8 [8] (Potion)",
            "Prima Vista/Cargo Room (Map 51) - Code9 [9] (47 Gil)",
            "Lindblum/Hideout (Map 2112) - ChestA [10] (Protect Ring)",
        ):
            with self.assertRaises(KeyError):
                w_all_field.get_location(omitted_loc_name)

        toggles = [
            ("items", {"randomize_items": RandomizeItems(0)}),
            ("chests", {"randomize_chests": RandomizeChests(0)}),
            ("hidden_chests", {"randomize_hidden_chests": RandomizeHiddenChests(0)}),
            ("cards", {"randomize_card_pickups": RandomizeCardPickups(0)}),
            ("gil_rewards", {"randomize_gil_rewards": RandomizeGilRewards(0)}),
        ]
        for item_type, kwargs in toggles:
            expected_removed = sum(
                1 for n, d in location_table.items()
                if d.code is not None and d.item_type == item_type and not _is_permanently_omitted_location(n)
            )
            self.assertGreater(expected_removed, 0, f"Expected > 0 locations for {item_type}")
            base_kwargs = {
                "randomize_items": RandomizeItems(1),
                "randomize_chests": RandomizeChests(1),
                "randomize_hidden_chests": RandomizeHiddenChests(1),
                "randomize_card_pickups": RandomizeCardPickups(1),
                "randomize_gil_rewards": RandomizeGilRewards(1),
                "chocobo_side_quest": ChocoboSideQuest(1),
                "stellazzio_side_quest": StellazzioSideQuest(1),
                "coffee_side_quest": CoffeeSideQuest(1),
                "mognet_side_quest": MognetSideQuest(1),
                "jump_rope_side_quest": JumpRopeSideQuest(1),
                "hippaul_racing_side_quest": HippaulRacingSideQuest(1),
                "frog_catching_side_quest": FrogCatchingSideQuest(1),
                "stiltzkin_side_quest": StiltzkinSideQuest(1),
                "excalibur_side_quest": ExcaliburSideQuest(1),
                "rank_s_side_quest": RankSSideQuest(1),
                "excalibur_ii_side_quest": ExcaliburIISideQuest(1),
                "card_tournament_side_quest": CardTournamentSideQuest(1),
                "shop_sanity": ShopSanity(0),
                "boss_sanity": BossSanity(0),
            }
            base_kwargs.update(kwargs)
            w = FFIXWorld(MockMultiworld(), player=1)
            w.options = make_options(**base_kwargs)
            w.create_regions()
            w.create_items()
            count = sum(1 for r in w._regions_dict.values() for l in r.locations if l.code is not None)
            self.assertEqual(count, 490 - expected_removed, f"Mismatch when disabling {item_type}")
            self.assertEqual(len(w._generated_itempool), count)


    def test_ice_cavern_vivi_chest_rules(self):
        """Verify Ice Cavern and Cleyra mirror gates and that frozen Ice Cavern chests require Unlock Vivi."""
        self.assertNotIn("Ice Cavern Pass", item_table)
        self.assertNotIn("Cleyra Pass", item_table)
        self.assertNotIn("Gulug Crest", item_table)
        self.assertEqual(item_table["Water Mirror"].game_id, 265)
        self.assertEqual(item_table["Wind Mirror"].game_id, 266)
        self.assertEqual(item_table["Fire Mirror"].game_id, 264)

        self.world.create_regions()
        self.world.set_rules()

        vivi_chests = [
            "Ice Cavern/Icicle Fiel (Map 303) - ChestA [17] (Potion)",
            "Ice Cavern/Icicle Fiel (Map 303) - ChestA [19] (Elixir)",
            "Ice Cavern/Ice Path (Map 304) - ChestA [16] (Leather Wrist)",
        ]
        other_chest = self.world.get_location("Ice Cavern/Icicle Fiel (Map 303) - ChestA [18] (Mage Masher)")

        empty_state = MockState()
        vivi_state = MockState()
        vivi_state.collect("Unlock Vivi")

        enter_ice = self.world.get_entrance("Enter Ice Cavern")
        self.assertFalse(enter_ice.access_rule(empty_state))
        ice_mirror_state = MockState()
        ice_mirror_state.collect("Water Mirror")
        self.assertTrue(enter_ice.access_rule(ice_mirror_state))

        enter_cleyra = self.world.get_entrance("Enter Cleyra")
        self.assertFalse(enter_cleyra.access_rule(empty_state))
        cleyra_mirror_state = MockState()
        cleyra_mirror_state.collect("Wind Mirror")
        self.assertTrue(enter_cleyra.access_rule(cleyra_mirror_state))

        for loc_name in vivi_chests:
            loc = self.world.get_location(loc_name)
            self.assertEqual(loc.parent_region.name, "Ice Cavern")
            self.assertFalse(loc.access_rule(empty_state), f"{loc_name} should require Unlock Vivi")
            self.assertTrue(loc.access_rule(vivi_state), f"{loc_name} should be accessible with Unlock Vivi")

        self.assertEqual(other_chest.parent_region.name, "Ice Cavern")
        self.assertTrue(other_chest.access_rule(empty_state))


    def test_early_airship_shuffle_keys_and_chocobo_sidequest(self):
        """Verify early_airship, all_passes=1, and chocobo_side_quest=0 behavior."""
        mw = MockMultiworld()
        w = FFIXWorld(mw, player=1)
        w.options = make_options(
            early_airship=EarlyAirship(1),
            all_passes=AllPasses(1),
            chocobo_side_quest=ChocoboSideQuest(0),
        )
        w.create_regions()
        w.create_items()
        w.set_rules()

        self.assertEqual(mw.early_items[1].get("Progressive Airship"), 1)
        pre_names = {it.name for it in mw.precollected_items}
        pre_counts = {}
        for it in mw.precollected_items:
            pre_counts[it.name] = pre_counts.get(it.name, 0) + 1
        self.assertIn("Continental Gate Key", pre_names)
        self.assertEqual(pre_counts.get("Progressive Alexandria Pass"), 4)
        self.assertEqual(pre_counts.get("Progressive Lindblum Pass"), 3)
        self.assertEqual(pre_counts.get("Progressive Dali Pass"), 2)
        self.assertEqual(pre_counts.get("Progressive Treno Crest"), 2)
        self.assertEqual(pre_counts.get("Progressive Black Mage Pass"), 2)
        pool_names = {it.name for it in w._generated_itempool}
        self.assertNotIn("Continental Gate Key", pool_names)
        for mirror_name in ("Earth Mirror", "Fire Mirror", "Water Mirror", "Wind Mirror"):
            self.assertIn(mirror_name, pre_names)
            self.assertNotIn(mirror_name, pool_names)
        self.assertIn("Progressive Airship", pool_names)
        self.assertIn("Memoria Shard", pool_names)

        # Chocobo Forest should be marked EXCLUDED and unfilled when chocobo_side_quest=0
        forest_loc = w.get_location("Chocobo\u2019s Forest (Map 2950) - Moogle Male [9] (Robe of Lords)")
        self.assertEqual(forest_loc.progress_type, LocationProgressType.EXCLUDED)
        self.assertIsNone(forest_loc.item)

    def test_disabled_areas_multi_era_town_expansion(self):
        """Verify _get_disabled_areas expands multi-era towns to all of their disc regions."""
        mw = MockMultiworld()
        w = FFIXWorld(mw, player=1)
        w.options = make_options(
            disabled_areas=DisabledAreas({"Alexandria", "Lindblum", "Dali", "Treno", "Black Mage Village"}),
        )
        expanded = w._get_disabled_areas()
        expected_era_regions = (
            "Alexandria (Disc 1)", "Alexandria (Disc 2)", "Alexandria (Disc 3)", "Alexandria (Disc 4)",
            "Lindblum (Disc 1)", "Lindblum (Disc 2)", "Lindblum (Disc 4)",
            "Dali (Disc 1)", "Dali (Disc 4)",
            "Treno (Disc 2)", "Treno (Disc 3)",
            "Black Mage Village (Disc 2)", "Black Mage Village (Disc 4)",
        )
        for era_region in expected_era_regions:
            self.assertIn(era_region, expanded)

        w.create_regions()
        w.create_items()
        for era_region in expected_era_regions:
            region = w._regions_dict[era_region]
            for loc in region.locations:
                if loc.address is not None:
                    self.assertEqual(loc.progress_type, LocationProgressType.EXCLUDED)
                    self.assertIsNone(loc.item, f"EXCLUDED location in disabled region {era_region} should stay unfilled: {loc.name}")


    def test_terra_gate_rules(self):
        """Verify Enter Terra requires Shimmering Pearl, flight, and at least 2 party members."""
        self.assertIn("Shimmering Pearl", item_table)
        self.assertEqual(item_table["Shimmering Pearl"].game_id, 288)
        self.assertEqual(item_table["Shimmering Pearl"].code, 190288)

        self.world.create_regions()
        self.world.set_rules()
        enter_terra = self.world.get_entrance("Enter Terra")

        empty_state = MockState()
        self.assertFalse(enter_terra.access_rule(empty_state))

        airship_only = MockState()
        airship_only.collect("Progressive Airship")
        self.assertFalse(enter_terra.access_rule(airship_only))

        sky_only = MockState()
        sky_only.collect("Progressive Chocobo", 5)
        self.assertFalse(enter_terra.access_rule(sky_only))

        pearl_only = MockState()
        pearl_only.collect("Shimmering Pearl")
        self.assertFalse(enter_terra.access_rule(pearl_only))

        pearl_and_airship_solo = MockState()
        pearl_and_airship_solo.collect("Shimmering Pearl")
        pearl_and_airship_solo.collect("Progressive Airship")
        self.assertFalse(enter_terra.access_rule(pearl_and_airship_solo))

        pearl_and_sky_solo = MockState()
        pearl_and_sky_solo.collect("Shimmering Pearl")
        pearl_and_sky_solo.collect("Progressive Chocobo", 5)
        self.assertFalse(enter_terra.access_rule(pearl_and_sky_solo))

        # Useful-only guest character unlocks do not satisfy progression party logic
        pearl_airship_useful_guest = MockState()
        pearl_airship_useful_guest.collect("Shimmering Pearl")
        pearl_airship_useful_guest.collect("Progressive Airship")
        pearl_airship_useful_guest.collect("Unlock Cinna")
        self.assertFalse(enter_terra.access_rule(pearl_airship_useful_guest))

        pearl_and_airship = MockState()
        pearl_and_airship.collect("Shimmering Pearl")
        pearl_and_airship.collect("Progressive Airship")
        pearl_and_airship.collect("Unlock Vivi")
        self.assertTrue(enter_terra.access_rule(pearl_and_airship))

        pearl_and_sky = MockState()
        pearl_and_sky.collect("Shimmering Pearl")
        pearl_and_sky.collect("Progressive Chocobo", 5)
        pearl_and_sky.collect("Unlock Beatrix")
        self.assertTrue(enter_terra.access_rule(pearl_and_sky))

    def test_lindblum_disc3_potions_registered(self):
        """Verify all 3 Lindblum Disc 3 Cid-frog potion checks are registered under Lindblum (Disc 4)."""
        self.world.create_regions()
        lindblum_d4 = self.world.get_region("Lindblum (Disc 4)")
        loc_names = {loc.name: loc for loc in lindblum_d4.locations}
        expected = {
            "Lindblum/Square (Map 2107) - YoungWomanA [6] (Beautiful Potion)": LOCATION_BASE_ID + 2107006,
            "Lindblum/Studio (Map 2111) - Zidane [10] (Strange Potion)": LOCATION_BASE_ID + 2111010,
            "Lindblum/Theater Ave. (Map 2114) - Zidane [13] (Unusual Potion)": LOCATION_BASE_ID + 2114013,
        }
        for name, code in expected.items():
            self.assertIn(name, loc_names)
            self.assertEqual(loc_names[name].code, code)
            self.assertEqual(location_table[name].item_type, "important_key_items")


    def test_mist_mountain_barriers_require_mountain_or_air(self):
        """Verify Continental Gate Key alone cannot cross Mist mountain barriers into Zamo Basin (Map 853) or Nolrich Heights."""
        self.world.create_regions()
        self.world.set_rules()

        key_only = MockState()
        key_only.collect("Continental Gate Key")
        key_only.collect("Water Mirror")
        self.assertFalse(self.world.get_entrance("Eunorus -> Bentini Heights").access_rule(key_only))
        self.assertFalse(self.world.get_entrance("King Ed -> Nolrich Heights").access_rule(key_only))
        self.assertFalse(self.world.get_entrance("Nolrich -> Gunitas Basin").access_rule(key_only))

        mountain_choco = MockState()
        mountain_choco.collect("Progressive Chocobo", 3)
        self.assertTrue(self.world.get_entrance("Eunorus -> Bentini Heights").access_rule(mountain_choco))
        self.assertTrue(self.world.get_entrance("King Ed -> Nolrich Heights").access_rule(mountain_choco))
        self.assertTrue(self.world.get_entrance("Nolrich -> Gunitas Basin").access_rule(mountain_choco))

    def test_card_sanity_options_rules_and_validation(self):
        """Verify card_sanity locations, slot_data, OptionError conflicts, per-card reachability, and Crystal World stacking."""
        from world._compat import OptionError

        # 1. Conflict with randomize_card_pickups raises OptionError
        w_conflict = FFIXWorld(MockMultiworld(), player=1)
        w_conflict.options = make_options(
            card_sanity=CardSanity(1),
            randomize_card_pickups=RandomizeCardPickups(1),
        )
        with self.assertRaises(OptionError):
            w_conflict.generate_early()

        # 2. Disabling required hubs (Treno, Daguerreo, Memoria) raises OptionError; Desert Palace is allowed
        for forbidden_area in ("Treno", "Daguerreo", "Memoria"):
            w_bad_area = FFIXWorld(MockMultiworld(), player=1)
            w_bad_area.options = make_options(
                card_sanity=CardSanity(1),
                disabled_areas=DisabledAreas({forbidden_area}),
            )
            with self.assertRaises(OptionError):
                w_bad_area.generate_early()

        # 3. Valid card_sanity world with Desert Palace disabled
        w_cards = FFIXWorld(MockMultiworld(), player=1)
        w_cards.options = make_options(
            card_sanity=CardSanity(1),
            boosted_card_drops=BoostedCardDrops(1),
            disabled_areas=DisabledAreas({"Desert Palace", "Alexandria"}),
        )
        w_cards.generate_early()
        w_cards.create_regions()
        w_cards.create_items()
        w_cards.set_rules()

        sd = w_cards.fill_slot_data()
        self.assertEqual(sd["card_sanity"], 1)
        self.assertEqual(sd["boosted_card_drops"], 1)
        self.assertEqual(sd["randomize_card_pickups"], 0)
        self.assertEqual(len(w_cards.location_name_groups["Cards"]), 100)

        card_locs = [
            loc for r in w_cards._regions_dict.values()
            for loc in r.locations
            if loc.code is not None and 89000000 <= loc.code < 89000100
        ]
        self.assertEqual(len(card_locs), 100)
        open_locs = [
            loc for r in w_cards._regions_dict.values()
            for loc in r.locations if loc.code is not None and loc.item is None
        ]
        self.assertEqual(len(w_cards._generated_itempool), len(open_locs))

        class ReachMockState(MockState):
            def __init__(self):
                super().__init__(player=1)
                self.reachable = set()

            def can_reach(self, spot_name: str, spot_type: str = "Region", player: int = 1) -> bool:
                return spot_name in self.reachable

        # Per-card reachability rules
        st = ReachMockState()
        namingway_loc = w_cards.get_location("Card Collected: Namingway")
        hades_loc = w_cards.get_location("Card Collected: Hades")
        ship_loc = w_cards.get_location("Card Collected: Blue Narciss")
        fat_choco_loc = w_cards.get_location("Card Collected: Fat Chocobo")
        excal2_loc = w_cards.get_location("Card Collected: Excalibur II")

        self.assertFalse(namingway_loc.access_rule(st))
        self.assertFalse(hades_loc.access_rule(st))
        self.assertFalse(ship_loc.access_rule(st))
        self.assertFalse(fat_choco_loc.access_rule(st))
        self.assertFalse(excal2_loc.access_rule(st))

        st.reachable.add("Treno (Disc 3)")
        self.assertTrue(excal2_loc.access_rule(st))
        self.assertFalse(ship_loc.access_rule(st))

        st.reachable.add("Daguerreo")
        self.assertTrue(ship_loc.access_rule(st))

        st.reachable.add("Airship Travel")
        self.assertFalse(fat_choco_loc.access_rule(st))
        st.collect("Progressive Chocobo", 5)
        self.assertTrue(fat_choco_loc.access_rule(st))

        st.reachable.add("Memoria")
        self.assertTrue(namingway_loc.access_rule(st))
        self.assertTrue(hades_loc.access_rule(st))

        # Crystal World requires the 4 Elemental Mirrors and does NOT require Card Sanity hubs
        gate_crystal = w_cards.get_entrance("Gate to Crystal World")
        self.assertFalse(gate_crystal.access_rule(st))
        st.collect("Earth Mirror")
        st.collect("Fire Mirror")
        st.collect("Water Mirror")
        self.assertFalse(gate_crystal.access_rule(st))
        st.collect("Wind Mirror")
        self.assertTrue(gate_crystal.access_rule(st))

        # Removing a Card Sanity hub does NOT lock Crystal World once all 4 Mirrors are collected
        st.reachable.remove("Daguerreo")
        self.assertTrue(gate_crystal.access_rule(st))

    def test_defeat_ozma_and_necron_goal_gates_crystal_world(self):
        """Verify goal=defeat_ozma_and_necron requires Sky Chocobo (Ozma) on Gate to Crystal World."""
        self.assertEqual(Goal.option_defeat_ozma_and_necron, 1)

        class ReachMockState(MockState):
            def __init__(self):
                super().__init__(player=1)
                self.reachable = {"Airship Travel"}

            def can_reach(self, spot_name: str, spot_type: str = "Region", player: int = 1) -> bool:
                return spot_name in self.reachable

        # 1. Default goal=defeat_ozma_and_necron: requires 4 Mirrors + Airship Travel + 5x Progressive Chocobo
        w_goal = FFIXWorld(MockMultiworld(), player=1)
        w_goal.options = make_options(
            goal=Goal(Goal.option_defeat_ozma_and_necron),
        )
        w_goal.generate_early()
        w_goal.create_regions()
        w_goal.create_items()
        w_goal.set_rules()

        self.assertEqual(w_goal.fill_slot_data()["goal"], 1)
        gate_crystal = w_goal.get_entrance("Gate to Crystal World")

        st = ReachMockState()
        for mirror in ("Earth Mirror", "Fire Mirror", "Water Mirror", "Wind Mirror"):
            st.collect(mirror)
        # 2x Progressive Airship (Invincible) alone is NOT enough without Sky Chocobo
        st.collect("Progressive Airship", 2)
        self.assertFalse(gate_crystal.access_rule(st))

        st.collect("Progressive Chocobo", 4)
        self.assertFalse(gate_crystal.access_rule(st))

        st.collect("Progressive Chocobo", 1)
        self.assertTrue(gate_crystal.access_rule(st))

        # Must also be able to reach Airship Travel
        st.reachable.remove("Airship Travel")
        self.assertFalse(gate_crystal.access_rule(st))

        # 2. Stacks with card_sanity=1 without gating Crystal World on Card Sanity hubs
        w_combo = FFIXWorld(MockMultiworld(), player=1)
        w_combo.options = make_options(
            goal=Goal(Goal.option_defeat_ozma_and_necron),
            card_sanity=CardSanity(1),
        )
        w_combo.generate_early()
        w_combo.create_regions()
        w_combo.create_items()
        w_combo.set_rules()
        gate_combo = w_combo.get_entrance("Gate to Crystal World")

        st3 = ReachMockState()
        for mirror in ("Earth Mirror", "Fire Mirror", "Water Mirror", "Wind Mirror"):
            st3.collect(mirror)
        st3.collect("Progressive Chocobo", 5)
        self.assertTrue(gate_combo.access_rule(st3))
        st3.reachable.remove("Airship Travel")
        self.assertFalse(gate_combo.access_rule(st3))

    def test_progressive_chocographs_and_deduplication(self):
        """Verify 24 Progressive Chocograph items/locations, Dead Pepper bit 0 logic, and duplicate removal."""
        from world.locations import CHOCOGRAPH_LOCATION_BASE_ID, DEAD_PEPPER_LOCATION_BASE_ID, location_table

        # 1. Duplicate Chocograph Piece barrels (18) and duplicate Lagoon/Air Garden prize shops (16) removed
        for name in location_table:
            self.assertNotIn("(Chocograph Piece)", name)
            self.assertNotIn("Chocobo\u2019s Lagoon (Map 2951) - Moogle Male [13]", name)
        self.assertNotIn("Chocobo\u2019s Air Garden (Map 2952) - Moogle Male [9] (Robe of Lords)", location_table)
        self.assertIn("Chocobo\u2019s Forest (Map 2950) - Moogle Male [9] (Robe of Lords)", location_table)
        self.assertIn("Chocobo\u2019s Air Garden (Map 2952) - Moogle Male [9] (Strategy Guide)", location_table)

        # 2. chocobo_side_quest=0 omits Progressive Chocograph items & 24 Chocograph checks, and doesn't gate Air Garden on bit 0
        w_off = FFIXWorld(MockMultiworld(), player=1)
        w_off.options = make_options(chocobo_side_quest=ChocoboSideQuest(0), randomize_card_pickups=RandomizeCardPickups(1))
        w_off.generate_early()
        w_off.create_regions()
        w_off.create_items()
        w_off.set_rules()
        self.assertEqual(w_off.fill_slot_data()["chocobo_side_quest"], 0)
        self.assertNotIn("Progressive Chocograph", {it.name for it in w_off._generated_itempool})
        self.assertFalse(any("Chocograph #" in loc.name for r in w_off._regions_dict.values() for loc in r.locations))
        self.assertFalse(any("Dead Pepper " in loc.name for r in w_off._regions_dict.values() for loc in r.locations))
        paradise_off = w_off.get_location("Chocobo\u2019s Paradise (Map 2955) - Chocobo Gold [14] (Dead Pepper)")
        fat_choco_off = w_off.get_location("Chocobo\u2019s Paradise (Map 2955) - Fat Chocobo [9] (Item_601)")
        st_off = MockState(player=1)
        st_off.collect("Progressive Chocobo", 5)
        self.assertTrue(paradise_off.access_rule(st_off))
        self.assertTrue(fat_choco_off.access_rule(st_off))

        # 3. chocobo_side_quest=1 adds 24 Progressive Chocograph items, 24 dig checks, and gates Dead Pepper menu on >= 1 Chocograph
        w_on = FFIXWorld(MockMultiworld(), player=1)
        w_on.options = make_options(chocobo_side_quest=ChocoboSideQuest(1), randomize_card_pickups=RandomizeCardPickups(1))
        w_on.generate_early()
        w_on.create_regions()
        w_on.create_items()
        w_on.set_rules()
        self.assertEqual(w_on.fill_slot_data()["chocobo_side_quest"], 1)

        choco_items = [it for it in w_on._generated_itempool if it.name == "Progressive Chocograph"]
        self.assertEqual(len(choco_items), 24)
        self.assertEqual(len(w_on.location_name_groups["Chocographs"]), 24)

        choco_locs = [
            loc for r in w_on._regions_dict.values()
            for loc in r.locations
            if loc.code is not None and CHOCOGRAPH_LOCATION_BASE_ID < loc.code <= CHOCOGRAPH_LOCATION_BASE_ID + 24
        ]
        self.assertEqual(len(choco_locs), 24)
        open_locs = [
            loc for r in w_on._regions_dict.values()
            for loc in r.locations if loc.code is not None and loc.item is None
        ]
        self.assertEqual(len(w_on._generated_itempool), len(open_locs))

        # Tier + Progressive Chocograph count rules
        checks_to_verify = (
            ("Chocograph #1: Streamside", 1, 1),
            ("Chocograph #10: Bird's-Eye Lagoon", 10, 2),
            ("Chocograph #13: Forbidden Forest", 13, 3),
            ("Chocograph #20: Mist Ocean", 20, 4),
            ("Chocograph #24: Forgotten Island", 24, 5),
        )
        for loc_name, req_count, req_tier in checks_to_verify:
            loc = w_on.get_location(loc_name)
            st_missing_choco = MockState(player=1)
            st_missing_choco.collect("Progressive Chocobo", req_tier)
            st_missing_choco.collect("Progressive Chocograph", req_count - 1)
            self.assertFalse(loc.access_rule(st_missing_choco))

            st_missing_tier = MockState(player=1)
            st_missing_tier.collect("Progressive Chocobo", req_tier - 1)
            st_missing_tier.collect("Progressive Chocograph", req_count)
            self.assertFalse(loc.access_rule(st_missing_tier))

            st_ok = MockState(player=1)
            st_ok.collect("Progressive Chocobo", req_tier)
            st_ok.collect("Progressive Chocograph", req_count)
            self.assertTrue(loc.access_rule(st_ok))

        # Dead Pepper menu requires Progressive Chocograph >= 1 for Paradise / Air Garden when chocobo_side_quest=1
        # Fat Chocobo Item_601 requires all 24 Progressive Chocographs when chocobo_side_quest=1
        paradise_on = w_on.get_location("Chocobo\u2019s Paradise (Map 2955) - Chocobo Gold [14] (Dead Pepper)")
        fat_choco_on = w_on.get_location("Chocobo\u2019s Paradise (Map 2955) - Fat Chocobo [9] (Item_601)")
        st_sky = MockState(player=1)
        st_sky.collect("Progressive Chocobo", 5)
        self.assertFalse(paradise_on.access_rule(st_sky))
        self.assertFalse(fat_choco_on.access_rule(st_sky))
        st_sky.collect("Progressive Chocograph", 1)
        self.assertTrue(paradise_on.access_rule(st_sky))
        self.assertFalse(fat_choco_on.access_rule(st_sky))
        st_sky.collect("Progressive Chocograph", 22)
        self.assertFalse(fat_choco_on.access_rule(st_sky))
        st_sky.collect("Progressive Chocograph", 1)
        self.assertTrue(fat_choco_on.access_rule(st_sky))

        # 4. 8 Dead Pepper treasure checks enabled under chocobo_side_quest=1
        self.assertEqual(len(w_on.location_name_groups["Dead Peppers"]), 8)
        dp_locs = [
            loc for r in w_on._regions_dict.values()
            for loc in r.locations
            if loc.code is not None and DEAD_PEPPER_LOCATION_BASE_ID < loc.code <= DEAD_PEPPER_LOCATION_BASE_ID + 8
        ]
        self.assertEqual(len(dp_locs), 8)

        crack_loc = w_on.get_location("Dead Pepper Crack: Forgotten Continent NE")
        st_crack = MockState(player=1)
        st_crack.collect("Progressive Chocobo", 2)
        st_crack.collect("Progressive Chocograph", 1)
        self.assertFalse(crack_loc.access_rule(st_crack))
        st_crack_no_menu = MockState(player=1)
        st_crack_no_menu.collect("Progressive Chocobo", 3)
        self.assertFalse(crack_loc.access_rule(st_crack_no_menu))
        st_crack.collect("Progressive Chocobo", 1)
        self.assertTrue(crack_loc.access_rule(st_crack))

        dive_loc = w_on.get_location("Dead Pepper Dive: Shimmering Island")
        st_dive = MockState(player=1)
        st_dive.collect("Progressive Chocobo", 3)
        st_dive.collect("Progressive Chocograph", 1)
        self.assertFalse(dive_loc.access_rule(st_dive))
        st_dive.collect("Progressive Chocobo", 1)
        self.assertTrue(dive_loc.access_rule(st_dive))

        quan_loc = w_on.get_location("Dead Pepper Dive: Quan's Dwelling")
        st_quan = MockState(player=1)
        st_quan.collect("Progressive Chocobo", 3)
        self.assertFalse(quan_loc.access_rule(st_quan))
        st_quan.collect("Progressive Chocobo", 1)
        self.assertTrue(quan_loc.access_rule(st_quan))

    def test_outer_continent_madain_sari_requires_ocean_or_pass_not_red_chocobo(self):
        """Red (Mountain) Chocobo cannot reach Madain Sari / Iifa Tree from Conde Petie; requires Pass, Ocean (Dark Blue/Blue Narciss), or Air."""
        from collections import deque
        from world.options import StartingZone

        def reachable_regions(starting_zone_val: int, items):
            w = FFIXWorld(MockMultiworld(), player=1)
            w.options = make_options(starting_zone=StartingZone(starting_zone_val))
            w.create_regions()
            w.set_rules()
            st = MockState(player=1)
            for item_name, count in items:
                st.collect(item_name, count)
            visited = {"Menu"}
            q = deque(["Menu"])
            while q:
                reg = w.get_region(q.popleft())
                for ent in reg.exits:
                    target = ent.connected_region
                    if target is not None and target.name not in visited and ent.access_rule(st):
                        visited.add(target.name)
                        q.append(target.name)
            return visited

        for zone in (StartingZone.option_outer_continent, StartingZone.option_mist_continent):
            base_items = [("Madain Sari Pass", 1), ("Iifa Tree Spores", 1)]
            if zone == StartingZone.option_mist_continent:
                base_items.append(("Continental Gate Key", 1))

            # Tier 3 Red/Mountain Chocobo alone must NOT reach Lucid/Pualei Plains or Madain Sari/Iifa Tree
            red_reach = reachable_regions(zone, base_items + [("Progressive Chocobo", 3)])
            self.assertNotIn("Lucid Plains", red_reach)
            self.assertNotIn("Pualei Plains", red_reach)
            self.assertNotIn("Madain Sari", red_reach)
            self.assertNotIn("Iifa Tree", red_reach)

            # Conde Petie Pass, Tier 4 Dark Blue/Sea Chocobo, Blue Narciss, or Airship MUST reach both
            for unlock_items in (
                [("Conde Petie Pass", 1)],
                [("Progressive Chocobo", 4)],
                [("Blue Narciss", 1)],
                [("Progressive Airship", 1)],
            ):
                ok_reach = reachable_regions(zone, base_items + unlock_items)
                self.assertIn("Lucid Plains", ok_reach, f"zone={zone}, unlock={unlock_items}")
                self.assertIn("Pualei Plains", ok_reach, f"zone={zone}, unlock={unlock_items}")
                self.assertIn("Madain Sari", ok_reach, f"zone={zone}, unlock={unlock_items}")
                self.assertIn("Iifa Tree", ok_reach, f"zone={zone}, unlock={unlock_items}")

    def test_northern_mist_grotto_burmecia_cleyra_walkable(self):
        """Gizamaluke's Grotto (North), Daines-Horse Basin (Burmecia), and Vube Desert (Cleyra) are mutually walkable on foot."""
        from collections import deque

        def reachable_from_menu(items):
            w = FFIXWorld(MockMultiworld(), player=1)
            w.options = make_options()
            w.create_regions()
            w.set_rules()
            st = MockState(player=1)
            for item_name in items:
                st.collect(item_name)
            visited = {"Menu"}
            q = deque(["Menu"])
            while q:
                reg = w.get_region(q.popleft())
                for ent in reg.exits:
                    target = ent.connected_region
                    if target is not None and target.name not in visited and ent.access_rule(st):
                        visited.add(target.name)
                        q.append(target.name)
            return visited

        # Gizamaluke Bell reaches Grotto, Daines-Horse Basin, Vube Desert, and Eesistern Coast on foot
        bell_reach = reachable_from_menu(["Gizamaluke Bell"])
        for reg in ("Gizamaluke Grotto", "Daines-Horse Basin", "Vube Desert", "Eesistern Coast"):
            self.assertIn(reg, bell_reach)
        self.assertNotIn("Burmecia", bell_reach)
        self.assertNotIn("Cleyra", bell_reach)

        self.assertIn("Burmecia", reachable_from_menu(["Gizamaluke Bell", "Protection Bell"]))
        self.assertIn("Cleyra", reachable_from_menu(["Gizamaluke Bell", "Wind Mirror"]))

        # Blue Narciss landing at Eesistern Coast reaches Vube Desert & Daines-Horse Basin on foot
        boat_reach = reachable_from_menu(["Blue Narciss"])
        for reg in ("Eesistern Coast", "Vube Desert", "Daines-Horse Basin"):
            self.assertIn(reg, boat_reach)
        self.assertNotIn("Gizamaluke Grotto", boat_reach)
        self.assertNotIn("Burmecia", boat_reach)
        self.assertNotIn("Cleyra", boat_reach)
        self.assertIn("Cleyra", reachable_from_menu(["Blue Narciss", "Wind Mirror"]))
        self.assertIn("Burmecia", reachable_from_menu(["Blue Narciss", "Protection Bell"]))
        self.assertIn("Gizamaluke Grotto", reachable_from_menu(["Blue Narciss", "Gizamaluke Bell"]))


if __name__ == "__main__":
    unittest.main()
