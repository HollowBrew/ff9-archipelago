using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Assets.Sources.Scripts.UI.Common;
using FF9;
using Memoria.Assets;
using Memoria.Data;
using UnityEngine;

namespace Memoria.Archipelago
{
    public enum ShopCategory
    {
        None = 0,
        ConsumableOnly = 1,
        EquipmentOnly = 2,
        MixedMogshop = 3,
        Synthesis = 4,
        IpsenBasicWeapons = 5,
        HadesSynthesis = 6
    }

    /// <summary>
    /// Dynamically populates Item Shops, Equipment/Mogshops, and Synthesis Shops using
    /// APWorld sphere-accessibility region_tiers (0.0 .. 1.0) while respecting scale_shops,
    /// all_passes vanilla fallback, Ipsen's Castle basic weapons, Hades secret recipes, and
    /// buyable synthesis ingredient availability.
    /// </summary>
    public static partial class APShopScalingManager
    {
        private static readonly object _syncLock = new object();

        public static bool ScaleShopsEnabled { get; private set; } = true;
        public static bool ShopScalingEnabled { get; private set; } = true;
        public static bool ShopSanityEnabled { get; private set; } = false;

        private static int _activeShopSanityShopId = -1;
        private static int _activeShopSanityCanonicalShopId = -1;
        private static double _activeShopSanityTier = 0.0;
        private static string _activeShopSanityRegion = null;
        private static int _activeShopSanitySlotCount = 0;

        private static bool _vanillaSnapshotsCaptured = false;
        private static readonly Dictionary<int, List<int>> _vanillaShopItems = new Dictionary<int, List<int>>();
        private static readonly Dictionary<int, HashSet<int>> _vanillaSynthesisShops = new Dictionary<int, HashSet<int>>();

        public static void Reset()
        {
            lock (_syncLock)
            {
                ScaleShopsEnabled = true;
                ShopScalingEnabled = true;
                ShopSanityEnabled = false;
                _activeShopSanityShopId = -1;
                _activeShopSanityCanonicalShopId = -1;
                _activeShopSanityTier = 0.0;
                _activeShopSanityRegion = null;
                _activeShopSanitySlotCount = 0;
            }
            RestoreAllVanillaShops();
        }

        public static void SyncFromSlotData(Dictionary<string, object> slotData)
        {
            if (slotData == null)
            {
                Reset();
                return;
            }

            lock (_syncLock)
            {
                ScaleShopsEnabled = true;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "scale_shops", out int rawScaleShops))
                {
                    ScaleShopsEnabled = rawScaleShops != 0;
                }

