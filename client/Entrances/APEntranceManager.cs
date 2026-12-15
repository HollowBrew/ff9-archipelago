using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using Assets.Scripts.Common;
using Color = UnityEngine.Color;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Key Item City and Dungeon Entrance Gating and Open-World Progression Coordinator.
    /// Split across partial files by subsystem (Gates, WorldDungeons, Vehicles, WorldReturn, MultiEra, StoryWorkarounds).
    /// </summary>
    public static partial class APEntranceManager
    {
        public static AlexandriaEra CurrentAlexandriaEra { get; set; } = AlexandriaEra.None;
        public static string ActiveEraTownName { get; set; } = null;
        public static string ActiveEraLabel { get; set; } = null;
        public static int ActiveEraScenarioCounter { get; set; } = 0;

        public static string PromptTownName { get; set; } = null;
        public static TownEraOption[] PromptEraOptions { get; set; } = null;

        public static bool IsEraPromptOpen
        {
            get { return !string.IsNullOrEmpty(PromptTownName) && PromptEraOptions != null && PromptEraOptions.Length > 0; }
            set
            {
                if (!value)
                {
                    PromptTownName = null;
                    PromptEraOptions = null;
                    APEraPromptUI.CloseNativeEraDialog();
                }
            }
        }

        public static readonly Vector3 DefaultWorldReturnAbsPos = new Vector3(1268.7f, 26.6f, -693.3f);
        private static Vector3 _savedWorldReturnAbsPos = DefaultWorldReturnAbsPos;
        private static bool _hasSavedWorldReturnPos = false;
        private static int _preFieldScenarioCounter = 11090;
        private static int _highestWorldScenarioCounter = 11090;
        private static int _preFieldWorldMapNo = 9003;
        private static int _preFieldTransport = 0;
        private static bool _returningToWorldMap = false;
        private static int _worldReturnSettleFrames = 0;
        private static string _lastExitedTownName = "World Map";
        private static int _savedDisc2TrenoScenarioCounter = 0;
        private static int _savedDisc3LindblumScenarioCounter = 0;
        private static bool _hasPendingAlexandriaTransition = false;
        private static int _pendingAlexandriaEraMap = 2450;
        private static int _pendingAlexandriaEraScenarioCounter = 11090;
        private static int _pendingEraFieldEntrance = 0;
        private static string _pendingEraTownName = null;
        private static string _pendingEraLabel = null;

        public static bool IsReturningToWorldMapPending => _returningToWorldMap;

        private static readonly Dictionary<int, GateInfo> _gateTable = new Dictionary<int, GateInfo>();
        private static readonly HashSet<string> _unlockedItems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly object _gateLock = new object();

        // Transition blocking state
        private static volatile bool _transitionBlocked = false;
        private static float _lastRejectionNoticeTime = -10f;
        private static int _clearFadeFrames = 0;

        // World-map custom/story dungeon constants & sessions
        public const int EvilForestStartMapNo = 201;
        public const int EvilForestStartScenarioCounter = 1900;
        public const string EvilForestPassItemName = "Evil Forest Pass";
        public const float EvilForestScriptTriggerMaxRadius = 40.0f;
        public const float CleyraScriptTriggerMaxRadius = 40.0f;
        public static readonly Vector3 DefaultEvilForestWorldAbsPos = new Vector3(1215.4f, 3.3f, -751.5f);
        private static bool _hasEvilForestTriggerCenter = false;
        private static Vector3 _evilForestTriggerCenter = DefaultEvilForestWorldAbsPos;

        public const int CleyraStartMapNo = 1000;
        public const int CleyraStartScenarioCounter = 4100;
        public const string CleyraPassItemName = "Wind Mirror";
        public const int CleyraWorldCellX = 28;
        public const int CleyraWorldCellY = 24;
        public const float CleyraWorldTriggerRadius = 10.0f;
        public static readonly Vector3 DefaultCleyraWorldAbsPos = new Vector3(904.5f, 6.2f, -774.1f);
        public static readonly Vector3 DefaultCleyraReturnAbsPos = new Vector3(924.0f, 3.3f, -774.0f);

        public const int DesertPalaceStartMapNo = 2203;
        public const int DesertPalaceStartScenarioCounter = 9820;
        public const int DesertPalaceGateMapNo = 2212;
        public const int DesertPalaceWorldCellX = 38;
        public const int DesertPalaceWorldCellY = 7;
        public static readonly Vector3 DefaultDesertPalaceWorldAbsPos = new Vector3(1221.5f, 2.4f, -249.0f);

        public const int EarthShrineStartMapNo = 2550;
        public const int EarthShrineStartScenarioCounter = 10660;
        public const int EarthShrineWorldCellX = 36;
        public const int EarthShrineWorldCellY = 11;
        public static readonly Vector3 DefaultEarthShrineWorldAbsPos = new Vector3(1150.2f, 3.5f, -355.6f);

        private static bool _mountGulugClearedInSession = false;
        private static readonly HashSet<int> _ipsenMirrorsCollected = new HashSet<int>();
        private static bool _alexandriaDisc2TimerManaged = false;
        private static bool _hillOfDespairPartySelectOpened = false;
        private static byte _hillOfDespairLastVar40 = 0;
        private static float _hillOfDespairVar40Since = -1f;
        public static readonly int[] MountGulugPrematureClearBoolIndices = new[]
        {
            3228, 3229, 3248, 3249, 3250, 3251, 3252, 3253, 3262, 3263
        };

        public const int FossilRooLaniDefeatedBoolIdx = 3243;
        private static bool _fossilRooLaniClearedInSession = false;

        public static readonly Vector3 DefaultEstoGazaWorldAbsPos = new Vector3(400.4f, 4.5f, -238.0f);

        public const int TerraStartMapNo = 2600;
        public const int TerraStartScenarioCounter = 10800;
        public const int ShimmeringIslandWorldCellX = 14;
        public const int ShimmeringIslandWorldCellY1 = 9;
        public const int ShimmeringIslandWorldCellY2 = 10;
        public static readonly Vector3 DefaultTerraWorldAbsPos = new Vector3(464.0f, 30.0f, -310.0f);

        public static readonly Vector3 MemoriaPortalWorldPos = new Vector3(767.9766f, 42.50781f, -320.3203f);
        private static bool _novaDragonClearedInSession = false;

        private static readonly WorldDungeonSession _evilForest = new WorldDungeonSession("Evil Forest", DefaultEvilForestWorldAbsPos);
        private static readonly WorldDungeonSession _cleyra = new WorldDungeonSession("Cleyra", DefaultCleyraWorldAbsPos, DefaultCleyraReturnAbsPos);
        private static readonly WorldDungeonSession _desertPalace = new WorldDungeonSession("Desert Palace", DefaultDesertPalaceWorldAbsPos);
        private static readonly WorldDungeonSession _earthShrine = new WorldDungeonSession("Earth Shrine", DefaultEarthShrineWorldAbsPos);
        private static readonly WorldDungeonSession _estoGaza = new WorldDungeonSession("Esto Gaza", DefaultEstoGazaWorldAbsPos, requireSavedPosOnReturn: false);
        private static readonly WorldDungeonSession _terra = new WorldDungeonSession("Terra", DefaultTerraWorldAbsPos, requireSavedPosOnReturn: false);
        private static readonly WorldDungeonSession _memoria = new WorldDungeonSession(
            "Memoria", MemoriaPortalWorldPos, defaultPreWorldMapNo: 9008, fallbackReturnOffset: new Vector3(24.0f, 0f, 0f));

        private static readonly WorldDungeonSession[] _dungeonSessions = new[]
        {
            _evilForest, _cleyra, _desertPalace, _earthShrine, _estoGaza, _terra, _memoria
        };

        internal static string GetActiveWorldDungeonPromptName()
        {
            if (_earthShrine.WasInWorldZone) return "Earth Shrine";
            if (_cleyra.WasInWorldZone) return "Cleyra";
            if (_desertPalace.WasInWorldZone) return "Desert Palace";
            if (_evilForest.WasInWorldZone) return "Evil Forest";
            if (_terra.WasInWorldZone) return "Shimmering Island (Terra)";
            return null;
        }

        static APEntranceManager()
        {
            InitializeGates();
        }

        public static int HighestWorldScenarioCounter => _highestWorldScenarioCounter;

        public static void ObserveWorldScenarioCounter(int scenarioCounter)
        {
            if (scenarioCounter >= 11090 && scenarioCounter < 30000 && scenarioCounter > _highestWorldScenarioCounter)
            {
                _highestWorldScenarioCounter = scenarioCounter;
            }
        }

        public static void ObserveCurrentEventScenarioCounter()
        {
            try
            {
                if (FF9StateSystem.EventState != null)
                {
                    ObserveWorldScenarioCounter(FF9StateSystem.EventState.ScenarioCounter);
                }
            }
            catch
            {
            }
        }

        public static void RestoreHighestWorldScenarioCounter(int scenarioCounter)
        {
            _highestWorldScenarioCounter = (scenarioCounter >= 11090 && scenarioCounter < 30000)
                ? scenarioCounter
                : 11090;
        }

        /// <summary>
        /// Populates the gate registry with all city and dungeon entrances across Gaia.
        /// </summary>
        public static void OnLoadedIntoFieldMap(int fldMapNo)
        {
            ObserveCurrentEventScenarioCounter();
            ClearAllDungeonSessionFlags();
            CancelPendingWorldReturn();
            APReceiver.SyncKupoNutInventoryForMap(fldMapNo);
            APReceiver.SyncLindblumPotionInventoryForCurrentMap();
            APReceiver.SyncAthleteQueenInventoryForMap(fldMapNo);
            APStellazzioManager.SyncOphiuchusInventory();
            APCoffeeManager.SyncCoffeeInventoryForMap(fldMapNo);

            if (IsDesertPalaceFieldMap(fldMapNo))
            {
                _desertPalace.SessionActive = true;
                APPartyManager.SwapLeaderForDesertPalace();
                APPartyManager.RefreshEnginePartyUID();
            }
            else if (IsEstoGazaOrGulugFieldMap(fldMapNo))
            {
                _estoGaza.SessionActive = true;
                _estoGaza.PreWorldMapNo = GetTargetWorldMapNo(_estoGaza.PreWorldMapNo);
            }
            else
            {
                int dungeonEntrySc = GetDungeonEntryScenarioCounter(fldMapNo);
                string dungeonName = GetStoryDungeonName(fldMapNo);
                if (dungeonEntrySc > 0 && dungeonEntrySc < 11090
                    && !string.IsNullOrEmpty(dungeonName)
                    && !IsEvilForestFieldMap(fldMapNo)
                    && !IsCleyraFieldMap(fldMapNo)
                    && !IsEarthShrineFieldMap(fldMapNo)
                    && !IsTerraFieldMap(fldMapNo)
                    && !IsMemoriaFieldMap(fldMapNo))
                {
                    ActiveEraTownName = dungeonName;
                    ActiveEraLabel = dungeonName;
                    ActiveEraScenarioCounter = dungeonEntrySc;
                }
            }

            if (fldMapNo == 2510)
            {
                TryAdvanceIpsenMuralIfReady();
            }

            if (fldMapNo == 2953)
            {
                APChocoboManager.PollWorldChestChecks();
            }

            if (fldMapNo == 1953 || fldMapNo == 2953)
            {
                APChocoboManager.PollDeadPepperChecks();
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void OnWorldMapInitialize()
        {
            try
            {
                if (FF9StateSystem.World != null && FF9StateSystem.World.IsBeeScene)
                    return;

                ClearOnFootWorldTrail();
                ClearActiveEraState();
                try { _memoria.LastTransitionTime = Time.unscaledTime; } catch { }

                bool appliedEnv = ApplyUnblockedWorldMapEnvironment();
                ff9.w_frameDisc = 1;

                if (FF9StateSystem.EventState != null)
                {
                    if (ApplyMognetCentralOpenFlags(FF9StateSystem.EventState.gEventGlobal))
                    {
                        APBootstrap.Log("[APEntranceManager] OnWorldMapInitialize opened Mognet Central mountain crack (Chocobo_MognetFound=1, VARL_GenBool_764=1, VARL_GenBool_1471=1).");
                    }

                    int currentCounter = FF9StateSystem.EventState.ScenarioCounter;
                    ObserveWorldScenarioCounter(currentCounter);
                    int worldMapNo = FF9StateSystem.Common?.FF9?.wldMapNo ?? 9003;
                    int targetCounter = ResolvePreservedWorldScenarioCounter(
                        currentCounter,
                        _preFieldScenarioCounter,
                        _highestWorldScenarioCounter,
                        worldMapNo);
                    ObserveWorldScenarioCounter(targetCounter);
                    if (FF9StateSystem.EventState.ScenarioCounter != targetCounter)
                    {
                        FF9StateSystem.EventState.ScenarioCounter = (short)targetCounter;
                        ff9.w_frameScenePtr = (ushort)targetCounter;
                        APBootstrap.Log($"[APEntranceManager] OnWorldMapInitialize restored Disc 4 ScenarioCounter={targetCounter} before WMWorld load.");
                    }
                }

                APReceiver.SyncKupoNutInventoryForMap(0);
                APReceiver.SyncLindblumPotionInventoryForMap(0, 0);
                APReceiver.SyncAthleteQueenInventoryForMap(0);
                APChocoboManager.SyncChocoboColorBeforeMapLoad();
                APStellazzioManager.SyncOphiuchusInventory();
                APCoffeeManager.SyncCoffeeInventoryForMap(0);

                if (appliedEnv)
                {
                    APBootstrap.Log("[APEntranceManager] OnWorldMapInitialize applied unblocked WorldDisc1 terrain + Effect Memoria override.");
                }
            }
            catch
            {
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        /// <summary>
        /// Clears all unlocked items and resets gate registry to defaults.
        /// </summary>
        public static void Reset()
        {
            lock (_gateLock)
            {
                _unlockedItems.Clear();
                _transitionBlocked = false;
                _lastRejectionNoticeTime = -10f;
                BypassGates = false;
                CurrentAlexandriaEra = AlexandriaEra.None;
                ActiveEraTownName = null;
                ActiveEraLabel = null;
                ActiveEraScenarioCounter = 0;
                IsEraPromptOpen = false;
                APEraPromptUI.CloseNativeWorldPrompt();
                _returningToWorldMap = false;
                _worldReturnSettleFrames = 0;
                _lastExitedTownName = "World Map";
                _savedDisc2TrenoScenarioCounter = 0;
                _savedDisc3LindblumScenarioCounter = 0;
                _hasSavedWorldReturnPos = false;
                _savedWorldReturnAbsPos = DefaultWorldReturnAbsPos;
                _preFieldScenarioCounter = 11090;
                _highestWorldScenarioCounter = 11090;
                _preFieldWorldMapNo = 9003;
                _preFieldTransport = 0;
                _hasPendingAlexandriaTransition = false;
                _pendingEraFieldEntrance = 0;
                _hasEvilForestTriggerCenter = false;
                _evilForestTriggerCenter = DefaultEvilForestWorldAbsPos;
                foreach (WorldDungeonSession session in _dungeonSessions)
                    session.Reset();

                _hiddenPlanePtr = null;
                _lastSyncedPlanePtr = null;
                _hasHiddenPlane = false;
                _trackedVehicleAbsPos = Vector3.zero;
                _hasTrackedVehicleAbsPos = false;
                _trackedVehicleWasAirship = false;
                _adoptNativeVehiclePosOnNextSync = false;
                _activeReturnSettleSeconds = 0f;
                _activeReturnStableSeconds = 0f;
                _postRestoreRemainingSeconds = 0f;
                _postRestoreNextLogSeconds = 0f;
                _postRestoreLoggedInitial = false;
                _postRestoreHasLastAbsPos = false;
                _postRestorePlayerWalked = false;
                _postRestoreResnapCount = 0;
                ClearOnFootWorldTrail();
                _progressiveAirshipCount = 0;
                _progressiveAlexandriaCount = 0;
                _progressiveLindblumCount = 0;
                _progressiveDaliCount = 0;
                _progressiveTrenoCount = 0;
                _progressiveBlackMageCount = 0;
                _mountGulugClearedInSession = false;
                _fossilRooLaniClearedInSession = false;
                _novaDragonClearedInSession = false;
            }
            InitializeGates();
        }

        private static void ClearActiveEraState()
        {
            CurrentAlexandriaEra = AlexandriaEra.None;
            ActiveEraTownName = null;
            ActiveEraLabel = null;
            ActiveEraScenarioCounter = 0;
        }

        public static int ResolveWorldMapExitForTest(int mapNo) => ResolveWorldMapExit(mapNo, "Test");

        public static void ClearAllDungeonSessionFlags()
        {
            foreach (WorldDungeonSession session in _dungeonSessions)
                session.SessionActive = false;

            _ipsenMirrorsCollected.Clear();
            _alexandriaDisc2TimerManaged = false;
            _hillOfDespairPartySelectOpened = false;
            _hillOfDespairLastVar40 = 0;
            _hillOfDespairVar40Since = -1f;
        }

        public static void DrawEraPromptGUI() => APEraPromptUI.Draw();

        private static int PrepareExitFieldToWorldState(string reason)
        {
            int sourceWorldMap = _preFieldWorldMapNo;
            int sourceScenario = _preFieldScenarioCounter;
            int sourceTransport = 0;
            bool isAerialReturn = false;
            WorldDungeonSession transportSession = null;
            int currentFldMap = 0;
            int currentTransport = 0;
            try
            {
                currentFldMap = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;
                byte[] evGlob = FF9StateSystem.EventState?.gEventGlobal;
                if (evGlob != null && evGlob.Length > 190)
                {
                    currentTransport = evGlob[190];
                }
            }
            catch { }

            if (IsEvilForestFieldMap(currentFldMap) || (_evilForest.SessionActive && currentFldMap == 0))
            {
                ClearAllDungeonSessionFlags();
                _evilForest.Returning = true;
                _evilForest.ReturnSettleFrames = 0;
                _returningToWorldMap = false;
                sourceWorldMap = _evilForest.PreWorldMapNo;
                sourceScenario = _evilForest.PreScenarioCounter;
            }
            else if (IsCleyraFieldMap(currentFldMap) || (_cleyra.SessionActive && currentFldMap == 0))
            {
                ClearAllDungeonSessionFlags();
                _cleyra.Returning = true;
                _cleyra.WasInWorldZone = true;
                _cleyra.ReturnSettleFrames = 0;
                _returningToWorldMap = false;
                sourceWorldMap = _cleyra.PreWorldMapNo;
                sourceScenario = _cleyra.PreScenarioCounter;
            }
            else if (IsDesertPalaceFieldMap(currentFldMap) || (_desertPalace.SessionActive && currentFldMap == 0))
            {
                APPartyManager.RestoreLeaderAfterDesertPalace();
                ClearAllDungeonSessionFlags();
                _desertPalace.Returning = true;
                _desertPalace.WasInWorldZone = true;
                _desertPalace.ReturnSettleFrames = 0;
                _returningToWorldMap = false;
                sourceWorldMap = _desertPalace.PreWorldMapNo;
                sourceScenario = _desertPalace.PreScenarioCounter;
            }
            else if (IsEarthShrineFieldMap(currentFldMap) || (_earthShrine.SessionActive && currentFldMap == 0))
            {
                ClearAllDungeonSessionFlags();
                _earthShrine.Returning = true;
                _earthShrine.ReturnSettleFrames = 0;
                _returningToWorldMap = false;
                sourceWorldMap = _earthShrine.PreWorldMapNo;
                sourceScenario = _earthShrine.PreScenarioCounter;
            }
            else if (IsEstoGazaOrGulugFieldMap(currentFldMap) || (_estoGaza.SessionActive && currentFldMap == 0))
            {
                ClearAllDungeonSessionFlags();
                _estoGaza.Returning = true;
                _estoGaza.ReturnSettleFrames = 0;
                _returningToWorldMap = false;
                sourceWorldMap = _estoGaza.PreWorldMapNo;
                sourceScenario = _estoGaza.PreScenarioCounter;
                sourceTransport = _estoGaza.PreTransport > 0 ? _estoGaza.PreTransport : currentTransport;
                transportSession = _estoGaza;
            }
            else if (IsTerraFieldMap(currentFldMap) || (_terra.SessionActive && currentFldMap == 0))
            {
                ClearAllDungeonSessionFlags();
                _terra.Returning = true;
                _terra.WasInWorldZone = true;
                _terra.ReturnSettleFrames = 0;
                _returningToWorldMap = false;
                isAerialReturn = true;
                sourceWorldMap = _terra.PreWorldMapNo;
                sourceScenario = _terra.PreScenarioCounter;
                sourceTransport = _terra.PreTransport;
                transportSession = _terra;
            }
            else if (IsMemoriaFieldMap(currentFldMap) || (_memoria.SessionActive && currentFldMap == 0))
            {
                ClearAllDungeonSessionFlags();
                _memoria.Returning = _memoria.HasSavedWorldPos;
                _memoria.ReturnSettleFrames = 0;
                _returningToWorldMap = false;
                isAerialReturn = true;
                sourceWorldMap = _memoria.PreWorldMapNo;
                sourceScenario = _memoria.PreScenarioCounter;
                sourceTransport = _memoria.PreTransport;
                transportSession = _memoria;
            }
            else
            {
                ClearAllDungeonSessionFlags();
                if (CurrentAlexandriaEra == AlexandriaEra.Disc1Kingdom || (currentFldMap >= 50 && currentFldMap <= 199))
                {
                    ResetAlexandriaDisc1ScenarioFlags(FF9StateSystem.EventState?.gEventGlobal);
                    APPartyManager.RestoreStagePlayCharacterPresets(force: true);
                }
                _returningToWorldMap = true;
                _worldReturnSettleFrames = 0;
                sourceTransport = _preFieldTransport;
            }
            if (!string.IsNullOrEmpty(ActiveEraTownName))
            {
                _lastExitedTownName = ActiveEraTownName;
            }
            _savedDisc2TrenoScenarioCounter = 0;
            _savedDisc3LindblumScenarioCounter = 0;
            CurrentAlexandriaEra = AlexandriaEra.None;
            ActiveEraTownName = null;
            ActiveEraLabel = null;
            ActiveEraScenarioCounter = 0;
            APReceiver.SyncLindblumPotionInventoryForMap(0, 0);
            APReceiver.SyncAthleteQueenInventoryForMap(0);
            APChocoboManager.SyncChocoboColorBeforeMapLoad();
            APCoffeeManager.PollMorridTurnIn();
            APCoffeeManager.SyncCoffeeInventoryForMap(0);

            int targetWorldMap = GetTargetWorldMapNo(sourceWorldMap);
            int currentCounter = 0;
            try
            {
                if (FF9StateSystem.EventState != null)
                {
                    currentCounter = FF9StateSystem.EventState.ScenarioCounter;
                    ObserveWorldScenarioCounter(currentCounter);
                }
            }
            catch { }
            int restoredCounter = ResolvePreservedWorldScenarioCounter(
                currentCounter,
                sourceScenario,
                _highestWorldScenarioCounter,
                targetWorldMap);
            ObserveWorldScenarioCounter(restoredCounter);
            int restoredTransport = isAerialReturn
                ? ResolveAerialDungeonReturnTransport(sourceTransport, currentTransport, targetWorldMap)
                : ResolveRestoredWorldTransport(sourceTransport, targetWorldMap);
            if (transportSession != null)
            {
                transportSession.PreTransport = restoredTransport;
            }

            if (FF9StateSystem.EventState != null)
            {
                FF9StateSystem.EventState.ScenarioCounter = (short)restoredCounter;
                if (FF9StateSystem.EventState.gEventGlobal != null && FF9StateSystem.EventState.gEventGlobal.Length > 190)
                {
                    FF9StateSystem.EventState.gEventGlobal[190] = (byte)restoredTransport;
                }
            }
            ff9.w_frameScenePtr = (ushort)restoredCounter;

            if (FF9StateSystem.Common?.FF9 != null)
            {
                FF9StateSystem.Common.FF9.wldMapNo = (short)targetWorldMap;
            }
            if (FF9StateSystem.Field?.FF9Field?.loc?.map != null)
            {
                FF9StateSystem.Field.FF9Field.loc.map.nextMapNo = (short)targetWorldMap;
                FF9StateSystem.Field.FF9Field.loc.map.nextMode = 3;
            }
            if (FF9StateSystem.World?.FF9World?.map != null)
            {
                FF9StateSystem.World.FF9World.map.nextMapNo = (short)targetWorldMap;
                FF9StateSystem.World.FF9World.map.nextMode = 1;
            }

            APBootstrap.Log($"[APEntranceManager] {reason} -> Returning to Gaia World Map {targetWorldMap} (ScenarioCounter={restoredCounter}).");
            return targetWorldMap;
        }
        public static void TriggerExitFieldToWorld()
        {
            try
            {
                string town = !string.IsNullOrEmpty(ActiveEraTownName) ? ActiveEraTownName : "Alexandria";
                PrepareExitFieldToWorldState($"Exiting {town}");
                SceneDirector.Replace("WorldMap", SceneTransition.FadeOutToBlack_FadeIn, true);
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APEntranceManager] Error exiting multi-era town to World Map: {ex.Message}");
            }
        }
    }
}
