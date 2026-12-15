using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.Helpers;
using Archipelago.MultiClient.Net.MessageLog.Messages;
using Archipelago.MultiClient.Net.Models;
using Archipelago.MultiClient.Net.Packets;
using Memoria.Prime;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Manages the Archipelago WebSocket network session and lifecycle.
    /// Thread-safe client manager for connecting, logging in, sending checks, and tracking server state.
    /// Compatible with .NET 3.5 / Unity 5 legacy Mono runtime.
    /// </summary>
    public class APClientManager
    {
        private static readonly APClientManager _instance = new APClientManager();
        public static APClientManager Instance => _instance;

        public const string GameName = "Final Fantasy IX";
        public static readonly Version ClientVersion = ResolveClientVersion();
        public static readonly Version ProtocolVersion = new Version(0, 6, 7);

        private static Version ResolveClientVersion()
        {
            try
            {
                Version asmVer = typeof(APClientManager).Assembly.GetName().Version;
                if (asmVer != null && (asmVer.Major > 0 || asmVer.Minor > 0 || asmVer.Build > 0))
                    return new Version(asmVer.Major, asmVer.Minor, asmVer.Build);
            }
            catch
            {
            }
            return new Version(0, 6, 0);
        }

        private readonly object _lock = new object();
        private readonly object _itemsLock = new object();
        private ArchipelagoSession _session;
        private int _sessionItemIndex = 0;
        private int _lastSentMapId = -1;
        private readonly List<ItemInfo> _receivedItems = new List<ItemInfo>();

        private string _lastHost;
        private int _lastPort;
        private string _lastSlotName;
        private string _lastPassword;
        private ItemsHandlingFlags _lastItemsHandlingFlags = ItemsHandlingFlags.AllItems;
        private bool _canAutoReconnect = false;
        private bool _manualDisconnect = false;
        private int _reconnectGeneration = 0;
        private bool _reconnectInProgress = false;

        public int LastSentMapId
        {
            get
            {
                lock (_lock)
                    return _lastSentMapId;
            }
        }

        public bool IsBridgeConnected => APBridgeClient.Instance != null && APBridgeClient.Instance.IsConnected;
        public bool IsConnected => IsBridgeConnected || (_session != null && _session.Socket != null && _session.Socket.Connected);
        private DateTime _connectedUtc = DateTime.MinValue;
        public static bool? TestInitialSyncOverride { get; set; } = null;
        public static Action<int> TestMapUpdateHandler { get; set; } = null;

        /// <summary>
        /// True once an Archipelago session (direct or via Launcher Bridge) is connected AND
        /// initial item sync has settled so loading a save will replay/restore key items reliably.
        /// </summary>
        public bool IsInitialSyncComplete
        {
            get
            {
                if (TestInitialSyncOverride.HasValue)
                    return TestInitialSyncOverride.Value;

                if (!IsConnected)
                    return false;

                if (IsBridgeConnected)
                {
                    if (APBridgeClient.Instance != null && APBridgeClient.Instance.HasReceivedInitialItems)
                        return true;

                    return _connectedUtc != DateTime.MinValue && (DateTime.UtcNow - _connectedUtc).TotalSeconds >= 1.0;
                }

                lock (_itemsLock)
                {
                    if (_receivedItems.Count > 0)
                        return true;
                }

                return _connectedUtc != DateTime.MinValue && (DateTime.UtcNow - _connectedUtc).TotalSeconds >= 1.0;
            }
        }
        public string ServerAddress { get; private set; }
        public int ServerPort { get; private set; }
        public string SlotName { get; private set; }
        public string SeedName { get; private set; }
        public int Slot { get; private set; }
        public int Team { get; private set; }
        public Dictionary<string, object> SlotData { get; private set; }

        public ReadOnlyCollection<ItemInfo> ReceivedItems
        {
            get
            {
                lock (_itemsLock)
                {
                    return new ReadOnlyCollection<ItemInfo>(new List<ItemInfo>(_receivedItems));
                }
            }
        }

        /// <summary>
        /// Immediately switches the seed-named log file when RoomInfo arrives over the Launcher bridge,
        /// without waiting for any pending direct WebSocket connection lock.
        /// </summary>
        public void NotifyBridgeSeedName(string seedName)
        {
            if (string.IsNullOrEmpty(seedName))
                return;

            SeedName = seedName;
            APBootstrap.SetSeedLogName(seedName);
        }

        /// <summary>
        /// Updates session metadata when connected indirectly through the local Python Launcher bridge.
        /// Clears any stale session item history and syncs slot_data options.
        /// </summary>
        public void NotifyBridgeConnected(int slot, int team, string slotName, Dictionary<string, object> slotData, string seedName = null)
        {
            if (!string.IsNullOrEmpty(seedName))
            {
                SeedName = seedName;
                APBootstrap.SetSeedLogName(seedName);
            }

            lock (_itemsLock)
            {
                _sessionItemIndex = 0;
                _receivedItems.Clear();
            }

            lock (_lock)
            {
                _manualDisconnect = true;
                _canAutoReconnect = false;
                _reconnectGeneration++;
                _reconnectInProgress = false;
                Slot = slot;
                Team = team;
                SlotName = slotName;
                _lastSentMapId = -1;
                _connectedUtc = DateTime.UtcNow;
                if (!string.IsNullOrEmpty(seedName))
                {
                    SeedName = seedName;
                }
                SlotData = slotData ?? new Dictionary<string, object>();
                APSpawnManager.SyncStartingLevelFromSlotData(SlotData);
                APSpawnManager.SyncStartingGilFromSlotData(SlotData);
                APEnemyScalingManager.SyncFromSlotData(SlotData);
                APShopScalingManager.SyncFromSlotData(SlotData);
                APBossManager.SyncFromSlotData(SlotData);
                APGoalManager.SyncFromSlotData(SlotData);
                APChocoboManager.SyncFromSlotData(SlotData);
                APFrogManager.SyncFromSlotData(SlotData);
                APStellazzioManager.SyncFromSlotData(SlotData);
                APCoffeeManager.SyncFromSlotData(SlotData);
                APCardManager.SyncFromSlotData(SlotData);
                APLocationInterceptor.SyncFromSlotData(SlotData);
                Log($"Connected successfully via Launcher Bridge! Team: {Team}, Slot: {Slot}, SlotName: '{SlotName}', Seed: '{SeedName}'");
                OnConnected?.Invoke(null);
            }
        }

        public ArchipelagoSession Session
        {
            get
            {
                lock (_lock)
                {
                    return _session;
                }
            }
        }

        // Events
        public event Action<LoginSuccessful> OnConnected;
        public event Action<string[]> OnConnectionFailed;
        public event Action<string> OnDisconnected;
        public event Action<int, ItemInfo> OnItemReceived;
        public event Action<string> OnMessageLogged;

        /// <summary>
        /// Cached metadata for a scouted Archipelago location, used to populate native pickup dialogs.
        /// </summary>
        public class ScoutedLocationInfo
        {
            public string ItemName;
            public string RecipientName;
            public bool IsForLocalPlayer;
            public bool IsProgression;
            public bool IsUseful;
            public int Flags;

            public ScoutedLocationInfo(string itemName, string recipientName, bool isForLocalPlayer, bool isProgression)
                : this(itemName, recipientName, isForLocalPlayer, isProgression, false, isProgression ? 1 : 0)
            {
            }

            public ScoutedLocationInfo(string itemName, string recipientName, bool isForLocalPlayer, bool isProgression, bool isUseful, int flags = 0)
            {
                ItemName = itemName;
                RecipientName = recipientName;
                IsForLocalPlayer = isForLocalPlayer;
                IsProgression = isProgression;
                IsUseful = isUseful;
                Flags = flags != 0 ? flags : ((isProgression ? 1 : 0) | (isUseful ? 2 : 0));
            }
        }

        private static readonly Dictionary<long, ScoutedLocationInfo> _scoutCache = new Dictionary<long, ScoutedLocationInfo>();
        private static readonly object _scoutLock = new object();

        /// <summary>Stores scouted item metadata for <paramref name="locationId"/> in the thread-safe cache.</summary>
        public static void CacheScoutedLocation(long locationId, ScoutedLocationInfo info)
        {
            lock (_scoutLock) { _scoutCache[locationId] = info; }
        }

        /// <summary>Constructs and caches a <see cref="ScoutedLocationInfo"/> entry (used by the Launcher bridge).</summary>
        public static void InjectScoutedLocation(long locationId, string itemName, string recipientName, bool isLocal, bool isProgression, bool isUseful = false, int flags = 0)
        {
            lock (_scoutLock)
            {
                _scoutCache[locationId] = new ScoutedLocationInfo(itemName, recipientName, isLocal, isProgression, isUseful, flags);
            }
        }

        /// <summary>Retrieves cached scout metadata for <paramref name="locationId"/> if available.</summary>
        public static bool TryGetScoutedLocation(long locationId, out ScoutedLocationInfo info)
        {
            lock (_scoutLock)
            {
                return _scoutCache.TryGetValue(locationId, out info);
            }
        }

        /// <summary>Clears all cached scout metadata (e.g. on disconnect).</summary>
        public static void ClearScoutCache()
        {
            lock (_scoutLock) { _scoutCache.Clear(); }
        }

        /// <summary>Returns true if <paramref name="locationId"/> is present in the scout cache.</summary>
        public static bool IsLocationScouted(long locationId)
        {
            lock (_scoutLock) { return _scoutCache.ContainsKey(locationId); }
        }

        /// <summary>
        /// Builds the text shown in the native FF9 pickup dialog for a location.
        /// </summary>
        public static string FormatPickupDialogMessage(long locationId, string fallbackLocationName)
        {
            string localPlayer = Instance != null && !string.IsNullOrEmpty(Instance.SlotName)
                ? Instance.SlotName
                : "Player";

            ScoutedLocationInfo info = null;
            lock (_scoutLock)
            {
                _scoutCache.TryGetValue(locationId, out info);
            }

            if (info != null && !string.IsNullOrEmpty(info.ItemName))
            {
                if (info.IsForLocalPlayer)
                {
                    return $"{localPlayer} found their [C8B040]{info.ItemName}[383838].";
                }
                return $"{localPlayer} sent [C8B040]{info.ItemName}[383838] to {info.RecipientName}.";
            }

            return $"{localPlayer} checked [C8B040]Randomized Item[383838].";
        }

        /// <summary>
        /// Scouts every registered location (no hint creation) and caches item / recipient info.
        /// </summary>
        private void ScoutAllLocations(ArchipelagoSession session)
        {
            try
            {
                if (session == null) return;

                long[] ids = null;
                try
                {
                    var serverLocs = session.Locations?.AllLocations;
                    if (serverLocs != null && serverLocs.Count > 0)
                    {
                        ids = new long[serverLocs.Count];
                        int idx = 0;
                        foreach (long locId in serverLocs)
                            ids[idx++] = locId;
                    }
                }
                catch { }

                if (ids == null || ids.Length == 0)
                {
                    ids = APLocationMapper.GetAllLocationIds(
                        APShopScalingManager.ShopSanityEnabled,
                        APBossManager.BossSanityEnabled,
                        APBossManager.SuperbossChecksEnabled);
                }
                if (ids == null || ids.Length == 0) return;

                int localSlot = Slot;
                string localPlayerName = !string.IsNullOrEmpty(SlotName) ? SlotName : "Player";

                Log($"[Scout] Requesting scout data for {ids.Length} locations...");

                session.Locations.ScoutLocationsAsync(result =>
                {
                    try
                    {
                        if (result == null)
                        {
                            Log("[Scout] Server returned null scout result.");
                            return;
                        }

                        int count = 0;
                        foreach (var kvp in result)
                        {
                            var netItem = kvp.Value;

                            // Resolve cross-game item names from the recipient player's DataPackage via ItemInfo.
                            long itemId = netItem.ItemId;
                            int playerSlot = netItem.Player != null ? netItem.Player.Slot : -1;
                            bool isLocal = playerSlot == localSlot;
                            string itemName = ResolveScoutedItemName(
                                netItem.ItemDisplayName,
                                netItem.ItemName,
                                itemId,
                                isLocal);

                            string recipientName = localPlayerName;
                            if (!isLocal)
                            {
                                recipientName = netItem.Player != null && !string.IsNullOrEmpty(netItem.Player.Name)
                                    ? netItem.Player.Name
                                    : $"Player {playerSlot}";
                            }

                            lock (_scoutLock)
                            {
                                // Fixed: Added global:: to avoid namespace collision
                                bool isProg = (netItem.Flags & global::Archipelago.MultiClient.Net.Enums.ItemFlags.Advancement) != 0;
                                bool isUseful = (netItem.Flags & global::Archipelago.MultiClient.Net.Enums.ItemFlags.NeverExclude) != 0;
                                int rawFlags = (int)netItem.Flags;

                                _scoutCache[kvp.Key] = new ScoutedLocationInfo(
                                    itemName,
                                    recipientName,
                                    isLocal,
                                    isProg,
                                    isUseful,
                                    rawFlags
                                );
                            }
                            count++;
                        }
                        Log($"[Scout] Successfully cached {count} locations.");
                    }
                    catch (Exception ex)
                    {
                        Log($"[Scout ERROR] Background callback crashed: {ex.Message}\n{ex.StackTrace}");
                    }
                }, global::Archipelago.MultiClient.Net.Enums.HintCreationPolicy.None, ids);
            }
            catch (Exception ex)
            {
                Log($"[Scout ERROR] Failed to send scout request: {ex.Message}");
            }
        }

        /// <summary>
        /// Resolves a scouted item's display name using the recipient player's DataPackage metadata
        /// (<paramref name="displayName"/> / <paramref name="itemName"/>) before falling back to local lookup.
        /// </summary>
        public static string ResolveScoutedItemName(string displayName, string itemName, long itemId, bool isLocal)
        {
            if (!string.IsNullOrEmpty(displayName))
                return displayName;
            if (!string.IsNullOrEmpty(itemName))
                return itemName;
            if (isLocal && Instance != null)
            {
                string localName = Instance.GetItemName(itemId);
                if (!string.IsNullOrEmpty(localName))
                    return localName;
            }
            return $"Item {itemId}";
        }

        /// <summary>
        /// Computes exponential reconnect backoff delay in milliseconds (3s, 6s, 12s, 24s, capped at 30s).
        /// </summary>
        public static int ComputeReconnectDelayMs(int attempt)
        {
            int clampedAttempt = Math.Max(0, Math.Min(attempt, 10));
            int delay = 3000 << clampedAttempt;
            return Math.Min(delay, 30000);
        }

        private APClientManager()
        {
            Slot = -1;
            Team = -1;
            SlotData = new Dictionary<string, object>();
        }

        /// <summary>
        /// Connects and logs into the Archipelago server synchronously.
        /// </summary>
        public LoginResult Connect(string host, int port, string slotName, string password = null, ItemsHandlingFlags itemsHandlingFlags = ItemsHandlingFlags.AllItems)
        {
            return ConnectInternal(host, port, slotName, password, itemsHandlingFlags, fromReconnect: false);
        }

        private LoginResult ConnectInternal(
            string host,
            int port,
            string slotName,
            string password,
            ItemsHandlingFlags itemsHandlingFlags,
            bool fromReconnect)
        {
            lock (_lock)
            {
                if (!fromReconnect)
                {
                    _manualDisconnect = false;
                    _canAutoReconnect = false;
                    _reconnectGeneration++;
                    _reconnectInProgress = false;
                }
                DisconnectSessionLocked(raiseEvent: true);

                ServerAddress = host;
                ServerPort = port;
                SlotName = slotName;
                SeedName = null;
                _lastSentMapId = -1;

                lock (_itemsLock)
                {
                    _sessionItemIndex = 0;
                    _receivedItems.Clear();
                }

                Log($"Attempting connection to {host}:{port} as slot '{slotName}'...");

                try
                {
                    _session = ArchipelagoSessionFactory.CreateSession(host, port);
                    WireSessionEvents(_session);

                    LoginResult result = _session.TryConnectAndLogin(
                        GameName,
                        slotName,
                        itemsHandlingFlags,
                        ProtocolVersion,
                        tags: new[] { "AP" },
                        password: password,
                        requestSlotData: true
                    );

                    if (result.Successful)
                    {
                        var success = (LoginSuccessful)result;
                        Slot = success.Slot;
                        Team = success.Team;
                        _connectedUtc = DateTime.UtcNow;
                        _lastHost = host;
                        _lastPort = port;
                        _lastSlotName = slotName;
                        _lastPassword = password;
                        _lastItemsHandlingFlags = itemsHandlingFlags;
                        _canAutoReconnect = true;
                        _manualDisconnect = false;

                        SlotData = success.SlotData ?? new Dictionary<string, object>();
                        APSpawnManager.SyncStartingLevelFromSlotData(SlotData);
                        APSpawnManager.SyncStartingGilFromSlotData(SlotData);
                        APEnemyScalingManager.SyncFromSlotData(SlotData);
                        APShopScalingManager.SyncFromSlotData(SlotData);
                        APBossManager.SyncFromSlotData(SlotData);
                        APGoalManager.SyncFromSlotData(SlotData);
                        APChocoboManager.SyncFromSlotData(SlotData);
                        APFrogManager.SyncFromSlotData(SlotData);
                        APStellazzioManager.SyncFromSlotData(SlotData);
                        APCoffeeManager.SyncFromSlotData(SlotData);
                        APCardManager.SyncFromSlotData(SlotData);
                        APLocationInterceptor.SyncFromSlotData(SlotData);
                        try { SeedName = _session.RoomState?.Seed; } catch { }
                        if (!string.IsNullOrEmpty(SeedName))
                            APBootstrap.SetSeedLogName(SeedName);

                        Log($"Connected successfully! Team: {Team}, Slot: {Slot}, Seed: '{SeedName}', SlotData keys: {SlotData.Count}");
                        OnConnected?.Invoke(success);
                        ScoutAllLocations(_session);
                    }
                    else
                    {
                        var failure = (LoginFailure)result;
                        string[] errors = failure.Errors ?? new[] { "Unknown connection failure." };
                        Log($"Connection failed: {string.Join(", ", errors)}");
                        OnConnectionFailed?.Invoke(errors);
                    }

                    return result;
                }
                catch (Exception ex)
                {
                    Log($"Exception during connection: {ex.Message}");
                    string[] errors = new[] { ex.Message };
                    OnConnectionFailed?.Invoke(errors);
                    return new LoginFailure(ex.Message);
                }
            }
        }

        /// <summary>
        /// Connects and logs into the Archipelago server asynchronously via ThreadPool.
        /// </summary>
        public void ConnectAsync(string host, int port, string slotName, string password = null, ItemsHandlingFlags itemsHandlingFlags = ItemsHandlingFlags.AllItems)
        {
            ThreadPool.QueueUserWorkItem(state =>
            {
                try
                {
                    Connect(host, port, slotName, password, itemsHandlingFlags);
                }
                catch (Exception ex)
                {
                    Log("Exception in background Connect: " + ex.Message);
                }
            });
        }

        /// <summary>
        /// Disconnects from current Archipelago session.
        /// </summary>
        public void Disconnect()
        {
            lock (_lock)
            {
                _manualDisconnect = true;
                _canAutoReconnect = false;
                _reconnectGeneration++;
                _reconnectInProgress = false;
                DisconnectSessionLocked(raiseEvent: true);
            }
        }

        private void DisconnectSessionLocked(bool raiseEvent)
        {
            _lastSentMapId = -1;
            if (_session != null)
            {
                Log("Disconnecting from Archipelago session...");
                UnwireSessionEvents(_session);
                try
                {
                    if (_session.Socket != null && _session.Socket.Connected)
                    {
                        var discMethod = _session.Socket.GetType().GetMethod("Disconnect") ?? _session.Socket.GetType().GetMethod("DisconnectAsync");
                        if (discMethod != null)
                            discMethod.Invoke(_session.Socket, null);
                    }
                }
                catch
                {
                    // Ignore clean disconnect exception
                }

                _session = null;
                Slot = -1;
                Team = -1;
                SeedName = null;
                _connectedUtc = DateTime.MinValue;
                SlotData.Clear();
                ClearScoutCache();
                lock (_itemsLock)
                {
                    _sessionItemIndex = 0;
                    _receivedItems.Clear();
                }
                if (raiseEvent)
                    OnDisconnected?.Invoke("Disconnected by client.");
            }
        }

        /// <summary>
        /// Notifies the Archipelago server that a location check was completed.
        /// </summary>
        public void SendLocation(long locationId)
        {
            SendLocations(new[] { locationId });
        }

        /// <summary>
        /// Notifies the Archipelago server that multiple location checks were completed.
        /// </summary>
        public void SendLocations(IEnumerable<long> locationIds)
        {
            if (IsBridgeConnected)
            {
                APBridgeClient.Instance.SendLocations(locationIds);
                return;
            }

            lock (_lock)
            {
                if (!IsConnected)
                {
                    Log($"Cannot send locations; not connected to server.");
                    return;
                }

                long[] ids = locationIds.ToArray();
                if (ids.Length == 0) return;

                Log($"Sending {ids.Length} location check(s) to server...");
                _session?.Locations?.CompleteLocationChecks(ids);
            }
        }

        /// <summary>
        /// Sends game victory/completion to the server.
        /// </summary>
        public void SendGoalCompletion()
        {
            if (IsBridgeConnected)
            {
                APBridgeClient.Instance.SendGoal();
                return;
            }

            lock (_lock)
            {
                if (!IsConnected)
                {
                    Log("Cannot send goal completion; not connected.");
                    return;
                }

                Log("Goal achieved! Sending game victory status to Archipelago...");
                _session?.SetGoalAchieved();
            }
        }

        /// <summary>
        /// Broadcasts the player's current Field or World Map ID to Archipelago DataStorage
        /// (<c>ff9_map_{team}_{slot}</c>) when it changes from the last sent value.
        /// </summary>
        public void SendCurrentMap(int mapId)
        {
            if (mapId <= 0)
                return;

            Action<int> testHandler = TestMapUpdateHandler;
            bool useBridge = false;
            ArchipelagoSession sessionSnapshot = null;
            int teamSnapshot = -1;
            int slotSnapshot = -1;

            lock (_lock)
            {
                if (mapId == _lastSentMapId)
                    return;

                if (testHandler == null)
                {
                    if (!IsConnected)
                        return;

                    useBridge = IsBridgeConnected;
                    if (!useBridge)
                    {
                        if (_session == null || _session.Socket == null || !_session.Socket.Connected || Slot < 0 || Team < 0)
                            return;

                        sessionSnapshot = _session;
                        teamSnapshot = Team;
                        slotSnapshot = Slot;
                    }
                }

                _lastSentMapId = mapId;
            }

            if (testHandler != null)
            {
                testHandler(mapId);
                return;
            }

            if (useBridge)
            {
                APBridgeClient.Instance.SendMapUpdate(mapId);
                return;
            }

            try
            {
                sessionSnapshot.Socket.SendPacket(new SetPacket
                {
                    Key = $"ff9_map_{teamSnapshot}_{slotSnapshot}",
                    DefaultValue = 0,
                    WantReply = false,
                    Operations = new[]
                    {
                        new OperationSpecification
                        {
                            OperationType = OperationType.Replace,
                            Value = mapId
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                Log($"Failed sending map update ({mapId}): {ex.Message}");
            }
        }

        /// <summary>
        /// Gets human-readable item name from an item ID using session data package.
        /// </summary>
        public string GetItemName(long itemId)
        {
            lock (_lock)
            {
                if (_session == null) return $"Item_{itemId}";
                try
                {
                    string name = _session.Items.GetItemName(itemId);
                    return !string.IsNullOrEmpty(name) ? name : $"Item_{itemId}";
                }
                catch
                {
                    return $"Item_{itemId}";
                }
            }
        }

        /// <summary>
        /// Gets human-readable location name from a location ID using session data package.
        /// </summary>
        public string GetLocationName(long locationId)
        {
            lock (_lock)
            {
                if (_session == null) return $"Location_{locationId}";
                try
                {
                    string name = _session.Locations.GetLocationNameFromId(locationId);
                    return !string.IsNullOrEmpty(name) ? name : $"Location_{locationId}";
                }
                catch
                {
                    return $"Location_{locationId}";
                }
            }
        }

        private void WireSessionEvents(ArchipelagoSession session)
        {
            session.Items.ItemReceived += OnSessionItemReceived;
            session.Socket.SocketClosed += OnSessionSocketClosed;
            session.Socket.ErrorReceived += OnSessionErrorReceived;
            session.MessageLog.OnMessageReceived += OnSessionMessageReceived;
        }

        private void UnwireSessionEvents(ArchipelagoSession session)
        {
            if (session == null) return;
            session.Items.ItemReceived -= OnSessionItemReceived;
            session.Socket.SocketClosed -= OnSessionSocketClosed;
            session.Socket.ErrorReceived -= OnSessionErrorReceived;
            session.MessageLog.OnMessageReceived -= OnSessionMessageReceived;
        }

        private void OnSessionItemReceived(ReceivedItemsHelper helper)
        {
            ItemInfo item = helper.DequeueItem();
            if (item != null)
            {
                int index;
                lock (_itemsLock)
                {
                    index = _sessionItemIndex++;
                    _receivedItems.Add(item);
                }
                Log($"Item received from server (index={index}): ID={item.ItemId}, Name='{item.ItemDisplayName}', Player='{item.Player?.Name}'");
                OnItemReceived?.Invoke(index, item);
            }
        }

        private void OnSessionSocketClosed(string reason)
        {
            bool shouldReconnect = false;
            int generationSnapshot = 0;
            string host = null;
            int port = 0;
            string slotName = null;
            string password = null;
            ItemsHandlingFlags flags = ItemsHandlingFlags.AllItems;

            lock (_lock)
            {
                _lastSentMapId = -1;
                if (!_manualDisconnect
                    && _canAutoReconnect
                    && !_reconnectInProgress
                    && !IsBridgeConnected
                    && !string.IsNullOrEmpty(_lastHost)
                    && !string.IsNullOrEmpty(_lastSlotName))
                {
                    _reconnectInProgress = true;
                    shouldReconnect = true;
                    generationSnapshot = _reconnectGeneration;
                    host = _lastHost;
                    port = _lastPort;
                    slotName = _lastSlotName;
                    password = _lastPassword;
                    flags = _lastItemsHandlingFlags;
                }
            }
            Log($"Socket closed: {reason}");
            OnDisconnected?.Invoke(reason);

            if (shouldReconnect)
            {
                StartReconnectLoop(generationSnapshot, host, port, slotName, password, flags);
            }
        }

        private void StartReconnectLoop(
            int generation,
            string host,
            int port,
            string slotName,
            string password,
            ItemsHandlingFlags itemsHandlingFlags)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    int attempt = 0;
                    while (true)
                    {
                        int delayMs = ComputeReconnectDelayMs(attempt);
                        Log($"Connection lost; attempting reconnect #{attempt + 1} in {delayMs / 1000.0:0.#}s...");
                        int waited = 0;
                        while (waited < delayMs)
                        {
                            lock (_lock)
                            {
                                if (_manualDisconnect || _reconnectGeneration != generation || IsBridgeConnected)
                                {
                                    _reconnectInProgress = false;
                                    return;
                                }
                            }
                            Thread.Sleep(Math.Min(250, delayMs - waited));
                            waited += 250;
                        }

                        lock (_lock)
                        {
                            if (_manualDisconnect || _reconnectGeneration != generation || IsBridgeConnected)
                            {
                                _reconnectInProgress = false;
                                return;
                            }
                        }

                        LoginResult res = ConnectInternal(host, port, slotName, password, itemsHandlingFlags, fromReconnect: true);
                        if (res != null && res.Successful)
                        {
                            lock (_lock)
                            {
                                _reconnectInProgress = false;
                            }
                            return;
                        }

                        attempt++;
                    }
                }
                catch (Exception ex)
                {
                    lock (_lock)
                    {
                        _reconnectInProgress = false;
                    }
                    Log($"Reconnect worker stopped: {ex.Message}");
                }
            });
        }

        private void OnSessionErrorReceived(Exception ex, string message)
        {
            Log($"Socket error: {message} ({ex?.Message})");
        }

        private void OnSessionMessageReceived(LogMessage message)
        {
            string text = message != null ? message.ToString() : string.Empty;
            Log($"[AP Message] {text}");

            // Suppress the raw "1 found their 190242 (21161013)" toast banner for local pickups
            if (message is ItemSendLogMessage itemSendMsg)
            {
                if (itemSendMsg.IsSenderTheActivePlayer || itemSendMsg.IsReceiverTheActivePlayer)
                    return;
            }

            // Also suppress if the formatted string starts with raw slot number "1 found their "
            //if (text.Contains(" found their ") || text.Contains(" sent "))
            //    return;

            if (!string.IsNullOrEmpty(text) && (text.Contains(" found their ") || text.Contains(" sent ")))
            {
                return; // Suppressed: handled by native FF9 pickup dialog box
            }
            OnMessageLogged?.Invoke(text);
        }

        private void Log(string message)
        {
            string line = $"[Archipelago.Client] {message}";
            APBootstrap.Log(line);
        }
    }
}
