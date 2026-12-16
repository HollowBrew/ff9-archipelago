using System;
using System.Collections.Generic;
using Archipelago.MultiClient.Net.Models;
using UnityEngine;
using Color = UnityEngine.Color;
using Memoria.Data;
using ItemInfo = Archipelago.MultiClient.Net.Models.ItemInfo;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Represents an inbound item queued from the Archipelago server.
    /// </summary>
    public class QueuedItem
    {
        public long APItemId { get; set; }
        public int GameItemId { get; set; }
        public string ItemName { get; set; }
        public string PlayerName { get; set; }
        public int Count { get; set; }
        public int ItemIndex { get; set; }
        public int Flags { get; set; }
        public bool IsProgression => (Flags & 1) != 0;
        public bool IsUseful => (Flags & 2) != 0;
        public bool IsTrap => (Flags & 4) != 0;
        public DateTime Timestamp { get; set; }

        public QueuedItem()
        {
            Count = 1;
            ItemIndex = -1;
            Flags = 0;
            Timestamp = DateTime.Now;
        }

        public override string ToString()
        {
            return $"[QueuedItem APID={APItemId}, GameID={GameItemId}, Name='{ItemName}', From='{PlayerName}', Count={Count}, Index={ItemIndex}, Flags={Flags}]";
        }
    }

    /// <summary>
    /// Thread-safe receiver queue and delivery coordinator for inbound Archipelago items.
    /// Compatible with .NET 3.5 / Unity 5 legacy Mono runtime.
    /// </summary>
    public class APReceiver
    {
        private static readonly APReceiver _instance = new APReceiver();
        public static APReceiver Instance => _instance;

        private readonly Queue<QueuedItem> _queue = new Queue<QueuedItem>();
        private readonly object _queueLock = new object();
        private int _inFlightItemIndex = -1;

        private readonly List<QueuedItem> _deliveredHistory = new List<QueuedItem>();
        private readonly object _historyLock = new object();

        public const int KupoNutGameItemId = 294;
        public const long KupoNutAPItemId = 190294;
        public const int SuperslickGameItemId = 324;
        public const long SuperslickAPItemId = 190324;
        public const int GizamalukeCavernMapId = 706;
        public const int UnusualPotionGameItemId = 274;
        public const long UnusualPotionLocationId = 19000000L + 2114013;
        public const int BeautifulPotionGameItemId = 275;
        public const long BeautifulPotionLocationId = 19000000L + 2107006;
        public const int StrangePotionGameItemId = 276;
        public const long StrangePotionLocationId = 19000000L + 2111010;
        public const int AthleteQueenGameItemId = 283;
        public const int HippaulRacingMapId = 1850;
        public const long AthleteQueenLocationId = 19000000L + 701850007L;
        public const uint MaxPartyGil = 9999999u;

        private static bool _kupoNutResyncPending = false;

        private readonly APNotificationOverlay _notificationOverlay = new APNotificationOverlay();

        public static int ReceivedKupoNuts => APSaveManager.CurrentState.ReceivedKupoNuts;
        public static int RedeemedKupoNuts => APSaveManager.CurrentState.RedeemedKupoNuts;
        public static int UnredeemedKupoNuts => Math.Max(0, ReceivedKupoNuts - RedeemedKupoNuts);

        /// <summary>
        /// Returns true if the given Archipelago/game item represents a Kupo Nut (key item 294).
        /// </summary>
        public static bool IsKupoNutItem(long apItemId, int gameItemId, string itemName)
        {
            if (apItemId == KupoNutAPItemId || gameItemId == KupoNutGameItemId)
                return true;
            if (!string.IsNullOrEmpty(itemName) &&
                string.Equals(itemName.Trim(), "Kupo Nut", StringComparison.OrdinalIgnoreCase))
                return true;
            return false;
        }

        /// <summary>
        /// Records a Gizamaluke Moguta Kupo Nut turn-in and schedules a next-frame Key Item 294 resync
        /// (after Moguta's script executes RemoveItem(294, 1)) so additional unredeemed Kupo Nuts can be turned in immediately.
        /// </summary>
        public static void OnGizamalukeKupoNutRedeemed()
        {
            APSaveManager.CurrentState.RedeemedKupoNuts++;
            _kupoNutResyncPending = true;
            APBootstrap.Log($"[APReceiver] Gizamaluke Kupo Nut redeemed ({RedeemedKupoNuts}/{ReceivedKupoNuts}, remaining={UnredeemedKupoNuts}).");
        }

        /// <summary>
        /// Synchronizes FF9's 1-bit Kupo Nut key item (ID 294) based on the active field map:
        /// - Inside Gizamaluke/Cavern (Map 706): grants Key Item 294 if UnredeemedKupoNuts > 0, removes otherwise.
        /// - On all other maps (or World Map 0): removes Key Item 294 so Moogle letter deliveries always pass !GetItemCount(294).
        /// </summary>
        public static void SyncKupoNutInventoryForMap(int mapId)
        {
            bool shouldHoldInInventory = (mapId == GizamalukeCavernMapId) && (UnredeemedKupoNuts > 0);
            try
            {
                SyncKupoNutImportantItemInternal(shouldHoldInInventory);
            }
            catch
            {
            }
        }

        /// <summary>
        /// Synchronizes Key Item 294 for whichever field map is currently loaded.
        /// </summary>
        public static void SyncKupoNutInventoryForCurrentMap()
        {
            int currentMapId = 0;
            try
            {
                currentMapId = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;
            }
            catch
            {
                currentMapId = 0;
            }
            SyncKupoNutInventoryForMap(currentMapId);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void SyncKupoNutImportantItemInternal(bool shouldHold)
        {
            int impId = ff9item.GetImportantIdFromItemId(KupoNutGameItemId);
            if (shouldHold)
            {
                if (!ff9item.FF9Item_IsExistImportant(impId))
                {
                    APLocationInterceptor.IsInboundDelivery = true;
                    try
                    {
                        ff9item.FF9Item_AddImportant(impId);
                        APBootstrap.Log($"[APReceiver] Granted Key Item 294 (Kupo Nut) on Map 706 ({UnredeemedKupoNuts} unredeemed).");
                    }
                    finally
                    {
                        APLocationInterceptor.IsInboundDelivery = false;
                    }
                }
            }
            else
            {
                if (ff9item.FF9Item_IsExistImportant(impId))
                {
                    ff9item.FF9Item_RemoveImportant(impId);
                    APBootstrap.Log("[APReceiver] Cleared Key Item 294 (Kupo Nut) outside Map 706 / when unredeemed == 0.");
                }
            }
        }

        private sealed class LindblumCollisionKeyItemEntry
        {
            public readonly int GameItemId;
            public readonly long LocationId;
            public readonly string PassName;

            public LindblumCollisionKeyItemEntry(int gameItemId, long locationId, string passName)
            {
                GameItemId = gameItemId;
                LocationId = locationId;
                PassName = passName;
            }
        }

        private static readonly LindblumCollisionKeyItemEntry[] LindblumCollisionKeyItems = new LindblumCollisionKeyItemEntry[]
        {
            new LindblumCollisionKeyItemEntry(UnusualPotionGameItemId, UnusualPotionLocationId, "Progressive Black Mage Pass"),
            new LindblumCollisionKeyItemEntry(BeautifulPotionGameItemId, BeautifulPotionLocationId, "Madain Sari Pass"),
            new LindblumCollisionKeyItemEntry(StrangePotionGameItemId, StrangePotionLocationId, "Iifa Tree Spores"),
        };

        /// <summary>
        /// Returns true when the player is actively inside Lindblum during Disc 3 Cid's Potion Quest
        /// before turning the 3 potions into Cid (where FF9 key item slots 274/275/276 represent
        /// Unusual/Beautiful/Strange Potions rather than AP passes).
        /// </summary>
        public static bool IsLindblumDisc3PotionQuestContext(
            int mapId,
            int scenarioCounter,
            string activeEraTownName,
            int activeEraScenarioCounter)
        {
            if (mapId < 2100 || mapId > 2175)
                return false;

            if (scenarioCounter >= 9300 && scenarioCounter < 9350)
                return true;

            return scenarioCounter == 9400
                && activeEraTownName == "Lindblum"
                && activeEraScenarioCounter >= 9300
                && activeEraScenarioCounter < 9350;
        }

        /// <summary>
        /// Determines whether colliding FF9 key item slot (274/275/276) should be held in inventory:
        /// inside the Disc 3 Lindblum potion quest it mirrors whether the potion location was checked;
        /// everywhere else it restores the player's Archipelago Pass ownership.
        /// </summary>
        public static bool ShouldHoldLindblumCollisionKeyItem(
            int gameItemId,
            bool inPotionQuestContext,
            bool potionLocationChecked,
            bool ownsArchipelagoPass)
        {
            if (gameItemId < UnusualPotionGameItemId || gameItemId > StrangePotionGameItemId)
                return false;

            return inPotionQuestContext ? potionLocationChecked : ownsArchipelagoPass;
        }

        /// <summary>
        /// Synchronizes colliding key item slots 274/275/276 for <paramref name="mapId"/> and
        /// <paramref name="scenarioCounter"/> so Cid's Disc 3 potion checks are always collectable
        /// while real AP passes remain intact outside the quest.
        /// </summary>
        public static void SyncLindblumPotionInventoryForMap(int mapId, int scenarioCounter)
        {
            bool inQuest = IsLindblumDisc3PotionQuestContext(
                mapId,
                scenarioCounter,
                APEntranceManager.ActiveEraTownName,
                APEntranceManager.ActiveEraScenarioCounter);

            foreach (var entry in LindblumCollisionKeyItems)
            {
                bool checkedLoc = APLocationInterceptor.IsLocationChecked(entry.LocationId);
                bool ownsPass = APEntranceManager.HasItem(entry.PassName, allowBypass: false);
                bool shouldHold = ShouldHoldLindblumCollisionKeyItem(entry.GameItemId, inQuest, checkedLoc, ownsPass);
                try
                {
                    SyncImportantItemBitInternal(entry.GameItemId, shouldHold);
                }
                catch
                {
                }
            }
        }

        /// <summary>
        /// Synchronizes colliding key item slots 274/275/276 for whichever field map is currently loaded.
        /// </summary>
        public static void SyncLindblumPotionInventoryForCurrentMap()
        {
            int currentMapId = 0;
            int scenarioCounter = 0;
            try
            {
                currentMapId = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;
                scenarioCounter = FF9StateSystem.EventState?.ScenarioCounter ?? 0;
            }
            catch
            {
                currentMapId = 0;
                scenarioCounter = 0;
            }
            SyncLindblumPotionInventoryForMap(currentMapId, scenarioCounter);
        }

        public static bool IsHippaulRacingMap(int mapId)
        {
            return mapId == HippaulRacingMapId;
        }

        /// <summary>
        /// Determines whether colliding FF9 key item slot 283 (Athlete Queen / Progressive Treno Crest)
        /// should be held in inventory: on Alexandria Main Street (Map 1850) it mirrors whether the
        /// Athlete Queen check was already claimed so Hippolady still awards it at Level 80;
        /// everywhere else it restores the player's Progressive Treno Crest ownership.
        /// </summary>
        public static bool ShouldHoldAthleteQueenCollisionKeyItem(
            bool onHippaulRacingMap,
            bool athleteQueenLocationChecked,
            bool ownsTrenoCrest)
        {
            return onHippaulRacingMap ? athleteQueenLocationChecked : ownsTrenoCrest;
        }

        /// <summary>
        /// Synchronizes colliding key item slot 283 for <paramref name="mapId"/> so Hippaul Racing
        /// can award Athlete Queen on Map 1850 even when Progressive Treno Crest is already owned.
        /// </summary>
        public static void SyncAthleteQueenInventoryForMap(int mapId)
        {
            bool onHippaulMap = IsHippaulRacingMap(mapId);
            bool checkedLoc = APLocationInterceptor.IsLocationChecked(AthleteQueenLocationId);
            bool ownsPass = APEntranceManager.HasItem("Progressive Treno Crest", allowBypass: false);
            bool shouldHold = ShouldHoldAthleteQueenCollisionKeyItem(onHippaulMap, checkedLoc, ownsPass);
            try
            {
                SyncImportantItemBitInternal(AthleteQueenGameItemId, shouldHold);
            }
            catch
            {
            }
        }

        /// <summary>
        /// Synchronizes colliding key item slot 283 for whichever field map is currently loaded.
        /// </summary>
        public static void SyncAthleteQueenInventoryForCurrentMap()
        {
            int currentMapId = 0;
            try
            {
                byte mode = FF9StateSystem.Instance != null ? FF9StateSystem.Instance.mode : (byte)0;
                if (mode == 1)
                    currentMapId = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;
            }
            catch
            {
                currentMapId = 0;
            }
            SyncAthleteQueenInventoryForMap(currentMapId);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void SyncImportantItemBitInternal(int gameItemId, bool shouldHold)
        {
            int impId = ff9item.GetImportantIdFromItemId(gameItemId);
            if (shouldHold)
            {
                if (!ff9item.FF9Item_IsExistImportant(impId))
                {
                    APLocationInterceptor.IsInboundDelivery = true;
                    try
                    {
                        ff9item.FF9Item_AddImportant(impId);
                    }
                    finally
                    {
                        APLocationInterceptor.IsInboundDelivery = false;
                    }
                }
            }
            else if (ff9item.FF9Item_IsExistImportant(impId))
            {
                ff9item.FF9Item_RemoveImportant(impId);
            }
        }

        // Recruited character roster tracking
        private readonly HashSet<CharacterId> _recruitedCharacters = new HashSet<CharacterId> { CharacterId.Zidane };
        private readonly object _rosterLock = new object();

        public bool IsCharacterRecruited(CharacterId id)
        {
            lock (_rosterLock)
            {
                return _recruitedCharacters.Contains(id);
            }
        }

        public HashSet<CharacterId> GetRecruitedCharacters()
        {
            lock (_rosterLock)
            {
                return new HashSet<CharacterId>(_recruitedCharacters);
            }
        }

        public void ResetRecruitment()
        {
            lock (_rosterLock)
            {
                _recruitedCharacters.Clear();
                _recruitedCharacters.Add(CharacterId.Zidane);
            }
        }

        public void RestoreRecruitedCharacters(IEnumerable<int> characterIds)
        {
            lock (_rosterLock)
            {
                _recruitedCharacters.Clear();
                _recruitedCharacters.Add(CharacterId.Zidane);
                if (characterIds != null)
                {
                    foreach (int id in characterIds)
                    {
                        _recruitedCharacters.Add((CharacterId)id);
                    }
                }
            }
        }

        public void ClearQueue()
        {
            lock (_queueLock)
            {
                _queue.Clear();
            }
        }

        public int QueueCount
        {
            get
            {
                lock (_queueLock)
                {
                    return _queue.Count;
                }
            }
        }

        public int DeliveredCount
        {
            get
            {
                lock (_historyLock)
                {
                    return _deliveredHistory.Count;
                }
            }
        }

        /// <summary>
        /// Checks whether an item with the given display name has already been received from Archipelago.
        /// </summary>
        public bool HasReceivedItem(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return false;
            lock (_historyLock)
            {
                for (int i = 0; i < _deliveredHistory.Count; i++)
                {
                    if (string.Equals(_deliveredHistory[i].ItemName, itemName, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Checks whether an item with the given Archipelago Item ID has already been received.
        /// </summary>
        public bool HasReceivedItem(long apItemId)
        {
            lock (_historyLock)
            {
                for (int i = 0; i < _deliveredHistory.Count; i++)
                {
                    if (_deliveredHistory[i].APItemId == apItemId)
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Clears received item history (for testing and new sessions).
        /// </summary>
        public void ClearHistory()
        {
            lock (_historyLock)
            {
                _deliveredHistory.Clear();
            }
        }

        public event Action<QueuedItem> OnItemDelivered;

        private APReceiver()
        {
            APClientManager.Instance.OnItemReceived += EnqueueAPItem;
            APClientManager.Instance.OnConnected += success =>
            {
                AddNotification($"Connected to Archipelago as '{APClientManager.Instance.SlotName}'!", Color.cyan);
            };
            APClientManager.Instance.OnConnectionFailed += errors =>
            {
                string msg = errors != null && errors.Length > 0 ? errors[0] : "Connection failed";
                AddNotification($"AP Connect Failed: {msg}", new Color(1f, 0.4f, 0.4f));
            };
        }

        private static string GetSafeItemDisplayName(ItemInfo item)
        {
            if (item == null) return string.Empty;
            try
            {
                if (!string.IsNullOrEmpty(item.ItemDisplayName))
                    return item.ItemDisplayName;
            }
            catch
            {
            }
            return APClientManager.Instance.GetItemName(item.ItemId);
        }

        /// <summary>
        /// Resolves effective Archipelago item flags (1=Progression, 2=Useful, 4=Trap, 0=Filler),
        /// falling back to FF9 item classification when Server-granted items (!getitem / start_inventory)
        /// arrive with <c>flags == 0</c>.
        /// </summary>
        public static int ResolveEffectiveItemFlags(long apItemId, string itemName, int rawFlags)
        {
            if (rawFlags != 0)
                return rawFlags;

            if (TryGetCharacterUnlock(apItemId, itemName, out CharacterId cid, out _))
            {
                if (cid == CharacterId.Cinna || cid == CharacterId.Marcus || cid == CharacterId.Blank)
                    return 2;
                return 1;
            }

            int gameItemId = MapAPItemIdToGameId(apItemId);
            if (TryGetChocoboUnlock(apItemId, itemName)
                || TryGetChocographUnlock(apItemId, itemName)
                || TryGetStellazzioUnlock(apItemId, itemName)
                || TryGetCoffeeUnlock(apItemId, itemName)
                || IsKupoNutItem(apItemId, gameItemId, itemName)
                || apItemId == SuperslickAPItemId)
            {
                return 1;
            }

            if (apItemId >= 190256 && apItemId <= 190288)
                return 1;

            if (!string.IsNullOrEmpty(itemName))
            {
                string trimmed = itemName.Trim();
                if (trimmed.StartsWith("Progressive ", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(trimmed, "Blue Narciss", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(trimmed, "Hilda Garde 3", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(trimmed, "Invincible", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(trimmed, "Superslick", StringComparison.OrdinalIgnoreCase)
                    || trimmed.EndsWith(" Pass", StringComparison.OrdinalIgnoreCase)
                    || trimmed.EndsWith(" Mirror", StringComparison.OrdinalIgnoreCase)
                    || trimmed.EndsWith(" Bell", StringComparison.OrdinalIgnoreCase)
                    || trimmed.EndsWith(" Key", StringComparison.OrdinalIgnoreCase)
                    || trimmed.EndsWith(" Crest", StringComparison.OrdinalIgnoreCase)
                    || trimmed.EndsWith(" Token", StringComparison.OrdinalIgnoreCase)
                    || trimmed.EndsWith(" Stone", StringComparison.OrdinalIgnoreCase)
                    || trimmed.EndsWith(" Spores", StringComparison.OrdinalIgnoreCase)
                    || trimmed.EndsWith(" Shard", StringComparison.OrdinalIgnoreCase)
                    || trimmed.EndsWith(" Pearl", StringComparison.OrdinalIgnoreCase))
                {
                    return 1;
                }
            }

            return 0;
        }

        /// <summary>
        /// Enqueues an inbound item from Archipelago MultiClient with its session item index.
        /// Ignores items whose index is already below APSaveManager.CurrentState.LastReceivedIndex.
        /// Thread-safe; called from WebSocket background thread.
        /// </summary>
        public void EnqueueAPItem(int index, ItemInfo item)
        {
            if (item == null) return;

            int lastIdx = APSaveManager.CurrentState.LastReceivedIndex;
            if (index >= 0 && index < lastIdx)
            {
                APBootstrap.Log($"[APReceiver] Ignoring already-received item at index {index} (< LastReceivedIndex {lastIdx}): {GetSafeItemDisplayName(item)}");
                return;
            }

            int gameItemId = MapAPItemIdToGameId(item.ItemId);
            string itemName = GetSafeItemDisplayName(item);
            string playerName = (item.Player != null && !string.IsNullOrEmpty(item.Player.Name))
                ? item.Player.Name
                : "Server";
            int itemFlags = ResolveEffectiveItemFlags(item.ItemId, itemName, (int)item.Flags);

            var queued = new QueuedItem
            {
                APItemId = item.ItemId,
                GameItemId = gameItemId,
                ItemName = itemName,
                PlayerName = playerName,
                Count = 1,
                ItemIndex = index,
                Flags = itemFlags
            };

            int count;
            lock (_queueLock)
            {
                if (index >= 0 && IsIndexQueued(index))
                {
                    APBootstrap.Log($"[APReceiver] Item index {index} is already queued; skipping duplicate enqueue.");
                    return;
                }
                _queue.Enqueue(queued);
                count = _queue.Count;
            }

            APBootstrap.Log($"[APReceiver] Enqueued item: {queued}. Remaining queue depth: {count}");
        }

        private bool IsIndexQueued(int index)
        {
            if (index >= 0 && _inFlightItemIndex == index)
                return true;

            foreach (var existing in _queue)
            {
                if (existing.ItemIndex == index)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Manually enqueue a test/bridge item (with optional session itemIndex for deduplication).
        /// </summary>
        public void EnqueueManual(long apItemId, int gameItemId, string itemName, string playerName, int count = 1, int itemIndex = -1, int flags = 0)
        {
            if (itemIndex >= 0)
            {
                int lastIdx = APSaveManager.CurrentState.LastReceivedIndex;
                if (itemIndex < lastIdx)
                {
                    APBootstrap.Log($"[APReceiver] Ignoring manual/bridge item at index {itemIndex} (< LastReceivedIndex {lastIdx}): {itemName}");
                    return;
                }
            }

            int resolvedFlags = ResolveEffectiveItemFlags(apItemId, itemName, flags);
            var queued = new QueuedItem
            {
                APItemId = apItemId,
                GameItemId = gameItemId,
                ItemName = itemName,
                PlayerName = playerName,
                Count = count,
                ItemIndex = itemIndex,
                Flags = resolvedFlags
            };

            int qCount;
            lock (_queueLock)
            {
                if (itemIndex >= 0 && IsIndexQueued(itemIndex))
                {
                    APBootstrap.Log($"[APReceiver] Manual/bridge item index {itemIndex} is already queued; skipping duplicate enqueue.");
                    return;
                }
                _queue.Enqueue(queued);
                qCount = _queue.Count;
            }

            APBootstrap.Log($"[APReceiver] Manually enqueued item: {queued}. Remaining queue depth: {qCount}");
        }

        /// <summary>
        /// Ticks the receiver queue. Call once per frame / engine tick.
        /// Delivers queued items if the player is in an active field state.
        /// </summary>
        public void Update()
        {
            UpdateBanners();

            if (_kupoNutResyncPending && IsSafeToDeliver())
            {
                _kupoNutResyncPending = false;
                SyncKupoNutInventoryForCurrentMap();
            }

            APCoffeeManager.PollMorridTurnIn();

            if (QueueCount == 0)
                return;

            if (!IsSafeToDeliver())
                return;

            QueuedItem nextItem = null;
            lock (_queueLock)
            {
                while (_queue.Count > 0)
                {
                    var candidate = _queue.Dequeue();
                    if (candidate.ItemIndex >= 0 && candidate.ItemIndex < APSaveManager.CurrentState.LastReceivedIndex)
                    {
                        APBootstrap.Log($"[APReceiver] Skipping stale queued item index {candidate.ItemIndex} (< LastReceivedIndex {APSaveManager.CurrentState.LastReceivedIndex}): {candidate.ItemName}");
                        continue;
                    }
                    nextItem = candidate;
                    _inFlightItemIndex = candidate.ItemIndex;
                    break;
                }
            }

            if (nextItem != null)
            {
                try
                {
                    DeliverItem(nextItem);
                }
                finally
                {
                    lock (_queueLock)
                    {
                        _inFlightItemIndex = -1;
                    }
                }
            }
        }

        /// <summary>
        /// Evaluates whether the active Unity scene and UIManager state allow safe in-game item delivery.
        /// Strictly allows only FieldHUD (1) on FieldMap and WorldHUD (2) on WorldMap, blocking Title,
        /// MainMenu, Shop, Save/Serialize, PartySetting, Battles, Game Over, and Ending screens.
        /// </summary>
        public static bool IsSceneAndUIStateSafeForDelivery(string currentScene, int uiStateValue)
        {
            if (string.Equals(currentScene, "FieldMap", StringComparison.Ordinal))
                return uiStateValue == 1;

            if (string.Equals(currentScene, "WorldMap", StringComparison.Ordinal))
                return uiStateValue == 2;

            return false;
        }

        /// <summary>
        /// Evaluates whether active gameplay interaction state allows safe item delivery,
        /// blocking while an Era Selection prompt is open, the game is paused, or user control is locked.
        /// </summary>
        public static bool IsGameplayInteractionSafeForDelivery(
            bool isEraPromptOpen,
            bool isNativeEraDialogActive,
            bool isPaused,
            bool hasUserControl)
        {
            return !isEraPromptOpen && !isNativeEraDialogActive && !isPaused && hasUserControl;
        }

        /// <summary>
        /// Evaluates whether the active field map and entrance allow safe in-game item delivery.
        /// Blocks delivery during the Chocobo Hot and Cold minigame (<c>General_FieldEntrance == 2</c>
        /// on Maps 2950..2952) so live Chocobo upgrades cannot desync the single initialized Chocobo actor.
        /// </summary>
        public static bool IsFieldContextSafeForDelivery(int fldMapNo, int fieldEntrance)
        {
            return !APChocoboManager.IsHotColdMinigameActive(fldMapNo, fieldEntrance);
        }

        /// <summary>
        /// Checks whether the game is currently in an active, non-blocking field state where
        /// it is safe to give items to the player.
        /// </summary>
        public bool IsSafeToDeliver()
        {
            try
            {
                return CheckEngineSafeCondition();
            }
            catch
            {
                return true;
            }
        }

        private static int _lastSafeLogFrame = -1;

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private bool CheckEngineSafeCondition()
        {
            // 1. Check Global Game State
            if (FF9StateSystem.Common == null || FF9StateSystem.Common.FF9 == null)
            {
                LogSafeStatus("FF9StateSystem.Common or FF9 is null.");
                return false;
            }

            // 2. Verify active scene is FieldMap or WorldMap and UI is not Title / Battle / GameOver / Ending.
            // FieldState.Awake() initializes mode=1 and fldMapNo=100 on the Title Screen, so checking fldMapNo alone
            // would prematurely deliver items before the player clicks New Game or Continue/Load.
            string currentScene = PersistenSingleton<global::Assets.Scripts.Common.SceneDirector>.Instance != null
                ? PersistenSingleton<global::Assets.Scripts.Common.SceneDirector>.Instance.CurrentScene
                : null;
            int uiStateValue = UIManager.Instance != null ? (int)UIManager.Instance.State : 0;
            if (!IsSceneAndUIStateSafeForDelivery(currentScene, uiStateValue))
            {
                LogSafeStatus($"Not in playable scene/UI: scene='{currentScene ?? "<null>"}', uiState={uiStateValue}");
                return false;
            }

            // 3. If in battle, not safe to deliver field items
            EventEngine ee = PersistenSingleton<EventEngine>.Instance;
            if (ee != null && (ee.gMode == EventEngine.modeBattle || ee.gMode == EventEngine.modeBattleResult))
            {
                LogSafeStatus($"In battle: gMode={ee.gMode}");
                return false;
            }

            int fld = FF9StateSystem.Common.FF9.fldMapNo;
            int wld = FF9StateSystem.Common.FF9.wldMapNo;

            // Must be on a field map or world map (non-zero map id)
            if (fld == 0 && wld == 0)
            {
                LogSafeStatus($"Map not loaded: fldMapNo={fld}, wldMapNo={wld}");
                return false;
            }

            bool isPaused = UIManager.Instance != null && UIManager.Instance.IsPause;
            bool hasUserControl = ee == null || ee.GetUserControl();
            bool eraPromptOpen = APEntranceManager.IsEraPromptOpen;
            bool nativeEraActive = APEraPromptUI.IsNativeEraDialogActive;
            if (!IsGameplayInteractionSafeForDelivery(eraPromptOpen, nativeEraActive, isPaused, hasUserControl))
            {
                LogSafeStatus($"Gameplay interaction blocked: eraPrompt={eraPromptOpen}, nativeEra={nativeEraActive}, paused={isPaused}, userControl={hasUserControl}");
                return false;
            }

            if (string.Equals(currentScene, "FieldMap", StringComparison.Ordinal))
            {
                int fieldEntrance = APEntranceManager.GetCurrentFieldEntrance();
                if (!IsFieldContextSafeForDelivery(fld, fieldEntrance))
                {
                    LogSafeStatus($"In Chocobo Hot & Cold minigame: fldMapNo={fld}, fieldEntrance={fieldEntrance}");
                    return false;
                }
            }

            return true;
        }

        private void LogSafeStatus(string reason)
        {
            try
            {
                int frame = Time.frameCount;
                if (frame - _lastSafeLogFrame > 60 || _lastSafeLogFrame < 0)
                {
                    _lastSafeLogFrame = frame;
                    APBootstrap.Log($"[SafeCheck] Delivery waiting ({QueueCount} queued). Reason: {reason}");
                }
            }
            catch
            {
            }
        }

        /// <summary>
        /// Parses an inbound Archipelago item as a Gil pack (AP IDs 192001..192004 / game IDs 2001..2004).
        /// </summary>
        public static bool TryGetGilGrant(long apItemId, int gameItemId, string itemName, out uint gilAmount)
        {
            if (apItemId == 192001 || gameItemId == 2001) { gilAmount = 500u; return true; }
            if (apItemId == 192002 || gameItemId == 2002) { gilAmount = 1000u; return true; }
            if (apItemId == 192003 || gameItemId == 2003) { gilAmount = 2500u; return true; }
            if (apItemId == 192004 || gameItemId == 2004) { gilAmount = 5000u; return true; }

            if (!string.IsNullOrEmpty(itemName))
            {
                string trimmed = itemName.Trim();
                if (trimmed.EndsWith(" Gil", StringComparison.OrdinalIgnoreCase))
                {
                    string numPart = trimmed.Substring(0, trimmed.Length - 4).Replace(",", "").Trim();
                    if (uint.TryParse(numPart, out uint parsed) && parsed > 0u)
                    {
                        gilAmount = parsed;
                        return true;
                    }
                }
            }

            gilAmount = 0u;
            return false;
        }

        /// <summary>
        /// Adds a Gil grant to the current party Gil while clamping to FF9's 9,999,999 Gil cap.
        /// </summary>
        public static uint AddGilClamped(uint currentGil, uint amount)
        {
            ulong sum = (ulong)currentGil + (ulong)amount;
            return sum >= MaxPartyGil ? MaxPartyGil : (uint)sum;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void DeliverGilInternal(uint totalGil)
        {
            PARTY_DATA party = FF9StateSystem.Common?.FF9?.party;
            if (party != null)
            {
                party.gil = AddGilClamped(party.gil, totalGil);
            }
        }

        /// <summary>
        /// Formats plain text, native FF9 styled dialog line, and IMGUI fallback color for a received item
        /// notification using Item Shop tier colors and sender attribution.
        /// </summary>
        public static void FormatItemReceivedNotification(
            string prefix,
            string itemLabel,
            string senderName,
            string suffixAfterSender,
            int itemFlags,
            out string plainText,
            out string nativeLine,
            out Color fallbackColor)
        {
            string sender = string.IsNullOrEmpty(senderName) ? "Server" : senderName.Trim();
            if (sender.Length == 0)
                sender = "Server";
            string suffix = $" from {sender}{suffixAfterSender ?? string.Empty}";
            plainText = $"{prefix ?? string.Empty}{itemLabel ?? string.Empty}{suffix}";
            nativeLine = APNotificationOverlay.FormatStyledItemNotificationLine(prefix, itemLabel, suffix, itemFlags);
            fallbackColor = APNotificationOverlay.GetItemClassificationColor(itemFlags);
        }

        private void AddStyledItemNotification(string prefix, string itemLabel, string senderName, string suffixAfterSender, int itemFlags)
        {
            FormatItemReceivedNotification(
                prefix,
                itemLabel,
                senderName,
                suffixAfterSender,
                itemFlags,
                out string plainText,
                out string nativeLine,
                out Color fallbackColor);
            AddStyledNotification(plainText, nativeLine, fallbackColor);
        }

        /// <summary>
        /// Gives the item to the FF9 inventory or recruits the character, and triggers UI/log notifications.
        /// </summary>
        private void DeliverItem(QueuedItem item)
        {
            APBootstrap.Log($"[APReceiver] Delivering item to player: {item}");

            CharacterId charId;
            string charDisplayName;
            bool isCharUnlock = TryGetCharacterUnlock(item.APItemId, item.ItemName, out charId, out charDisplayName);

            if (isCharUnlock)
            {
                RecruitCharacter(charId, charDisplayName, item.PlayerName, item.Flags);
            }
            else if (TryGetChocographUnlock(item.APItemId, item.ItemName))
            {
                int count = APChocoboManager.UnlockNextChocograph();
                string chocoName = APChocoboManager.GetChocographLocationName(count);
                string label = $"Progressive Chocograph ({count}/{APChocoboManager.TotalChocographs}): {chocoName}";
                AddStyledItemNotification("Received ", label, item.PlayerName, "!", item.Flags);
                APBootstrap.Log($"[APReceiver] Progressive Chocograph unlocked #{count} ({chocoName}) from {item.PlayerName}.");
            }
            else if (TryGetStellazzioUnlock(item.APItemId, item.ItemName))
            {
                int count = APStellazzioManager.UnlockNextCoin(out string coinName, out bool grantedNow);
                string label = $"Progressive Stellazzio ({count}/{APStellazzioManager.TotalCoins}): {coinName}";
                string extra = (count >= APStellazzioManager.TotalCoins && !grantedNow)
                    ? " (turn in 12 & visit Quan's Cave)!"
                    : "!";
                AddStyledItemNotification("Received ", label, item.PlayerName, extra, item.Flags);
                APBootstrap.Log($"[APReceiver] Progressive Stellazzio unlocked #{count} ({coinName}, grantedNow={grantedNow}) from {item.PlayerName}.");
            }
            else if (TryGetCoffeeUnlock(item.APItemId, item.ItemName))
            {
                int count = APCoffeeManager.UnlockNextCoffee(out string coffeeName, out bool readyForMorrid);
                string label = $"Progressive Rare Coffee ({count}/{APCoffeeManager.TotalCoffees}): {coffeeName}";
                string extra = readyForMorrid
                    ? " (visit Morrid at Observatory Mountain)!"
                    : "!";
                AddStyledItemNotification("Received ", label, item.PlayerName, extra, item.Flags);
                APBootstrap.Log($"[APReceiver] Progressive Rare Coffee unlocked #{count} ({coffeeName}, readyForMorrid={readyForMorrid}) from {item.PlayerName}.");
            }
            else if (TryGetChocoboUnlock(item.APItemId, item.ItemName))
            {
                int newTier = APChocoboManager.Upgrade();
                string tierName = APChocoboManager.GetTierName(newTier);
                AddStyledItemNotification("Received ", $"Progressive Chocobo: {tierName}", item.PlayerName, "!", item.Flags);
                APBootstrap.Log($"[APReceiver] Progressive Chocobo upgraded to tier {newTier} ({tierName}) from {item.PlayerName}.");
            }
            else if (IsKupoNutItem(item.APItemId, item.GameItemId, item.ItemName))
            {
                int addCount = Math.Max(1, item.Count);
                APSaveManager.CurrentState.ReceivedKupoNuts += addCount;
                SyncKupoNutInventoryForCurrentMap();
                AddStyledItemNotification("Received ", "Kupo Nut", item.PlayerName, $" ({UnredeemedKupoNuts} ready for Gizamaluke)!", item.Flags);
                APBootstrap.Log($"[APReceiver] Received Kupo Nut (+{addCount} -> {ReceivedKupoNuts} total, {UnredeemedKupoNuts} unredeemed) from {item.PlayerName}.");
            }
            else if (TryGetGilGrant(item.APItemId, item.GameItemId, item.ItemName, out uint gilAmount))
            {
                ulong rawTotal = (ulong)gilAmount * (ulong)Math.Max(1, item.Count);
                uint clampedGrant = rawTotal >= MaxPartyGil ? MaxPartyGil : (uint)rawTotal;
                try
                {
                    DeliverGilInternal(clampedGrant);
                }
                catch (Exception ex)
                {
                    APBootstrap.Log($"[APReceiver] DeliverGilInternal note: {ex.Message}");
                }
                AddStyledItemNotification("Received ", $"{clampedGrant:N0} Gil", item.PlayerName, "!", item.Flags);
                APBootstrap.Log($"[APReceiver] Granted {clampedGrant:N0} Gil from {item.PlayerName}.");
            }
            else
            {
                try
                {
                    APLocationInterceptor.IsInboundDelivery = true;
                    DeliverItemInternal(item.GameItemId, item.Count);
                }
                catch (Exception ex)
                {
                    APBootstrap.Log($"[APReceiver] Failed invoking FF9Item_Add_Generic: {ex.Message}");
                }
                finally
                {
                    APLocationInterceptor.IsInboundDelivery = false;
                }

                // Unlock corresponding city/dungeon gate if this is a key item/pass
                if (!string.IsNullOrEmpty(item.ItemName))
                {
                    APEntranceManager.UnlockItem(item.ItemName);
                }

                if (item.GameItemId >= UnusualPotionGameItemId && item.GameItemId <= StrangePotionGameItemId)
                {
                    SyncLindblumPotionInventoryForCurrentMap();
                }

                if (item.GameItemId == AthleteQueenGameItemId)
                {
                    SyncAthleteQueenInventoryForCurrentMap();
                }

                if (item.GameItemId == APCoffeeManager.MocchaCoffeeGameItemId)
                {
                    APCoffeeManager.SyncCoffeeInventoryForCurrentMap();
                }

                // Show on-screen notification matching Shop tier colors + sender
                AddStyledItemNotification("Received ", item.ItemName, item.PlayerName, "!", item.Flags);
            }

            if (item.ItemIndex >= 0 && item.ItemIndex + 1 > APSaveManager.CurrentState.LastReceivedIndex)
            {
                APSaveManager.CurrentState.LastReceivedIndex = item.ItemIndex + 1;
            }

            lock (_historyLock)
            {
                _deliveredHistory.Add(item);
            }

            OnItemDelivered?.Invoke(item);
        }

        public const long ProgressiveChocographItemId = 191021L;

        /// <summary>
        /// Detects if an inbound Archipelago item corresponds to a Progressive Stellazzio Coin unlock.
        /// </summary>
        public static bool TryGetStellazzioUnlock(long apItemId, string itemName)
        {
            if (apItemId == APStellazzioManager.ProgressiveStellazzioItemId) return true;
            if (!string.IsNullOrEmpty(itemName))
            {
                string lower = itemName.Trim().ToLowerInvariant();
                if (lower.Contains("stellazzio"))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Detects if an inbound Archipelago item corresponds to a Progressive Rare Coffee unlock.
        /// </summary>
        public static bool TryGetCoffeeUnlock(long apItemId, string itemName)
        {
            if (apItemId == APCoffeeManager.ProgressiveRareCoffeeItemId) return true;
            if (!string.IsNullOrEmpty(itemName))
            {
                string lower = itemName.Trim().ToLowerInvariant();
                if (lower.Contains("rare coffee") || lower.Contains("progressive coffee"))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Detects if an inbound Archipelago item corresponds to a Progressive Chocograph unlock.
        /// </summary>
        public static bool TryGetChocographUnlock(long apItemId, string itemName)
        {
            if (apItemId == ProgressiveChocographItemId) return true;
            if (!string.IsNullOrEmpty(itemName))
            {
                string lower = itemName.Trim().ToLowerInvariant();
                if (lower.Contains("chocograph"))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Detects if an inbound Archipelago item corresponds to a Progressive Chocobo upgrade.
        /// </summary>
        public static bool TryGetChocoboUnlock(long apItemId, string itemName)
        {
            if (apItemId == 191020) return true;
            if (!string.IsNullOrEmpty(itemName))
            {
                string lower = itemName.Trim().ToLowerInvariant();
                if (lower.Contains("chocobo"))
                {
                    if (lower.Contains("hairpin")) return false;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Detects if an inbound Archipelago item corresponds to a Character recruitment unlock.
        /// Supports both standard AP item IDs (191000-191020, 190100-190120) and item display names.
        /// Specifically avoids mistaking regular equipment (like weapon "Dagger") or gems (like "Garnet") for character unlocks.
        /// </summary>
        public static bool TryGetCharacterUnlock(long apItemId, string itemName, out CharacterId charId, out string charDisplayName)
        {
            charId = CharacterId.NONE;
            charDisplayName = null;

            long id = apItemId;
            int code = -1;
            if (id >= 191000 && id <= 191020)
            {
                code = (int)(id - 191000);
            }

            if (code >= 0)
            {
                switch (code)
                {
                    case 0: charId = CharacterId.Zidane; charDisplayName = "Zidane"; return true;
                    case 1: charId = CharacterId.Vivi; charDisplayName = "Vivi"; return true;
                    case 2: charId = CharacterId.Garnet; charDisplayName = "Dagger"; return true;
                    case 3: charId = CharacterId.Steiner; charDisplayName = "Steiner"; return true;
                    case 4: charId = CharacterId.Freya; charDisplayName = "Freya"; return true;
                    case 5: charId = CharacterId.Quina; charDisplayName = "Quina"; return true;
                    case 6: charId = CharacterId.Eiko; charDisplayName = "Eiko"; return true;
                    case 7: charId = CharacterId.Amarant; charDisplayName = "Amarant"; return true;
                    case 8: charId = CharacterId.Cinna; charDisplayName = "Cinna"; return true;
                    case 9: charId = CharacterId.Marcus; charDisplayName = "Marcus"; return true;
                    case 10: charId = CharacterId.Blank; charDisplayName = "Blank"; return true;
                    case 11: charId = CharacterId.Beatrix; charDisplayName = "Beatrix"; return true;
                }
            }

            if (!string.IsNullOrEmpty(itemName))
            {
                string lower = itemName.Trim().ToLowerInvariant();

                // Name-based fallback matching requires an unlock/party keyword to prevent accidental item collision
                // (e.g. the basic weapon "Dagger", "Mythril Dagger", or gemstone "Garnet")
                bool isUnlockKeyword = lower.StartsWith("unlock") || lower.StartsWith("recruit") || lower.Contains("party") || lower.Contains("join");
                if (isUnlockKeyword)
                {
                    if (lower.Contains("vivi")) { charId = CharacterId.Vivi; charDisplayName = "Vivi"; return true; }
                    if (lower.Contains("garnet") || lower.Contains("dagger")) { charId = CharacterId.Garnet; charDisplayName = "Dagger"; return true; }
                    if (lower.Contains("steiner")) { charId = CharacterId.Steiner; charDisplayName = "Steiner"; return true; }
                    if (lower.Contains("freya")) { charId = CharacterId.Freya; charDisplayName = "Freya"; return true; }
                    if (lower.Contains("quina")) { charId = CharacterId.Quina; charDisplayName = "Quina"; return true; }
                    if (lower.Contains("eiko")) { charId = CharacterId.Eiko; charDisplayName = "Eiko"; return true; }
                    if (lower.Contains("amarant")) { charId = CharacterId.Amarant; charDisplayName = "Amarant"; return true; }
                    if (lower.Contains("beatrix")) { charId = CharacterId.Beatrix; charDisplayName = "Beatrix"; return true; }
                    if (lower.Contains("cinna")) { charId = CharacterId.Cinna; charDisplayName = "Cinna"; return true; }
                    if (lower.Contains("marcus")) { charId = CharacterId.Marcus; charDisplayName = "Marcus"; return true; }
                    if (lower.Contains("blank")) { charId = CharacterId.Blank; charDisplayName = "Blank"; return true; }
                    if (lower.Contains("zidane")) { charId = CharacterId.Zidane; charDisplayName = "Zidane"; return true; }
                }
            }

            return false;
        }

        /// <summary>
        /// Recruits a character into the party roster. Places the character into the first available
        /// active party slot (0-3), or into the reserve roster if the active party is full.
        /// </summary>
        public bool RecruitCharacter(CharacterId charId, string charDisplayName, string playerName)
        {
            return RecruitCharacter(charId, charDisplayName, playerName, 1);
        }

        public bool RecruitCharacter(CharacterId charId, string charDisplayName, string playerName, int itemFlags)
        {
            bool addedToActiveParty = false;
            int activeSlot = -1;

            lock (_rosterLock)
            {
                _recruitedCharacters.Add(charId);
            }

            try
            {
                RecruitCharacterInternal(charId, out addedToActiveParty, out activeSlot);
                APPartyManager.RecordPlayerParty(true);
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APReceiver] RecruitCharacter note: {ex.Message}");
            }

            string name = !string.IsNullOrEmpty(charDisplayName) ? charDisplayName : charId.ToString();
            int resolvedFlags = itemFlags != 0 ? itemFlags : 1;
            if (addedToActiveParty)
            {
                AddStyledItemNotification(string.Empty, name, playerName, $" joined active party (Slot {activeSlot + 1})!", resolvedFlags);
                APBootstrap.Log($"[APReceiver] {name} recruited and placed into active party slot {activeSlot} from {playerName}.");
            }
            else
            {
                AddStyledItemNotification(string.Empty, name, playerName, " recruited! (Swap in Menu > Party)", resolvedFlags);
                APBootstrap.Log($"[APReceiver] {name} recruited into reserves (active party full) from {playerName}.");
            }

            return true;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void RecruitCharacterInternal(CharacterId charId, out bool addedToActiveParty, out int activeSlot)
        {
            addedToActiveParty = false;
            activeSlot = -1;

            FF9StateGlobal ff9 = APPartyManager.GetFF9State();
            if (ff9 == null) return;

            PLAYER player = ff9.GetPlayer(charId);
            if (player == null && APPartyManager.TestStateOverride == null)
            {
                try
                {
                    ff9play.FF9Play_New(charId);
                    player = ff9.GetPlayer(charId);
                }
                catch { }
            }

            if (player != null)
            {
                APPartyManager.Detour_FF9Play_Add(player);

                // Auto-scale level to party average if lower
                if (APPartyManager.TestStateOverride == null)
                {
                    try
                    {
                        int avgLevel = GetAveragePartyLevel(charId);
                        if (player.level < avgLevel && avgLevel >= 1)
                        {
                            ff9play.FF9Play_ChangeLevel(player, avgLevel, true);
                            APBootstrap.Log($"[APReceiver] Scaled {charId} level to {avgLevel}.");
                        }
                    }
                    catch { }
                }
            }

            // Check active party slots (0 to 3): verify character is not already present before filling an empty slot
            if (ff9.party?.member != null)
            {
                bool alreadyInParty = false;
                for (int i = 0; i < 4 && i < ff9.party.member.Length; i++)
                {
                    if (ff9.party.member[i]?.info != null && ff9.party.member[i].info.slot_no == charId)
                    {
                        alreadyInParty = true;
                        APBootstrap.Log($"[APReceiver] {charId} is already in active party slot {i}; skipping duplicate assignment.");
                        break;
                    }
                }

                if (!alreadyInParty)
                {
                    for (int slot = 0; slot < 4 && slot < ff9.party.member.Length; slot++)
                    {
                        if (ff9.party.member[slot] == null)
                        {
                            APPartyManager.SetPartyAuthoritative(slot, charId);
                            addedToActiveParty = true;
                            activeSlot = slot;
                            break;
                        }
                    }
                }
            }

            // Engine sync
            if (APPartyManager.TestStateOverride == null)
            {
                try
                {
                    BattleAchievement.UpdateParty();
                    EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                    if (ee != null)
                    {
                        var mi = typeof(EventEngine).GetMethod("SetupPartyUID", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                        if (mi != null)
                            mi.Invoke(ee, null);
                    }
                }
                catch { }
            }
        }

        public static int GetAveragePartyLevel(CharacterId exceptionId)
        {
            try
            {
                FF9StateGlobal ff9 = APPartyManager.GetFF9State();
                if (ff9 == null) return 1;

                int total = 0;
                int count = 0;

                // 1. Average active party slots (0..3) first so benched reserves never drag down the party average
                if (ff9.party?.member != null)
                {
                    for (int i = 0; i < 4 && i < ff9.party.member.Length; i++)
                    {
                        PLAYER p = ff9.party.member[i];
                        if (p == null) continue;
                        CharacterId cid = p.info != null ? p.info.slot_no : p.Index;
                        if (cid == CharacterId.NONE || cid == exceptionId) continue;
                        if (p.level <= 0) continue;

                        total += p.level;
                        count++;
                    }
                }

                if (count > 0)
                    return Math.Max(1, total / count);

                // 2. Fallback to recruited reserve players only if no other active slot was populated
                if (ff9.player != null)
                {
                    foreach (PLAYER p in ff9.player.Values)
                    {
                        if (p == null || p.info == null) continue;
                        CharacterId cid = p.info.slot_no;
                        if (cid == CharacterId.NONE || cid == exceptionId) continue;
                        if (p.info.party == 0 || p.level <= 0) continue;

                        total += p.level;
                        count++;
                    }
                }

                return count > 0 ? Math.Max(1, total / count) : Math.Max(1, APSpawnManager.StartingLevel);
            }
            catch
            {
                return 1;
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void DeliverItemInternal(int gameItemId, int count)
        {
            APLocationInterceptor.InvokeOriginalAdd(gameItemId, count);
        }

        /// <summary>
        /// Maps an Archipelago item ID to an internal FF9 Item ID.
        /// </summary>
        public static int MapAPItemIdToGameId(long apItemId)
        {
            if (apItemId >= 190000 && apItemId < 200000)
            {
                return (int)(apItemId - 190000);
            }

            if (apItemId < 10000)
            {
                return (int)apItemId;
            }

            return (int)(apItemId % 1000);
        }

        public void AddNotification(string text, Color color)
            => _notificationOverlay.AddNotification(text, color);

        public void AddStyledNotification(string plainText, string nativeLine, Color fallbackColor)
            => _notificationOverlay.AddStyledNotification(plainText, nativeLine, fallbackColor);

        private void UpdateBanners()
            => _notificationOverlay.Update();

        public void DismissNativeNotificationImmediately()
            => _notificationOverlay.DismissNativeDialogImmediately();

        /// <summary>
        /// Renders notification banners on screen via immediate Unity GUI.
        /// </summary>
        public void DrawGUI()
            => _notificationOverlay.DrawGUI();
    }
}
