using System;
using System.Collections.Generic;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Maps game context (Field Map ID + Entity Script ID + Vanilla Item ID) to Archipelago 64-bit Location IDs.
    /// Supports exact (MapId, EntitySid, DefaultItemId), entity list resolution, and Zone-aware resolution.
    /// </summary>
    public static partial class APLocationMapper
    {
        public const long BaseLocationId = 19000000L;
        public const long ShopLocationBaseId = BaseLocationId + 50000000L;

        public sealed class ShopSanityDefinition
        {
            public readonly int ShopId;
            public readonly string ShopName;
            public readonly string RegionName;
            public readonly int SlotCount;

            public ShopSanityDefinition(int shopId, string shopName, string regionName, int slotCount)
            {
                ShopId = shopId;
                ShopName = shopName;
                RegionName = regionName;
                SlotCount = slotCount;
            }
        }

        // Reachable Option A Equipment/Mogshops — must match world/locations.py SHOP_SANITY_SHOPS exactly.
        public static readonly ShopSanityDefinition[] ShopSanityShops = new ShopSanityDefinition[]
        {
            new ShopSanityDefinition(0, "Dali Weapon Shop", "Dali (Disc 1)", 16),
            new ShopSanityDefinition(1, "Lindblum Armory (Disc 1)", "Lindblum (Disc 1)", 16),
            new ShopSanityDefinition(2, "Burmecia Atla Mogshop", "Burmecia", 16),
            new ShopSanityDefinition(3, "South Gate Summit Station Shop", "Bohden Heights", 20),
            new ShopSanityDefinition(4, "Treno Armory (Disc 2)", "Treno (Disc 2)", 25),
            new ShopSanityDefinition(5, "Cleyra Soldier Dan Shop", "Cleyra", 18),
            new ShopSanityDefinition(6, "Lindblum Armory (Disc 2)", "Lindblum (Disc 2)", 28),
            new ShopSanityDefinition(7, "Lindblum Dragon Gate Mogshop", "Lindblum (Disc 2)", 22),
            new ShopSanityDefinition(8, "Conde Petie Weapons Stall", "Conde Petie", 14),
            new ShopSanityDefinition(9, "Black Mage Village Armory (Disc 2)", "Black Mage Village (Disc 2)", 32),
            new ShopSanityDefinition(10, "Madain Sari Morrison Mogshop", "Madain Sari", 23),
            new ShopSanityDefinition(11, "Alexandria Weapons Shop", "Alexandria (Disc 3)", 32),
            new ShopSanityDefinition(12, "Treno Armory (Disc 3)", "Treno (Disc 3)", 29),
            new ShopSanityDefinition(13, "Lindblum Armory (Disc 4)", "Lindblum (Disc 4)", 32),
            new ShopSanityDefinition(14, "Oeilvert Mimoza Mogshop", "Oeilvert", 31),
            new ShopSanityDefinition(15, "Esto Gaza Shop", "Esto Gaza", 32),
            new ShopSanityDefinition(16, "Ipsen Castle Mogshop", "Ipsen Castle", 32),
            new ShopSanityDefinition(18, "Bran Bal Moorock Mogshop", "Terra", 31),
            new ShopSanityDefinition(19, "Daguerreo Weaponsmith", "Daguerreo", 30),
            new ShopSanityDefinition(20, "Black Mage Village Equipment Shop (Disc 4)", "Black Mage Village (Disc 4)", 6),
            new ShopSanityDefinition(22, "Desert Palace Mojito Mogshop", "Desert Palace", 30),
            new ShopSanityDefinition(40, "Fossil Roo Treasure Hunter Shop", "Fossil Roo", 22),
        };

        private static readonly Dictionary<int, ShopSanityDefinition> _shopSanityByShopId = new Dictionary<int, ShopSanityDefinition>();
        private static readonly Dictionary<long, string> _shopLocationIdToName = new Dictionary<long, string>();

        private static readonly Dictionary<string, LocationInfo> _contextToLocation = new Dictionary<string, LocationInfo>();
        private static readonly Dictionary<string, LocationInfo> _contextWithItemToLocation = new Dictionary<string, LocationInfo>();
        private static readonly Dictionary<string, List<LocationInfo>> _entityToLocations = new Dictionary<string, List<LocationInfo>>();
        private static readonly Dictionary<int, Dictionary<int, long>> _mapItemToLocation = new Dictionary<int, Dictionary<int, long>>();
        private static readonly Dictionary<int, Dictionary<int, List<long>>> _mapItemToLocations = new Dictionary<int, Dictionary<int, List<long>>>();
        private static readonly Dictionary<long, string> _locationIdToName = new Dictionary<long, string>();
        private static readonly Dictionary<long, string> _locationIdToItemType = new Dictionary<long, string>();
        private static readonly Dictionary<string, List<LocationInfo>> _zoneToLocations = new Dictionary<string, List<LocationInfo>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, long> _rawCheckCache = new Dictionary<string, long>();
        private static readonly object _mapperLock = new object();

        static APLocationMapper()
        {
            RegisterWellKnownLocations();
            RegisterShopSanityLocations();
        }

        private static void RegisterShopSanityLocations()
        {
            lock (_mapperLock)
            {
                _shopSanityByShopId.Clear();
                _shopLocationIdToName.Clear();
                foreach (ShopSanityDefinition def in ShopSanityShops)
                {
                    _shopSanityByShopId[def.ShopId] = def;
                    for (int slot = 0; slot < def.SlotCount; slot++)
                    {
                        long locId = GetShopLocationId(def.ShopId, slot);
                        _shopLocationIdToName[locId] = GetShopLocationName(def.ShopId, def.ShopName, slot);
                    }
                }
            }
        }

        public static long GetShopLocationId(int shopId, int slotIndex)
        {
            return ShopLocationBaseId + (shopId * 100L) + slotIndex;
        }

        public static string GetShopLocationName(int shopId, string shopName, int slotIndex)
        {
            return string.Format("{0} (Shop {1}) - Slot {2}", shopName, shopId, slotIndex + 1);
        }

        public static bool TryGetShopSanityDefinition(int shopId, out ShopSanityDefinition definition)
        {
            lock (_mapperLock)
            {
                return _shopSanityByShopId.TryGetValue(shopId, out definition);
            }
        }

        public static long[] GetAllShopLocationIds()
        {
            lock (_mapperLock)
            {
                long[] ids = new long[_shopLocationIdToName.Count];
                _shopLocationIdToName.Keys.CopyTo(ids, 0);
                return ids;
            }
        }

        public class LocationInfo
        {
            public long LocationId { get; set; }
            public string Name { get; set; }
            public string Zone { get; set; }
            public string ItemType { get; set; }
            public int MapId { get; set; }
            public int EntitySid { get; set; }
            public int DefaultItemId { get; set; }
        }

        /// <summary>
        /// Registers a location mapping between in-game context and Archipelago location ID.
        /// </summary>
        public static void RegisterLocation(int mapId, int entitySid, long locationId, string name, int defaultItemId = 0, string zone = null, string itemType = "items")
        {
            if (string.IsNullOrEmpty(zone))
            {
                zone = GetZoneForMapId(mapId) ?? "General";
            }
            string normalizedItemType = string.IsNullOrEmpty(itemType) ? "items" : itemType;

            string baseKey = BuildKey(mapId, entitySid);
            string itemKey = string.Format("{0}:{1}:{2}", mapId, entitySid, defaultItemId);
            var info = new LocationInfo
            {
                LocationId = locationId,
                Name = name,
                Zone = zone,
                ItemType = normalizedItemType,
                MapId = mapId,
                EntitySid = entitySid,
                DefaultItemId = defaultItemId
            };

            lock (_mapperLock)
            {
                if (!_contextToLocation.ContainsKey(baseKey))
                {
                    _contextToLocation[baseKey] = info;
                }
                if (!_contextWithItemToLocation.ContainsKey(itemKey))
                {
                    _contextWithItemToLocation[itemKey] = info;
                }

                List<LocationInfo> entityList;
                if (!_entityToLocations.TryGetValue(baseKey, out entityList))
                {
                    entityList = new List<LocationInfo>();
                    _entityToLocations[baseKey] = entityList;
                }
                entityList.Add(info);

                _locationIdToName[locationId] = name;
                _locationIdToItemType[locationId] = normalizedItemType;

                if (defaultItemId > 0 || (defaultItemId == 0 && mapId > 0))
                {
                    Dictionary<int, long> itemDict;
                    if (!_mapItemToLocation.TryGetValue(mapId, out itemDict))
                    {
                        itemDict = new Dictionary<int, long>();
                        _mapItemToLocation[mapId] = itemDict;
                    }
                    if (!itemDict.ContainsKey(defaultItemId))
                    {
                        itemDict[defaultItemId] = locationId;
                    }

                    Dictionary<int, List<long>> itemListDict;
                    if (!_mapItemToLocations.TryGetValue(mapId, out itemListDict))
                    {
                        itemListDict = new Dictionary<int, List<long>>();
                        _mapItemToLocations[mapId] = itemListDict;
                    }
                    List<long> locList;
                    if (!itemListDict.TryGetValue(defaultItemId, out locList))
                    {
                        locList = new List<long>();
                        itemListDict[defaultItemId] = locList;
                    }
                    if (!locList.Contains(locationId))
                    {
                        locList.Add(locationId);
                    }
                }

                List<LocationInfo> zoneList;
                if (!_zoneToLocations.TryGetValue(zone, out zoneList))
                {
                    zoneList = new List<LocationInfo>();
                    _zoneToLocations[zone] = zoneList;
                }
                zoneList.Add(info);

                string localZone = GetZoneForMapId(mapId);
                if (!string.IsNullOrEmpty(localZone) && !string.Equals(localZone, zone, StringComparison.OrdinalIgnoreCase))
                {
                    List<LocationInfo> localZoneList;
                    if (!_zoneToLocations.TryGetValue(localZone, out localZoneList))
                    {
                        localZoneList = new List<LocationInfo>();
                        _zoneToLocations[localZone] = localZoneList;
                    }
                    localZoneList.Add(info);
                }
            }
        }

        /// <summary>
        /// Returns all registered field location IDs (optionally including ShopSanity, Story Boss, and Superboss location IDs).
        /// </summary>
        public static long[] GetAllLocationIds(
            bool includeShopLocations = false,
            bool includeStoryBossLocations = false,
            bool includeSuperbossLocations = false)
        {
            lock (_mapperLock)
            {
                var ids = new List<long>(_locationIdToName.Count);
                foreach (long id in _locationIdToName.Keys)
                    ids.Add(id);

                if (includeShopLocations && _shopLocationIdToName.Count > 0)
                {
                    foreach (long id in _shopLocationIdToName.Keys)
                        ids.Add(id);
                }

                if (includeStoryBossLocations)
                {
                    ids.AddRange(APBossManager.GetStoryBossLocationIds());
                }

                if (includeSuperbossLocations)
                {
                    ids.AddRange(APBossManager.GetSuperbossLocationIds());
                }

                return ids.ToArray();
            }
        }

        public static void ResetRawCheckCache()
        {
            lock (_mapperLock)
            {
                _rawCheckCache.Clear();
            }
        }

        /// <summary>
        /// Looks up an Archipelago Location ID using the composite (Map ID, Vanilla Item ID) key.
        /// </summary>
        public static bool TryGetLocationId(int mapId, int itemId, out long locationId)
        {
            lock (_mapperLock)
            {
                Dictionary<int, long> itemDict;
                if (_mapItemToLocation.TryGetValue(mapId, out itemDict) &&
                    itemDict.TryGetValue(itemId, out locationId))
                {
                    return true;
                }
            }

            locationId = 0;
            return false;
        }

        /// <summary>
        /// Returns true for Chocobo Hot &amp; Cold sanctuary maps where random ground digs
        /// (<c>entitySid == 0</c>) share item IDs with Mene's Prize Shop (<c>Moogle Male</c>)
        /// and must never fall through to map-wide <c>(mapId, itemId)</c> matching.
        /// </summary>
        public static bool RequiresExactEntitySidForPickup(int mapId)
        {
            return mapId == 2950 || mapId == 2951 || mapId == 2952;
        }

        /// <summary>
        /// Resolves a field pickup on <paramref name="mapId"/> for <paramref name="itemId"/>,
        /// preferring an exact unchecked (mapId, entitySid, itemId) match and otherwise selecting
        /// the next unchecked location ID registered for (mapId, itemId) (for maps with multiple
        /// pickups of the same vanilla item, e.g. Map 100 Potions). Returns true with the first
        /// location ID if all matches on the map have already been checked so duplicates are suppressed.
        /// </summary>
        public static bool TryGetLocationIdForPickup(int mapId, int entitySid, int itemId, HashSet<long> checkedLocations, out long locationId)
        {
            lock (_mapperLock)
            {
                if (RequiresExactEntitySidForPickup(mapId))
                {
                    if (entitySid > 0)
                    {
                        string exactKey = string.Format("{0}:{1}:{2}", mapId, entitySid, itemId);
                        LocationInfo exactSanctuaryInfo;
                        if (_contextWithItemToLocation.TryGetValue(exactKey, out exactSanctuaryInfo))
                        {
                            locationId = exactSanctuaryInfo.LocationId;
                            return true;
                        }
                    }

                    locationId = 0;
                    return false;
                }

                if (entitySid > 0)
                {
                    string itemKey = string.Format("{0}:{1}:{2}", mapId, entitySid, itemId);
                    LocationInfo exactInfo;
                    if (_contextWithItemToLocation.TryGetValue(itemKey, out exactInfo) &&
                        (checkedLocations == null || !checkedLocations.Contains(exactInfo.LocationId)))
                    {
                        locationId = exactInfo.LocationId;
                        return true;
                    }
                }

                Dictionary<int, List<long>> itemListDict;
                List<long> candidates;
                if (_mapItemToLocations.TryGetValue(mapId, out itemListDict) &&
                    itemListDict.TryGetValue(itemId, out candidates) &&
                    candidates.Count > 0)
                {
                    if (checkedLocations != null)
                    {
                        for (int i = 0; i < candidates.Count; i++)
                        {
                            if (!checkedLocations.Contains(candidates[i]))
                            {
                                locationId = candidates[i];
                                return true;
                            }
                        }
                    }

                    // Gizamaluke's Grotto Moguta (Map 706, SID 8) repeat Kupo Nut turn-in rewards are RNG in vanilla.
                    // If the rolled repeat reward was already checked, advance deterministically to the next unchecked
                    // repeat reward on (706, 8) (excluding Holy Bell itemId=270) so 7 Kupo Nuts always yield all 7 checks.
                    if (mapId == 706 && entitySid == 8 && itemId != 270 && checkedLocations != null)
                    {
                        List<LocationInfo> mogutaLocs;
                        if (_entityToLocations.TryGetValue(BuildKey(706, 8), out mogutaLocs))
                        {
                            for (int i = 0; i < mogutaLocs.Count; i++)
                            {
                                LocationInfo cand = mogutaLocs[i];
                                if (cand.DefaultItemId != 270 && !checkedLocations.Contains(cand.LocationId))
                                {
                                    locationId = cand.LocationId;
                                    return true;
                                }
                            }
                        }
                    }

                    locationId = candidates[0];
                    return true;
                }
            }

            locationId = 0;
            return false;
        }

        /// <summary>
        /// Resolves the Archipelago Location ID for the given map, entity, and item.
        /// </summary>
        public static long GetLocationId(int mapId, int entitySid, int defaultItemId = 0)
        {
            return ResolveLocationId(mapId, entitySid, defaultItemId, null);
        }

        /// <summary>
        /// Resolves an in-game chest/pickup to a registered Archipelago Location ID, accounting for
        /// already-checked locations in the same Zone so every real chest in a town/dungeon maps to a valid AP check.
        /// </summary>
        public static long ResolveLocationId(int mapId, int entitySid, int defaultItemId, HashSet<long> checkedLocations)
        {
            lock (_mapperLock)
            {
                string rawKey = string.Format("{0}:{1}:{2}", mapId, entitySid, defaultItemId);
                long cachedId;
                if (_rawCheckCache.TryGetValue(rawKey, out cachedId))
                {
                    return cachedId;
                }

                // 1. Check exact (mapId, entitySid, defaultItemId) registration
                LocationInfo itemInfo;
                if (_contextWithItemToLocation.TryGetValue(rawKey, out itemInfo))
                {
                    if (checkedLocations == null || !checkedLocations.Contains(itemInfo.LocationId))
                    {
                        _rawCheckCache[rawKey] = itemInfo.LocationId;
                        return itemInfo.LocationId;
                    }
                }

                // 2. Check entity list for first unchecked check on this entity
                string baseKey = BuildKey(mapId, entitySid);
                List<LocationInfo> entityList;
                if (_entityToLocations.TryGetValue(baseKey, out entityList) && entityList.Count > 0)
                {
                    for (int i = 0; i < entityList.Count; i++)
                    {
                        LocationInfo cand = entityList[i];
                        if (checkedLocations == null || !checkedLocations.Contains(cand.LocationId))
                        {
                            _rawCheckCache[rawKey] = cand.LocationId;
                            return cand.LocationId;
                        }
                    }
                }

                // 2.5. Exact (mapId, defaultItemId) constraint before cross-map zone fallback
                if (defaultItemId > 0)
                {
                    Dictionary<int, long> mapItems;
                    long exactMapItemLocId;
                    if (_mapItemToLocation.TryGetValue(mapId, out mapItems) &&
                        mapItems.TryGetValue(defaultItemId, out exactMapItemLocId) &&
                        (checkedLocations == null || !checkedLocations.Contains(exactMapItemLocId)))
                    {
                        _rawCheckCache[rawKey] = exactMapItemLocId;
                        return exactMapItemLocId;
                    }
                }

                // 3. Zone-aware resolution for field maps
                string zone = GetZoneForMapId(mapId);
                if (!string.IsNullOrEmpty(zone))
                {
                    List<LocationInfo> zoneList;
                    if (_zoneToLocations.TryGetValue(zone, out zoneList) && zoneList.Count > 0)
                    {
                        if (defaultItemId > 0)
                        {
                            for (int i = 0; i < zoneList.Count; i++)
                            {
                                LocationInfo candidate = zoneList[i];
                                if (candidate.DefaultItemId == defaultItemId &&
                                    (checkedLocations == null || !checkedLocations.Contains(candidate.LocationId)))
                                {
                                    _rawCheckCache[rawKey] = candidate.LocationId;
                                    return candidate.LocationId;
                                }
                            }
                        }

                        for (int i = 0; i < zoneList.Count; i++)
                        {
                            LocationInfo candidate = zoneList[i];
                            if (checkedLocations == null || !checkedLocations.Contains(candidate.LocationId))
                            {
                                _rawCheckCache[rawKey] = candidate.LocationId;
                                return candidate.LocationId;
                            }
                        }
                    }
                }

                // 4. Deterministic fallback formula
                long computed = BaseLocationId + (mapId * 1000L) + entitySid;
                _rawCheckCache[rawKey] = computed;
                return computed;
            }
        }

        /// <summary>
        /// Maps real FF9 Field Map IDs to logical APWorld Zones.
        /// </summary>
        public static string GetZoneForMapId(int mapId)
        {
            return FF9RegionMap.GetZoneForMapId(mapId);
        }

        /// <summary>
        /// Gets human-readable name for a location ID.
        /// </summary>
        public static string GetLocationName(long locationId)
        {
            lock (_mapperLock)
            {
                string name;
                if (_locationIdToName.TryGetValue(locationId, out name))
                {
                    return name;
                }
                if (_shopLocationIdToName.TryGetValue(locationId, out name))
                {
                    return name;
                }
                if (APBossManager.TryGetBossLocationName(locationId, out name))
                {
                    return name;
                }
                if (APCardManager.TryGetCardLocationName(locationId, out name))
                {
                    return name;
                }
                if (APChocoboManager.TryGetChocographLocationName(locationId, out name))
                {
                    return name;
                }
                if (APChocoboManager.TryGetDeadPepperLocationName(locationId, out name))
                {
                    return name;
                }
            }

            if (locationId >= BaseLocationId)
            {
                long offset = locationId - BaseLocationId;
                long mapId = offset / 1000L;
                long sid = offset % 1000L;
                return string.Format("Map {0} - Entity {1} Chest", mapId, sid);
            }

            return string.Format("Location {0}", locationId);
        }

        private static string BuildKey(int mapId, int entitySid)
        {
            return string.Format("{0}:{1}", mapId, entitySid);
        }

        /// <summary>
        /// Returns a sorted list of all unique field map IDs across the FF9 field database and registered AP locations.
        /// </summary>
        public static List<int> GetAllUniqueMapIds()
        {
            var unique = new HashSet<int>(_allFieldMapIds);
            lock (_mapperLock)
            {
                foreach (var info in _contextToLocation.Values)
                {
                    if (info != null && info.MapId > 0)
                    {
                        unique.Add(info.MapId);
                    }
                }
            }

            var result = new List<int>(unique);
            result.Sort();
            return result;
        }

        /// <summary>
        /// Counts distinct registered Archipelago location IDs whose Field Map ID falls within [minMapId, maxMapId].
        /// Used by multi-era entrance routing to avoid prompting for alternate eras with zero unique checks.
        /// </summary>
        public static int CountRegisteredLocationsInMapRange(int minMapId, int maxMapId)
        {
            if (maxMapId < minMapId)
                return 0;

            var uniqueIds = new HashSet<long>();
            lock (_mapperLock)
            {
                foreach (var kvp in _entityToLocations)
                {
                    foreach (var info in kvp.Value)
                    {
                        if (info != null && info.MapId >= minMapId && info.MapId <= maxMapId)
                        {
                            uniqueIds.Add(info.LocationId);
                        }
                    }
                }
            }
            return uniqueIds.Count;
        }

        /// <summary>
        /// Returns true if at least one registered Archipelago location ID exists in [minMapId, maxMapId].
        /// </summary>
        public static bool HasRegisteredLocationsInMapRange(int minMapId, int maxMapId)
        {
            return CountRegisteredLocationsInMapRange(minMapId, maxMapId) > 0;
        }

        /// <summary>
        /// Returns the registered item_type category ("important_key_items", "items", "chests", "hidden_chests", "cards", "gil_rewards")
        /// for a field location ID, or "items" if unknown.
        /// </summary>
        public static string GetLocationItemType(long locationId)
        {
            lock (_mapperLock)
            {
                string itemType;
                if (_locationIdToItemType.TryGetValue(locationId, out itemType) && !string.IsNullOrEmpty(itemType))
                    return itemType;
            }
            return "items";
        }
    }
}
