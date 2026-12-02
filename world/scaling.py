"""
Generation-time sphere accessibility sweep and unweighted BFS scaling calculations
used to export per-region difficulty tiers and target enemy/shop levels.
"""

from collections import deque
from typing import Any, Dict, Set, Tuple, TYPE_CHECKING

if TYPE_CHECKING:
    from . import FFIXWorld


def collect_state_items(player: int, state: Any, items) -> bool:
    """Adds player-owned items from an iterable into an accessibility state."""
    collected = False
    for item in items or ():
        if item is not None and getattr(item, "player", player) == player:
            name = getattr(item, "name", None)
            if name and name != "Victory":
                state.items[name] = state.items.get(name, 0) + 1
                collected = True
    return collected


def compute_region_accessibility(world: "FFIXWorld") -> Tuple[Dict[str, int], Dict[str, float], Dict[str, int]]:
    """
    Runs a full region-accessibility sphere sweep and unweighted graph BFS from 'Menu'
    to compute per-region sphere depths, normalized progression tiers [0.0, 1.0],
    and target scaling levels [1, 99].
    """
    if not world._regions_dict:
        return {}, {}, {}

    class _AccessibilityState:
        def __init__(self, player: int):
            self.player = player
            self.items: Dict[str, int] = {}
            self.reachable_regions: Set[str] = set()

        def has(self, item_name: str, player: int = 1, count: int = 1) -> bool:
            if player != self.player:
                return False
            return self.items.get(item_name, 0) >= count

        def has_all(self, item_names, player: int = 1) -> bool:
            return all(self.has(name, player) for name in item_names)

        def has_any(self, item_names, player: int = 1) -> bool:
            return any(self.has(name, player) for name in item_names)

        def count(self, item_name: str, player: int = 1) -> int:
            if player != self.player:
                return 0
            return self.items.get(item_name, 0)

        def can_reach(self, spot_name: str, spot_type: str = "Region", player: int = 1) -> bool:
            if player != self.player:
                return False
            return spot_name in self.reachable_regions

    # 1. Unweighted BFS hop distances from starting region ("Menu" -> "Start Game" = 0)
    hops: Dict[str, int] = {}
    if "Menu" in world._regions_dict:
        queue = deque([("Menu", -1)])
        visited: Set[str] = {"Menu"}
        hops["Menu"] = 0
        while queue:
            reg_name, dist = queue.popleft()
            for ent in world._regions_dict[reg_name].exits:
                target = getattr(ent, "connected_region", None)
                if target is not None and target.name not in visited:
                    visited.add(target.name)
                    hops[target.name] = max(0, dist + 1)
                    queue.append((target.name, dist + 1))

    for reg_name in world._regions_dict:
        if reg_name not in hops:
            hops[reg_name] = 1
    max_hops = max(hops.values()) if hops else 1
    if max_hops <= 0:
        max_hops = 1

    # 2. Full region-accessibility sphere sweep
    state = _AccessibilityState(world.player)
    mw_pre = getattr(world.multiworld, "precollected_items", None)
    if isinstance(mw_pre, dict) and mw_pre.get(world.player):
        collect_state_items(world.player, state, mw_pre[world.player])
    elif getattr(world, "_precollected_items", None):
        collect_state_items(world.player, state, world._precollected_items)

    region_spheres: Dict[str, int] = {}
    collected_locs: Set[Any] = set()

    def _expand_reachable(sphere_idx: int) -> bool:
        added_any = False
        while True:
            progressed = False
            for reg_name in list(state.reachable_regions):
                reg = world._regions_dict.get(reg_name)
                if reg is None:
                    continue
                for loc in reg.locations:
                    if getattr(loc, "address", None) is None and loc not in collected_locs:
                        item = getattr(loc, "item", None)
                        if item is not None and getattr(item, "player", world.player) == world.player:
                            name = getattr(item, "name", None)
                            if name and name != "Victory":
                                rule = getattr(loc, "access_rule", None)
                                if rule is None or rule(state):
                                    collected_locs.add(loc)
                                    state.items[name] = state.items.get(name, 0) + 1
                                    progressed = True
                for ent in reg.exits:
                    target = getattr(ent, "connected_region", None)
                    if target is None or target.name in state.reachable_regions:
                        continue
                    rule = getattr(ent, "access_rule", None)
                    if rule is None or rule(state):
                        state.reachable_regions.add(target.name)
                        if target.name not in region_spheres:
                            region_spheres[target.name] = sphere_idx
                        progressed = True
                        added_any = True
            if not progressed:
                break
        return added_any

    if "Menu" in world._regions_dict:
        state.reachable_regions.add("Menu")
        region_spheres["Menu"] = 0
        _expand_reachable(0)

    current_sphere = 1

    # Pass A: Multiworld spheres (captures cross-world items placed in other players' worlds)
    get_spheres_fn = getattr(world.multiworld, "get_spheres", None)
    if callable(get_spheres_fn):
        try:
            for sphere_locs in get_spheres_fn():
                gained = False
                for loc in sphere_locs:
                    if loc in collected_locs:
                        continue
                    collected_locs.add(loc)
                    item = getattr(loc, "item", None)
                    if item is not None and getattr(item, "player", None) == world.player:
                        name = getattr(item, "name", None)
                        if name and name != "Victory":
                            state.items[name] = state.items.get(name, 0) + 1
                            gained = True
                reached_new = _expand_reachable(current_sphere)
                if gained or reached_new:
                    current_sphere += 1
        except Exception:
            pass

    # Pass B: Local placed items sweep
    while True:
        gained = False
        for reg_name in list(state.reachable_regions):
            reg = world._regions_dict.get(reg_name)
            if reg is None:
                continue
            for loc in reg.locations:
                if loc in collected_locs:
                    continue
                rule = getattr(loc, "access_rule", None)
                if rule is None or rule(state):
                    collected_locs.add(loc)
                    item = getattr(loc, "item", None)
                    if item is not None and getattr(item, "player", world.player) == world.player:
                        name = getattr(item, "name", None)
                        if name and name != "Victory":
                            state.items[name] = state.items.get(name, 0) + 1
                            gained = True
        reached_new = _expand_reachable(current_sphere)
        if gained or reached_new:
            current_sphere += 1
        else:
            break

    # Pass C: Fallback progressive wave sweep if unreached regions remain (e.g. pre-Fill unit tests)
    if len(region_spheres) < len(world._regions_dict):
        fallback_waves = [
            (
                "Progressive Chocobo", "Unlock Vivi", "Unlock Quina", "Unlock Eiko",
                "Progressive Lindblum Pass", "Progressive Dali Pass",
                "Gizamaluke Bell", "Conde Petie Pass", "Protection Bell",
            ),
            (
                "Blue Narciss", "Continental Gate Key", "Progressive Chocobo",
                "Unlock Steiner", "Unlock Freya", "Unlock Garnet", "Unlock Amarant",
                "Progressive Lindblum Pass", "Progressive Treno Crest", "Progressive Black Mage Pass",
                "Madain Sari Pass", "Iifa Tree Spores",
                "Esto Gaza Pass", "Daguerreo Token",
            ),
            (
                "Progressive Chocobo", "Progressive Alexandria Pass",
                "Ice Cavern Pass", "Evil Forest Pass",
                "Progressive Treno Crest", "Cleyra Pass", "Desert Palace Key",
                "Gulug Stone", "Ipsen Mirror", "Gulug Crest",
            ),
            (
                "Progressive Chocobo", "Progressive Airship",
                "Progressive Alexandria Pass", "Progressive Lindblum Pass",
                "Progressive Dali Pass", "Progressive Black Mage Pass",
                "Shimmering Pearl",
            ),
            (
                "Progressive Chocobo", "Progressive Airship",
                "Progressive Alexandria Pass",
            ),
            (
                "Progressive Alexandria Pass",
                "Earth Mirror", "Fire Mirror", "Water Mirror", "Wind Mirror",
                "Memoria Shard",
            ),
        ]
        for wave_items in fallback_waves:
            if len(region_spheres) >= len(world._regions_dict):
                break
            for item_name in wave_items:
                state.items[item_name] = state.items.get(item_name, 0) + 1
            if _expand_reachable(current_sphere):
                current_sphere += 1

        for reg_name in world._regions_dict:
            if reg_name not in region_spheres:
                region_spheres[reg_name] = current_sphere

    # 3. Compute normalized progression tiers and target levels
    max_sphere = max((s for r, s in region_spheres.items() if r != "Menu"), default=1)
    if max_sphere <= 0:
        max_sphere = 1

    endgame_tier_floors = {
        "Terra": 0.75,
        "Memoria": 0.88,
        "Airship Travel": 0.90,
        "Crystal World": 0.95,
    }

    start_lvl = max(1, min(99, int(getattr(getattr(world.options, "starting_level", None), "value", 5))))
    end_lvl = min(99, max(55, start_lvl + 25))

    region_tiers: Dict[str, float] = {}
    region_target_levels: Dict[str, int] = {}

    for reg_name in world._regions_dict:
        if reg_name == "Menu":
            tier = 0.0
        else:
            sphere_norm = region_spheres.get(reg_name, 0) / float(max_sphere)
            hop_norm = hops.get(reg_name, 0) / float(max_hops)
            tier = 0.75 * sphere_norm + 0.25 * hop_norm
            floor = endgame_tier_floors.get(reg_name, 0.0)
            if tier < floor:
                tier = floor
            tier = round(max(0.0, min(1.0, tier)), 4)

        region_tiers[reg_name] = tier
        target_lvl = int(round(start_lvl + (end_lvl - start_lvl) * (tier ** 1.60)))
        region_target_levels[reg_name] = max(1, min(99, target_lvl))

    return region_spheres, region_tiers, region_target_levels
