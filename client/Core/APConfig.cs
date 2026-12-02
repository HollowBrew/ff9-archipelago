using System;
using System.IO;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Loads and initializes <c>archipelago.ini</c> connection configuration.
    /// </summary>
    internal static class APConfig
    {
        public static string ServerHost { get; set; } = "127.0.0.1";
        public static int ServerPort { get; set; } = 38281;
        public static string SlotName { get; set; } = "Player1";
        public static string Password { get; set; } = "";
        public static bool AutoConnect { get; set; } = false;

        public static void Load(string configFilePath)
        {
            try
            {
                if (!File.Exists(configFilePath))
                {
                    CreateDefault(configFilePath);
                    return;
                }

                string[] lines = File.ReadAllLines(configFilePath);
                foreach (string rawLine in lines)
                {
                    string line = rawLine.Trim();
                    if (string.IsNullOrEmpty(line) || line.StartsWith(";") || line.StartsWith("#"))
                        continue;

                    int sep = line.IndexOf('=');
                    if (sep <= 0) continue;

                    string key = line.Substring(0, sep).Trim();
                    string val = line.Substring(sep + 1).Trim();

                    switch (key.ToLowerInvariant())
                    {
                        case "host":
                        case "server":
                            ServerHost = val;
                            break;
                        case "port":
                            if (int.TryParse(val, out int p)) ServerPort = p;
                            break;
                        case "slot":
                        case "slotname":
                        case "player":
                            SlotName = val;
                            break;
                        case "password":
                            Password = val;
                            break;
                        case "autoconnect":
                            if (bool.TryParse(val, out bool ac)) AutoConnect = ac;
                            else if (int.TryParse(val, out int acInt)) AutoConnect = acInt != 0;
                            break;
                    }
                }

                APLogger.Log($"Config loaded: Host={ServerHost}, Port={ServerPort}, Slot={SlotName}, AutoConnect={AutoConnect}");
            }
            catch (Exception ex)
            {
                APLogger.Log($"Failed loading configuration from '{configFilePath}': {ex.Message}");
            }
        }

        private static void CreateDefault(string configFilePath)
        {
            try
            {
                string template =
@"[Archipelago]
; Archipelago Server address (IP or hostname)
Host = 127.0.0.1
; Port given by Archipelago room generator
Port = 38281
; Your slot / player name in the multiworld
Slot = Zidane
; Room password if one was set
Password = 
; Connect automatically when game starts (1 = true, 0 = false)
AutoConnect = 0
";
                File.WriteAllText(configFilePath, template);
                APLogger.Log($"Created default configuration file at '{configFilePath}'.");
            }
            catch (Exception ex)
            {
                APLogger.Log($"Could not write default config: {ex.Message}");
            }
        }
    }
}
