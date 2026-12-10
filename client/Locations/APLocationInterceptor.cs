using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Color = UnityEngine.Color;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Intercepts in-game item reward calls (chests, NPCs, field pickups).
    /// Resolves the current map and entity context to an Archipelago location ID,
    /// transmits the check to the multiworld server, and suppresses vanilla inventory drops.
    /// </summary>
    public static class APLocationInterceptor
    {
        private static bool _isHooked = false;
        private static readonly HashSet<long> _checkedLocations = new HashSet<long>();
        private static readonly object _lock = new object();

        // Field randomization category toggles (default true so offline unit tests retain full interception until slot_data sync).
        public static bool RandomizeItemsEnabled { get; set; } = true;
        public static bool RandomizeChestsEnabled { get; set; } = true;
        public static bool RandomizeHiddenChestsEnabled { get; set; } = true;
        public static bool RandomizeCardsEnabled { get; set; } = true;
        public static bool RandomizeGilRewardsEnabled { get; set; } = true;

        /// <summary>
        /// Resets field randomization category toggles back to defaults (enabled).
        /// </summary>
        public static void ResetRandomizationOptions()
        {
            lock (_lock)
            {
                RandomizeItemsEnabled = true;
                RandomizeChestsEnabled = true;
                RandomizeHiddenChestsEnabled = true;
                RandomizeCardsEnabled = true;
                RandomizeGilRewardsEnabled = true;
            }
        }

        /// <summary>
        /// Parses the 5 <c>randomize_*</c> location category toggles from connected Archipelago slot_data.
        /// Disabled categories pass through to vanilla rewards instead of being intercepted as AP checks.
        /// </summary>
        public static void SyncFromSlotData(Dictionary<string, object> slotData)
        {
            if (slotData == null)
                return;

            lock (_lock)
            {
                int val;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "randomize_items", out val))
                    RandomizeItemsEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "randomize_chests", out val))
                    RandomizeChestsEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "randomize_hidden_chests", out val))
                    RandomizeHiddenChestsEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "randomize_card_pickups", out val))
                    RandomizeCardsEnabled = val != 0;
                else if (SlotDataParser.TryGetBoolOrInt(slotData, "randomize_cards", out val))
                    RandomizeCardsEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "card_sanity", out val) && val != 0)
                    RandomizeCardsEnabled = false;
                else if (APCardManager.CardSanityEnabled)
                    RandomizeCardsEnabled = false;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "randomize_gil_rewards", out val))
                    RandomizeGilRewardsEnabled = val != 0;

                APBootstrap.Log(
                    $"[APLocationInterceptor] Synced slot_data toggles: " +
                    $"Items={RandomizeItemsEnabled}, Chests={RandomizeChestsEnabled}, Hidden={RandomizeHiddenChestsEnabled}, " +
                    $"Cards={RandomizeCardsEnabled}, Gil={RandomizeGilRewardsEnabled}.");
            }
        }

        /// <summary>
        /// Returns true when the given <c>item_type</c> category is currently randomized.
        /// </summary>
        public static bool IsItemTypeEnabled(string itemType)
        {
            lock (_lock)
            {
                switch (itemType)
                {
                    case "important_key_items": return true;
                    case "items": return RandomizeItemsEnabled;
                    case "chests": return RandomizeChestsEnabled;
                    case "hidden_chests": return RandomizeHiddenChestsEnabled;
                    case "cards": return RandomizeCardsEnabled;
                    case "gil_rewards": return RandomizeGilRewardsEnabled;
                    default: return true;
                }
            }
        }

        /// <summary>
        /// Returns true when the given field location ID belongs to an active randomized category.
        /// </summary>
        public static bool IsLocationCategoryEnabled(long locationId)
        {
            return IsItemTypeEnabled(APLocationMapper.GetLocationItemType(locationId));
        }

        /// <summary>
        /// Flag set to true during APReceiver inbound item injection to allow genuine items
        /// to pass through to the player's inventory without being intercepted as checks.
        /// </summary>
        [ThreadStatic]
        public static bool IsInboundDelivery;

        public static bool IsHooked => _isHooked;
        public static int CheckedCount
        {
            get
            {
                lock (_lock)
                {
                    return _checkedLocations.Count;
                }
            }
        }

        public static event Action<long, string> OnLocationChecked;

        /// <summary>
        /// Initializes the outbound location check interceptor.
        /// </summary>
        public static void Initialize()
        {
            if (!_isHooked)
            {
                _isHooked = true;
                APClientManager.Instance.OnConnected += success =>
                {
                    FlushCheckedLocations();
                };
            }
            APBootstrap.Log("[APLocationInterceptor] Interceptor active on ff9item.FF9Item_Add_Generic.");
        }

        /// <summary>
        /// Re-sends all locations checked in the current session to the Archipelago server upon connection.
        /// </summary>
        public static void FlushCheckedLocations()
        {
            long[] pending;
            lock (_lock)
            {
                if (_checkedLocations.Count == 0)
                    return;
                pending = new long[_checkedLocations.Count];
                _checkedLocations.CopyTo(pending);
            }

            APBootstrap.Log($"[APLocationInterceptor] Flushing {pending.Length} checked location(s) to connected Archipelago server...");
            APClientManager.Instance.SendLocations(pending);
        }

        /// <summary>
        /// Restores original state if needed.
        /// </summary>
        public static void Unhook()
        {
            _isHooked = false;
        }

        /// <summary>
        /// Detour entry point replacing ff9item.FF9Item_Add_Generic.
        /// </summary>
        public static int Detour_FF9Item_Add_Generic(int id, int count)
        {
            APBootstrap.Log($"[APLocationInterceptor] Detour_FF9Item_Add_Generic called: id={id}, count={count}, isInbound={IsInboundDelivery}");

            // 0. Battle audit: never alter save state or emit location checks
            if (APEngineTracer.IsBattleAuditRunning)
            {
                return 1;
            }

            // 1. Inbound item delivery from Archipelago: pass through to game state
            if (IsInboundDelivery)
            {
                return InvokeOriginalAdd(id, count);
            }

            // 2. Battle drops/steals: allow normal execution unless battle randomizer is opted in
            if (IsInBattle())
            {
                APBootstrap.Log($"[APLocationInterceptor] Item {id} passed through because IsInBattle() is true.");
                return InvokeOriginalAdd(id, count);
            }

            // 3. Prologue / starting items or scene initialization: allow normal execution
            if (IsPrologueOrStartingItem(id))
            {
                APBootstrap.Log($"[APLocationInterceptor] Item {id} passed through as prologue/starting inventory item.");
                return InvokeOriginalAdd(id, count);
            }

            // 4. Field exploration / event script (chest opened, NPC gift, story check)
            return HandleFieldItemIntercept(id, count);
        }

        /// <summary>
        /// Detour entry point for EventEngine.DoEventCode ADD_GIL opcode.
        /// Intercepts field gil rewards (including hidden Treasure_Gil pickups) and suppresses vanilla gil when mapped.
        /// </summary>
        public static uint Detour_AddGil(uint amount)
        {
            int lookupId = (amount > 0 && amount <= 1000000) ? (1000 + (int)amount) : 0;
            if (APEngineTracer.IsBattleAuditRunning || IsInboundDelivery || IsInBattle() || IsPrologueOrStartingItem(lookupId))
            {
                return amount;
            }

            return HandleFieldGilIntercept(amount);
        }

        /// <summary>
        /// Evaluates current map + gil amount against mapped Archipelago gil checks (itemId = 1000 + amount).
        /// Returns 0 when intercepted as an AP check, or the original amount when unmapped.
        /// </summary>
        public static uint HandleFieldGilIntercept(uint amount, int? mapIdOverride = null)
        {
            if (APEngineTracer.IsBattleAuditRunning || amount == 0 || amount > 1000000)
                return amount;

            int currentMapId = ResolveCurrentMapId(mapIdOverride);
            int lookupItemId = 1000 + (int)amount;

            if (TryRecordAndDispatchLocation(currentMapId, lookupItemId, $"AddGil({amount})", out _, out bool skippedDisabledCategory))
            {
                return 0u;
            }

            if (!skippedDisabledCategory)
                APBootstrap.Log($"[APLocationInterceptor] [Map {currentMapId}] AddGil({amount}) (lookupId={lookupItemId}) has no mapped Archipelago location. Passing through to vanilla.");
            return amount;
        }

        /// <summary>
        /// Evaluates current game context, transmits the location check to AP server, and suppresses the vanilla drop.
        /// </summary>
        public static bool IsReservedArchipelagoKeyItemId(int itemId)
        {
            return (itemId >= 256 && itemId <= 266) || (itemId >= 270 && itemId <= 288);
        }

        public static int HandleFieldItemIntercept(int itemId, int count, int? mapIdOverride = null)
        {
            if (APEngineTracer.IsBattleAuditRunning) return 1;

            int currentMapId = ResolveCurrentMapId(mapIdOverride);

            if (currentMapId == 0 && APChocoboManager.TryHandleWorldChocographRewardIntercept(itemId))
            {
                return 1;
            }

            if (TryRecordAndDispatchLocation(currentMapId, itemId, $"item {itemId}", out _, out bool skippedDisabledCategory))
            {
                // Suppress the vanilla item addition by not calling the original method.
                // Return 1 to indicate successful execution so the event script continues and chest stays open.
                return 1;
            }

            if (IsReservedArchipelagoKeyItemId(itemId))
            {
                if (currentMapId == 2510 && itemId >= 278 && itemId <= 281)
                {
                    APEntranceManager.OnIpsenMirrorPickedUp(itemId);
                }
                APBootstrap.Log($"[APLocationInterceptor] [Map {currentMapId}] Suppressing unmapped vanilla key item {itemId} (count={count}) because this slot is reserved for an Archipelago Key Item.");
                return 1;
            }

            if (!skippedDisabledCategory)
                APBootstrap.Log($"[APLocationInterceptor] [Map {currentMapId}] No Archipelago location mapped for item {itemId}. Passing through to vanilla.");
            return InvokeOriginalAdd(itemId, count);
        }

        /// <summary>
        /// Maps game mode and field map number to the active Archipelago map ID.
        /// On the World Map (<paramref name="gameMode"/> == 3), FF9 leaves the last visited
        /// field map ID in <c>fldMapNo</c>, so it must be normalized to 0.
        /// </summary>
        public static int ResolveMapIdForMode(int gameMode, int fldMapNo)
        {
            return gameMode == 3 ? 0 : fldMapNo;
        }

        private static int ResolveCurrentMapId(int? mapIdOverride)
        {
            if (mapIdOverride.HasValue)
                return mapIdOverride.Value;

            try
            {
                int mode = FF9StateSystem.Instance != null ? (int)FF9StateSystem.Instance.mode : 0;
                int fldMapNo = (FF9StateSystem.Common != null && FF9StateSystem.Common.FF9 != null)
                    ? FF9StateSystem.Common.FF9.fldMapNo
                    : 0;
                return ResolveMapIdForMode(mode, fldMapNo);
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APLocationInterceptor] [Map 0] Exception getting context: {ex.Message}");
                return 0;
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static int GetCurrentEntitySidSafe()
        {
            try
            {
                EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                return (ee != null && ee.gCur != null) ? ee.gCur.sid : 0;
            }
            catch
            {
                return 0;
            }
        }

        private static bool TryRecordAndDispatchLocation(int currentMapId, int lookupItemId, string sourceLabel, out long locationId, out bool skippedDisabledCategory)
        {
            skippedDisabledCategory = false;
            int entitySid = GetCurrentEntitySidSafe();
            string locationName;
            bool isNewCheck;

            lock (_lock)
            {
                if (!APLocationMapper.TryGetLocationIdForPickup(currentMapId, entitySid, lookupItemId, _checkedLocations, out locationId))
                    return false;

                locationName = APLocationMapper.GetLocationName(locationId);
                string itemType = APLocationMapper.GetLocationItemType(locationId);
                if (!IsItemTypeEnabled(itemType))
                {
                    APBootstrap.Log($"[APLocationInterceptor] [Map {currentMapId}] Skipping {sourceLabel} -> Location {locationId} ('{locationName}') because category '{itemType}' is disabled (vanilla passthrough).");
                    locationId = 0;
                    skippedDisabledCategory = true;
                    return false;
                }

                isNewCheck = _checkedLocations.Add(locationId);
            }

            if (isNewCheck)
            {
                APBootstrap.Log($"[APLocationInterceptor] [Map {currentMapId}] Intercepted {sourceLabel} -> Location {locationId} ('{locationName}')");
                if (currentMapId == APReceiver.GizamalukeCavernMapId &&
                    lookupItemId != 270 &&
                    locationId != 19706008L &&
                    !string.IsNullOrEmpty(locationName) &&
                    locationName.StartsWith("Gizamaluke/Cavern (Map 706) - Moogle Male [8]", StringComparison.Ordinal))
                {
                    APReceiver.OnGizamalukeKupoNutRedeemed();
                }
                string dialogMsg = APClientManager.FormatPickupDialogMessage(locationId, locationName);
                APDialogHook.SetPendingItemDialog(dialogMsg);
                APClientManager.Instance.SendLocation(locationId);
                OnLocationChecked?.Invoke(locationId, locationName);
            }
            else
            {
                APBootstrap.Log($"[APLocationInterceptor] [Map {currentMapId}] Location {locationId} ('{locationName}') already checked previously. Suppressing duplicate.");
                if (lookupItemId == 268)
                {
                    APDialogHook.SetPendingItemDialog("Already checked!");
                }
            }

            if (locationId == APReceiver.UnusualPotionLocationId
                || locationId == APReceiver.BeautifulPotionLocationId
                || locationId == APReceiver.StrangePotionLocationId)
            {
                APReceiver.SyncLindblumPotionInventoryForCurrentMap();
            }

            if (locationId == APReceiver.AthleteQueenLocationId)
            {
                APReceiver.SyncAthleteQueenInventoryForCurrentMap();
            }

            if (locationId == APStellazzioManager.RobeOfLordsLocationId)
            {
                APStellazzioManager.OnRobeOfLordsChecked();
            }
            else if (locationId == APStellazzioManager.QuansCaveOphiuchusLocationId)
            {
                APStellazzioManager.OnQuansCaveOphiuchusChecked();
            }
            else if (locationId == APStellazzioManager.HammerLocationId)
            {
                APStellazzioManager.OnHammerChecked();
            }

            return true;
        }

        public static int InvokeOriginalAdd(int id, int count)
        {
            try
            {
                if (ff9item.IsItemRegular(id))
                {
                    var regularId = ff9item.GetRegularIdFromItemId(id);
                    int res = ff9item.FF9Item_Add(regularId, count);
                    APBootstrap.Log($"[APLocationInterceptor] FF9Item_Add regular item {id} (enum={regularId}, count={count}) result: {res}");
                    return res;
                }
                if (ff9item.IsItemImportant(id))
                {
                    if (count > 0)
                    {
                        int impId = ff9item.GetImportantIdFromItemId(id);
                        ff9item.FF9Item_AddImportant(impId);
                        APBootstrap.Log($"[APLocationInterceptor] FF9Item_AddImportant key item {id} (internalId={impId})");
                        return 1;
                    }
                    return 0;
                }
                if (ff9item.IsItemCard(id))
                {
                    int added = 0;
                    for (int i = 0; i < count; i++)
                    {
                        added += QuadMistDatabase.MiniGame_SetCard(ff9item.GetCardIdFromItemId(id));
                    }
                    APBootstrap.Log($"[APLocationInterceptor] MiniGame_SetCard card {id} (count={count}) added: {added}");
                    return added;
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APLocationInterceptor] Error in InvokeOriginalAdd: {ex.Message}");
            }
            return 0;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool IsInBattle()
        {
            try
            {
                EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                if (ee != null)
                {
                    return ee.gMode == EventEngine.modeBattle || ee.gMode == EventEngine.modeBattleResult;
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool IsPrologueOrStartingItem(int id)
        {
            try
            {
                EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                if (ee != null && !ee.autoStartEntriesDone)
                {
                    if (id > 0)
                    {
                        GetContext(out int mapId, out int entitySid);
                        long mappedId;
                        if (mapId > 0)
                        {
                            long resolvedId = APLocationMapper.GetLocationId(mapId, entitySid, id);
                            if (resolvedId > 0 && IsLocationCategoryEnabled(resolvedId))
                                return false;
                            if (APLocationMapper.TryGetLocationId(mapId, id, out mappedId) && IsLocationCategoryEnabled(mappedId))
                                return false;
                        }
                    }
                    return true;
                }
            }
            catch
            {
            }

            return false;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void GetContext(out int mapId, out int entitySid)
        {
            mapId = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;

            EventEngine ee = PersistenSingleton<EventEngine>.Instance;
            if (ee != null && ee.gCur != null)
            {
                entitySid = ee.gCur.sid;
            }
            else
            {
                entitySid = 0;
            }
        }


        /// <summary>
        /// Checks exploration-based locations when the player enters a field screen.
        /// Currently a no-op as all 534 field chests and event pickups are intercepted directly via FF9Item_Add_Generic.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static void CheckFieldEntryLocations()
        {
            // All field checks are mapped 1:1 in APLocationMapper via extracted_locations.json.
        }

        public static bool IsLocationChecked(long locationId)
        {
            lock (_lock)
            {
                return _checkedLocations.Contains(locationId);
            }
        }

        public static void TriggerExplicitCheck(long locationId, int mapId = 0, bool playSfx = true)
        {
            if (APEngineTracer.IsBattleAuditRunning) return;

            string locationName;
            bool isNewCheck;

            lock (_lock)
            {
                locationName = APLocationMapper.GetLocationName(locationId);
                isNewCheck = _checkedLocations.Add(locationId);
            }

            if (isNewCheck)
            {
                APBootstrap.Log($"[APLocationInterceptor] Discovered Exploration Check: ID={locationId}, Name='{locationName}', Map={mapId}");
                APClientManager.Instance.SendLocation(locationId);
                if (playSfx)
                {
                    try
                    {
                        SoundLib.PlaySoundEffect(102, 1f, 0f, 1f);
                    }
                    catch
                    {
                    }
                }
                OnLocationChecked?.Invoke(locationId, locationName);
            }
        }

        /// <summary>
        /// Returns a snapshot of all checked location IDs.
        /// </summary>
        public static HashSet<long> GetCheckedLocations()
        {
            lock (_lock)
            {
                return new HashSet<long>(_checkedLocations);
            }
        }

        /// <summary>
        /// Restores checked location IDs from a loaded save file.
        /// </summary>
        public static void RestoreCheckedLocations(IEnumerable<long> locations)
        {
            lock (_lock)
            {
                _checkedLocations.Clear();
                APLocationMapper.ResetRawCheckCache();
                if (locations != null)
                {
                    foreach (long id in locations)
                    {
                        _checkedLocations.Add(id);
                    }
                }
            }
        }

        /// <summary>
        /// Clears checked location history (used for test suites or new/sidecarless save files).
        /// Slot-data randomization category toggles are intentionally preserved; call
        /// <see cref="ResetRandomizationOptions"/> explicitly to reset toggles back to defaults.
        /// </summary>
        public static void ResetHistory()
        {
            lock (_lock)
            {
                _checkedLocations.Clear();
                APLocationMapper.ResetRawCheckCache();
            }
        }
    }
}
