using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Color = UnityEngine.Color;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Local bridge client that communicates with the Archipelago Launcher Client
    /// via a local TCP socket (127.0.0.1:28929).
    /// Eliminates the requirement to manually configure archipelago.ini by receiving
    /// active session state, multiworld items, and server events directly from the Launcher GUI.
    /// Compatible with .NET 3.5 / Unity 5 legacy runtime.
    /// </summary>
    public class APBridgeClient
    {
        private static readonly APBridgeClient _instance = new APBridgeClient();
        public static APBridgeClient Instance => _instance;

        public const string DefaultBridgeHost = "127.0.0.1";
        public const int DefaultBridgePort = 28929;

        private readonly object _lock = new object();
        private readonly object _bridgeItemsLock = new object();
        private readonly List<BridgeReceivedItem> _bridgeItems = new List<BridgeReceivedItem>();
        private int _bridgeItemIndex = 0;
        private TcpClient _tcpClient;
        private NetworkStream _stream;
        private StreamWriter _writer;
        private Thread _workerThread;
        private volatile bool _running = false;

        public bool IsConnected { get; private set; }
        public bool HasReceivedInitialItems { get; private set; }
        public int ReceivedItemCount
        {
            get
            {
                lock (_bridgeItemsLock)
                {
                    int count = 0;
                    for (int i = 0; i < _bridgeItems.Count; i++)
                    {
                        if (_bridgeItems[i] != null)
                            count++;
                    }
                    return count;
                }
            }
        }
        public string Host { get; set; } = DefaultBridgeHost;
        public int Port { get; set; } = DefaultBridgePort;

        public event Action OnBridgeConnected;
        public event Action OnBridgeDisconnected;

        private APBridgeClient()
        {
        }

        /// <summary>
        /// Starts the background bridge connector thread.
        /// Continually attempts to connect or reconnect to the Launcher Client.
        /// </summary>
        public void Start()
        {
            lock (_lock)
            {
                if (_running)
                    return;

                _running = true;
                _workerThread = new Thread(WorkerLoop)
                {
                    IsBackground = true,
                    Name = "APBridgeClientWorker"
                };
                _workerThread.Start();
                APBootstrap.Log($"[APBridgeClient] Bridge worker thread started (targeting {Host}:{Port}).");
            }
        }

        /// <summary>
        /// Stops the background connector and closes active streams.
        /// </summary>
        public void Stop()
        {
            _running = false;
            Disconnect();
            try
            {
                if (_workerThread != null && _workerThread.IsAlive)
                    _workerThread.Abort();
            }
            catch
            {
            }
        }

        private void Disconnect()
        {
            lock (_lock)
            {
                IsConnected = false;
                HasReceivedInitialItems = false;
                try { _writer?.Close(); } catch { }
                try { _stream?.Close(); } catch { }
                try { _tcpClient?.Close(); } catch { }
                _writer = null;
                _stream = null;
                _tcpClient = null;
            }
        }

        private void WorkerLoop()
        {
            while (_running)
            {
                try
                {
                    if (!IsConnected)
                    {
                        TryConnect();
                    }

                    if (IsConnected)
                    {
                        ReadLoop();
                    }
                }
                catch (ThreadAbortException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    APBootstrap.Log($"[APBridgeClient] Bridge loop exception: {ex.Message}");
                }

                // If disconnected, wait 3 seconds before next connection attempt
                if (_running && !IsConnected)
                {
                    try
                    {
                        Thread.Sleep(3000);
                    }
                    catch (ThreadAbortException)
                    {
                        break;
                    }
                }
            }
        }

        private void TryConnect()
        {
            try
            {
                var client = new TcpClient();
                var result = client.BeginConnect(Host, Port, null, null);
                bool success = result.AsyncWaitHandle.WaitOne(1000, false);

                if (!success || !client.Connected)
                {
                    try { client.Close(); } catch { }
                    return;
                }

                client.EndConnect(result);
                client.NoDelay = true;

                lock (_lock)
                {
                    _tcpClient = client;
                    _stream = client.GetStream();
                    _writer = new StreamWriter(_stream, Encoding.UTF8) { AutoFlush = true };
                    IsConnected = true;
                }

                APBootstrap.Log($"[APBridgeClient] Successfully connected to Archipelago Launcher Client on {Host}:{Port}!");
                OnBridgeConnected?.Invoke();

                // Send sync handshake
                SendRaw("{\"cmd\":\"Sync\",\"game\":\"Final Fantasy IX\"}");
            }
            catch
            {
                Disconnect();
            }
        }

        private void ReadLoop()
        {
            StreamReader reader = null;
            try
            {
                reader = new StreamReader(_stream, Encoding.UTF8);
            }
            catch
            {
                Disconnect();
                return;
            }

            while (_running && IsConnected)
            {
                string line = null;
                try
                {
                    line = reader.ReadLine();
                }
                catch
                {
                    break;
                }

                if (line == null)
                    break; // Socket closed

                if (string.IsNullOrEmpty(line.Trim()))
                    continue;

                try
                {
                    ProcessIncomingMessage(line.Trim());
                }
                catch (Exception ex)
                {
                    APBootstrap.Log($"[APBridgeClient] Error processing message: {ex.Message}");
                }
            }

            APBootstrap.Log("[APBridgeClient] Connection to Archipelago Launcher Client lost.");
            Disconnect();
            OnBridgeDisconnected?.Invoke();
        }

        /// <summary>
        /// Parses a newline-delimited JSON command from the Python Launcher Client
        /// (Connected, ReceivedItems, PrintJSON, Resync, ScoutCache).
        /// </summary>
        private void ProcessIncomingMessage(string json)
        {
            JObject obj = JObject.Parse(json);
            string cmd = (string)obj["cmd"] ?? (string)obj["MessageType"];

            switch (cmd)
            {
                case "RoomInfo":
                {
                    string seedName = (string)obj["seed_name"] ?? (string)obj["seed"];
                    if (!string.IsNullOrEmpty(seedName))
                    {
                        APBootstrap.Log($"[APBridgeClient] Launcher RoomInfo received: Seed='{seedName}'");
                        APClientManager.Instance.NotifyBridgeSeedName(seedName);
                    }
                    break;
                }

                case "Connected":
                {
                    int slot = obj["slot"] != null ? (int)obj["slot"] : 0;
                    int team = obj["team"] != null ? (int)obj["team"] : 0;
                    string slotName = (string)obj["slot_name"] ?? "Zidane";

                    var slotDataDict = new Dictionary<string, object>();
                    JObject slotDataObj = obj["slot_data"] as JObject;
                    if (slotDataObj != null)
                    {
                        foreach (var prop in slotDataObj.Properties())
                        {
                            slotDataDict[prop.Name] = prop.Value?.ToString();
                        }
                    }

                    string seedName = (string)obj["seed_name"] ?? (string)obj["seed"];

                    APClientManager.Instance.NotifyBridgeSeedName(seedName);
                    lock (_bridgeItemsLock)
                    {
                        _bridgeItems.Clear();
                        _bridgeItemIndex = 0;
                    }
                    HasReceivedInitialItems = false;

                    APBootstrap.Log($"[APBridgeClient] Launcher Connected: Slot='{slotName}', ID={slot}, Team={team}, Seed='{seedName ?? "<none>"}'");
                    APClientManager.Instance.NotifyBridgeConnected(slot, team, slotName, slotDataDict, seedName);

                    if (APReceiver.Instance != null)
                    {
                        APReceiver.Instance.AddNotification($"Connected to AP as '{slotName}' via Launcher!", Color.cyan);
                    }

                    APLocationInterceptor.FlushCheckedLocations();
                    break;
                }

                case "ReceivedItems":
                {
                    HasReceivedInitialItems = true;
                    JArray items = obj["items"] as JArray;
                    if (items != null)
                    {
                        int baseIndex = obj["index"] != null ? (int)obj["index"] : -1;
                        APBootstrap.Log($"[APBridgeClient] Received {items.Count} item(s) from Launcher Client (baseIndex={baseIndex}).");
                        int offset = 0;
                        foreach (JToken t in items)
                        {
                            if (t is JObject itemObj)
                            {
                                long itemId = 0;
                                if (itemObj["item"] != null)
                                {
                                    if (itemObj["item"].Type == JTokenType.Integer)
                                        itemId = (long)itemObj["item"];
                                    else if (itemObj["item"] is JObject nested && nested["item"] != null)
                                        itemId = (long)nested["item"];
                                }

                                int player = itemObj["player"] != null ? (int)itemObj["player"] : 0;
                                string itemName = (string)itemObj["name"];
                                string rawPlayerName = (string)(itemObj["player_name"] ?? itemObj["playerName"]);
                                string senderName = ResolveBridgeSenderName(player, rawPlayerName);
                                int flags = itemObj["flags"] != null ? (int)itemObj["flags"] : 0;
                                int itemIndex;
                                lock (_bridgeItemsLock)
                                {
                                    if (itemObj["index"] != null)
                                        itemIndex = (int)itemObj["index"];
                                    else if (baseIndex >= 0)
                                        itemIndex = baseIndex + offset;
                                    else
                                        itemIndex = _bridgeItemIndex;

                                    if (itemIndex >= _bridgeItemIndex)
                                        _bridgeItemIndex = itemIndex + 1;
                                }
                                offset++;

                                if (itemId > 0 && APReceiver.Instance != null)
                                {
                                    int gameItemId = APReceiver.MapAPItemIdToGameId(itemId);
                                    if (string.IsNullOrEmpty(itemName))
                                        itemName = APClientManager.Instance.GetItemName(itemId);

                                    lock (_bridgeItemsLock)
                                    {
                                        while (_bridgeItems.Count <= itemIndex)
                                            _bridgeItems.Add(null);
                                        _bridgeItems[itemIndex] = new BridgeReceivedItem
                                        {
                                            Index = itemIndex,
                                            APItemId = itemId,
                                            GameItemId = gameItemId,
                                            ItemName = itemName,
                                            PlayerName = senderName,
                                            Flags = flags
                                        };
                                    }

                                    APBootstrap.Log($"[APBridgeClient] Delivering received item (index={itemIndex}): APID={itemId}, GameID={gameItemId}, Name='{itemName}', Flags={flags} from '{senderName}' (slot {player})");
                                    APReceiver.Instance.EnqueueManual(itemId, gameItemId, itemName, senderName, 1, itemIndex, flags);
                                }
                            }
                        }
                    }
                    break;
                }

                case "PrintJSON":
                    // Ignored: pickup notifications are rendered via FF9's native dialog hook.
                    break;

                case "Resync":
                {
                    APBootstrap.Log("[APBridgeClient] Resync requested by Launcher Client.");
                    APLocationInterceptor.FlushCheckedLocations();
                    break;
                }

                case "ScoutCache":
                {
                    JObject cacheObj = obj["Locations"] as JObject
                        ?? obj["locations"] as JObject
                        ?? obj["data"] as JObject
                        ?? obj["ScoutCache"] as JObject
                        ?? obj["cache"] as JObject
                        ?? obj;

                    int count = 0;
                    foreach (var prop in cacheObj.Properties())
                    {
                        long locationId;
                        if (!long.TryParse(prop.Name, out locationId))
                            continue;

                        if (prop.Value is JObject infoObj)
                        {
                            // Accept multiple casing conventions across launcher client versions
                            string itemName = (string)(infoObj["ItemName"] ?? infoObj["itemName"] ?? infoObj["item_name"]) ?? string.Empty;
                            string recipientName = (string)(infoObj["RecipientName"] ?? infoObj["recipientName"] ?? infoObj["recipient_name"]) ?? string.Empty;
                            JToken localToken = infoObj["IsLocal"] ?? infoObj["isLocal"] ?? infoObj["is_local"] ?? infoObj["IsForLocalPlayer"] ?? infoObj["isForLocalPlayer"];
                            bool isLocal = localToken != null && (bool)localToken;
                            JToken progToken = infoObj["IsProgression"] ?? infoObj["isProgression"] ?? infoObj["is_progression"];
                            bool isProgression = progToken != null && (bool)progToken;
                            JToken flagsToken = infoObj["Flags"] ?? infoObj["flags"];
                            int flags = flagsToken != null ? (int)flagsToken : (isProgression ? 1 : 0);
                            JToken usefulToken = infoObj["IsUseful"] ?? infoObj["isUseful"] ?? infoObj["is_useful"];
                            bool isUseful = usefulToken != null ? (bool)usefulToken : ((flags & 2) != 0);

                            APClientManager.InjectScoutedLocation(locationId, itemName, recipientName, isLocal, isProgression, isUseful, flags);
                            count++;
                        }
                    }

                    APBootstrap.Log($"[APBridgeClient] Populated scout cache with {count} location(s) from Launcher Client.");
                    break;
                }
            }
        }

        /// <summary>
        /// Sends a single checked location ID to the Launcher Client.
        /// </summary>
        public void SendLocation(long locationId)
        {
            SendLocations(new[] { locationId });
        }

        /// <summary>
        /// Formats a JSON <c>LocationChecks</c> command payload.
        /// </summary>
        public static string FormatLocationChecksPayload(IEnumerable<long> locationIds)
        {
            var payload = new JObject
            {
                ["cmd"] = "LocationChecks",
                ["locations"] = new JArray(locationIds)
            };
            return payload.ToString(Newtonsoft.Json.Formatting.None);
        }

        /// <summary>
        /// Formats a properly escaped JSON <c>DeathLink</c> command payload.
        /// </summary>
        public static string FormatDeathLinkPayload(string source, string cause)
        {
            double unixSeconds = (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
            var payload = new JObject
            {
                ["cmd"] = "DeathLink",
                ["time"] = unixSeconds,
                ["source"] = source ?? "Final Fantasy IX",
                ["cause"] = cause ?? string.Empty
            };
            return payload.ToString(Newtonsoft.Json.Formatting.None);
        }

        /// <summary>
        /// Formats a JSON <c>MapUpdate</c> command payload.
        /// </summary>
        public static string FormatMapUpdatePayload(int mapId)
        {
            var payload = new JObject
            {
                ["cmd"] = "MapUpdate",
                ["map_id"] = mapId
            };
            return payload.ToString(Newtonsoft.Json.Formatting.None);
        }

        /// <summary>
        /// Sends a batch of checked location IDs to the Launcher Client.
        /// </summary>
        public void SendLocations(IEnumerable<long> locationIds)
        {
            if (!IsConnected || locationIds == null) return;
            var list = new List<long>(locationIds);
            if (list.Count == 0) return;

            SendRaw(FormatLocationChecksPayload(list));
        }

        /// <summary>
        /// Notifies the Launcher Client that the player has achieved their victory goal.
        /// </summary>
        public void SendGoal()
        {
            if (!IsConnected) return;
            SendRaw("{\"cmd\":\"Goal\"}");
        }

        /// <summary>
        /// Transmits a DeathLink bounce event to the Launcher Client.
        /// </summary>
        public void SendDeathLink(string source, string cause)
        {
            if (!IsConnected) return;
            SendRaw(FormatDeathLinkPayload(source, cause));
        }

        /// <summary>
        /// Sends the player's current Field or World Map ID to the Launcher Client.
        /// </summary>
        public void SendMapUpdate(int mapId)
        {
            if (!IsConnected) return;
            SendRaw(FormatMapUpdatePayload(mapId));
        }

        /// <summary>
        /// Returns names of bridge-received items for indices in [0, endExclusive) so non-inventory key flags
        /// can be restored cleanly after loading a save without re-delivering consumables or gil.
        /// </summary>
        public List<string> GetItemNamesUpTo(int endExclusive)
        {
            var names = new List<string>();
            if (endExclusive <= 0)
                return names;

            lock (_bridgeItemsLock)
            {
                int limit = Math.Min(endExclusive, _bridgeItems.Count);
                for (int i = 0; i < limit; i++)
                {
                    if (_bridgeItems[i] != null && !string.IsNullOrEmpty(_bridgeItems[i].ItemName))
                        names.Add(_bridgeItems[i].ItemName);
                }
            }
            return names;
        }

        /// <summary>
        /// Resolves a human-readable sender name from bridge item metadata.
        /// </summary>
        public static string ResolveBridgeSenderName(int playerSlot, string rawPlayerName)
        {
            if (!string.IsNullOrEmpty(rawPlayerName))
            {
                string trimmed = rawPlayerName.Trim();
                if (trimmed.Length > 0)
                    return trimmed;
            }

            if (playerSlot > 0)
                return $"Player {playerSlot}";

            return "Server";
        }

        /// <summary>
        /// Re-enqueues bridge-received items starting at <paramref name="startIndex"/> (e.g. after save load).
        /// </summary>
        public void ReplayItemsFrom(int startIndex)
        {
            List<BridgeReceivedItem> toReplay = null;
            lock (_bridgeItemsLock)
            {
                if (_bridgeItems.Count > startIndex)
                {
                    toReplay = new List<BridgeReceivedItem>();
                    for (int i = Math.Max(0, startIndex); i < _bridgeItems.Count; i++)
                    {
                        if (_bridgeItems[i] != null)
                            toReplay.Add(_bridgeItems[i]);
                    }
                }
            }

            if (toReplay != null && APReceiver.Instance != null)
            {
                foreach (var entry in toReplay)
                {
                    APReceiver.Instance.EnqueueManual(entry.APItemId, entry.GameItemId, entry.ItemName, entry.PlayerName, 1, entry.Index, entry.Flags);
                }
            }
        }

        /// <summary>
        /// Test helper: injects a bridge-received item at <paramref name="index"/> and resets the bridge item list when requested.
        /// </summary>
        public void InjectBridgeItemForTest(int index, long apItemId, int gameItemId, string itemName, string playerName = "Archipelago", int flags = 0)
        {
            if (index < 0)
                return;

            lock (_bridgeItemsLock)
            {
                while (_bridgeItems.Count <= index)
                    _bridgeItems.Add(null);
                _bridgeItems[index] = new BridgeReceivedItem
                {
                    Index = index,
                    APItemId = apItemId,
                    GameItemId = gameItemId,
                    ItemName = itemName,
                    PlayerName = playerName,
                    Flags = flags
                };
                if (index >= _bridgeItemIndex)
                    _bridgeItemIndex = index + 1;
            }
        }

        /// <summary>
        /// Test helper: clears cached bridge items.
        /// </summary>
        public void ClearBridgeItemsForTest()
        {
            lock (_bridgeItemsLock)
            {
                _bridgeItems.Clear();
                _bridgeItemIndex = 0;
            }
        }

        private class BridgeReceivedItem
        {
            public int Index;
            public long APItemId;
            public int GameItemId;
            public string ItemName;
            public string PlayerName;
            public int Flags;
        }

        private void SendRaw(string payload)
        {
            lock (_lock)
            {
                if (!IsConnected || _writer == null) return;
                try
                {
                    _writer.WriteLine(payload);
                }
                catch (Exception ex)
                {
                    APBootstrap.Log($"[APBridgeClient] Send error: {ex.Message}");
                    Disconnect();
                }
            }
        }
    }
}
