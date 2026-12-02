using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using Memoria.Data;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Startup and lifecycle bootstrapper for the Memoria Archipelago mod.
    /// Injected when Unity loads assemblies and initializes scenes.
    /// </summary>
    public class APBootstrap : MonoBehaviour
    {
        private static bool _initialized = false;
        private static readonly object _initLock = new object();
        private static bool _wasInPartySetting = false;
        private static int _lastUpdateExceptionFrame = -1000;

        public static string LogFilePath => APLogger.LogFilePath;

        public static APBootstrap Instance { get; private set; }

        public static string GameDirectory { get; private set; }
        public static string ManagedDirectory { get; private set; }
        public static string ModDirectory { get; private set; }
        public static string LogsDirectory { get; private set; }
        public static string ConfigFilePath { get; private set; }

        public static string ServerHost
        {
            get => APConfig.ServerHost;
            set => APConfig.ServerHost = value;
        }

        public static int ServerPort
        {
            get => APConfig.ServerPort;
            set => APConfig.ServerPort = value;
        }

        public static string SlotName
        {
            get => APConfig.SlotName;
            set => APConfig.SlotName = value;
        }

        public static string Password
        {
            get => APConfig.Password;
            set => APConfig.Password = value;
        }

        public static bool AutoConnect
        {
            get => APConfig.AutoConnect;
            set => APConfig.AutoConnect = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void RuntimeInit()
        {
            Initialize();
        }

        /// <summary>
        /// Polls convenience hotkeys (F5 connect/sync, F11 party menu).
        /// </summary>
        public static void CheckDebugHotkey() => APHotkeys.CheckDebugHotkey();

        /// <summary>
        /// Opens FF9's native Party Setting screen outside normal save-point/story triggers (bound to F11).
        /// </summary>
        public static void OpenPartyMenu() => APHotkeys.OpenPartyMenu();

        /// <summary>
        /// Returns true when FF9 is currently in an active battle or battle-result state.
        /// Uses engine mode rather than FF9.btlMapNo because FF9 leaves btlMapNo non-zero after battle ends.
        /// </summary>
        public static bool IsActiveBattleMode(byte systemMode, byte eventEngineMode)
        {
            return systemMode == EventEngine.modeBattle
                || eventEngineMode == EventEngine.modeBattle
                || eventEngineMode == EventEngine.modeBattleResult;
        }

        /// <summary>
        /// Per-frame callback registered with Memoria's GameLoopManager.Update.
        /// Drives item delivery, spawn/chocobo/goal managers, world-map safety checks, and party enforcement.
        /// </summary>
        private static void OnGameLoopUpdate()
        {
            // Poll hotkeys (F5/F11) independently so an exception in another manager
            // can never silently disable function keys.
            CheckDebugHotkey();

            try
            {
                APReceiver.Instance.Update();
                APSpawnManager.Update();
                APMoogleWarpManager.Update();
                APEntranceManager.UpdateWorldReturnPosition();
                APEntranceManager.EnforceVehicleAccessOnWorldMap();
                APEntranceManager.EnsureQuMarshFossilRooAccess();
                APEntranceManager.CheckFossilRooExitReverseEntrance();
                APEntranceManager.EnsureAlexandriaDisc2TimerSafe();
                APEntranceManager.EnsureHillOfDespairNecronSafe();
                APEntranceManager.EnsureIpsenMuralTaharkaReady();
                APEngineTracer.Update();
                APChocoboManager.Update();
                APGoalManager.Update();

                bool isInPartySetting = UIManager.Instance != null && UIManager.Instance.State == UIManager.UIState.PartySetting;
                if (isInPartySetting)
                {
                    _wasInPartySetting = true;
                }

                EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                byte sysMode = FF9StateSystem.Instance != null ? FF9StateSystem.Instance.mode : (byte)0;
                byte eeMode = ee != null ? (byte)ee.gMode : (byte)0;
                bool inBattle = IsActiveBattleMode(sysMode, eeMode);
                if (sysMode == EventEngine.modeBattle || eeMode == EventEngine.modeBattle)
                {
                    APPartyManager.EnsureBattlePartyReady();
                }
                else if (!inBattle && !isInPartySetting && ee != null && (ee.gMode == 1 || ee.gMode == 3) && ee.GetUserControl() && (UIManager.Instance == null || !UIManager.Instance.IsPause))
                {
                    if (_wasInPartySetting)
                    {
                        _wasInPartySetting = false;
                        APPartyManager.RecordPlayerParty(force: true);
                        APPartyManager.RefreshEnginePartyUID();
                    }
                    APPartyManager.EnforceCleanPartyState();
                }

                if (FF9StateSystem.Instance != null && FF9StateSystem.Common?.FF9 != null)
                {
                    if (!inBattle)
                    {
                        APEnemyScalingManager.RecordNonBattleContext(
                            sysMode,
                            FF9StateSystem.Common.FF9.fldMapNo,
                            FF9StateSystem.Common.FF9.wldMapNo);
                    }

                    if (APClientManager.Instance != null && APClientManager.Instance.IsConnected
                        && !APEngineTracer.IsBattleAuditRunning && !APEngineTracer.IsFieldAuditRunning)
                    {
                        int mapId = ResolveActiveMapId(
                            FF9StateSystem.Instance.mode,
                            FF9StateSystem.Common.FF9.fldMapNo,
                            FF9StateSystem.Common.FF9.wldMapNo);
                        if (mapId > 0)
                            APClientManager.Instance.SendCurrentMap(mapId);
                    }
                }
            }
            catch (Exception ex)
            {
                int frame = 0;
                try { frame = Time.frameCount; } catch { }
                if (frame - _lastUpdateExceptionFrame >= 300 || frame < _lastUpdateExceptionFrame)
                {
                    _lastUpdateExceptionFrame = frame;
                    Log($"[APBootstrap] OnGameLoopUpdate exception: {ex.GetType().Name}: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Resolves the active Field or World Map ID for the current FF9 engine mode.
        /// </summary>
        public static int ResolveActiveMapId(byte mode, short fldMapNo, short wldMapNo)
        {
            if (mode == 1)
                return fldMapNo;
            if (mode == 3)
                return wldMapNo;
            return 0;
        }

        /// <summary>
        /// Explicit initialization entry point, safe to call from any hook or test harness.
        /// </summary>
        public static void Initialize()
        {
            if (_initialized)
                return;

            lock (_initLock)
            {
                if (_initialized)
                    return;
                _initialized = true;
            }

            try
            {
                SetupPaths();
                APLogger.ResetSessionLog();

                Log("=================================================");
                Log("Final Fantasy IX Archipelago Mod - Initializing");
                Log($"Client Version: {APClientManager.ClientVersion}");
                Log($"Mod Directory: {ModDirectory}");
                Log("=================================================");

                LoadConfiguration();

                APEngineSafety.SafeInitBattleIcons();
                APEngineSafety.SafePatchDictionaries();
                TrySpawnUnityRunner();

                try
                {
                    Memoria.Prime.GameLoopManager.Update += OnGameLoopUpdate;
                    Log("Subscribed to Memoria GameLoopManager.Update.");
                }
                catch
                {
                }

                APLocationInterceptor.Initialize();

                try
                {
                    APBridgeClient.Instance.Start();
                }
                catch (Exception bridgeEx)
                {
                    Log($"[APBootstrap] Bridge start notice: {bridgeEx.Message}");
                }

                if (AutoConnect && !string.IsNullOrEmpty(SlotName))
                {
                    Log($"AutoConnect enabled. Connecting to {ServerHost}:{ServerPort} as '{SlotName}'...");
                    APClientManager.Instance.ConnectAsync(ServerHost, ServerPort, SlotName, Password);
                }
            }
            catch (Exception ex)
            {
                Log($"Error during APBootstrap.Initialize(): {ex}");
            }
        }

        // Public Cecil detour forwarding entry points (signatures referenced by APCecilPatcher)
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void SafeAddAnimationClip(Animation anim, AnimationClip clip, string newName)
            => APEngineSafety.SafeAddAnimationClip(anim, clip, newName);

        public static FF9Char SafeGetCharPtr(FF9StateGlobal self, int uid)
            => APEngineSafety.SafeGetCharPtr(self, uid);

        public static FF9FieldCharState SafeGetFieldCharState(System.Collections.Generic.Dictionary<int, FF9FieldCharState> dict, int uid)
            => APEngineSafety.SafeGetFieldCharState(dict, uid);

        public static void SafeShadowOffField(int uid)
            => APEngineSafety.SafeShadowOffField(uid);

        public static void SafeShadowOnField(int uid)
            => APEngineSafety.SafeShadowOnField(uid);

        private static void TrySpawnUnityRunner()
        {
            try
            {
                SpawnUnityRunnerInternal();
            }
            catch
            {
                // Non-Unity environment (unit tests / CLI runner)
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SpawnUnityRunnerInternal()
        {
            if (Application.isPlaying)
            {
                var go = new GameObject("Memoria.Archipelago.Bootstrap");
                DontDestroyOnLoad(go);
                Instance = go.AddComponent<APBootstrap>();
                Log("Attached APBootstrap MonoBehaviour to persistent GameObject.");
            }
        }

        /// <summary>
        /// Resolves GameDirectory, ManagedDirectory, ModDirectory, log path, and archipelago.ini path
        /// from the executing assembly location or working directory.
        /// </summary>
        public static void SetupPaths()
        {
            string baseDir = null;

            try
            {
                string asmLoc = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(asmLoc))
                {
                    string managedDir = Path.GetDirectoryName(asmLoc);
                    string ff9DataDir = Path.GetDirectoryName(managedDir);
                    string x64Dir = Path.GetDirectoryName(ff9DataDir);
                    string gameDir = Path.GetDirectoryName(x64Dir);
                    if (!string.IsNullOrEmpty(gameDir) && Directory.Exists(gameDir) &&
                        (File.Exists(Path.Combine(gameDir, "Memoria.ini")) || File.Exists(Path.Combine(gameDir, "FF9_Launcher.exe"))))
                    {
                        baseDir = gameDir;
                    }
                    else if (!string.IsNullOrEmpty(x64Dir) && Directory.Exists(x64Dir))
                    {
                        baseDir = x64Dir;
                    }
                }
            }
            catch
            {
            }

            if (string.IsNullOrEmpty(baseDir))
            {
                try
                {
                    string currentDir = Directory.GetCurrentDirectory();
                    if (!string.IsNullOrEmpty(currentDir))
                    {
                        if (File.Exists(Path.Combine(currentDir, "Memoria.ini")) || File.Exists(Path.Combine(currentDir, "archipelago.ini")))
                        {
                            baseDir = currentDir;
                        }
                        else if (File.Exists(Path.Combine(currentDir, "..\\Memoria.ini")) || File.Exists(Path.Combine(currentDir, "..\\archipelago.ini")))
                        {
                            baseDir = Path.GetFullPath(Path.Combine(currentDir, ".."));
                        }
                    }
                }
                catch
                {
                }
            }

            if (string.IsNullOrEmpty(baseDir))
            {
                try
                {
                    string appBase = AppDomain.CurrentDomain.BaseDirectory;
                    if (!string.IsNullOrEmpty(appBase))
                        baseDir = appBase;
                }
                catch
                {
                }
            }

            if (string.IsNullOrEmpty(baseDir))
                baseDir = ".";

            baseDir = Path.GetFullPath(baseDir);
            GameDirectory = baseDir;

            string managed64 = Path.Combine(baseDir, "x64\\FF9_Data\\Managed");
            ManagedDirectory = Directory.Exists(managed64)
                ? managed64
                : Path.Combine(baseDir, "FF9_Data\\Managed");

            ModDirectory = Path.Combine(baseDir, "Archipelago");
            if (!Directory.Exists(ModDirectory))
            {
                try { Directory.CreateDirectory(ModDirectory); } catch { }
            }

            LogsDirectory = Path.Combine(baseDir, "ap_logs");
            if (!Directory.Exists(LogsDirectory))
            {
                try { Directory.CreateDirectory(LogsDirectory); } catch { }
            }

            APLogger.SetDefaultPath(Path.Combine(LogsDirectory, "Archipelago.log"));
            ConfigFilePath = Path.Combine(baseDir, "archipelago.ini");
        }

        public static string SanitizeSeedForFilename(string seedName)
            => APLogger.SanitizeSeedForFilename(seedName);

        public static void ConfigureLogFileForTest(string logFilePath)
            => APLogger.ConfigureLogFileForTest(logFilePath);

        public static void SetSeedLogName(string seedName, string logDirectoryOverride = null)
            => APLogger.SetSeedLogName(seedName, logDirectoryOverride);

        public static void LoadConfiguration()
            => APConfig.Load(ConfigFilePath);

        public static void Log(string message)
            => APLogger.Log(message);

        private void OnGUI()
        {
            APReceiver.Instance.DrawGUI();
            APEntranceManager.DrawEraPromptGUI();
            APSaveManager.DrawTitleSyncBannerGUI();
        }

        private void OnDestroy()
        {
            Log("APBootstrap destroyed. Cleaning up hooks and disconnecting client...");
            APLocationInterceptor.Unhook();
            APClientManager.Instance.Disconnect();
        }
    }
}

namespace Doorstop
{
    /// <summary>
    /// Official entrypoint required by Unity Doorstop v3 and v4.
    /// Executes immediately upon Mono initialization before Unity scenes load.
    /// </summary>
    public static class Entrypoint
    {
        public static void Start()
        {
            try
            {
                Memoria.Archipelago.APBootstrap.SetupPaths();
                string gameDir = Memoria.Archipelago.APBootstrap.GameDirectory;
                string managedDir = Memoria.Archipelago.APBootstrap.ManagedDirectory;

                if (!string.IsNullOrEmpty(gameDir) && !string.IsNullOrEmpty(managedDir))
                {
                    Memoria.Archipelago.APAutoPatcher.EnsurePatched(gameDir, managedDir);
                }

                Memoria.Archipelago.APBootstrap.Initialize();
            }
            catch (Exception ex)
            {
                try
                {
                    string logsDir = Memoria.Archipelago.APBootstrap.LogsDirectory;
                    string errPath = !string.IsNullOrEmpty(logsDir)
                        ? Path.Combine(logsDir, "Archipelago_Doorstop_Error.log")
                        : "Archipelago_Doorstop_Error.log";
                    if (!string.IsNullOrEmpty(logsDir) && !Directory.Exists(logsDir))
                        Directory.CreateDirectory(logsDir);
                    File.AppendAllText(errPath, ex.ToString() + Environment.NewLine);
                }
                catch { }
            }
        }
    }
}
