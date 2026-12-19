import os
import re
import unittest

from tests.world._helpers import FFIXWorldTestCase, MockMultiworld, MockState, REPO_ROOT, make_options
from world import FFIXWorld, LocationProgressType
from world.items import ITEM_BASE_ID, ItemClassification, item_table
from world.locations import LOCATION_BASE_ID, location_table
from world.options import (
    RandomizeGilRewards,
)


class TestFFIXLocationsAndParity(FFIXWorldTestCase):
    def test_csharp_aplocationmapper_parity(self):
        """Verify every open location in world/locations.py is registered in client/APLocationMapper.cs with identical ID."""
        import os
        import re
        mapper_path = os.path.join(REPO_ROOT, "client", "Locations", "APLocationMapper.cs")
        mapper_data_path = os.path.join(REPO_ROOT, "client", "Locations", "APLocationMapper.Data.cs")
        with open(mapper_path, "r", encoding="utf-8") as f:
            mapper_content = f.read()
        with open(mapper_data_path, "r", encoding="utf-8") as f:
            mapper_data_content = f.read()
        content = mapper_content + "\n" + mapper_data_content

        # Match RegisterLocation(mapId, sid, BaseLocationId + offset, "Location Name", defaultItemId, "Zone", "item_type")
        pattern = re.compile(
            r'RegisterLocation\([^,]+,[^,]+,\s*BaseLocationId\s*\+\s*(\d+)\s*,\s*"([^"]+)",\s*[^,]+,\s*"[^"]+",\s*"([^"]+)"\)'
        )
        cs_locations = {}
        cs_item_types = {}
        for match in pattern.finditer(content):
            offset = int(match.group(1))
            name = match.group(2)
            item_type = match.group(3)
            cs_locations[name] = LOCATION_BASE_ID + offset
            cs_item_types[name] = item_type

        py_locations = {
            name: data.code
            for name, data in location_table.items()
            if data.code is not None and data.item_type not in ("shops", "bosses", "superbosses", "card_sanity", "chocographs", "dead_peppers")
        }
        py_item_types = {
            name: data.item_type
            for name, data in location_table.items()
            if data.code is not None and data.item_type not in ("shops", "bosses", "superbosses", "card_sanity", "chocographs", "dead_peppers")
        }
        self.assertEqual(cs_locations, py_locations, "Mismatch between Python location_table and C# APLocationMapper!")
        self.assertEqual(cs_item_types, py_item_types, "Mismatch between Python item_type and C# APLocationMapper!")

        # Also verify ShopSanity shop definitions match client/APLocationMapper.cs 1:1
        from world.locations import CARD_SANITY_CHECKS, SHOP_SANITY_SHOPS, STORY_BOSS_CHECKS, SUPERBOSS_CHECKS
        shop_pattern = re.compile(r'new ShopSanityDefinition\((\d+),\s*"([^"]+)",\s*"([^"]+)",\s*(\d+)\)')
        cs_shops = tuple(
            (int(m.group(1)), m.group(2), m.group(3), int(m.group(4)))
            for m in shop_pattern.finditer(content)
        )
        self.assertEqual(cs_shops, SHOP_SANITY_SHOPS, "Mismatch between Python SHOP_SANITY_SHOPS and C# APLocationMapper.ShopSanityShops!")

        # Also verify Boss & Superboss definitions match client/APBossManager.cs 1:1
        boss_mgr_path = os.path.join(REPO_ROOT, "client", "Gameplay", "APBossManager.cs")
        with open(boss_mgr_path, "r", encoding="utf-8") as f:
            boss_content = f.read()

        mode_map = {
            "BossResultMode.Victory": "victory",
            "BossResultMode.Interruption": "interruption",
            "BossResultMode.EnemyFlee": "enemy_flee",
        }
        boss_pattern = re.compile(
            r'new BossCheckDefinition\((\d+),\s*new\[\]\s*\{\s*([^}]+)\s*\},\s*"([^"]+)",\s*"([^"]+)",\s*(BossResultMode\.\w+),\s*(true|false)\)'
        )
        cs_story_bosses = []
        cs_superbosses = []
        for m in boss_pattern.finditer(boss_content):
            primary_bid = int(m.group(1))
            bids = tuple(int(x.strip()) for x in m.group(2).split(",") if x.strip())
            loc_name = m.group(3)
            region_name = m.group(4)
            result_mode = mode_map[m.group(5)]
            is_super = m.group(6) == "true"
            entry = (primary_bid, bids, loc_name, region_name, result_mode)
            if is_super:
                cs_superbosses.append(entry)
            else:
                cs_story_bosses.append(entry)

        self.assertEqual(tuple(cs_story_bosses), STORY_BOSS_CHECKS, "Mismatch between Python STORY_BOSS_CHECKS and C# APBossManager.StoryBosses!")
        self.assertEqual(tuple(cs_superbosses), SUPERBOSS_CHECKS, "Mismatch between Python SUPERBOSS_CHECKS and C# APBossManager.Superbosses!")

        # Also verify Card Sanity 100 card names match client/Gameplay/APCardManager.cs CardNames 1:1
        card_mgr_path = os.path.join(REPO_ROOT, "client", "Gameplay", "APCardManager.cs")
        with open(card_mgr_path, "r", encoding="utf-8") as f:
            card_mgr_content = f.read()
        arr_match = re.search(r"CardNames\s*=\s*new\s+string\[TotalUniqueCards\]\s*\{(.*?)\};", card_mgr_content, re.S)
        self.assertIsNotNone(arr_match, "Could not locate CardNames array in APCardManager.cs")
        cs_card_names = re.findall(r'"([^"]+)"', arr_match.group(1))
        py_card_names = [name for _, name, _ in CARD_SANITY_CHECKS]
        self.assertEqual(len(CARD_SANITY_CHECKS), 100)
        self.assertEqual([cid for cid, _, _ in CARD_SANITY_CHECKS], list(range(100)))
        self.assertEqual(cs_card_names, py_card_names, "Mismatch between Python CARD_SANITY_CHECKS and C# APCardManager.CardNames!")

        # Also verify 24 Chocograph dig check names match client/Gameplay/APChocoboManager.cs ChocographNames 1:1
        from world.locations import CHOCOGRAPH_CHECKS
        choco_mgr_path = os.path.join(REPO_ROOT, "client", "Gameplay", "APChocoboManager.cs")
        with open(choco_mgr_path, "r", encoding="utf-8") as f:
            choco_mgr_content = f.read()
        choco_arr_match = re.search(r"ChocographNames\s*=\s*new\s+string\[TotalChocographs\]\s*\{(.*?)\};", choco_mgr_content, re.S)
        self.assertIsNotNone(choco_arr_match, "Could not locate ChocographNames array in APChocoboManager.cs")
        cs_choco_names = re.findall(r'"([^"]+)"', choco_arr_match.group(1))
        py_choco_names = [name for _, name, _, _ in CHOCOGRAPH_CHECKS]
        self.assertEqual(len(CHOCOGRAPH_CHECKS), 24)
        self.assertEqual([cid for cid, _, _, _ in CHOCOGRAPH_CHECKS], list(range(1, 25)))
        self.assertEqual(cs_choco_names, py_choco_names, "Mismatch between Python CHOCOGRAPH_CHECKS and C# APChocoboManager.ChocographNames!")

        # Also verify 8 Dead Pepper treasure checks match client/Gameplay/APChocoboManager.cs DeadPepperChecks 1:1
        from world.locations import DEAD_PEPPER_CHECKS
        dp_arr_match = re.search(r"DeadPepperChecks\s*=\s*new\s+DeadPepperCheckDefinition\[TotalDeadPepperSpots\]\s*\{(.*?)\};", choco_mgr_content, re.S)
        self.assertIsNotNone(dp_arr_match, "Could not locate DeadPepperChecks array in APChocoboManager.cs")
        cs_dp_entries = [(int(pid), name) for pid, name in re.findall(r'new\s+DeadPepperCheckDefinition\((\d+),\s*"([^"]+)"', dp_arr_match.group(1))]
        py_dp_entries = [(pid, name) for pid, name, _, _, _ in DEAD_PEPPER_CHECKS]
        self.assertEqual(len(DEAD_PEPPER_CHECKS), 8)
        self.assertEqual(cs_dp_entries, py_dp_entries, "Mismatch between Python DEAD_PEPPER_CHECKS and C# APChocoboManager.DeadPepperChecks!")


    def test_burmecia_and_ticket_booth_locations(self):
        """Verify Map 761, Gate Arch Misty/Clear, and Gizamaluke Bell deduplications."""
        codes = {data.code for data in location_table.values() if data.code is not None}
        self.assertNotIn(LOCATION_BASE_ID + 761002, codes)
        self.assertNotIn(LOCATION_BASE_ID + 761003, codes)
        self.assertIn(LOCATION_BASE_ID + 762002, codes)
        self.assertIn(LOCATION_BASE_ID + 762003, codes)
        self.assertIn(LOCATION_BASE_ID + 757000, codes)
        self.assertIn(LOCATION_BASE_ID + 764000, codes)
        self.assertIn(LOCATION_BASE_ID + 765004, codes)
        prot_bell = location_table.get("Burmecia/Residence (Map 757) - Zidane [PC0] (Protection Bell)")
        self.assertIsNotNone(prot_bell)
        self.assertEqual(prot_bell.code, LOCATION_BASE_ID + 757000)
        self.assertEqual(prot_bell.region, "Burmecia")
        self.assertEqual(prot_bell.item_type, "important_key_items")
        self.assertIn(LOCATION_BASE_ID + 104001, codes)
        self.assertIn(LOCATION_BASE_ID + 100104001, codes)
        self.assertIn(LOCATION_BASE_ID + 200104001, codes)

        # Shared Misty/Clear Gate Arch chests (850/851/852 deduplicated in favor of 854/855/856) and Bridge 808 -> 805
        for removed_offset in (808004, 850008, 850006, 851004, 851005, 852006, 852007):
            self.assertNotIn(LOCATION_BASE_ID + removed_offset, codes)
        for kept_offset in (805004, 854005, 854006, 855004, 855005, 856003, 856004):
            self.assertIn(LOCATION_BASE_ID + kept_offset, codes)

        # Gizamaluke Grotto Bells: 4 valid bells (702, 703 #1, 703 #2, 704), no phantom 269 #2 duplicates
        for kept_bell in (702012, 703010, 100703010, 704013):
            self.assertIn(LOCATION_BASE_ID + kept_bell, codes)
        for removed_bell in (703012, 100703012, 100704013):
            self.assertNotIn(LOCATION_BASE_ID + removed_bell, codes)

        # Alexandria Steeple (Map 115 / Map 1865) Hippaul's stash Tetra Master cards
        steeple_cards = (
            ("Alexandria/Steeple (Map 115) - Vivi [16] (Ironite Card)", 115016, "Alexandria (Disc 1)"),
            ("Alexandria/Steeple (Map 115) - Vivi [16] (Goblin Card)", 100115016, "Alexandria (Disc 1)"),
            ("Alexandria/Steeple (Map 115) - Vivi [16] (Fang Card)", 200115016, "Alexandria (Disc 1)"),
            ("Alexandria/Steeple (Map 1865) - Zidane [24] (Shiva Card)", 1865024, "Alexandria (Disc 3)"),
            ("Alexandria/Steeple (Map 1865) - Zidane [24] (Ramuh Card)", 101865024, "Alexandria (Disc 3)"),
        )
        for name, suffix, region in steeple_cards:
            self.assertIn(name, location_table)
            self.assertEqual(location_table[name].code, LOCATION_BASE_ID + suffix)
            self.assertEqual(location_table[name].region, region)
            self.assertEqual(location_table[name].item_type, "cards")

        # Pluto Knights minigame (Map 1807, Beatrix [33]) collapses all 4 score-tier rewards into one check
        pluto_loc = location_table.get("A. Castle/Hallway (Map 1807) - Beatrix [33] (Pluto Knights Reward)")
        self.assertIsNotNone(pluto_loc)
        self.assertEqual(pluto_loc.code, LOCATION_BASE_ID + 1807033)
        self.assertEqual(pluto_loc.region, "Alexandria (Disc 3)")
        self.assertEqual(pluto_loc.item_type, "items")


    def test_madain_sari_no_duplicate_checks(self):
        """Verify shared-flag Chimomo and Disc 4 Madain Sari duplicate checks are removed while canonical checks remain."""
        canonical = (
            "Mdn. Sari/Open Area (Map 1601) - ChestA [16] (Tent)",
            "Mdn. Sari/Path (Map 1603) - ChestA [11] (Exploda)",
            "Mdn. Sari/Path (Map 1603) - ChestA [12] (Elixir)",
            "Mdn. Sari/Resting Room (Map 1606) - ChestA [26] (Ore)",
            "Mdn. Sari/Resting Room (Map 1606) - ChestA [27] (Phoenix Pinion)",
            "Mdn. Sari/Kitchen (Map 1607) - Region25 [25] (Kirman Coffee)",
            "Mdn. Sari/Secret Room (Map 1608) - ChestA [7] (Survival Vest)",
            "Mdn. Sari/Secret Room (Map 1608) - ChestA [8] (Phoenix Down)",
        )
        for name in canonical:
            self.assertIn(name, location_table)

        removed_duplicates = (
            "Mdn. Sari/Path (Map 1603) - Moogle Male [7] (Exploda)",
            "Mdn. Sari/Path (Map 1603) - Moogle Male [7] (Elixir)",
            "Mdn. Sari/Open Area (Map 1701) - ChestA [9] (Tent)",
            "Mdn. Sari/Path (Map 1703) - ChestA [6] (Exploda)",
            "Mdn. Sari/Path (Map 1703) - ChestA [7] (Elixir)",
            "Mdn. Sari/Resting Room (Map 1705) - ChestA [8] (Ore)",
            "Mdn. Sari/Resting Room (Map 1705) - ChestA [9] (Phoenix Pinion)",
            "Mdn. Sari/Kitchen (Map 1706) - Region9 [9] (Kirman Coffee)",
            "Mdn. Sari/Secret Room (Map 1707) - ChestA [4] (Survival Vest)",
            "Mdn. Sari/Secret Room (Map 1707) - ChestA [5] (Phoenix Down)",
        )
        for name in removed_duplicates:
            self.assertNotIn(name, location_table)


    def test_gastro_fork_single_canonical_check(self):
        """Verify Gastro Fork is collapsed to canonical Map 656 (Unlock Quina) with Maps 657-659 removed."""
        canonical_name = "Marsh/Pond (Map 656) - Main [0] (Gastro Fork)"
        self.assertIn(canonical_name, location_table)
        for dup_name in (
            "Marsh/Pond (Map 657) - Main [0] (Gastro Fork)",
            "Marsh/Pond (Map 658) - Main [0] (Gastro Fork)",
            "Marsh/Pond (Map 659) - Main [0] (Gastro Fork)",
        ):
            self.assertNotIn(dup_name, location_table)

        from world.options import FrogCatchingSideQuest
        self.world.options.frog_catching_side_quest = FrogCatchingSideQuest(1)
        self.world.create_regions()
        self.world.set_rules()
        loc = self.world.get_location(canonical_name)
        self.assertEqual(loc.parent_region.name, "Lachenta Wetlands")
        empty_state = MockState(player=1)
        self.assertFalse(loc.access_rule(empty_state))
        empty_state.collect("Unlock Quina")
        self.assertFalse(loc.access_rule(empty_state))
        empty_state.collect("Progressive Airship")
        self.assertTrue(loc.access_rule(empty_state))


    def test_lindblum_no_duplicate_checks(self):
        """Verify shared-flag Lindblum duplicates are removed while Disc 1 canonicals and Madain Sari Libra exist."""
        canonical = (
            "Lindblum/Inn (Map 553) - Code5 [5] (163 Gil)",
            "Lindblum/Residence (Map 558) - ChestA [6] (Echo Screen)",
            "Lindblum/Synthesist (Map 560) - Code3 [3] (Silver Gloves)",
            "Lindblum/Hideout (Map 565) - Code4 [4] (Mini-Burmecia)",
            "Lindblum/Station Area (Map 566) - Code9 [9] (127 Gil)",
        )
        for name in canonical:
            self.assertIn(name, location_table)

        removed_duplicates = (
            "Lindblum/Inn (Map 1303) - Code5 [5] (163 Gil)",
            "Lindblum/Hideout (Map 1312) - Code4 [4] (Mini-Burmecia)",
            "Lindblum/Station Area (Map 1313) - Code2 [2] (127 Gil)",
            "L. Castle/Serpent’s Ga (Map 1355) - ChestA [14] (Echo Screen)",
            "Lindblum/Inn (Map 2103) - Code4 [4] (163 Gil)",
            "Lindblum/Synthesist (Map 2108) - Code3 [3] (Silver Gloves)",
            "Lindblum/Station Area (Map 2113) - Code6 [6] (127 Gil)",
        )
        for name in removed_duplicates:
            self.assertNotIn(name, location_table)

        libra_name = "Mdn. Sari/Open Area (Map 1601) - Zidane [PC0] (Libra)"
        self.assertIn(libra_name, location_table)
        self.assertEqual(location_table[libra_name].region, "Madain Sari")
        self.assertEqual(location_table[libra_name].code, LOCATION_BASE_ID + 1601000)

        aqua_name = "Iifa Tree/Eidolon Moun (Map 1656) - Dagger [PC2] (Aquamarine)"
        self.assertIn(aqua_name, location_table)
        self.assertEqual(location_table[aqua_name].region, "Iifa Tree")
        self.assertEqual(location_table[aqua_name].code, LOCATION_BASE_ID + 1656002)
        self.assertEqual(location_table[aqua_name].item_type, "items")
        self.assertIn("Aquamarine", item_table)
        self.assertEqual(item_table["Aquamarine"].game_id, 226)

        ruby_name = "Iifa Tree/Outer Seal (Map 1650) - Eiko [PC6] (Ruby)"
        self.assertIn(ruby_name, location_table)
        self.assertEqual(location_table[ruby_name].region, "Iifa Tree")
        self.assertEqual(location_table[ruby_name].code, LOCATION_BASE_ID + 1650006)
        self.assertEqual(location_table[ruby_name].item_type, "items")

        earring_name = "Mdn. Sari/Secret Room (Map 1608) - Eiko [PC6] (Memory Earring)"
        self.assertIn(earring_name, location_table)
        self.assertEqual(location_table[earring_name].region, "Madain Sari")
        self.assertEqual(location_table[earring_name].code, LOCATION_BASE_ID + 1608006)
        self.assertEqual(location_table[earring_name].item_type, "important_key_items")


    def test_v080_regression_locations_shops_and_rules(self):
        """Verify Map 50/Queen Brahne consolidation, Shop 11 Disc 3 region, Shop 40 split, and Earth Mirror rule."""
        # Map 50 unreachable opening Cargo Room removed; Map 51 retained
        self.assertNotIn("Prima Vista/Cargo Room (Map 50) - Code8 [8] (Potion)", location_table)
        self.assertNotIn("Prima Vista/Cargo Room (Map 50) - Code9 [9] (47 Gil)", location_table)
        self.assertIn("Prima Vista/Cargo Room (Map 51) - Code8 [8] (Potion)", location_table)
        self.assertIn("Prima Vista/Cargo Room (Map 51) - Code9 [9] (47 Gil)", location_table)

        # Queen Brahne consolidated into single canonical check (Moonstone)
        self.assertIn("A. Castle/Throne (Map 151) - Queen Brahne [3] (Moonstone)", location_table)
        for removed_brahne in (
            "A. Castle/Throne (Map 151) - Queen Brahne [3] (Ether)",
            "A. Castle/Throne (Map 151) - Queen Brahne [3] (Elixir)",
            "A. Castle/Throne (Map 151) - Queen Brahne [3] (Silk Shirt)",
        ):
            self.assertNotIn(removed_brahne, location_table)

        # Shop 11 moved to Alexandria (Disc 3); Shop 7 stays Lindblum (Disc 2); Shop 40 added in Fossil Roo
        from world.locations import SHOP_SANITY_SHOPS
        shops_by_id = {sid: (name, region, slots) for sid, name, region, slots in SHOP_SANITY_SHOPS}
        self.assertEqual(shops_by_id[11], ("Alexandria Weapons Shop", "Alexandria (Disc 3)", 32))
        self.assertEqual(shops_by_id[7], ("Lindblum Dragon Gate Mogshop", "Lindblum (Disc 2)", 22))
        self.assertEqual(shops_by_id[40], ("Fossil Roo Treasure Hunter Shop", "Fossil Roo", 22))
        self.assertIn("Alexandria Weapons Shop (Shop 11) - Slot 1", location_table)
        self.assertEqual(location_table["Alexandria Weapons Shop (Shop 11) - Slot 1"].region, "Alexandria (Disc 3)")
        self.assertIn("Fossil Roo Treasure Hunter Shop (Shop 40) - Slot 1", location_table)
        self.assertEqual(location_table["Fossil Roo Treasure Hunter Shop (Shop 40) - Slot 1"].region, "Fossil Roo")
        self.assertEqual(location_table["Fossil Roo Treasure Hunter Shop (Shop 40) - Slot 22"].region, "Fossil Roo")

        # Earth Shrine - Boss: Earth Guardian requires Earth Mirror in set_rules()
        self.world.create_regions()
        self.world.set_rules()
        earth_guardian = self.world.get_location("Earth Shrine - Boss: Earth Guardian")
        state = MockState(player=1)
        self.assertFalse(earth_guardian.access_rule(state))
        state.collect("Earth Mirror")
        self.assertTrue(earth_guardian.access_rule(state))


    def test_playthrough_dedupes_and_pc0_additions(self):
        from world.locations import LOCATION_BASE_ID, location_table

        codes_by_name = {name: data.code for name, data in location_table.items()}
        all_codes = set(codes_by_name.values())

        # Kuja's Room (inaccessible) and mutually exclusive Daguerreo Item_569 removed
        self.assertNotIn(LOCATION_BASE_ID + 2209003, all_codes)
        self.assertNotIn(LOCATION_BASE_ID + 102803000, all_codes)

        # Missing PC0 checks added
        ancient_aroma = "I. Castle/Sword Room (Map 2513) - Zidane [12] (Ancient Aroma)"
        capricorn = "Daguerreo/Entrance (Map 2800) - Zidane [27] (Capricorn)"
        self.assertIn(ancient_aroma, location_table)
        self.assertEqual(location_table[ancient_aroma].code, LOCATION_BASE_ID + 2513012)
        self.assertEqual(location_table[ancient_aroma].region, "Ipsen Castle")
        self.assertEqual(location_table[ancient_aroma].item_type, "items")

        self.assertIn(capricorn, location_table)
        self.assertEqual(location_table[capricorn].code, LOCATION_BASE_ID + 2800027)
        self.assertEqual(location_table[capricorn].region, "Daguerreo")
        self.assertEqual(location_table[capricorn].item_type, "important_key_items")

        # Lindblum Hideout Protect Ring (Map 2112 [10]) is quest-gated, not a duplicate
        self.assertIn(LOCATION_BASE_ID + 2112010, all_codes)

        # Representative and all removed shared-VARL_GenBool duplicate offsets must be absent
        removed_dupe_offsets = (
            1850010, 2456005, 2400008, 2457006, 3050011, 1912018,
            1005002, 1108034, 1109015, 1102008, 1254018, 801013,
            2908005, 2918007, 2955000,
        )
        for offset in removed_dupe_offsets:
            self.assertNotIn(
                LOCATION_BASE_ID + offset,
                all_codes,
                f"Duplicate offset {offset} should have been removed",
            )

        # Fat Chocobo's 14 lost-and-found card recovery entries must be absent; Item_601 remains
        removed_fat_chocobo_offsets = (
            2955009, 102955009, 202955009, 302955009, 402955009,
            502955009, 602955009, 702955009, 802955009, 902955009,
            1002955009, 1102955009, 1202955009, 1302955009,
        )
        for offset in removed_fat_chocobo_offsets:
            self.assertNotIn(
                LOCATION_BASE_ID + offset,
                all_codes,
                f"Lost-and-found Fat Chocobo offset {offset} should have been removed",
            )
        fat_choco_reward = "Chocobo\u2019s Paradise (Map 2955) - Fat Chocobo [9] (Item_601)"
        self.assertIn(fat_choco_reward, location_table)
        self.assertEqual(location_table[fat_choco_reward].code, LOCATION_BASE_ID + 1402955009)


    def test_mayors_key_and_missing_pc_pickups(self):
        """Verify Mayor's Key progression item, Map 358 access rules, and the 4 added PC pickup locations."""
        from world.items import ItemClassification, item_table, ITEM_BASE_ID
        from world.locations import LOCATION_BASE_ID, location_table
        from world.options import RandomizeGilRewards

        # 1. Mayor's Key item definition & Key Items group membership
        self.assertIn("Mayor's Key", item_table)
        mk = item_table["Mayor's Key"]
        self.assertEqual(mk.code, ITEM_BASE_ID + 284)
        self.assertEqual(mk.game_id, 284)
        self.assertEqual(mk.classification, ItemClassification.progression)
        self.assertIn("Mayor's Key", FFIXWorld.item_name_groups["Key Items"])

        # 2. All 4 PC pickup locations registered in location_table
        expected_locs = (
            ("Dali/Mayor\u2019s House (Map 353) - Zidane [16] (Mayor\u2019s Key)", 353016, "Dali (Disc 4)"),
            ("Dali/Windmill 1F (Map 356) - Zidane [16] (Aries)", 356016, "Dali (Disc 1)"),
            ("Dali/Windmill (Map 358) - Zidane [12] (Burman Coffee)", 358012, "Dali (Disc 4)"),
            ("Treno/Gate (Map 908) - Dagger [16] (Gemini)", 908016, "Treno (Disc 2)"),
        )
        for name, suffix, region in expected_locs:
            self.assertIn(name, location_table)
            self.assertEqual(location_table[name].code, LOCATION_BASE_ID + suffix)
            self.assertEqual(location_table[name].region, region)
            self.assertEqual(location_table[name].item_type, "important_key_items")

        # 3. Map 358 items (30000 Gil & Burman Coffee) gated behind Mayor's Key; Map 353 pickup is not
        w = FFIXWorld(MockMultiworld(), player=1)
        w.options = make_options(
            randomize_gil_rewards=RandomizeGilRewards(1),
        )
        w.create_regions()
        w.create_items()
        w.set_rules()

        empty_state = MockState(player=1)
        key_state = MockState(player=1)
        key_state.collect("Mayor's Key")

        gil_loc = w.get_location("Dali/Windmill (Map 358) - ChestA [11] (30000 Gil)")
        coffee_loc = w.get_location("Dali/Windmill (Map 358) - Zidane [12] (Burman Coffee)")
        mk_loc = w.get_location("Dali/Mayor\u2019s House (Map 353) - Zidane [16] (Mayor\u2019s Key)")

        self.assertFalse(gil_loc.access_rule(empty_state))
        self.assertTrue(gil_loc.access_rule(key_state))
        self.assertFalse(coffee_loc.access_rule(empty_state))
        self.assertTrue(coffee_loc.access_rule(key_state))
        self.assertTrue(mk_loc.access_rule(empty_state))

        # 4. All 12 base Stellazzio field pickups exist in location_table
        base_coins = (
            "Aries", "Taurus", "Gemini", "Cancer", "Leo", "Virgo",
            "Libra", "Scorpio", "Sagittarius", "Capricorn", "Aquarius", "Pisces",
        )
        for coin in base_coins:
            field_matches = [
                k for k in location_table
                if f"({coin})" in k and "Queen\u2019s House (Map 911)" not in k
            ]
            self.assertEqual(len(field_matches), 1, f"Expected 1 field pickup for {coin}, found {field_matches}")

    def test_side_quest_option_map_csharp_parity(self):
        """Verify APLocationInterceptor.SideQuestLocationOptionMap matches Python side-quest omissions 1:1."""
        from world import (
            _CARD_TOURNAMENT_LOCATION,
            _CHOCOBO_SANCTUARY_PREFIXES,
            _COFFEE_SIDE_QUEST_LOCATION,
            _EXCALIBUR_II_SIDE_QUEST_LOCATION,
            _EXCALIBUR_SIDE_QUEST_LOCATION,
            _FROG_CATCHING_PREFIX,
            _HIPPAUL_RACING_PREFIX,
            _JUMP_ROPE_PREFIX,
            _RANK_S_SIDE_QUEST_LOCATION,
            _STELLAZZIO_QUEST_LOCATIONS,
            _STILTZKIN_MARKER,
            _TRENO_WEAPON_SHOP_BEAST_LOCATIONS,
            _is_active_mognet_quest_location,
            _is_permanently_omitted_location,
        )

        interceptor_path = os.path.join(REPO_ROOT, "client", "Locations", "APLocationInterceptor.cs")
        with open(interceptor_path, "r", encoding="utf-8") as f:
            cs_text = f.read()

        dict_match = re.search(
            r"SideQuestLocationOptionMap\s*=\s*new\s+Dictionary<long,\s*string>\s*\{(.*?)\};",
            cs_text,
            re.S,
        )
        self.assertIsNotNone(dict_match, "Could not locate SideQuestLocationOptionMap in APLocationInterceptor.cs")
        cs_map = {
            int(loc_id): opt_key
            for loc_id, opt_key in re.findall(r"\{\s*(\d+)L,\s*\"([^\"]+)\"\s*\}", dict_match.group(1))
        }

        py_map = {}
        for name, data in location_table.items():
            if data.code is None or _is_permanently_omitted_location(name):
                continue
            if data.item_type != "superbosses" and any(p in name for p in _CHOCOBO_SANCTUARY_PREFIXES):
                py_map[data.code] = "chocobo_side_quest"
            elif any(p in name for p in _STELLAZZIO_QUEST_LOCATIONS):
                py_map[data.code] = "stellazzio_side_quest"
            elif name == _COFFEE_SIDE_QUEST_LOCATION:
                py_map[data.code] = "coffee_side_quest"
            elif _is_active_mognet_quest_location(name):
                py_map[data.code] = "mognet_side_quest"
            elif _JUMP_ROPE_PREFIX in name:
                py_map[data.code] = "jump_rope_side_quest"
            elif _HIPPAUL_RACING_PREFIX in name:
                py_map[data.code] = "hippaul_racing_side_quest"
            elif _FROG_CATCHING_PREFIX in name:
                py_map[data.code] = "frog_catching_side_quest"
            elif _STILTZKIN_MARKER in name:
                py_map[data.code] = "stiltzkin_side_quest"
            elif name == _EXCALIBUR_SIDE_QUEST_LOCATION:
                py_map[data.code] = "excalibur_side_quest"
            elif name == _RANK_S_SIDE_QUEST_LOCATION:
                py_map[data.code] = "rank_s_side_quest"
            elif name == _EXCALIBUR_II_SIDE_QUEST_LOCATION:
                py_map[data.code] = "excalibur_ii_side_quest"
            elif name == _CARD_TOURNAMENT_LOCATION:
                py_map[data.code] = "card_tournament_side_quest"
            elif name in _TRENO_WEAPON_SHOP_BEAST_LOCATIONS:
                py_map[data.code] = "superboss_checks"

        self.assertEqual(len(py_map), 91)
        self.assertEqual(cs_map, py_map, "Mismatch between Python side-quest omissions and C# SideQuestLocationOptionMap!")


if __name__ == "__main__":
    unittest.main()
