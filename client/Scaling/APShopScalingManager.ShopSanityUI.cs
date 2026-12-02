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
    public static partial class APShopScalingManager
    {
        // Cached reflection members for ShopUI private fields/methods
        private static bool _shopUiReflectionInit = false;
        private static FieldInfo _fiShopCurrentMenu;
        private static FieldInfo _fiShopType;
        private static FieldInfo _fiShopCurrentItemIndex;
        private static FieldInfo _fiShopMixStartIndex;
        private static FieldInfo _fiShopIsItemEnableList;
        private static FieldInfo _fiShopCount;
        private static FieldInfo _fiShopMinCount;
        private static FieldInfo _fiShopMaxCount;
        private static FieldInfo _fiShopConfirmItemHud;
        private static FieldInfo _fiShopConfirmPriceLabel;
        private static FieldInfo _fiShopConfirmQuantityLabel;
        private static FieldInfo _fiShopConfirmFundLabel;
        private static FieldInfo _fiShopConfirmCountLabel;
        private static FieldInfo _fiShopItemGroupButton;
        private static FieldInfo _fiShopWeaponGroupButton;
        private static FieldInfo _fiShopQuantityGroupButton;
        private static MethodInfo _miShopClearConfirmDialog;
        private static MethodInfo _miShopClearCharacterInfo;
        private static MethodInfo _miShopDisplayInfo;
        private static MethodInfo _miShopDisplayItem;
        private static MethodInfo _miShopDisplayWeapon;
        private static FieldInfo _fiShopItemDataPrice;
        private static FieldInfo _fiShopItemDataEnable;

        public static int GetCanonicalShopSanityId(int shopId, int fldMapNo = 0)
        {
            // Daguerreo Weaponsmith opens Shop 17 (D3) at ScenarioCounter 11090 and Shop 19 (D4) later;
            // both have 30 slots and share the canonical Daguerreo Weaponsmith (Shop 19) AP pool.
            if (shopId == 17)
                return 19;
            // Vanilla Fossil Roo/Nest (Map 1414) reuses Menu(2, 7) from Lindblum Dragon's Gate (Map 1352);
            // split it into its own canonical Fossil Roo ShopSanity shop (Shop 40).
            if (shopId == 7 && fldMapNo == 1414)
                return 40;
            return shopId;
        }

        public static bool IsShopSanityShop(int shopId)
        {
            return APLocationMapper.TryGetShopSanityDefinition(GetCanonicalShopSanityId(shopId), out _);
        }

        /// <summary>
        /// Hybrid ShopSanity pricing formula scaled by item classification and shop region_tier [0.0, 1.0]:
        /// - Filler:      round_50(100 + 400 * t)               => 100..500 Gil
        /// - Useful:      round_50(500 + 3500 * t)              => 500..4,000 Gil
        /// - Progression: min(10000, round_50(1500 + 8500 * t)) => 1,500..10,000 Gil
        /// </summary>
        public static uint ComputeHybridShopPrice(double regionTier, bool isProgression, bool isUseful)
        {
            double t = ClampTier(regionTier);
            if (isProgression)
            {
                uint price = RoundToNearest50(1500.0 + 8500.0 * t);
                return Math.Min(10000u, Math.Max(1500u, price));
            }
            if (isUseful)
            {
                uint price = RoundToNearest50(500.0 + 3500.0 * t);
                return Math.Min(4000u, Math.Max(500u, price));
            }
            uint filler = RoundToNearest50(100.0 + 400.0 * t);
            return Math.Min(500u, Math.Max(100u, filler));
        }

        private static uint RoundToNearest50(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0.0)
                return 0u;
            return (uint)(Math.Round(value / 50.0, MidpointRounding.AwayFromZero) * 50.0);
        }

        public static uint GetShopSlotPrice(int shopId, int slotIndex, double regionTier)
        {
            long locId = APLocationMapper.GetShopLocationId(shopId, slotIndex);
            if (APClientManager.TryGetScoutedLocation(locId, out APClientManager.ScoutedLocationInfo info) && info != null)
            {
                return ComputeHybridShopPrice(regionTier, info.IsProgression, info.IsUseful);
            }
            return ComputeHybridShopPrice(regionTier, false, false);
        }

        public static string FormatShopSlotDisplayName(long locationId, int slotIndex)
        {
            if (APClientManager.TryGetScoutedLocation(locationId, out APClientManager.ScoutedLocationInfo info) &&
                info != null &&
                !string.IsNullOrEmpty(info.ItemName))
            {
                if (info.IsForLocalPlayer || string.IsNullOrEmpty(info.RecipientName))
                {
                    return info.ItemName;
                }
                return $"{info.ItemName} ({info.RecipientName})";
            }

            return $"AP Item #{slotIndex + 1}";
        }

        public static string FormatShopSlotHelpText(long locationId, uint price, bool isChecked)
        {
            if (isChecked)
            {
                return "Sold Out — Archipelago check already completed.";
            }

            if (APClientManager.TryGetScoutedLocation(locationId, out APClientManager.ScoutedLocationInfo info) &&
                info != null &&
                !string.IsNullOrEmpty(info.ItemName))
            {
                string tierTag = info.IsProgression ? "Progression" : (info.IsUseful ? "Useful" : "Filler");
                if (info.IsForLocalPlayer)
                {
                    return $"Archipelago {tierTag} Item for you ({price} Gil).";
                }
                string recipient = string.IsNullOrEmpty(info.RecipientName) ? "another player" : info.RecipientName;
                return $"Archipelago {tierTag} Item for {recipient} ({price} Gil).";
            }

            return $"Archipelago randomized shop check ({price} Gil).";
        }

        private static void EnsureShopUIReflection()
        {
            if (_shopUiReflectionInit)
                return;

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Type t = typeof(ShopUI);
            _fiShopCurrentMenu = t.GetField("currentMenu", flags);
            _fiShopType = t.GetField("type", flags);
            _fiShopCurrentItemIndex = t.GetField("currentItemIndex", flags);
            _fiShopMixStartIndex = t.GetField("mixStartIndex", flags);
            _fiShopIsItemEnableList = t.GetField("isItemEnableList", flags);
            _fiShopCount = t.GetField("count", flags);
            _fiShopMinCount = t.GetField("minCount", flags);
            _fiShopMaxCount = t.GetField("maxCount", flags);
            _fiShopConfirmItemHud = t.GetField("confirmItemHud", flags);
            _fiShopConfirmPriceLabel = t.GetField("confirmPriceLabel", flags);
            _fiShopConfirmQuantityLabel = t.GetField("confirmQuantityLabel", flags);
            _fiShopConfirmFundLabel = t.GetField("confirmFundLabel", flags);
            _fiShopConfirmCountLabel = t.GetField("confirmCountLabel", flags);
            _fiShopItemGroupButton = t.GetField("ItemGroupButton", flags);
            _fiShopWeaponGroupButton = t.GetField("WeaponGroupButton", flags);
            _fiShopQuantityGroupButton = t.GetField("QuantityGroupButton", flags);
            _miShopClearConfirmDialog = t.GetMethod("ClearConfirmDialog", flags);
            _miShopClearCharacterInfo = t.GetMethod("ClearCharacterInfo", flags);
            _miShopDisplayInfo = t.GetMethod("DisplayInfo", flags);
            _miShopDisplayItem = t.GetMethod("DisplayItem", flags);
            _miShopDisplayWeapon = t.GetMethod("DisplayWeapon", flags);

            Type listDataType = t.GetNestedType("ShopItemListData", flags);
            if (listDataType != null)
            {
                _fiShopItemDataPrice = listDataType.GetField("Price", flags);
                _fiShopItemDataEnable = listDataType.GetField("Enable", flags);
            }

            _shopUiReflectionInit = true;
        }

        private static bool TryGetActiveShopSanityContext(ShopUI shopUI, out int shopId, out double tier, out int slotCount)
        {
            shopId = -1;
            tier = 0.0;
            slotCount = 0;
            if (shopUI == null)
                return false;

            lock (_syncLock)
            {
                if (!ShopSanityEnabled || _activeShopSanityShopId < 0 || shopUI.Id != _activeShopSanityShopId)
                    return false;

                shopId = _activeShopSanityCanonicalShopId >= 0 ? _activeShopSanityCanonicalShopId : _activeShopSanityShopId;
                tier = _activeShopSanityTier;
                slotCount = _activeShopSanitySlotCount;
                return slotCount > 0;
            }
        }

        private static bool IsShopBuyMode(ShopUI shopUI, out int shopTypeInt)
        {
            shopTypeInt = -1;
            EnsureShopUIReflection();
            if (_fiShopCurrentMenu == null || _fiShopType == null)
                return false;

            int menuInt = Convert.ToInt32(_fiShopCurrentMenu.GetValue(shopUI), CultureInfo.InvariantCulture);
            shopTypeInt = Convert.ToInt32(_fiShopType.GetValue(shopUI), CultureInfo.InvariantCulture);
            // SubMenu.Buy == 0; ShopType.Item == 0, ShopType.Weapon == 1
            return menuInt == 0 && (shopTypeInt == 0 || shopTypeInt == 1);
        }

        private static bool IsValidShopSanitySlot(ShopUI shopUI, int shopTypeInt, int slotIndex, int slotCount)
        {
            if (slotIndex < 0 || slotIndex >= slotCount)
                return false;

            if (shopTypeInt == 1 && _fiShopMixStartIndex != null)
            {
                int mixStart = (int)_fiShopMixStartIndex.GetValue(shopUI);
                if (mixStart > 0 && slotIndex >= mixStart)
                    return false;
            }

            return true;
        }

        private static uint GetPartyGilSafe()
        {
            try
            {
                return FF9StateSystem.Common?.FF9?.party?.gil ?? 0u;
            }
            catch
            {
                return 0u;
            }
        }

        public static bool OnBeforeShopDisplayCharacterInfo(ShopUI shopUI)
        {
            try
            {
                if (!TryGetActiveShopSanityContext(shopUI, out _, out _, out _))
                    return false;
                if (!IsShopBuyMode(shopUI, out _))
                    return false;

                _miShopClearCharacterInfo?.Invoke(shopUI, null);
                return true;
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APShopScalingManager] OnBeforeShopDisplayCharacterInfo note: {ex.Message}");
                return false;
            }
        }

        public static void OnAfterShopDisplayList(ShopUI shopUI)
        {
            try
            {
                if (!TryGetActiveShopSanityContext(shopUI, out int shopId, out double tier, out int slotCount))
                    return;
                if (!IsShopBuyMode(shopUI, out int shopTypeInt))
                    return;

                var enableList = _fiShopIsItemEnableList?.GetValue(shopUI) as List<bool>;
                if (enableList == null)
                    return;

                uint gil = GetPartyGilSafe();
                int count = Math.Min(enableList.Count, slotCount);
                for (int i = 0; i < count; i++)
                {
                    if (!IsValidShopSanitySlot(shopUI, shopTypeInt, i, slotCount))
                        continue;

                    long locId = APLocationMapper.GetShopLocationId(shopId, i);
                    bool isChecked = APLocationInterceptor.IsLocationChecked(locId);
                    uint price = GetShopSlotPrice(shopId, i, tier);
                    enableList[i] = !isChecked && gil >= price;
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APShopScalingManager] OnAfterShopDisplayList note: {ex.Message}");
            }
        }

        public static void OnAfterShopDisplayItemDetail(ShopUI shopUI, Transform item, ListDataTypeBase data, int index)
        {
            try
            {
                if (item == null || !TryGetActiveShopSanityContext(shopUI, out int shopId, out double tier, out int slotCount))
                    return;
                if (!IsShopBuyMode(shopUI, out int shopTypeInt))
                    return;
                if (!IsValidShopSanitySlot(shopUI, shopTypeInt, index, slotCount))
                    return;

                long locId = APLocationMapper.GetShopLocationId(shopId, index);
                bool isChecked = APLocationInterceptor.IsLocationChecked(locId);
                uint price = GetShopSlotPrice(shopId, index, tier);
                uint gil = GetPartyGilSafe();
                bool enable = !isChecked && gil >= price;

                if (data != null)
                {
                    try
                    {
                        _fiShopItemDataPrice?.SetValue(data, price);
                        _fiShopItemDataEnable?.SetValue(data, enable);
                    }
                    catch { }
                }

                var hud = new ItemListDetailWithIconHUD(item.gameObject, true);
                string displayName = FormatShopSlotDisplayName(locId, index);
                if (hud.NameLabel != null)
                    hud.NameLabel.rawText = displayName;
                if (hud.NumberLabel != null)
                    hud.NumberLabel.rawText = isChecked ? "SOLD" : price.ToString(CultureInfo.InvariantCulture);

                Color textColor = FF9TextTool.Gray;
                if (enable)
                {
                    if (APClientManager.TryGetScoutedLocation(locId, out APClientManager.ScoutedLocationInfo info) && info != null)
                    {
                        if (info.IsProgression)
                            textColor = new Color(1.0f, 0.88f, 0.42f, 1.0f);
                        else if (info.IsUseful)
                            textColor = new Color(0.72f, 0.92f, 1.0f, 1.0f);
                        else
                            textColor = FF9TextTool.White;
                    }
                    else
                    {
                        textColor = FF9TextTool.White;
                    }
                }

                if (hud.NameLabel != null)
                    hud.NameLabel.color = textColor;
                if (hud.NumberLabel != null)
                    hud.NumberLabel.color = enable ? FF9TextTool.White : FF9TextTool.Gray;

                if (hud.Self != null)
                    ButtonGroupState.SetButtonAnimation(hud.Self, enable);

                if (hud.Button != null && hud.Button.Help != null)
                {
                    hud.Button.Help.TextKey = string.Empty;
                    hud.Button.Help.Text = FormatShopSlotHelpText(locId, price, isChecked);
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APShopScalingManager] OnAfterShopDisplayItemDetail note: {ex.Message}");
            }
        }

        public static void OnAfterShopStartCountItem(ShopUI shopUI)
        {
            try
            {
                if (!TryGetActiveShopSanityContext(shopUI, out int shopId, out double tier, out int slotCount))
                    return;
                if (!IsShopBuyMode(shopUI, out int shopTypeInt))
                    return;

                int index = _fiShopCurrentItemIndex != null ? (int)_fiShopCurrentItemIndex.GetValue(shopUI) : -1;
                if (!IsValidShopSanitySlot(shopUI, shopTypeInt, index, slotCount))
                    return;

                long locId = APLocationMapper.GetShopLocationId(shopId, index);
                bool isChecked = APLocationInterceptor.IsLocationChecked(locId);
                uint price = GetShopSlotPrice(shopId, index, tier);
                uint gil = GetPartyGilSafe();

                if (!isChecked && gil >= price)
                {
                    _fiShopCount?.SetValue(shopUI, 1);
                    _fiShopMinCount?.SetValue(shopUI, 1);
                    _fiShopMaxCount?.SetValue(shopUI, 1);
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APShopScalingManager] OnAfterShopStartCountItem note: {ex.Message}");
            }
        }

        public static void OnAfterShopDisplayConfirmDialog(ShopUI shopUI)
        {
            try
            {
                if (!TryGetActiveShopSanityContext(shopUI, out int shopId, out double tier, out int slotCount))
                    return;
                if (!IsShopBuyMode(shopUI, out int shopTypeInt))
                    return;

                int index = _fiShopCurrentItemIndex != null ? (int)_fiShopCurrentItemIndex.GetValue(shopUI) : -1;
                if (!IsValidShopSanitySlot(shopUI, shopTypeInt, index, slotCount))
                    return;

                long locId = APLocationMapper.GetShopLocationId(shopId, index);
                bool isChecked = APLocationInterceptor.IsLocationChecked(locId);
                uint price = GetShopSlotPrice(shopId, index, tier);

                var confirmHud = _fiShopConfirmItemHud?.GetValue(shopUI) as ItemListDetailWithIconHUD;
                if (confirmHud?.NameLabel != null)
                {
                    confirmHud.NameLabel.rawText = FormatShopSlotDisplayName(locId, index);
                }

                var priceLabel = _fiShopConfirmPriceLabel?.GetValue(shopUI) as UILabel;
                if (priceLabel != null)
                {
                    string gilFmt = Localization.GetWithDefault("GilSymbol");
                    if (string.IsNullOrEmpty(gilFmt) || !gilFmt.Contains("%"))
                        priceLabel.rawText = $"{price} Gil";
                    else
                        priceLabel.rawText = gilFmt.Replace("%", price.ToString(CultureInfo.InvariantCulture));
                }

                var qtyLabel = _fiShopConfirmQuantityLabel?.GetValue(shopUI) as UILabel;
                if (qtyLabel != null)
                {
                    qtyLabel.rawText = "1";
                }

                var countLabel = _fiShopConfirmCountLabel?.GetValue(shopUI) as UILabel;
                if (countLabel != null)
                {
                    countLabel.rawText = isChecked ? "1" : "0";
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APShopScalingManager] OnAfterShopDisplayConfirmDialog note: {ex.Message}");
            }
        }

        public static bool OnBeforeShopKeyConfirm(ShopUI shopUI, GameObject go)
        {
            try
            {
                if (shopUI == null || shopUI.Loading)
                    return false;
                if (!TryGetActiveShopSanityContext(shopUI, out int shopId, out double tier, out int slotCount))
                    return false;
                if (!IsShopBuyMode(shopUI, out int shopTypeInt))
                    return false;

                string qtyGroup = _fiShopQuantityGroupButton?.GetValue(null) as string;
                if (string.IsNullOrEmpty(qtyGroup))
                    return false;

                if (ButtonGroupState.ActiveGroup != qtyGroup || !ButtonGroupState.ContainButtonInGroup(go, qtyGroup))
                    return false;

                int index = _fiShopCurrentItemIndex != null ? (int)_fiShopCurrentItemIndex.GetValue(shopUI) : -1;
                if (!IsValidShopSanitySlot(shopUI, shopTypeInt, index, slotCount))
                    return false;

                _miShopClearConfirmDialog?.Invoke(shopUI, null);

                long locId = APLocationMapper.GetShopLocationId(shopId, index);
                uint price = GetShopSlotPrice(shopId, index, tier);
                PARTY_DATA party = FF9StateSystem.Common?.FF9?.party;

                string returnGroup = (shopTypeInt == 0)
                    ? (_fiShopItemGroupButton?.GetValue(null) as string)
                    : (_fiShopWeaponGroupButton?.GetValue(null) as string);

                if (party == null || APLocationInterceptor.IsLocationChecked(locId) || party.gil < price)
                {
                    FF9Sfx.FF9SFX_Play(102);
                    if (!string.IsNullOrEmpty(returnGroup))
                        ButtonGroupState.ActiveGroup = returnGroup;
                    return true;
                }

                party.gil -= price;
                FF9Sfx.FF9SFX_Play(1045);

                int fldMapNo = 0;
                try { fldMapNo = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0; } catch { }

                APLocationInterceptor.TriggerExplicitCheck(locId, fldMapNo, playSfx: false);

                string itemLabel = FormatShopSlotDisplayName(locId, index);
                APBootstrap.Log($"[APShopScalingManager] Purchased ShopSanity slot: Shop={shopId}, Slot={index}, LocID={locId}, Item='{itemLabel}', Price={price} Gil, RemainingGil={party.gil}.");

                try
                {
                    _miShopDisplayInfo?.Invoke(shopUI, new object[] { shopUI.Type });
                    if (shopTypeInt == 0)
                        _miShopDisplayItem?.Invoke(shopUI, null);
                    else
                        _miShopDisplayWeapon?.Invoke(shopUI, null);
                }
                catch (Exception refreshEx)
                {
                    APBootstrap.Log($"[APShopScalingManager] ShopUI refresh note: {refreshEx.Message}");
                }

                if (!string.IsNullOrEmpty(returnGroup))
                    ButtonGroupState.ActiveGroup = returnGroup;

                return true;
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APShopScalingManager] OnBeforeShopKeyConfirm error: {ex.Message}");
                return false;
            }
        }
    }
}