                bool allPasses = false;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "all_passes", out int rawAllPasses))
                {
                    allPasses = rawAllPasses != 0;
                }

                if (SlotDataParser.TryGetBoolOrInt(slotData, "shop_scaling_enabled", out int rawShopScaling))
                {
                    ShopScalingEnabled = rawShopScaling != 0;
                }
                else
                {
                    ShopScalingEnabled = ScaleShopsEnabled && !allPasses;
                }

                ShopSanityEnabled = false;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "shop_sanity", out int rawShopSanity))
                {
                    ShopSanityEnabled = rawShopSanity != 0;
                }

                APBootstrap.Log($"[APShopScalingManager] Synced slot_data: ScaleShops={ScaleShopsEnabled}, ShopScalingEnabled={ShopScalingEnabled}, ShopSanity={ShopSanityEnabled}.");
            }
        }

        public static ShopCategory GetShopCategory(int shopId)
        {
            if (shopId == 16) return ShopCategory.IpsenBasicWeapons;
            if (shopId == 39) return ShopCategory.HadesSynthesis;
            if (shopId >= 32 && shopId <= 38) return ShopCategory.Synthesis;
            if (shopId >= 25 && shopId <= 31) return ShopCategory.ConsumableOnly;

            switch (shopId)
            {
                case 0:
                case 1:
                case 4:
                case 5:
                case 6:
                case 8:
                case 9:
                case 11:
                case 12:
                case 17:
                case 19:
                case 20:
                    return ShopCategory.EquipmentOnly;

                case 2:
                case 3:
                case 7:
                case 10:
                case 13:
                case 14:
                case 15:
                case 18:
                case 21:
                case 22:
                    return ShopCategory.MixedMogshop;

                default:
                    return ShopCategory.None;
            }
        }

        public static string GetFallbackRegionForShopId(int shopId, int scenarioCounter = 0)
        {
            switch (shopId)
            {
                case 0: return scenarioCounter >= 6000 ? "Dali (Disc 4)" : "Dali (Disc 1)";
                case 1:
                case 32: return "Lindblum (Disc 1)";
                case 2: return "Burmecia";
                case 3:
                case 26: return "Bohden Heights";
                case 4:
                case 28:
                case 34: return "Treno (Disc 2)";
                case 5: return "Cleyra";
                case 6:
                case 7: return "Lindblum (Disc 2)";
                case 8:
                case 27: return "Conde Petie";
                case 9:
                case 36: return "Black Mage Village (Disc 2)";
                case 10: return "Madain Sari";
                case 11: return "Alexandria (Disc 3)";
                case 33: return scenarioCounter >= 6000 ? "Alexandria (Disc 3)" : "Alexandria (Disc 1)";
                case 12:
                case 35: return "Treno (Disc 3)";
                case 13:
                case 37: return "Lindblum (Disc 4)";
                case 14: return "Oeilvert";
                case 15:
                case 21: return "Esto Gaza";
                case 16: return "Ipsen Castle";
                case 17:
                case 19:
                case 38: return "Daguerreo";
                case 18: return "Terra";
                case 20:
                case 30: return "Black Mage Village (Disc 4)";
                case 22: return "Desert Palace";
                case 25: return "Alexandria (Disc 1)";
                case 29: return "Fossil Roo";
                case 31: return "Eunorus Plains";
                case 39: return "Memoria";
                case 40: return "Fossil Roo";
                default: return null;
            }
        }

        public static bool ResolveShopRegionAndTier(int shopId, int fldMapNo, int scenarioCounter, out string regionName, out double tier)
        {
            regionName = null;
            tier = 0.0;

            if (shopId == 39)
            {
                regionName = "Memoria";
                if (APEnemyScalingManager.TryGetRegionTier(regionName, out tier))
                    return true;
            }

            if (fldMapNo > 0)
            {
                string mapRegion = APEnemyScalingManager.ResolveRegionForFieldMap(fldMapNo, scenarioCounter);
                if (!string.IsNullOrEmpty(mapRegion) && APEnemyScalingManager.TryGetRegionTier(mapRegion, out tier))
                {
                    regionName = mapRegion;
                    return true;
                }
            }

            string fallback = GetFallbackRegionForShopId(shopId, scenarioCounter);
            if (!string.IsNullOrEmpty(fallback) && APEnemyScalingManager.TryGetRegionTier(fallback, out tier))
            {
                regionName = fallback;
                return true;
            }

            return false;
        }

        public static List<int> GetTieredConsumables(double tier)
        {
            tier = ClampTier(tier);
            var result = new List<int>
            {
                236, // Potion
                240, // Phoenix Down
                243, // Antidote
                244, // Eye Drops
                246, // Vaccine
                253  // Tent
            };

            if (tier >= 0.15)
            {
                result.Add(241); // Echo Screen
                result.Add(242); // Soft
                result.Add(248); // Annoyntment
                result.Add(251); // Gysahl Greens
                result.Add(254); // Ore
            }

            if (tier >= 0.35)
            {
                result.Add(237); // Hi-Potion
                result.Add(245); // Magic Tag
                result.Add(247); // Remedy
            }

            if (tier >= 0.55)
            {
                result.Add(238); // Ether
                result.Add(249); // Phoenix Pinion
            }

            if (tier >= 0.72)
            {
                result.Add(252); // Dead Pepper
            }

            return result;
        }

        public static HashSet<int> BuildTieredSynthesisRecipeIds(int shopId, string regionName, double tier)
        {
            tier = ClampTier(tier);
            var recipes = new HashSet<int>();

            foreach (var synthTier in CumulativeSynthTiers)
            {
                if (tier >= synthTier.MinTier)
                {
                    foreach (int id in synthTier.RecipeIds)
                        recipes.Add(id);
                }
            }

            if (GetShopCategory(shopId) == ShopCategory.HadesSynthesis)
            {
                foreach (int id in HadesSecretRecipeIds)
                    recipes.Add(id);
            }

            return recipes;
        }

        public static List<int> GetBuyableIngredientsForTier(double tier)
        {
            tier = ClampTier(tier);
            var unlockedRecipes = BuildTieredSynthesisRecipeIds(38, null, tier);
            var result = new List<int>();
            var seen = new HashSet<int>();

            foreach (int recipeId in unlockedRecipes)
            {
                if (!RecipeIngredients.TryGetValue(recipeId, out int[] ingredients))
                    continue;

                foreach (int ing in ingredients)
                {
                    if (ExcludedRareItemIds.Contains(ing))
                        continue;
                    if (seen.Add(ing))
                        result.Add(ing);
                }
            }

            return result;
        }

        public static List<int> GetTieredEquipment(double tier, bool includeIpsenStarterWeapons)
        {
            tier = ClampTier(tier);
            var seen = new HashSet<int>();
            var result = new List<int>();

            if (includeIpsenStarterWeapons)
            {
                foreach (int weaponId in IpsenStarterWeapons)
                {
                    if (seen.Add(weaponId))
                        result.Add(weaponId);
                }
                return result;
            }

            foreach (var band in EquipmentBands)
            {
                if (tier >= band.MinTier && tier <= band.MaxTier)
                {
                    foreach (int itemId in band.Items)
                    {
                        if (!ExcludedRareItemIds.Contains(itemId) && seen.Add(itemId))
                            result.Add(itemId);
                    }
                }
            }

            // Ensure every non-rare, non-consumable ingredient for unlocked synthesis recipes is buyable.
            foreach (int ing in GetBuyableIngredientsForTier(tier))
            {
                if (IsConsumableItemId(ing))
                    continue;
                if (!ExcludedRareItemIds.Contains(ing) && seen.Add(ing))
                    result.Add(ing);
            }

            return result;
        }

        public static List<int> BuildTieredShopInventory(int shopId, string regionName, double tier)
        {
            tier = ClampTier(tier);
            ShopCategory category = GetShopCategory(shopId);
            var result = new List<int>();
            var seen = new HashSet<int>();

            if (category == ShopCategory.None || category == ShopCategory.Synthesis || category == ShopCategory.HadesSynthesis)
                return result;

            if (category == ShopCategory.IpsenBasicWeapons)
            {
                foreach (int w in GetTieredEquipment(tier, includeIpsenStarterWeapons: true))
                {
                    if (seen.Add(w))
                        result.Add(w);
                }
                foreach (int c in GetTieredConsumables(tier))
                {
                    if (seen.Add(c))
                        result.Add(c);
                }
                return result;
            }

            if (category == ShopCategory.EquipmentOnly || category == ShopCategory.MixedMogshop)
            {
                foreach (int eq in GetTieredEquipment(tier, includeIpsenStarterWeapons: false))
                {
                    if (seen.Add(eq))
                        result.Add(eq);
                }
            }

            if (category == ShopCategory.ConsumableOnly || category == ShopCategory.MixedMogshop)
            {
                foreach (int c in GetTieredConsumables(tier))
                {
                    if (seen.Add(c))
                        result.Add(c);
                }
            }

            return result;
        }

        /// <summary>
        /// Builds a deterministic sphere-weighted shop inventory capped to the vanilla shop's item count.
        /// Preserves vanilla equip/consumable mix, Ipsen's starter weapons, and buyable synthesis ingredients.
        /// </summary>
        public static List<int> BuildCappedShopInventory(
            int shopId,
            string regionName,
            double tier,
            IList<int> vanillaItems,
            Func<int, bool> isItemValid = null)
        {
            tier = ClampTier(tier);
            ShopCategory category = GetShopCategory(shopId);
            if (category == ShopCategory.None || category == ShopCategory.Synthesis || category == ShopCategory.HadesSynthesis)
                return new List<int>();

            Func<List<int>, List<int>> filterPool = pool =>
            {
                var filtered = new List<int>();
                var localSeen = new HashSet<int>();
                if (pool == null)
                    return filtered;

                foreach (int id in pool)
                {
                    if (ExcludedRareItemIds.Contains(id))
                        continue;
                    if (isItemValid != null && !isItemValid(id))
                        continue;
                    if (localSeen.Add(id))
                        filtered.Add(id);
                }
                return filtered;
            };

            if (vanillaItems == null || vanillaItems.Count == 0)
                return filterPool(BuildTieredShopInventory(shopId, regionName, tier));

            int targetCount = vanillaItems.Count;
            int seed = ComputeDeterministicShopSeed(shopId, regionName, tier);
            var rng = new System.Random(seed);
            var pickedSet = new HashSet<int>();
            var picked = new List<int>(targetCount);

            if (category == ShopCategory.IpsenBasicWeapons)
            {
                List<int> starters = filterPool(GetTieredEquipment(tier, includeIpsenStarterWeapons: true));
                foreach (int w in starters)
                {
                    if (pickedSet.Add(w))
                        picked.Add(w);
                }

                if (picked.Count < targetCount)
                {
                    List<int> consPool = filterPool(GetTieredConsumables(tier));
                    PickDeterministic(consPool, targetCount - picked.Count, rng, pickedSet, picked);
                }
            }
            else if (category == ShopCategory.ConsumableOnly)
            {
                List<int> consPool = filterPool(GetTieredConsumables(tier));
                if (targetCount >= 3)
                {
                    // Ensure Potion, Phoenix Down & Vaccine are always represented alongside randomized tier consumables.
                    int[] essentials = new[] { 236, 240, 246 };
                    foreach (int ess in essentials)
                    {
                        if (picked.Count < targetCount && consPool.Contains(ess) && pickedSet.Add(ess))
                            picked.Add(ess);
                    }
                }
                PickDeterministic(consPool, targetCount - picked.Count, rng, pickedSet, picked);
            }
            else if (category == ShopCategory.EquipmentOnly)
            {
                var bandItems = new List<int>();
                foreach (var band in EquipmentBands)
                {
                    if (tier >= band.MinTier && tier <= band.MaxTier)
                        bandItems.AddRange(band.Items);
                }
                List<int> primaryEquipPool = filterPool(bandItems);

                var nonConsumableIngredients = new List<int>();
                foreach (int ing in GetBuyableIngredientsForTier(tier))
                {
                    if (!IsConsumableItemId(ing))
                        nonConsumableIngredients.Add(ing);
                }
                List<int> synthIngPool = filterPool(nonConsumableIngredients);

                int synthQuota = (targetCount >= 4 && synthIngPool.Count > 0)
                    ? Math.Min(Math.Min(2, synthIngPool.Count), Math.Max(1, targetCount / 4))
                    : 0;
                int equipQuota = Math.Max(1, targetCount - synthQuota);

                PickDeterministic(primaryEquipPool, equipQuota, rng, pickedSet, picked);
                if (picked.Count < targetCount)
                    PickDeterministic(synthIngPool, targetCount - picked.Count, rng, pickedSet, picked);
                if (picked.Count < targetCount)
                    PickDeterministic(primaryEquipPool, targetCount - picked.Count, rng, pickedSet, picked);
            }
            else if (category == ShopCategory.MixedMogshop)
            {
                int vanillaEquipCount = 0;
                foreach (int vId in vanillaItems)
                {
                    if (!IsConsumableItemId(vId))
                        vanillaEquipCount++;
                }

                int desiredEquipCount = Math.Max(1, Math.Min(targetCount, vanillaEquipCount));
                int desiredConsumableCount = Math.Max(0, targetCount - desiredEquipCount);

                List<int> equipPool = filterPool(GetTieredEquipment(tier, includeIpsenStarterWeapons: false));
                List<int> consPool = filterPool(GetTieredConsumables(tier));

                PickDeterministic(equipPool, desiredEquipCount, rng, pickedSet, picked);
                PickDeterministic(consPool, desiredConsumableCount, rng, pickedSet, picked);

                if (picked.Count < targetCount)
                    PickDeterministic(equipPool, targetCount - picked.Count, rng, pickedSet, picked);
                if (picked.Count < targetCount)
                    PickDeterministic(consPool, targetCount - picked.Count, rng, pickedSet, picked);
            }

            // Group equipment first (sorted by ID), then consumables (sorted by ID) for clean shop navigation.
            var sortedEquip = new List<int>();
            var sortedCons = new List<int>();
            foreach (int id in picked)
            {
                if (IsConsumableItemId(id))
                    sortedCons.Add(id);
                else
                    sortedEquip.Add(id);
            }
            sortedEquip.Sort();
            sortedCons.Sort();

            var ordered = new List<int>(sortedEquip.Count + sortedCons.Count);
            ordered.AddRange(sortedEquip);
            ordered.AddRange(sortedCons);
            return ordered;
        }

        private static int ComputeDeterministicShopSeed(int shopId, string regionName, double tier)
        {
            unchecked
            {
                uint hash = 2166136261u;
                hash = (hash ^ (uint)shopId) * 16777619u;
                hash = (hash ^ (uint)(int)Math.Round(tier * 1000.0)) * 16777619u;
                if (!string.IsNullOrEmpty(regionName))
                {
                    foreach (char c in regionName)
                    {
                        hash = (hash ^ c) * 16777619u;
                    }
                }
                return (int)(hash & 0x7FFFFFFFu);
            }
        }

        private static void PickDeterministic(
            List<int> pool,
            int count,
            System.Random rng,
            HashSet<int> alreadyPicked,
            List<int> output)
        {
            if (pool == null || count <= 0)
                return;

            var candidates = new List<int>();
            foreach (int id in pool)
            {
                if (!alreadyPicked.Contains(id))
                    candidates.Add(id);
            }

            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                int tmp = candidates[i];
                candidates[i] = candidates[j];
                candidates[j] = tmp;
            }

            int take = Math.Min(count, candidates.Count);
            for (int i = 0; i < take; i++)
            {
                int chosen = candidates[i];
                if (alreadyPicked.Add(chosen))
                    output.Add(chosen);
            }
        }

        public static void OnBeforeShopInitializeData(ShopUI shopUI)
        {
            if (shopUI == null)
                return;

            try
            {
                int shopId = shopUI.Id;
                int fldMapNo = 0;
                try { fldMapNo = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0; } catch { }

                int scenarioCounter = APEntranceManager.ActiveEraScenarioCounter;
                if (scenarioCounter <= 0)
                {
                    try
                    {
                        if (FF9StateSystem.EventState != null)
                            scenarioCounter = FF9StateSystem.EventState.ScenarioCounter;
                    }
                    catch { }
                }

                ApplyShopScalingForShopId(shopId, fldMapNo, scenarioCounter);
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APShopScalingManager] Error while preparing ShopUI data: {ex.Message}");
            }
        }

        public static void ApplyShopScalingForShopId(int shopId, int fldMapNo, int scenarioCounter)
        {
            CaptureVanillaSnapshotsIfNeeded();

            ShopCategory category = GetShopCategory(shopId);
            if (category == ShopCategory.None)
                return;

            bool enabled;
            bool shopSanity;
            lock (_syncLock)
            {
                enabled = ShopScalingEnabled;
                shopSanity = ShopSanityEnabled;
                _activeShopSanityShopId = -1;
                _activeShopSanityCanonicalShopId = -1;
                _activeShopSanitySlotCount = 0;
            }

            int canonicalShopId = GetCanonicalShopSanityId(shopId, fldMapNo);
            if (shopSanity && APLocationMapper.TryGetShopSanityDefinition(canonicalShopId, out APLocationMapper.ShopSanityDefinition shopDef))
            {
                string sanityRegion = shopDef.RegionName;
                double sanityTier = 0.0;
                if (ResolveShopRegionAndTier(shopId, fldMapNo, scenarioCounter, out string resolvedRegion, out double resolvedTier))
                {
                    sanityRegion = resolvedRegion;
                    sanityTier = resolvedTier;
                }
                else if (APEnemyScalingManager.TryGetRegionTier(shopDef.RegionName, out double defTier))
                {
                    sanityTier = defTier;
                }

                if (ff9buy.ShopItems != null && ff9buy.ShopItems.TryGetValue(shopId, out ShopItems sanityShopData) && sanityShopData != null && sanityShopData.ItemIds != null)
                {
                    List<int> origVanilla = null;
                    lock (_syncLock)
                    {
                        _vanillaShopItems.TryGetValue(shopId, out origVanilla);
                    }

                    sanityShopData.ItemIds.Clear();
                    bool hasEquip = false;
                    for (int i = 0; i < shopDef.SlotCount; i++)
                    {
                        RegularItem placeholder = (origVanilla != null && i < origVanilla.Count)
                            ? (RegularItem)origVanilla[i]
                            : (RegularItem)1;
                        if (ff9item._FF9Item_Data == null || !ff9item._FF9Item_Data.ContainsKey(placeholder))
                            placeholder = (RegularItem)1;

                        sanityShopData.ItemIds.Add(placeholder);
                        if (ff9item._FF9Item_Data != null &&
                            ff9item._FF9Item_Data.TryGetValue(placeholder, out FF9ITEM_DATA pMeta) &&
                            pMeta != null && (((int)pMeta.type & 240) != 0))
                        {
                            hasEquip = true;
                        }
                    }

                    if (!hasEquip && sanityShopData.ItemIds.Count > 0)
                    {
                        sanityShopData.ItemIds[0] = (RegularItem)1;
                    }
                }

                lock (_syncLock)
                {
                    _activeShopSanityShopId = shopId;
                    _activeShopSanityCanonicalShopId = canonicalShopId;
                    _activeShopSanityTier = sanityTier;
                    _activeShopSanityRegion = sanityRegion;
                    _activeShopSanitySlotCount = shopDef.SlotCount;
                }

                APBootstrap.Log($"[APShopScalingManager] ShopSanity Shop {shopId} (canonical={canonicalShopId}, '{shopDef.ShopName}', region='{sanityRegion}', tier={sanityTier:F3}): prepared {shopDef.SlotCount} AP slots.");
                return;
            }

            if (!enabled || !ResolveShopRegionAndTier(shopId, fldMapNo, scenarioCounter, out string regionName, out double tier))
            {
                RestoreVanillaShop(shopId);
                return;
            }

            if (category == ShopCategory.Synthesis || category == ShopCategory.HadesSynthesis)
            {
                if (ff9mix.SynthesisData == null)
                    return;

                HashSet<int> desiredRecipes = BuildTieredSynthesisRecipeIds(shopId, regionName, tier);
                int enabledCount = 0;
                foreach (var kvp in ff9mix.SynthesisData)
                {
                    FF9MIX_DATA mix = kvp.Value;
                    if (mix == null || mix.Shops == null)
                        continue;

                    if (mix.Result == RegularItem.NoItem)
                    {
                        mix.Shops.Remove(shopId);
                        continue;
                    }

                    if (desiredRecipes.Contains(kvp.Key))
                    {
                        mix.Shops.Add(shopId);
                        enabledCount++;
                    }
                    else
                    {
                        mix.Shops.Remove(shopId);
                    }
                }

                APBootstrap.Log($"[APShopScalingManager] Synthesis Shop {shopId} in '{regionName}' (tier={tier:F3}): enabled {enabledCount} recipes.");
                return;
            }

            if (ff9buy.ShopItems == null || !ff9buy.ShopItems.TryGetValue(shopId, out ShopItems shopData) || shopData == null || shopData.ItemIds == null)
                return;

            List<int> vanillaItems = null;
            lock (_syncLock)
            {
                _vanillaShopItems.TryGetValue(shopId, out vanillaItems);
            }

            Func<int, bool> isValid = itemId =>
                !ExcludedRareItemIds.Contains(itemId) &&
                ff9item._FF9Item_Data != null &&
                ff9item._FF9Item_Data.TryGetValue((RegularItem)itemId, out FF9ITEM_DATA itemMeta) &&
                itemMeta != null &&
                itemMeta.price > 10;

            List<int> desiredItemIds = BuildCappedShopInventory(shopId, regionName, tier, vanillaItems, isValid);
            shopData.ItemIds.Clear();

            bool requiresEquipFlag = (category == ShopCategory.EquipmentOnly || category == ShopCategory.MixedMogshop || category == ShopCategory.IpsenBasicWeapons);
            bool hasEquipItem = false;

            foreach (int itemId in desiredItemIds)
            {
                if (!isValid(itemId))
                    continue;

                RegularItem regItem = (RegularItem)itemId;
                FF9ITEM_DATA itemMeta = ff9item._FF9Item_Data[regItem];
                shopData.ItemIds.Add(regItem);
                if (((int)itemMeta.type & 240) != 0)
                    hasEquipItem = true;
            }

            // Guard so FF9Buy_GetType never misclassifies an equipment/mixed shop as ConsumableOnly.
            if (requiresEquipFlag && !hasEquipItem)
            {
                shopData.ItemIds.Insert(0, (RegularItem)1);
            }

            APBootstrap.Log($"[APShopScalingManager] Shop {shopId} ({category}) in '{regionName}' (tier={tier:F3}): stocked {shopData.ItemIds.Count} items (vanilla={vanillaItems?.Count ?? 0}).");
        }

        private static void CaptureVanillaSnapshotsIfNeeded()
        {
            lock (_syncLock)
            {
                if (_vanillaSnapshotsCaptured)
                    return;

                bool capturedAny = false;
                if (ff9buy.ShopItems != null && ff9buy.ShopItems.Count > 0)
                {
                    foreach (var kvp in ff9buy.ShopItems)
                    {
                        if (kvp.Value == null || kvp.Value.ItemIds == null)
                            continue;

                        var copy = new List<int>(kvp.Value.ItemIds.Count);
                        foreach (RegularItem item in kvp.Value.ItemIds)
                            copy.Add((int)item);
                        _vanillaShopItems[kvp.Key] = copy;
                    }
                    capturedAny = true;
                }

                if (ff9mix.SynthesisData != null && ff9mix.SynthesisData.Count > 0)
                {
                    foreach (var kvp in ff9mix.SynthesisData)
                    {
                        if (kvp.Value == null || kvp.Value.Shops == null)
                            continue;

                        _vanillaSynthesisShops[kvp.Key] = new HashSet<int>(kvp.Value.Shops);
                    }
                    capturedAny = true;
                }

                if (capturedAny)
                    _vanillaSnapshotsCaptured = true;
            }
        }

        private static void RestoreVanillaShop(int shopId)
        {
            lock (_syncLock)
            {
                if (!_vanillaSnapshotsCaptured)
                    return;

                if (ff9buy.ShopItems != null &&
                    _vanillaShopItems.TryGetValue(shopId, out List<int> vanillaItems) &&
                    ff9buy.ShopItems.TryGetValue(shopId, out ShopItems shopData) &&
                    shopData != null && shopData.ItemIds != null)
                {
                    shopData.ItemIds.Clear();
                    foreach (int id in vanillaItems)
                        shopData.ItemIds.Add((RegularItem)id);
                }

                if (ff9mix.SynthesisData != null)
                {
                    foreach (var kvp in ff9mix.SynthesisData)
                    {
                        if (kvp.Value == null || kvp.Value.Shops == null)
                            continue;

                        if (_vanillaSynthesisShops.TryGetValue(kvp.Key, out HashSet<int> origShops))
                        {
                            if (origShops.Contains(shopId))
                                kvp.Value.Shops.Add(shopId);
                            else
                                kvp.Value.Shops.Remove(shopId);
                        }
                    }
                }
            }
        }

        private static void RestoreAllVanillaShops()
        {
            lock (_syncLock)
            {
                if (!_vanillaSnapshotsCaptured)
                    return;

                if (ff9buy.ShopItems != null)
                {
                    foreach (var kvp in _vanillaShopItems)
                    {
                        if (ff9buy.ShopItems.TryGetValue(kvp.Key, out ShopItems shopData) && shopData != null && shopData.ItemIds != null)
                        {
                            shopData.ItemIds.Clear();
                            foreach (int id in kvp.Value)
                                shopData.ItemIds.Add((RegularItem)id);
                        }
                    }
                }

                if (ff9mix.SynthesisData != null)
                {
                    foreach (var kvp in _vanillaSynthesisShops)
                    {
                        if (ff9mix.SynthesisData.TryGetValue(kvp.Key, out FF9MIX_DATA mix) && mix != null && mix.Shops != null)
                        {
                            mix.Shops.Clear();
                            foreach (int s in kvp.Value)
                                mix.Shops.Add(s);
                        }
                    }
                }
            }
        }

        private static bool IsConsumableItemId(int itemId)
        {
            return itemId >= 236 && itemId <= 254;
        }

        private static double ClampTier(double tier)
        {
            if (double.IsNaN(tier) || double.IsInfinity(tier))
                return 0.0;
            if (tier < 0.0) return 0.0;
            if (tier > 1.0) return 1.0;
            return tier;
        }

    }
}
