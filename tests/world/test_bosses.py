import os
import re
import unittest

from tests.world._helpers import FFIXWorldTestCase, MockMultiworld, MockState, make_options
from world import FFIXWorld, LocationProgressType
from world.locations import BOSS_LOCATION_BASE_ID, STORY_BOSS_CHECKS, SUPERBOSS_CHECKS, get_boss_location_id
from world.options import (
    BossSanity,
    CardTournamentSideQuest,
    ChocoboSideQuest,
    CoffeeSideQuest,
    DisabledAreas,
    ExcaliburIISideQuest,
    ExcaliburSideQuest,
    FrogCatchingSideQuest,
    HippaulRacingSideQuest,
    JumpRopeSideQuest,
    MognetSideQuest,
    ProtectRingSideQuest,
    RandomizeCardPickups,
    RandomizeGilRewards,
    RandomizeHiddenChests,
    RankSSideQuest,
    ShopSanity,
    StellazzioSideQuest,
    StiltzkinSideQuest,
    SuperbossChecks,
)


class TestFFIXBosses(FFIXWorldTestCase):
    def test_boss_sanity_and_superboss_checks(self):
        """Verify boss_sanity & superboss_checks toggles, counts, IDs, rules, and DisabledAreas handling."""
        # 1. Defaults: boss_sanity=1 (41 story bosses), superboss_checks=0 (0 superbosses)
        self.assertEqual(self.world.options.boss_sanity.value, 1)
        self.assertEqual(self.world.options.superboss_checks.value, 0)
        sd_default = self.world.fill_slot_data()
        self.assertEqual(sd_default["boss_sanity"], 1)
        self.assertEqual(sd_default["superboss_checks"], 0)

        self.world.create_regions()
        default_story_locs = [
            loc for r in self.world._regions_dict.values()
            for loc in r.locations if " - Boss: " in loc.name
        ]
        default_super_locs = [
            loc for r in self.world._regions_dict.values()
            for loc in r.locations if " - Superboss: " in loc.name
        ]
        self.assertEqual(len(default_story_locs), 41)
        self.assertEqual(len(default_super_locs), 0)

        w_no_boss = FFIXWorld(MockMultiworld(), player=1)
        w_no_boss.options = make_options(boss_sanity=BossSanity(0), superboss_checks=SuperbossChecks(0))
        w_no_boss.create_regions()
        off_boss_locs = [
            loc for r in w_no_boss._regions_dict.values()
            for loc in r.locations if " - Boss: " in loc.name or " - Superboss: " in loc.name
        ]
        self.assertEqual(len(off_boss_locs), 0)

        # 2. Verify counts & unique IDs in STORY_BOSS_CHECKS (41) and SUPERBOSS_CHECKS (9)
        self.assertEqual(len(STORY_BOSS_CHECKS), 41)
        self.assertEqual(len(SUPERBOSS_CHECKS), 9)
        all_battle_ids = []
        for _, bids, _, _, _ in STORY_BOSS_CHECKS + SUPERBOSS_CHECKS:
            all_battle_ids.extend(bids)
        self.assertEqual(len(all_battle_ids), len(set(all_battle_ids)), "Duplicate battle ID across boss definitions!")
        for omitted_bid in (938, 336):
            self.assertNotIn(omitted_bid, all_battle_ids)
        self.assertIn(52, all_battle_ids)
        self.assertIn(931, all_battle_ids)
        self.assertNotIn(302, all_battle_ids)
        self.assertIn(301, all_battle_ids)

        # 3. Story bosses only (boss_sanity=1, superboss_checks=0, shop_sanity=0, all 6 field types ON)
        w_story = FFIXWorld(MockMultiworld(), player=1)
        w_story.options = make_options(
            randomize_hidden_chests=RandomizeHiddenChests(1),
            randomize_card_pickups=RandomizeCardPickups(1),
            randomize_gil_rewards=RandomizeGilRewards(1),
            chocobo_side_quest=ChocoboSideQuest(1),
            stellazzio_side_quest=StellazzioSideQuest(1),
            coffee_side_quest=CoffeeSideQuest(1),
            mognet_side_quest=MognetSideQuest(1),
            protect_ring_side_quest=ProtectRingSideQuest(1),
            jump_rope_side_quest=JumpRopeSideQuest(1),
            hippaul_racing_side_quest=HippaulRacingSideQuest(1),
            frog_catching_side_quest=FrogCatchingSideQuest(1),
            stiltzkin_side_quest=StiltzkinSideQuest(1),
            excalibur_side_quest=ExcaliburSideQuest(1),
            rank_s_side_quest=RankSSideQuest(1),
            excalibur_ii_side_quest=ExcaliburIISideQuest(1),
            card_tournament_side_quest=CardTournamentSideQuest(1),
            shop_sanity=ShopSanity(0),
            boss_sanity=BossSanity(1),
            superboss_checks=SuperbossChecks(0),
        )
        w_story.create_regions()
        w_story.create_items()
        w_story.set_rules()

        story_locs = [
            loc for r in w_story._regions_dict.values()
            for loc in r.locations if " - Boss: " in loc.name
        ]
        super_locs_in_story = [
            loc for r in w_story._regions_dict.values()
            for loc in r.locations if " - Superboss: " in loc.name
        ]
        self.assertEqual(len(story_locs), 41)
        self.assertEqual(len(super_locs_in_story), 0)
        self.assertNotIn("Lindblum (Disc 1) - Boss: Zaghnol", [loc.name for loc in story_locs])
        self.assertEqual(len(w_story._generated_itempool), 505 + 41)
        self.assertEqual(w_story.fill_slot_data()["boss_sanity"], 1)
        self.assertEqual(w_story.fill_slot_data()["superboss_checks"], 0)

        # Check specific boss codes & location rules
        empty_state = MockState()
        bw3_rematch = w_story.get_location("South Gate - Boss: Black Waltz No. 3 (Rematch)")
        self.assertEqual(bw3_rematch.parent_region.name, "Bohden Heights")
        self.assertEqual(bw3_rematch.code, get_boss_location_id(52))
        self.assertEqual(bw3_rematch.code, BOSS_LOCATION_BASE_ID + 52)
        self.assertFalse(bw3_rematch.access_rule(empty_state))
        key_state = MockState()
        key_state.collect("Continental Gate Key")
        self.assertTrue(bw3_rematch.access_rule(key_state))

        nova_dragon = w_story.get_location("Memoria - Boss: Nova Dragon")
        self.assertEqual(nova_dragon.parent_region.name, "Memoria")
        self.assertEqual(nova_dragon.code, get_boss_location_id(931))

        lani = w_story.get_location("Fossil Roo - Boss: Lani")
        self.assertEqual(lani.parent_region.name, "Fossil Roo")
        self.assertEqual(lani.code, get_boss_location_id(83))

        earth_guardian = w_story.get_location("Earth Shrine - Boss: Earth Guardian")
        self.assertEqual(earth_guardian.parent_region.name, "Triquai Plains")
        self.assertEqual(earth_guardian.code, get_boss_location_id(2))
        earth_empty = MockState()
        self.assertFalse(earth_guardian.access_rule(earth_empty))
        earth_empty.collect("Earth Mirror")
        self.assertTrue(earth_guardian.access_rule(earth_empty))

        trance_kuja = w_story.get_location("Crystal World - Boss: Trance Kuja")
        self.assertEqual(trance_kuja.parent_region.name, "Crystal World")
        self.assertEqual(trance_kuja.code, get_boss_location_id(937))

        # 4. Superbosses only (boss_sanity=0, superboss_checks=1, chocobo_side_quest=0)
        w_super = FFIXWorld(MockMultiworld(), player=1)
        w_super.options = make_options(
            chocobo_side_quest=ChocoboSideQuest(0),
            stellazzio_side_quest=StellazzioSideQuest(1),
            boss_sanity=BossSanity(0),
            superboss_checks=SuperbossChecks(1),
        )
        w_super.create_regions()
        w_super.create_items()
        w_super.set_rules()

        super_locs = [
            loc for r in w_super._regions_dict.values()
            for loc in r.locations if " - Superboss: " in loc.name
        ]
        self.assertEqual(len(super_locs), 9)
        self.assertIn("Lindblum (Disc 1) - Superboss: Zaghnol", [loc.name for loc in super_locs])
        self.assertEqual(w_super.fill_slot_data()["boss_sanity"], 0)
        self.assertEqual(w_super.fill_slot_data()["superboss_checks"], 1)

        ozma_loc = w_super.get_location("Chocobo's Air Garden - Superboss: Ozma")
        self.assertEqual(ozma_loc.parent_region.name, "Airship Travel")
        self.assertEqual(ozma_loc.code, get_boss_location_id(211))
        self.assertNotEqual(ozma_loc.progress_type, LocationProgressType.EXCLUDED)
        self.assertIsNone(ozma_loc.item)
        self.assertFalse(ozma_loc.access_rule(empty_state))
        airship_only = MockState()
        airship_only.collect("Progressive Airship", 2)
        self.assertFalse(ozma_loc.access_rule(airship_only))
        sky_state = MockState()
        sky_state.collect("Progressive Chocobo", 5)
        self.assertTrue(ozma_loc.access_rule(sky_state))

        quale_loc = w_super.get_location("Qu's Marsh - Superboss: Quale")
        self.assertEqual(quale_loc.parent_region.name, "Lachenta Wetlands")
        self.assertEqual(quale_loc.code, get_boss_location_id(330))
        self.assertFalse(quale_loc.access_rule(empty_state))
        quina_state = MockState()
        quina_state.collect("Unlock Quina")
        self.assertFalse(quale_loc.access_rule(quina_state))
        quina_state.collect("Progressive Airship")
        self.assertTrue(quale_loc.access_rule(quina_state))
        quina_sky_state = MockState()
        quina_sky_state.collect("Unlock Quina")
        quina_sky_state.collect("Progressive Chocobo", 5)
        self.assertTrue(quale_loc.access_rule(quina_sky_state))

        # 5. DisabledAreas marks bosses & superbosses in disabled regions as EXCLUDED (unfilled)
        w_disabled = FFIXWorld(MockMultiworld(), player=1)
        w_disabled.options = make_options(
            boss_sanity=BossSanity(1),
            superboss_checks=SuperbossChecks(1),
            disabled_areas=DisabledAreas({"Alexandria", "Desert Palace"}),
        )
        w_disabled.create_regions()
        w_disabled.create_items()
        for loc_name in (
            "Alexandria (Disc 1) - Boss: King Leo",
            "Alexandria (Disc 2) - Boss: Beatrix (Round 3)",
            "Alexandria (Disc 2) - Superboss: Tantarian",
            "Desert Palace - Boss: Valia Pira",
        ):
            loc = w_disabled.get_location(loc_name)
            self.assertEqual(loc.progress_type, LocationProgressType.EXCLUDED)
            self.assertIsNone(loc.item)


if __name__ == "__main__":
    unittest.main()
