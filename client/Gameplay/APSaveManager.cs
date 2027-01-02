using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using Memoria.Data;
using Newtonsoft.Json;
using UnityEngine;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Serializable Archipelago progression state persisted alongside each FF9 save slot.
    /// </summary>
    public class APSaveState
    {
        public int LastReceivedIndex { get; set; } = 0;
        public string SeedName { get; set; } = string.Empty;
        public string SlotName { get; set; } = string.Empty;
        public HashSet<long> CheckedLocations { get; set; } = new HashSet<long>();
        public List<int> RecruitedCharacters { get; set; } = new List<int>();
        public int ReceivedKupoNuts { get; set; } = 0;
        public int RedeemedKupoNuts { get; set; } = 0;
        public bool HasTrackedVehiclePos { get; set; } = false;
        public float TrackedVehicleX { get; set; } = 0f;
        public float TrackedVehicleY { get; set; } = 0f;
        public float TrackedVehicleZ { get; set; } = 0f;
        public bool TrackedVehicleWasAirship { get; set; } = false;
        public List<int> CollectedCardIds { get; set; } = new List<int>();
        public bool OzmaDefeated { get; set; } = false;
        public int ProgressiveChocographCount { get; set; } = 0;
        public int ChocoboTier { get; set; } = 0;
        public bool FatChocoboBonusCardsGranted { get; set; } = false;
        public int ProgressiveStellazzioCount { get; set; } = 0;
        public int ProgressiveRareCoffeeCount { get; set; } = 0;
        public int HighestWorldScenarioCounter { get; set; } = 11090;
    }

    /// <summary>
    /// Persists and restores Archipelago sync state (LastReceivedIndex, CheckedLocations,
    /// RecruitedCharacters) per FF9 save slot as a sidecar JSON file in the Memoria save directory.
    /// </summary>
    public static class APSaveManager
    {
        private static readonly object _lock = new object();
        private static APSaveState _currentState = new APSaveState();

        public static APSaveState CurrentState
        {
            get
            {
                lock (_lock)
                {
                    return _currentState;
                }
            }
        }

        /// <summary>
        /// Optional directory override for unit tests. When null, uses Memoria's save directory.
        /// </summary>
        public static string CustomSaveDirectory { get; set; }

        /// <summary>
        /// Resolves the active Memoria save directory (falling back to ModDirectory/Temp outside Unity).
        /// </summary>
        public static string GetSaveDirectory()
        {
            if (!string.IsNullOrEmpty(CustomSaveDirectory))
                return CustomSaveDirectory;

            try
            {
                string dir = GetMemoriaSaveDirectoryInternal();
                if (!string.IsNullOrEmpty(dir))
                    return dir;
            }
            catch
            {
            }

            if (!string.IsNullOrEmpty(APBootstrap.ModDirectory))
                return APBootstrap.ModDirectory;

            return Path.GetTempPath();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string GetMemoriaSaveDirectoryInternal()
        {
            string filePath = SharedDataBytesStorage.MetaData.FilePath;
            if (!string.IsNullOrEmpty(filePath))
            {
                string parent = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(parent))
                    return parent;
            }

            return SharedDataBytesStorage.MetaData.DirPath;
        }

        /// <summary>
        /// Computes the sidecar JSON path for the specified save slot (or Autosave).
        /// </summary>
        public static string GetSaveFilePath(int slotId, int saveId, bool isAutosave = false)
        {
            string dir = GetSaveDirectory();
            string fileName = isAutosave
                ? "Autosave_ap.json"
                : $"Slot{slotId}_{saveId}_ap.json";
            return Path.Combine(dir, fileName);
        }

        /// <summary>
        /// Returns only the sidecar filename (never the parent user/profile directory) for safe logging.
        /// </summary>
        public static string SanitizeSavePathForLog(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath))
                return "<save>";

            string normalized = fullPath.Replace('\\', '/').TrimEnd('/');
            int lastSlash = normalized.LastIndexOf('/');
            string fileName = lastSlash >= 0 ? normalized.Substring(lastSlash + 1) : normalized;
            return string.IsNullOrEmpty(fileName) ? "<save>" : fileName;
        }

        private static string SanitizeErrorForLog(string message, string fullPath)
        {
            if (string.IsNullOrEmpty(message) || string.IsNullOrEmpty(fullPath))
                return message ?? string.Empty;

            string safeName = SanitizeSavePathForLog(fullPath);
            string result = message.Replace(fullPath, safeName);
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir))
            {
                result = result.Replace(dir, "<save_dir>");
                result = result.Replace(dir.Replace('\\', '/'), "<save_dir>");
                result = result.Replace(dir.Replace('/', '\\'), "<save_dir>");
            }
            return result;
        }

        /// <summary>
        /// Cecil hook target for WinIosAndrSharedDataSerializer.OnDataSaveFinish.
        /// </summary>
        public static void OnSaveCompleted(int slotId, int saveId, bool isSuccess)
        {
            if (!isSuccess)
                return;

            OnSave(slotId, saveId, false);
        }

        /// <summary>
        /// Cecil hook target for WinIosAndrSharedDataSerializer.OnDataAutosaveFinish.
        /// </summary>
        public static void OnAutosaveCompleted(bool isSuccess)
        {
            if (!isSuccess)
                return;

            OnSave(0, 0, true);
        }

        /// <summary>
        /// Cecil hook target for WinIosAndrSharedDataSerializer.OnDataLoadFinish.
        /// </summary>
        public static void OnLoadCompleted(int slotId, int saveId)
        {
            OnLoad(slotId, saveId, false);
        }

        /// <summary>
        /// Cecil hook target for WinIosAndrSharedDataSerializer.OnDataAutoloadFinish.
        /// </summary>
        public static void OnAutoloadCompleted()
        {
            OnLoad(0, 0, true);
        }

        /// <summary>
        /// Writes the sidecar JSON with current LastReceivedIndex, checked locations, and recruited characters.
        /// </summary>
        public static void OnSave(int slotId, int saveId, bool isAutosave = false)
        {
            string path = null;
            try
            {
                APSaveState snapshot;
                lock (_lock)
                {
                    string activeSeed = APClientManager.Instance.SeedName;
                    if (!string.IsNullOrEmpty(activeSeed))
                        _currentState.SeedName = activeSeed;

                    string activeSlot = APClientManager.Instance.SlotName;
                    if (!string.IsNullOrEmpty(activeSlot))
                        _currentState.SlotName = activeSlot;

                    _currentState.CheckedLocations = APLocationInterceptor.GetCheckedLocations();
                    _currentState.CollectedCardIds = APCardManager.GetCollectedCardIds();
                    _currentState.OzmaDefeated = APGoalManager.IsOzmaDefeated();
                    _currentState.ProgressiveChocographCount = APChocoboManager.ProgressiveChocographCount;
                    _currentState.ChocoboTier = APChocoboManager.ChocoboTier;
                    _currentState.FatChocoboBonusCardsGranted = APChocoboManager.FatChocoboBonusCardsGranted;
                    _currentState.ProgressiveStellazzioCount = APStellazzioManager.ProgressiveStellazzioCount;
                    _currentState.ProgressiveRareCoffeeCount = APCoffeeManager.ProgressiveRareCoffeeCount;
                    APEntranceManager.ObserveCurrentEventScenarioCounter();
                    _currentState.HighestWorldScenarioCounter = APEntranceManager.HighestWorldScenarioCounter;

                    var recruited = new List<int>();
                    foreach (CharacterId cid in APReceiver.Instance.GetRecruitedCharacters())
                    {
                        recruited.Add((int)cid);
                    }
                    recruited.Sort();
                    _currentState.RecruitedCharacters = recruited;

                    APEntranceManager.GetTrackedVehicleState(
                        out bool hasTrackedVehicle,
                        out float trackedX,
                        out float trackedY,
                        out float trackedZ,
                        out bool trackedWasAirship);
                    if (hasTrackedVehicle)
                    {
                        _currentState.HasTrackedVehiclePos = true;
                        _currentState.TrackedVehicleX = trackedX;
                        _currentState.TrackedVehicleY = trackedY;
                        _currentState.TrackedVehicleZ = trackedZ;
                        _currentState.TrackedVehicleWasAirship = trackedWasAirship;
                    }

                    snapshot = new APSaveState
                    {
                        LastReceivedIndex = _currentState.LastReceivedIndex,
                        SeedName = _currentState.SeedName ?? string.Empty,
                        SlotName = _currentState.SlotName ?? string.Empty,
                        CheckedLocations = new HashSet<long>(_currentState.CheckedLocations),
                        RecruitedCharacters = new List<int>(_currentState.RecruitedCharacters),
                        ReceivedKupoNuts = _currentState.ReceivedKupoNuts,
                        RedeemedKupoNuts = _currentState.RedeemedKupoNuts,
                        HasTrackedVehiclePos = _currentState.HasTrackedVehiclePos,
                        TrackedVehicleX = _currentState.TrackedVehicleX,
                        TrackedVehicleY = _currentState.TrackedVehicleY,
                        TrackedVehicleZ = _currentState.TrackedVehicleZ,
                        TrackedVehicleWasAirship = _currentState.TrackedVehicleWasAirship,
                        CollectedCardIds = new List<int>(_currentState.CollectedCardIds),
                        OzmaDefeated = _currentState.OzmaDefeated,
                        ProgressiveChocographCount = _currentState.ProgressiveChocographCount,
                        ChocoboTier = _currentState.ChocoboTier,
                        FatChocoboBonusCardsGranted = _currentState.FatChocoboBonusCardsGranted,
                        ProgressiveStellazzioCount = _currentState.ProgressiveStellazzioCount,
                        ProgressiveRareCoffeeCount = _currentState.ProgressiveRareCoffeeCount,
                        HighestWorldScenarioCounter = _currentState.HighestWorldScenarioCounter
                    };
                }

                string savePath = GetSaveFilePath(slotId, saveId, isAutosave);
                path = savePath;
                string dir = Path.GetDirectoryName(savePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string json = JsonConvert.SerializeObject(snapshot, Formatting.Indented);
                File.WriteAllText(savePath, json);
                APBootstrap.Log($"[APSaveManager] Saved AP state to '{SanitizeSavePathForLog(savePath)}' (LastReceivedIndex={snapshot.LastReceivedIndex}, Checks={snapshot.CheckedLocations.Count}, Recruited={snapshot.RecruitedCharacters.Count}).");
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APSaveManager] Failed to save AP sidecar state: {SanitizeErrorForLog(ex.Message, path)}");
            }
        }

        /// <summary>
        /// Loads sidecar JSON for the given slot (or resets to 0 if none exists), restores recruited
        /// characters and checked locations, and replays only items with index >= LastReceivedIndex.
        /// </summary>
        public static void OnLoad(int slotId, int saveId, bool isAutosave = false)
        {
            string path = null;
            try
            {
                _isTitleMenuVisible = false;
                APDialogHook.Clear();
                APBossManager.ClearLastHandledBattle();

                // Discard any items queued before the load (e.g. Title Screen AutoConnect)
                APReceiver.Instance.ClearQueue();
                APReceiver.Instance.ClearHistory();

                path = GetSaveFilePath(slotId, saveId, isAutosave);
                APSaveState loaded = null;

                if (File.Exists(path))
                {
                    try
                    {
                        string json = File.ReadAllText(path);
                        loaded = JsonConvert.DeserializeObject<APSaveState>(json);
                    }
                    catch (Exception parseEx)
                    {
                        APBootstrap.Log($"[APSaveManager] Corrupt AP save sidecar '{SanitizeSavePathForLog(path)}': {SanitizeErrorForLog(parseEx.Message, path)}");
                    }
                }

                if (loaded != null)
                {
                    if (loaded.LastReceivedIndex < 0)
                        loaded.LastReceivedIndex = 0;
                    if (loaded.ReceivedKupoNuts < 0)
                        loaded.ReceivedKupoNuts = 0;
                    if (loaded.RedeemedKupoNuts < 0)
                        loaded.RedeemedKupoNuts = 0;
                    if (loaded.CheckedLocations == null)
                        loaded.CheckedLocations = new HashSet<long>();
                    if (loaded.RecruitedCharacters == null)
                        loaded.RecruitedCharacters = new List<int>();
                    if (loaded.CollectedCardIds == null)
                        loaded.CollectedCardIds = new List<int>();
                    if (loaded.SeedName == null)
                        loaded.SeedName = string.Empty;
                    if (loaded.SlotName == null)
                        loaded.SlotName = string.Empty;

                    string activeSeed = APClientManager.Instance.SeedName;
                    if (!string.IsNullOrEmpty(loaded.SeedName) &&
                        !string.IsNullOrEmpty(activeSeed) &&
                        !string.Equals(loaded.SeedName, activeSeed, StringComparison.Ordinal))
                    {
                        APBootstrap.Log($"[APSaveManager] Seed mismatch on load (save='{loaded.SeedName}', session='{activeSeed}'). Resetting LastReceivedIndex to 0.");
                        loaded.LastReceivedIndex = 0;
                    }

                    lock (_lock)
                    {
                        _currentState = loaded;
                    }

                    APReceiver.Instance.RestoreRecruitedCharacters(loaded.RecruitedCharacters);
                    APLocationInterceptor.RestoreCheckedLocations(loaded.CheckedLocations);
                    APCardManager.RestoreCollectedCards(loaded.CollectedCardIds);
                    APCardManager.SyncFromQuadMistInventory();
                    APGoalManager.RestoreOzmaDefeated(loaded.OzmaDefeated);
                    APChocoboManager.ProgressiveChocographCount = Math.Max(0, loaded.ProgressiveChocographCount);
                    APChocoboManager.ChocoboTier = Math.Max(0, loaded.ChocoboTier);
                    APChocoboManager.FatChocoboBonusCardsGranted = loaded.FatChocoboBonusCardsGranted;
                    APStellazzioManager.ProgressiveStellazzioCount = Math.Max(0, loaded.ProgressiveStellazzioCount);
                    APCoffeeManager.ProgressiveRareCoffeeCount = Math.Max(0, loaded.ProgressiveRareCoffeeCount);
                    APEntranceManager.RestoreHighestWorldScenarioCounter(loaded.HighestWorldScenarioCounter);
                    APEntranceManager.ObserveCurrentEventScenarioCounter();
                    if (loaded.HasTrackedVehiclePos)
                    {
                        APEntranceManager.RestoreTrackedVehicleState(
                            loaded.TrackedVehicleX,
                            loaded.TrackedVehicleY,
                            loaded.TrackedVehicleZ,
                            loaded.TrackedVehicleWasAirship);
                    }
                    else
                    {
                        APEntranceManager.AdoptNativeVehiclePosOnNextWorldMapLoad();
                    }
                    APSpawnManager.OnSaveLoaded();

                    APBootstrap.Log($"[APSaveManager] Loaded AP state from '{SanitizeSavePathForLog(path)}' (LastReceivedIndex={loaded.LastReceivedIndex}, Checks={loaded.CheckedLocations.Count}, Recruited={loaded.RecruitedCharacters.Count}).");
                }
                else
                {
                    lock (_lock)
                    {
                        _currentState = new APSaveState();
                    }

                    APReceiver.Instance.ResetRecruitment();
                    APLocationInterceptor.ResetHistory();
                    APCardManager.ResetCollectedCards();
                    APCardManager.SyncFromQuadMistInventory();
                    APGoalManager.RestoreOzmaDefeated(false);
                    APChocoboManager.ProgressiveChocographCount = 0;
                    APChocoboManager.ChocoboTier = 0;
                    APChocoboManager.FatChocoboBonusCardsGranted = false;
                    APStellazzioManager.ProgressiveStellazzioCount = 0;
                    APCoffeeManager.ProgressiveRareCoffeeCount = 0;
                    APEntranceManager.RestoreHighestWorldScenarioCounter(11090);
                    APEntranceManager.ObserveCurrentEventScenarioCounter();
                    APEntranceManager.AdoptNativeVehiclePosOnNextWorldMapLoad();

                    APBootstrap.Log($"[APSaveManager] No AP sidecar found for '{SanitizeSavePathForLog(path)}'. Reset LastReceivedIndex=0.");
                }

                APPartyManager.RecordPlayerParty(true);
                APPartyManager.EnforceCleanPartyState();
                APPartyManager.RecordPlayerParty(true);

                try
                {
                    APEntranceManager.ClearAllDungeonSessionFlags();
                    int fldMapNo = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;
                    if (fldMapNo > 0)
                    {
                        APEntranceManager.OnLoadedIntoFieldMap(fldMapNo);
                    }
                }
                catch { }

                ReplayMissingItems();
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APSaveManager] Error in OnLoad: {SanitizeErrorForLog(ex.Message, path)}");
            }
        }

        /// <summary>
        /// Resets cached save state and LastReceivedIndex to 0 for a New Game.
        /// </summary>
        public static void OnNewGame()
        {
            lock (_lock)
            {
                _currentState = new APSaveState();
            }

            _isTitleMenuVisible = false;
            APReceiver.Instance.ClearQueue();
            APReceiver.Instance.ClearHistory();
            APReceiver.Instance.ResetRecruitment();
            APEntranceManager.ResetUnlockedKeyItems();
            APLocationInterceptor.ResetHistory();
            APCardManager.ResetCollectedCards();
            APGoalManager.ResetSessionState();
            APBossManager.ClearLastHandledBattle();
            APChocoboManager.ResetSessionState();
            APStellazzioManager.ResetSessionState();
            APCoffeeManager.ResetSessionState();
            APEntranceManager.RestoreHighestWorldScenarioCounter(11090);

            APBootstrap.Log("[APSaveManager] New Game started: Reset LastReceivedIndex=0 and cleared cached save state.");
        }

        /// <summary>
        /// Replays any items from the current session whose index is >= CurrentState.LastReceivedIndex.
        /// Also rebuilds unlocked non-inventory key items (Airship, passes, dungeon keys) from index 0.
        /// </summary>
        public static void ReplayMissingItems()
        {
            int startIndex = CurrentState.LastReceivedIndex;
            var received = APClientManager.Instance.ReceivedItems;
            List<string> bridgeEarlyNames = APBridgeClient.Instance?.GetItemNamesUpTo(startIndex);
            bool hasBridgeItems = APBridgeClient.Instance != null && APBridgeClient.Instance.ReceivedItemCount > 0;

            bool hasBridgeEarly = bridgeEarlyNames != null && bridgeEarlyNames.Count > 0;
            bool hasClientItems = received != null && received.Count > 0;
            if (hasClientItems || hasBridgeItems || APClientManager.Instance.IsConnected)
            {
                APEntranceManager.ResetUnlockedKeyItems();
                int earlyChocographCount = 0;
                int earlyChocoboCount = 0;
                int earlyStellazzioCount = 0;
                int earlyCoffeeCount = 0;
                if (hasClientItems)
                {
                    int earlyLimit = Math.Min(startIndex, received.Count);
                    for (int i = 0; i < earlyLimit; i++)
                    {
                        string itemName = received[i]?.ItemDisplayName ?? received[i]?.ItemName;
                        long itemId = received[i]?.ItemId ?? 0;
                        if (!string.IsNullOrEmpty(itemName))
                            APEntranceManager.UnlockItem(itemName);
                        if (APReceiver.TryGetChocographUnlock(itemId, itemName))
                            earlyChocographCount++;
                        if (APReceiver.TryGetChocoboUnlock(itemId, itemName))
                            earlyChocoboCount++;
                        if (APReceiver.TryGetStellazzioUnlock(itemId, itemName))
                            earlyStellazzioCount++;
                        if (APReceiver.TryGetCoffeeUnlock(itemId, itemName))
                            earlyCoffeeCount++;
                    }
                }
                else if (hasBridgeEarly)
                {
                    foreach (string itemName in bridgeEarlyNames)
                    {
                        APEntranceManager.UnlockItem(itemName);
                        if (APReceiver.TryGetChocographUnlock(0, itemName))
                            earlyChocographCount++;
                        if (APReceiver.TryGetChocoboUnlock(0, itemName))
                            earlyChocoboCount++;
                        if (APReceiver.TryGetStellazzioUnlock(0, itemName))
                            earlyStellazzioCount++;
                        if (APReceiver.TryGetCoffeeUnlock(0, itemName))
                            earlyCoffeeCount++;
                    }
                }

                if (earlyChocographCount > APChocoboManager.ProgressiveChocographCount)
                {
                    APChocoboManager.ProgressiveChocographCount = earlyChocographCount;
                }
                int clampedEarlyChocoboTier = Math.Min(5, earlyChocoboCount);
                if (clampedEarlyChocoboTier > APChocoboManager.ChocoboTier)
                {
                    APChocoboManager.ChocoboTier = clampedEarlyChocoboTier;
                }
                if (earlyStellazzioCount > APStellazzioManager.ProgressiveStellazzioCount)
                {
                    APStellazzioManager.ProgressiveStellazzioCount = earlyStellazzioCount;
                }
                if (earlyCoffeeCount > APCoffeeManager.ProgressiveRareCoffeeCount)
                {
                    APCoffeeManager.ProgressiveRareCoffeeCount = earlyCoffeeCount;
                }
                APStellazzioManager.SyncOphiuchusInventory();
                APCoffeeManager.SyncCoffeeInventoryForCurrentMap();
            }

            if (hasClientItems)
            {
                if (received.Count > startIndex)
                {
                    APBootstrap.Log($"[APSaveManager] Replaying session items from index {startIndex} to {received.Count - 1}...");
                    for (int i = startIndex; i < received.Count; i++)
                    {
                        APReceiver.Instance.EnqueueAPItem(i, received[i]);
                    }
                }
            }
            else
            {
                APBridgeClient.Instance?.ReplayItemsFrom(startIndex);
            }

            if (APClientManager.Instance.IsConnected)
            {
                APLocationInterceptor.FlushCheckedLocations();
            }
        }

        private static bool _isTitleMenuVisible = false;
        public static bool IsTitleMenuVisible => _isTitleMenuVisible;
        private static DateTime _lastTitleBlockedNoticeUtc = DateTime.MinValue;
        internal static DateTime LastTitleBlockedNoticeUtc => _lastTitleBlockedNoticeUtc;
        private static DateTime _lastTitleBlockLogUtc = DateTime.MinValue;
        private static bool? _lastDimmedAllowedState = null;

        private static readonly FieldInfo TitleMenuPanelField =
            typeof(TitleUI).GetField("MenuPanelObject", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo TitleNewGameButtonField =
            typeof(TitleUI).GetField("newGameButton", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo TitleContinueButtonField =
            typeof(TitleUI).GetField("continueButton", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo TitleLoadGameButtonField =
            typeof(TitleUI).GetField("loadGameButton", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo TitleCanContinueField =
            typeof(TitleUI).GetField("canContinue", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        /// <summary>
        /// Returns true when Archipelago has connected and finished initial item sync,
        /// allowing Title Screen Continue / Load Game without stranding key items.
        /// </summary>
        public static bool IsTitleLoadAllowed()
        {
            return APClientManager.Instance != null && APClientManager.Instance.IsInitialSyncComplete;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PlayTitleBlockedSfxInternal()
        {
            FF9Sfx.FF9SFX_Play(102);
        }

        /// <summary>
        /// Cecil guard invoked at the start of TitleUI.OnContinueButtonClick, TitleUI.OnLoadGameButtonClick,
        /// and TitleUI.LoadAutosave. Blocks loading until AP initial sync completes.
        /// </summary>
        public static bool CheckTitleNewGameAllowed(bool playErrorSfx)
        {
            if (APAutoPatcher.IsPatchSymbolMissing("OnNewGameClicked"))
            {
                DateTime now = DateTime.UtcNow;
                if (playErrorSfx)
                {
                    try { PlayTitleBlockedSfxInternal(); } catch { }
                    _lastTitleBlockedNoticeUtc = now;
                }

                if ((now - _lastTitleBlockLogUtc).TotalSeconds >= 1.5)
                {
                    _lastTitleBlockLogUtc = now;
                    APBootstrap.Log("[APSaveManager] Blocked New Game on Title Screen: required hook 'OnNewGameClicked' failed to patch. Update Memoria and restart.");
                }

                return false;
            }

            return CheckTitleActionAllowed(playErrorSfx, "New Game");
        }

        public static bool CheckTitleLoadAllowed(bool playErrorSfx)
        {
            return CheckTitleActionAllowed(playErrorSfx, "Continue/Load");
        }

        private static bool CheckTitleActionAllowed(bool playErrorSfx, string actionName)
        {
            if (IsTitleLoadAllowed())
                return true;

            DateTime now = DateTime.UtcNow;
            if (playErrorSfx)
            {
                try { PlayTitleBlockedSfxInternal(); } catch { }
                _lastTitleBlockedNoticeUtc = now;
            }

            if ((now - _lastTitleBlockLogUtc).TotalSeconds >= 1.5)
            {
                _lastTitleBlockLogUtc = now;
                APBootstrap.Log($"[APSaveManager] Blocked {actionName} on Title Screen: waiting for Archipelago connection & item sync.");
            }

            return false;
        }

        /// <summary>
        /// Cecil update hook called every frame from TitleUI.Update to dim/un-dim Continue and Load Game
        /// according to Archipelago connection and sync state.
        /// </summary>
        public static void OnTitleUIUpdate(object titleObj)
        {
            TitleUI title = titleObj as TitleUI;
            if (title == null)
            {
                _isTitleMenuVisible = false;
                return;
            }

            try
            {
                GameObject menuPanel = TitleMenuPanelField?.GetValue(title) as GameObject;
                _isTitleMenuVisible = menuPanel != null && menuPanel.activeInHierarchy;

                bool allowed = IsTitleLoadAllowed();
                if (!_lastDimmedAllowedState.HasValue || _lastDimmedAllowedState.Value != allowed || !allowed)
                {
                    _lastDimmedAllowedState = allowed;

                    bool canContinue = TitleCanContinueField != null && (bool)TitleCanContinueField.GetValue(title);
                    GameObject newGameBtn = TitleNewGameButtonField?.GetValue(title) as GameObject;
                    GameObject continueBtn = TitleContinueButtonField?.GetValue(title) as GameObject;
                    GameObject loadBtn = TitleLoadGameButtonField?.GetValue(title) as GameObject;

                    SetButtonWidgetsAlpha(newGameBtn, allowed ? 1.0f : 0.45f);
                    SetButtonWidgetsAlpha(continueBtn, (allowed && canContinue) ? 1.0f : 0.45f);
                    SetButtonWidgetsAlpha(loadBtn, allowed ? 1.0f : 0.45f);
                }
            }
            catch
            {
            }
        }

        private static void SetButtonWidgetsAlpha(GameObject go, float alpha)
        {
            if (go == null) return;
            UIWidget[] widgets = go.GetComponentsInChildren<UIWidget>(true);
            if (widgets == null) return;
            for (int i = 0; i < widgets.Length; i++)
            {
                if (widgets[i] != null && Math.Abs(widgets[i].alpha - alpha) > 0.01f)
                {
                    widgets[i].alpha = alpha;
                }
            }
        }

        /// <summary>
        /// Renders a centered Title Screen notice whenever Continue / Load Game are locked awaiting AP sync.
        /// </summary>
        public static void DrawTitleSyncBannerGUI() => APTitleSyncBannerUI.Draw();
    }
}
