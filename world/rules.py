from typing import TYPE_CHECKING
from ._compat import add_item_rule, add_rule, set_rule
from .items import GIL_PACK_ITEMS
from .locations import (
    CARD_SANITY_CHECKS,
    CHOCOGRAPH_CHECKS,
    DEAD_PEPPER_CHECKS,
    get_card_location_name,
    get_chocograph_location_name,
    location_table,
)
from .options import Goal
from .regions import COASTAL_SUBCONTINENTS, AIRSHIP_LANDING_ZONES

if TYPE_CHECKING:
    from . import FFIXWorld


def set_rules(world: "FFIXWorld") -> None:
    """
    Applies logical progression requirements across sub-continent terrain edges,
    regional entrances, and location checks for the Disc 4 Open-World model.
    """
    player = world.player

    def has(item_name: str):
        return lambda state: state.has(item_name, player)

    def has_all(*item_names: str):
        return lambda state: all(state.has(name, player) for name in item_names)

    # Choco is always pre-awakened, so Progressive Chocobo immediately grants its ability anywhere.
    def chocobo_active(state, tier: int):
        return state.has("Progressive Chocobo", player, tier)

    def has_ocean_or_air(state):
        return (
            state.has("Blue Narciss", player) or
            chocobo_active(state, 4) or
            state.has("Progressive Airship", player, 1)
        )

    def has_mountain_or_air(state):
        return (
            chocobo_active(state, 3) or
            state.has("Progressive Airship", player, 1)
        )

    def has_air_or_sky(state):
        return (
            state.has("Progressive Airship", player, 1) or
            chocobo_active(state, 5)
        )

    chocobo_side_quest_enabled = bool(getattr(getattr(world.options, "chocobo_side_quest", None), "value", 0))

    def has_dead_pepper_menu(state):
        if chocobo_side_quest_enabled:
            return state.has("Progressive Chocograph", player, 1)
        return True

    _EXTRA_PARTY_MEMBERS = (
        "Unlock Vivi",
        "Unlock Garnet",
        "Unlock Steiner",
        "Unlock Freya",
        "Unlock Quina",
        "Unlock Eiko",
        "Unlock Amarant",
        "Unlock Beatrix",
    )

    def has_second_party_member(state):
        return any(state.has(member, player) for member in _EXTRA_PARTY_MEMBERS)

    # --- Mist Continent Overworld Terrain & Gate Barriers ---

    for ent_name in (
        "Climb Eunorus -> Poppo Heights",
        "Climb Poppo Heights -> Eunorus",
        "King Ed -> Bohden Heights",
        "Bohden Heights -> King Ed",
        "Eunorus -> Bentini Heights",
        "Bentini Heights -> Eunorus",
        "King Ed -> Nolrich Heights",
        "Nolrich Heights -> King Ed",
        "Nolrich -> Gunitas Basin",
        "Gunitas Basin -> Nolrich",
        "Climb Eunorus -> Nolrich Heights",
        "Climb Nolrich Heights -> Eunorus",
        "Climb Eunorus -> Daines-Horse Basin",
        "Climb Daines-Horse Basin -> Eunorus",
        "Climb Daines-Horse -> Vube Desert",
        "Climb Vube Desert -> Daines-Horse",
    ):
        set_rule(world.get_entrance(ent_name), has_mountain_or_air)

    # --- Mist Continent Cities & Dungeons ---

    for disc in range(1, 5):
        set_rule(
            world.get_entrance(f"Enter Alexandria (Disc {disc})"),
            lambda state, d=disc: state.has("Progressive Alexandria Pass", player, d)
        )

    set_rule(world.get_entrance("Enter Evil Forest"), has("Evil Forest Pass"))
    set_rule(world.get_entrance("Enter Ice Cavern"), has("Water Mirror"))
    for count, disc in ((1, 1), (2, 2), (3, 4)):
        set_rule(
            world.get_entrance(f"Enter Lindblum (Disc {disc})"),
            lambda state, c=count: state.has("Progressive Lindblum Pass", player, c)
        )
    for count, disc in ((1, 1), (2, 4)):
        set_rule(
            world.get_entrance(f"Enter Dali (Disc {disc})"),
            lambda state, c=count: state.has("Progressive Dali Pass", player, c)
        )
    for count, disc in ((1, 2), (2, 3)):
        set_rule(
            world.get_entrance(f"Enter Treno (Disc {disc})"),
            lambda state, c=count: state.has("Progressive Treno Crest", player, c)
        )
    set_rule(world.get_entrance("Enter Gizamaluke"), has("Gizamaluke Bell"))
    set_rule(world.get_entrance("Path to Burmecia"), has("Protection Bell"))
    set_rule(world.get_entrance("Enter Burmecia"), has("Protection Bell"))
    set_rule(world.get_entrance("Enter Cleyra"), has("Wind Mirror"))

    # --- Inter-Continental Fossil Roo Tunnel ---

    set_rule(world.get_entrance("Enter Fossil Roo"), has("Continental Gate Key"))
    set_rule(world.get_entrance("Enter Fossil Roo from Outer"), has("Continental Gate Key"))

    # --- Outer Continent Overworld & Dungeons ---

    for ent_name in (
        "Donna -> Pualei Plains",
        "Pualei Plains -> Donna",
        "Donna -> Lucid Plains",
        "Lucid Plains -> Donna",
        "Pualei -> Lucid Plains",
        "Lucid Plains -> Pualei",
    ):
        set_rule(
            world.get_entrance(ent_name),
            lambda state: state.has("Conde Petie Pass", player) or has_mountain_or_air(state)
        )

    for ent_name in (
        "Climb Donna -> Kiera Desert",
        "Climb Kiera Desert -> Donna",
        "Climb Lucid -> Kiera Desert",
        "Climb Kiera Desert -> Lucid",
    ):
        set_rule(world.get_entrance(ent_name), has_mountain_or_air)

    for ent_name in ("Reef: Shengalasta -> Commure", "Reef: Commure -> Shengalasta"):
        set_rule(world.get_entrance(ent_name), lambda state: chocobo_active(state, 2))

    set_rule(world.get_entrance("Enter Conde Petie"), has("Conde Petie Pass"))
    for count, disc in ((1, 2), (2, 4)):
        set_rule(
            world.get_entrance(f"Enter Black Mage Village (Disc {disc})"),
            lambda state, c=count: state.has("Progressive Black Mage Pass", player, c)
        )
    set_rule(world.get_entrance("Enter Madain Sari"), has("Madain Sari Pass"))
    set_rule(world.get_entrance("Enter Iifa Tree"), has("Iifa Tree Spores"))
    set_rule(
        world.get_entrance("Enter Desert Palace"),
        lambda state: (
            state.has("Desert Palace Key", player) and (
                state.has("Unlock Eiko", player) or
                state.has("Unlock Vivi", player) or
                state.has("Unlock Steiner", player) or
                state.has("Unlock Freya", player)
            )
        )
    )

    # --- Forgotten Continent Overworld & Dungeons (No Shores) ---

    for ent_name in (
        "Climb Blairsurpass -> Hadres Basin",
        "Climb Hadres Basin -> Blairsurpass",
        "Climb Blairsurpass -> Gusty Valley",
        "Climb Gusty Valley -> Blairsurpass",
    ):
        set_rule(world.get_entrance(ent_name), has_mountain_or_air)

    set_rule(world.get_entrance("Enter Oeilvert"), has("Gulug Stone"))
    set_rule(world.get_entrance("Enter Ipsen Castle"), has("Ipsen Mirror"))

    # --- Lost Continent Overworld & Dungeons ---

    for ent_name in ("Climb Ryuki -> Fire Shrine Area", "Climb Fire Shrine Area -> Ryuki"):
        set_rule(world.get_entrance(ent_name), has_mountain_or_air)

    set_rule(world.get_entrance("Enter Esto Gaza"), has("Esto Gaza Pass"))
    set_rule(world.get_entrance("Enter Mount Gulug"), has("Fire Mirror"))

    # --- Salvage Archipelago & Islands ---

    set_rule(world.get_entrance("Enter Daguerreo"), has("Daguerreo Token"))
    set_rule(
        world.get_entrance("Enter Terra"),
        lambda state: (
            state.has("Shimmering Pearl", player)
            and has_air_or_sky(state)
            and has_second_party_member(state)
        ),
    )

    # --- Coastal Sea Travel (Open Ocean) ---

    for coast in COASTAL_SUBCONTINENTS:
        set_rule(world.get_entrance(f"Sail: {coast} -> Open Ocean"), has_ocean_or_air)
        set_rule(world.get_entrance(f"Sail: Open Ocean -> {coast}"), has_ocean_or_air)

    # --- Airship & Sky Travel ---

    set_rule(world.get_entrance("Board Airship"), has_air_or_sky)
    for zone in AIRSHIP_LANDING_ZONES:
        if zone != "Donna Plains":
            set_rule(world.get_entrance(f"Board Airship from {zone}"), has_air_or_sky)
        # Landing rules are True once inside Airship Travel

    # --- Location-Level Rules ---

    # Field (Tier 1) for Chocobo's Forest
    king_ed_region = world.get_region("King Ed Plains")
    for loc in king_ed_region.locations:
        if "Chocobo\u2019s Forest" in loc.name or "Chocobo's Forest" in loc.name:
            set_rule(loc, lambda state: chocobo_active(state, 1))

    # South Gate interior (entered via Map 801/810/811), Summit Station shop, and Black Waltz No. 3 Rematch require Continental Gate Key
    bohden_region = world.get_region("Bohden Heights")
    for loc in bohden_region.locations:
        if any(f"(Map {m})" in loc.name for m in (801, 802, 805, 810)) or "(Shop 3)" in loc.name or "South Gate - Boss:" in loc.name:
            set_rule(loc, has("Continental Gate Key"))

    # Reef (Tier 2) for Chocobo's Lagoon on Palmnell Island
    palmnell_region = world.get_region("Palmnell Island")
    for loc in palmnell_region.locations:
        if "Chocobo\u2019s Lagoon" in loc.name or "Chocobo's Lagoon" in loc.name:
            set_rule(loc, lambda state: chocobo_active(state, 2))

    # Earth Shrine (Earth Guardian) requires Earth Mirror
    triquai_region = world.get_region("Triquai Plains")
    for loc in triquai_region.locations:
        if "Earth Shrine - Boss:" in loc.name:
            set_rule(loc, has("Earth Mirror"))

    # Tiered Quina + travel gates for Qu's Marsh Frog Catching milestones and Quale superboss
    # (Maps 656-659 aliased to 656):
    #   2, 5, 9 frogs (Ore, Ether, Silk Robe)                   -> Unlock Quina (1 marsh)
    #   15, 23 frogs (Elixir, Silver Fork)                      -> Unlock Quina + Ocean/Air travel
    #   33, 45, 99 frogs (Bistro Fork, Battle Boots, Gastro)    -> Unlock Quina + Air/Sky flight (all 4 marshes)
    #   & Superboss: Quale
    _FROG_TIER2_REWARDS = ("(Elixir)", "(Silver Fork)")
    _FROG_TIER3_REWARDS = ("(Bistro Fork)", "(Battle Boots)", "(Gastro Fork)")
    marsh_region = world.get_region("Lachenta Wetlands")
    for loc in marsh_region.locations:
        if "Marsh/Pond (Map 656)" in loc.name:
            if any(tag in loc.name for tag in _FROG_TIER2_REWARDS):
                set_rule(loc, lambda state: state.has("Unlock Quina", player) and has_ocean_or_air(state))
            elif any(tag in loc.name for tag in _FROG_TIER3_REWARDS):
                set_rule(loc, lambda state: state.has("Unlock Quina", player) and has_air_or_sky(state))
            else:
                set_rule(loc, has("Unlock Quina"))
        elif "Superboss: Quale" in loc.name:
            set_rule(loc, lambda state: state.has("Unlock Quina", player) and has_air_or_sky(state))

    # Unlock Vivi to thaw frozen Ice Cavern chests
    ice_cavern_vivi_chests = {
        "Ice Cavern/Icicle Fiel (Map 303) - ChestA [17] (Potion)",
        "Ice Cavern/Icicle Fiel (Map 303) - ChestA [19] (Elixir)",
        "Ice Cavern/Ice Path (Map 304) - ChestA [16] (Leather Wrist)",
    }
    ice_cavern_region = world.get_region("Ice Cavern")
    for loc in ice_cavern_region.locations:
        if loc.name in ice_cavern_vivi_chests:
            set_rule(loc, has("Unlock Vivi"))

    # Dali Windmill locked room (Map 358: 30000 Gil chest & Burman Coffee) requires Mayor's Key
    dali_d4_region = world.get_region("Dali (Disc 4)")
    for loc in dali_d4_region.locations:
        if "(Map 358)" in loc.name:
            set_rule(loc, has("Mayor's Key"))

    # Sky (Tier 5) + Dead Pepper menu for Air Garden & Paradise; Airship (Tier 1) for Hilda Garde 3
    airship_region = world.get_region("Airship Travel")
    for loc in airship_region.locations:
        if "Chocobo\u2019s Air Garden" in loc.name or "Chocobo's Air Garden" in loc.name:
            set_rule(loc, lambda state: chocobo_active(state, 5) and has_dead_pepper_menu(state))
        elif "Chocobo\u2019s Paradise" in loc.name or "Chocobo's Paradise" in loc.name:
            if "Fat Chocobo" in loc.name and chocobo_side_quest_enabled:
                set_rule(loc, lambda state: chocobo_active(state, 5) and state.has("Progressive Chocograph", player, 24))
            else:
                set_rule(loc, lambda state: chocobo_active(state, 5) and has_dead_pepper_menu(state))
        elif "Hilda Garde 3" in loc.name:
            set_rule(loc, lambda state: state.has("Progressive Airship", player, 1))

    # 24 World Map Chocograph Dig Locations (require Progressive Chocograph #k + corresponding Chocobo tier)
    # and 8 Dead Pepper treasure checks (3 mountain cracks + 5 ocean dives)
    if chocobo_side_quest_enabled:
        for choco_id, choco_name, _choco_region, choco_tier in CHOCOGRAPH_CHECKS:
            choco_loc = world.get_location(get_chocograph_location_name(choco_id, choco_name))
            set_rule(
                choco_loc,
                lambda state, cid=choco_id, t=choco_tier: (
                    state.has("Progressive Chocograph", player, cid)
                    and chocobo_active(state, t)
                ),
            )
        for _dp_id, dp_name, _dp_region, dp_tier, dp_menu in DEAD_PEPPER_CHECKS:
            dp_loc = world.get_location(dp_name)
            if dp_menu:
                set_rule(
                    dp_loc,
                    lambda state, t=dp_tier: chocobo_active(state, t) and has_dead_pepper_menu(state),
                )
            else:
                set_rule(
                    dp_loc,
                    lambda state, t=dp_tier: chocobo_active(state, t),
                )

    # --- Stellazzio Coins & Queen Stella Rewards ---
    stella_reward_thresholds = {
        "(Phoenix Pinion)": 2,
        "(Blood Sword)": 4,
        "(Elixir)": 6,
        "(Black Belt)": 8,
        "(Rosetta Ring)": 10,
        "(Robe of Lords)": 12,
    }
    treno_d2_region = world.get_region("Treno (Disc 2)")
    for loc in treno_d2_region.locations:
        if "Queen Stella [3]" in loc.name:
            if "(Hammer)" in loc.name:
                set_rule(
                    loc,
                    lambda state: (
                        state.can_reach("Bentini Heights", "Region", player)
                        and state.has("Progressive Stellazzio", player, 13)
                    ),
                )
            else:
                for suffix, threshold in stella_reward_thresholds.items():
                    if suffix in loc.name:
                        set_rule(loc, lambda state, t=threshold: state.has("Progressive Stellazzio", player, t))
                        break

    # Quan's Cave Ophiuchus only spawns after turning in the 12 base Stellazzio coins to Queen Stella
    try:
        quans_ophiuchus = world.get_location("Quan’s/Cave (Map 1950) - Region7 [7] (Ophiuchus)")
        set_rule(
            quans_ophiuchus,
            lambda state: state.can_reach("Treno (Disc 2)", "Region", player) and state.has("Progressive Stellazzio", player, 12),
        )
    except KeyError:
        pass

    # Morrid's Coffee Side Quest (Observatory Mountain, Map 457) requires all 3 Progressive Rare Coffee
    try:
        morrid_reward = world.get_location("Mountain/Shack (Map 457) - Morrid [4] (Mini-Prima Vista)")
        set_rule(morrid_reward, lambda state: state.has("Progressive Rare Coffee", player, 3))
    except KeyError:
        pass

    # --- Mognet Side Quest: Kupo Nuts (Gizamaluke Moguta) & Disc 4 Mognet Central Relay ---
    # 1. Gizamaluke's Grotto Moguta turn-ins (Map 706):
    #    - Holy Bell is free on Moguta's initial rescue cutscene (costs 0 Kupo Nuts)
    #    - The 6 RNG repeat rewards require all 6 Kupo Nuts (no Kupo Nut can ever self-lock inside Moguta's rewards)
    gizamaluke_region = world.get_region("Gizamaluke Grotto")
    for loc in gizamaluke_region.locations:
        if "Gizamaluke/Cavern (Map 706) - Moogle Male [8]" in loc.name and "(Holy Bell)" not in loc.name:
            set_rule(loc, lambda state: state.has("Kupo Nut", player, 6))

    # 2. Disc 4 Mognet Central 6-Moogle letter relay (requires ScenarioCounter >= 11100):
    #    Kupo (Alexandria D4) -> Atla (Burmecia) -> Mogryo (BMV D4) -> Kumool (Ipsen)
    #    -> Mois (Qu's Marsh / Lachenta Wetlands) -> Noggy (Daguerreo) -> Kupo (Alexandria D4) -> Ruby (Superslick)
    mognet_relay_prereqs = (
        ("Burmecia/Vault (Map 764) - Moogle Male [4] (Kupo Nut)", ("Alexandria (Disc 4)",)),
        ("Mage Village/Water Mil (Map 3057) - Moogle Male [4] (Kupo Nut)", ("Alexandria (Disc 4)", "Burmecia")),
        ("I. Castle/Small Room (Map 2504) - Moogle Male [15] (Kupo Nut)", ("Alexandria (Disc 4)", "Burmecia", "Black Mage Village (Disc 4)")),
        ("Marsh/Thicket (Map 662) - Moogle Male [6] (Kupo Nut)", ("Alexandria (Disc 4)", "Burmecia", "Black Mage Village (Disc 4)", "Ipsen Castle")),
        ("Daguerreo/Right Hall (Map 2801) - Moogle Male [19] (Kupo Nut)", ("Alexandria (Disc 4)", "Burmecia", "Black Mage Village (Disc 4)", "Ipsen Castle", "Lachenta Wetlands")),
        ("Alexandria/Steeple (Map 2456) - Moogle Male [7] (Kupo Nut)", ("Alexandria (Disc 4)", "Burmecia", "Black Mage Village (Disc 4)", "Ipsen Castle", "Lachenta Wetlands", "Daguerreo")),
        ("Alexandria/Mini-Theate (Map 2457) - Ruby [3] (Superslick)", ("Alexandria (Disc 4)", "Burmecia", "Black Mage Village (Disc 4)", "Ipsen Castle", "Lachenta Wetlands", "Daguerreo")),
    )
    for loc_name, req_regions in mognet_relay_prereqs:
        try:
            relay_loc = world.get_location(loc_name)
            set_rule(
                relay_loc,
                lambda state, regs=req_regions: all(state.can_reach(r, "Region", player) for r in regs),
            )
        except KeyError:
            pass

    # 3. Mognet Central (Map 3100) Artemicion Protect Ring requires Superslick (prevents Superslick self-locking)
    #    The World Map mountain crack is auto-opened via Chocobo_MognetFound=1 in C# (no Dead Pepper required).
    try:
        mognet_central_loc = world.get_location("Mognet Central (Map 3100) - Artemicion [2] (Protect Ring)")
        set_rule(mognet_central_loc, has("Superslick"))
    except KeyError:
        pass

    # --- Optional Sidequest Cross-Region & Progression Rules ---
    # 1. Stiltzkin's final Disc 4 Ribbon requires Stiltzkin_ItemBought >= 8 (all 7 earlier stops + Alexandria Disc 4)
    stiltzkin_ribbon_prereqs = (
        "Burmecia",
        "Cleyra",
        "Fossil Roo",
        "Conde Petie",
        "Alexandria (Disc 3)",
        "Oeilvert",
        "Terra",
    )
    try:
        stiltzkin_ribbon = world.get_location("Alexandria/Steeple (Map 2456) - Stiltzkin [12] (Ribbon)")
        set_rule(
            stiltzkin_ribbon,
            lambda state, regs=stiltzkin_ribbon_prereqs: all(state.can_reach(r, "Region", player) for r in regs),
        )
    except KeyError:
        pass

    # 2. Daguerreo Excalibur requires buying Magical Fingertip from Treno Auction House (Treno Disc 3)
    try:
        dag_excalibur = world.get_location("Daguerreo/2nd Floor (Map 2803) - GrandpaC [23] (Excalibur)")
        set_rule(dag_excalibur, lambda state: state.can_reach("Treno (Disc 3)", "Region", player))
    except KeyError:
        pass

    # 3. Daguerreo Treasure Hunter Rank S Medal requires full world exploration (Sky Chocobo + Airship)
    try:
        rank_s_medal = world.get_location("Daguerreo/Entrance (Map 2800) - Main [0] (Rank S Medal)")
        set_rule(rank_s_medal, lambda state: chocobo_active(state, 5) and state.has("Progressive Airship", player, 1))
    except KeyError:
        pass

    # --- Endgame: Memoria & Crystal World ---
    enter_memoria = world.get_entrance("Enter Memoria")
    set_rule(enter_memoria, lambda state: (
        state.has("Memoria Shard", player) and
        (state.has("Progressive Airship", player, 2) or chocobo_active(state, 5))
    ))

    def can_reach_card_source(state, src: str) -> bool:
        if src == "Chocobo Paradise":
            return state.can_reach("Airship Travel", "Region", player) and chocobo_active(state, 5) and has_dead_pepper_menu(state)
        return state.can_reach(src, "Region", player)

    card_sanity_enabled = bool(getattr(getattr(world.options, "card_sanity", None), "value", 0))
    if card_sanity_enabled:
        disabled_areas = world._get_disabled_areas() if hasattr(world, "_get_disabled_areas") else set()
        for _card_id, card_name, sources in CARD_SANITY_CHECKS:
            active_sources = tuple(s for s in sources if s not in disabled_areas) or sources
            loc = world.get_location(get_card_location_name(card_name))
            set_rule(loc, lambda state, srcs=active_sources: any(can_reach_card_source(state, s) for s in srcs))

    require_ozma = getattr(getattr(world.options, "goal", None), "value", 0) == Goal.option_defeat_ozma_and_necron
    gate_crystal = world.get_entrance("Gate to Crystal World")

    def can_enter_crystal_world(state) -> bool:
        if not (
            state.has("Earth Mirror", player)
            and state.has("Fire Mirror", player)
            and state.has("Water Mirror", player)
            and state.has("Wind Mirror", player)
        ):
            return False
        if require_ozma and not (
            state.can_reach("Airship Travel", "Region", player)
            and chocobo_active(state, 5)
            and has_dead_pepper_menu(state)
        ):
            return False
        if card_sanity_enabled and not (
            can_reach_card_source(state, "Treno (Disc 3)")
            and can_reach_card_source(state, "Daguerreo")
            and can_reach_card_source(state, "Chocobo Paradise")
            and can_reach_card_source(state, "Memoria")
        ):
            return False
        return True

    set_rule(gate_crystal, can_enter_crystal_world)

    try:
        invincible_pisces = world.get_location("Invincible/Core (Map 2753) - Chest TerranA [17] (Pisces)")
        set_rule(invincible_pisces, lambda state: state.has("Progressive Airship", player, 2))
    except KeyError:
        pass

    # --- Shop Sanity Item Rules ---
    # Keep local Gil packs out of Shop Sanity slots so shops never sell Gil for Gil.
    for region in world._regions_dict.values():
        for loc in region.locations:
            loc_data = location_table.get(loc.name)
            if loc_data is not None and getattr(loc_data, "item_type", "") == "shops":
                add_item_rule(
                    loc,
                    lambda item, p=player: not (
                        getattr(item, "player", p) == p
                        and getattr(item, "name", "") in GIL_PACK_ITEMS
                    ),
                )

    # --- Goal / Victory Condition ---
    goal_loc = world.get_location("Crystal World - Defeat Necron")
    set_rule(goal_loc, lambda state: True)
    world.multiworld.completion_condition[player] = lambda state: state.has("Victory", player)
