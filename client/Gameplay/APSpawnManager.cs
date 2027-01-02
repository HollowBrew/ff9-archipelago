using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using Memoria.Data;
using Assets.Scripts.Common;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Coordinates the Open-World Disc 4 game lifecycle.
    /// Intercepts New Game initiation to bypass linear prologue/story sequences
    /// and spawn the player directly onto the Mist Continent on the World Map in Disc 4 state.
    /// </summary>
    public static class APSpawnManager
    {
        private static bool _isSpawnRequested = false;
        private static bool _hasSpawnedOnWorldMap = false;
        private static bool _forceResetSpawnOnWorldMap = false;
        private static int _spawnSettleFrames = 0;
        private static float _spawnSettleSeconds = 0f;
        private static float _spawnConsecutiveStableSeconds = 0f;
        private static int _startingLevel = 15;
        private static int _startingGil = 1500;
        private static bool _hasGrantedStartingChecks = false;
        private static bool _hasAppliedInitialLevel = false;
        private static uint _initialLevelAppliedExp = 0;
        private static bool _pendingStartingLevelSync = false;
        private static bool _hasAppliedInitialGil = false;
        private static uint _initialGilAppliedAmount = 0;
        private static bool _pendingStartingGilSync = false;
        private static Vector3 _resolvedSpawnVehicleAbsPos = Vector3.zero;
        private static bool _hasResolvedSpawnVehicleAbsPos = false;
        private static bool _ff9PlayUpdateLookupDone = false;
        private static MethodInfo _ff9PlayUpdateMethod = null;
        private static object[] _ff9PlayUpdateTemplateArgs = null;

        public static readonly long[] StartingInventoryLocationIds = new long[]
        {
            APLocationMapper.BaseLocationId + 1, // Starting Inventory - Potion
            APLocationMapper.BaseLocationId + 2, // Starting Inventory - Hi-Potion
            APLocationMapper.BaseLocationId + 3, // Starting Inventory - Phoenix Down
            APLocationMapper.BaseLocationId + 4, // Starting Inventory - Tent
            APLocationMapper.BaseLocationId + 5, // Starting Inventory - Moonstone
        };

        public static int StartingLevel
        {
            get { return _startingLevel; }
            set { _startingLevel = Math.Max(1, Math.Min(99, value)); }
        }

        public static int StartingGil
        {
            get { return _startingGil; }
            set { _startingGil = Math.Max(0, Math.Min(50000, value)); }
        }

        public static bool IsSpawnRequested
        {
            get { return _isSpawnRequested; }
            set { _isSpawnRequested = value; }
        }

        public static bool HasSpawnedOnWorldMap
        {
            get { return _hasSpawnedOnWorldMap; }
            set { _hasSpawnedOnWorldMap = value; }
        }

        /// <summary>
        /// Clears active spawn-settle state so an immediate airship World Map upgrade reload
        /// cannot keep fighting another World Map settle loop.
        /// </summary>
        public static void ResetSpawnSettleProgress()
        {
            _isSpawnRequested = false;
            _forceResetSpawnOnWorldMap = false;
            _spawnSettleFrames = 0;
            _spawnSettleSeconds = 0f;
            _spawnConsecutiveStableSeconds = 0f;
            _resolvedSpawnVehicleAbsPos = Vector3.zero;
            _hasResolvedSpawnVehicleAbsPos = false;
        }

        /// <summary>
        /// Called when the player clicks 'New Game' on the Title screen.
        /// Replaces the vanilla prologue with the Disc 4 Open-World setup.
        /// </summary>
        public static void OnNewGameClicked()
        {
            try
            {
                APBootstrap.Log("[APSpawnManager] New Game clicked! Initializing Disc 4 Open-World state...");

                // 1. Standard game state re-initialization
                FF9StateSystem.ReInitStateSystem();

                // Reset New Game tracking flags
                _hasGrantedStartingChecks = false;
                _hasAppliedInitialLevel = false;
                _initialLevelAppliedExp = 0;
                _pendingStartingLevelSync = false;
                _hasAppliedInitialGil = false;
                _initialGilAppliedAmount = 0;
                _pendingStartingGilSync = false;
                _forceResetSpawnOnWorldMap = false;
                _spawnSettleFrames = 0;
                _spawnSettleSeconds = 0f;
                _spawnConsecutiveStableSeconds = 0f;
                _resolvedSpawnVehicleAbsPos = Vector3.zero;
                _hasResolvedSpawnVehicleAbsPos = false;

                // 2. Initialize world event context and flags before scene load
                // Must be done before SetupDisc4State() so InitializeFlags() does not zero out our Disc 4 & Chocobo flags!
                SafeInitEventEngine();

                // 3. Setup Disc 4 Open-World environment (scenario counter 11090, starting inventory, Choco pre-awakening)
                SetupDisc4State();

                // Replay any session items received prior to clicking New Game (starting from index 0)
                APSaveManager.ReplayMissingItems();

                // 4. Mark spawn requested
                _isSpawnRequested = true;
                _hasSpawnedOnWorldMap = false;

                // 5. Notify world session constructor
                SafeFrameNewSession();

                // 6. Transition scene directly to WorldMap
                APBootstrap.Log("[APSpawnManager] Transitioning directly to 'WorldMap' scene...");
                SceneDirector.Replace("WorldMap", SceneTransition.FadeOutToBlack_FadeIn, true);
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APSpawnManager] Error in OnNewGameClicked: {ex}");
                // Fallback to normal scene transition if anything fails
                SceneDirector.Replace("FieldMap", SceneTransition.FadeOutToBlack_FadeIn, true);
            }
        }

        /// <summary>
        /// Configures the engine state to Disc 4 World Map with Level 1 solo Zidane.
        /// </summary>
        public static void SetupDisc4State()
        {
            try
            {
                SetWorldEngineDisc4();

                short initialWorldMap = (short)APEntranceManager.GetTargetWorldMapNo(9003);

                // Set World Map (9003 Blue Narciss, 9007 Hilda Garde 3, or 9008 Invincible)
                if (FF9StateSystem.Common != null && FF9StateSystem.Common.FF9 != null)
                {
                    FF9StateSystem.Common.FF9.wldMapNo = initialWorldMap;
                    FF9StateSystem.Common.FF9.fldMapNo = 0;
                    FF9StateSystem.Common.FF9.fldLocNo = 0;
                    FF9StateSystem.Common.FF9.wldLocNo = 68; // Gaia World Map location text ID
                }

                // Configure World Map system next state
                if (FF9StateSystem.World != null && FF9StateSystem.World.FF9World != null && FF9StateSystem.World.FF9World.map != null)
                {
                    FF9StateSystem.World.FF9World.map.nextMode = 3;
                    FF9StateSystem.World.FF9World.map.nextMapNo = initialWorldMap;
                }

                // Set Game Mode to World
                if (FF9StateSystem.Instance != null)
                {
                    FF9StateSystem.Instance.mode = 3; // EventEngine.modeWorld
                    FF9StateSystem.Instance.prevMode = 1; // EventEngine.modeField
                }

                // Initialize starting party: solo Zidane at configured StartingLevel (must run before SafeResetInventory so FF9Play_Init doesn't re-equip Moonstone)
                InitializeSoloZidane();

                // Reset inventory and items (clears vanilla consumables, unequips Moonstone, stocks 50 Gysahl Greens & 50 Dead Peppers)
                SafeResetInventory();

                // Reset save sync state, character recruitment roster, chocobo tier, and location checks
                APSaveManager.OnNewGame();
                APChocoboManager.ResetSessionState();
                APStellazzioManager.ResetSessionState();
                APCoffeeManager.ResetSessionState();

                // Pre-awaken Choco immediately so Gysahl Greens works as soon as Progressive Chocobo is received
                APChocoboManager.AwakenChoco();

                // Set Disc 4 scenario counter (11090, or 11100 for 9008 World_Invincible)
                SafeSetScenarioCounter(APEntranceManager.GetRestoredWorldScenarioCounter(11090, initialWorldMap));

                bool initialIsAirship = APEntranceManager.IsAirshipWorldMap(initialWorldMap);
                APEntranceManager.SetWorldVehiclePosition(
                    GetStartingZoneVehicleWorldAbsPos(GetStartingZone(), initialIsAirship),
                    isAirship: initialIsAirship);

                APBootstrap.Log("[APSpawnManager] Disc 4 Open-World state successfully configured.");
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APSpawnManager] Error in SetupDisc4State: {ex.Message}");
            }
        }

        public static void SafeSetScenarioCounter(int value)
        {
            try
            {
                SafeSetScenarioCounterInternal(value);
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APSpawnManager] SafeSetScenarioCounter note: {ex.Message}");
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void SafeSetScenarioCounterInternal(int value)
        {
            if (FF9StateSystem.EventState != null)
            {
                FF9StateSystem.EventState.ScenarioCounter = value;
                APBootstrap.Log($"[APSpawnManager] ScenarioCounter set to {value}.");
            }
        }

        public static void SafeInitEventEngine()
        {
            try
            {
                SafeInitEventEngineInternal();
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APSpawnManager] SafeInitEventEngine note: {ex.Message}");
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void SafeInitEventEngineInternal()
        {
            EventEngine ee = PersistenSingleton<EventEngine>.Instance;
            if (ee != null)
            {
                ee.InitializeFlags();
                ee.InitEvents(3);
            }

            if (FF9StateSystem.Settings != null)
            {
                FF9StateSystem.Settings.StartGameTime = Time.time;
            }
        }

        public static void SafeFrameNewSession()
        {
            try
            {
                SafeFrameNewSessionInternal();
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APSpawnManager] SafeFrameNewSession note: {ex.Message}");
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void SafeFrameNewSessionInternal()
        {
            ff9.w_frameNewSession();
        }

        private static void SetWorldEngineDisc4()
        {
            try
            {
                SetWorldEngineDisc4Internal();
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APSpawnManager] SetWorldEngineDisc4 note: {ex.Message}");
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void SetWorldEngineDisc4Internal()
        {
            ff9.w_frameScenePtr = 11090;
            ff9.w_frameDisc = 1;
            APEntranceManager.ApplyUnblockedWorldMapEnvironment();
        }

        /// <summary>
        /// Stocks the starting Chocobo consumables (50 Gysahl Greens and 50 Dead Peppers).
        /// </summary>
        public static void StockStartingChocoboConsumables(Action<int, int> addItem)
        {
            if (addItem == null)
                return;

            addItem(APChocoboManager.GysahlGreensItemId, APChocoboManager.StartingConsumableCount);
            addItem(APChocoboManager.DeadPepperItemId, APChocoboManager.StartingConsumableCount);
        }

        private static void SafeResetInventory()
        {
            try
            {
                SafeResetInventoryInternal();
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APSpawnManager] SafeResetInventory note: {ex.Message}");
            }
        }

        private static void SafeFF9PlayUpdate(PLAYER player)
        {
            if (player == null)
                return;

            if (!_ff9PlayUpdateLookupDone)
            {
                _ff9PlayUpdateLookupDone = true;
                Type t = typeof(ff9play);

                // 1. Memoria <= 2026-11-09: FF9Play_Update(PLAYER)
                MethodInfo oneArg = t.GetMethod("FF9Play_Update", BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(PLAYER) }, null);
                if (oneArg != null)
                {
                    _ff9PlayUpdateMethod = oneArg;
                    _ff9PlayUpdateTemplateArgs = new object[] { null };
                }
                else
                {
                    // 2. Memoria Canary 2026-12-12+: FF9Play_Update(PLAYER, bool isPreview = false)
                    MethodInfo twoArg = t.GetMethod("FF9Play_Update", BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(PLAYER), typeof(bool) }, null);
                    if (twoArg != null)
                    {
                        _ff9PlayUpdateMethod = twoArg;
                        _ff9PlayUpdateTemplateArgs = new object[] { null, false };
                    }
                    else
                    {
                        // 3. Generic fallback: any overload taking (PLAYER, optional...)
                        MethodInfo[] methods = t.GetMethods(BindingFlags.Public | BindingFlags.Static);
                        for (int i = 0; i < methods.Length; i++)
                        {
                            MethodInfo m = methods[i];
                            if (!string.Equals(m.Name, "FF9Play_Update", StringComparison.Ordinal))
                                continue;

                            ParameterInfo[] ps = m.GetParameters();
                            if (ps.Length < 1 || ps[0].ParameterType != typeof(PLAYER))
                                continue;

                            bool allRemainingOptional = true;
                            object[] args = new object[ps.Length];
                            for (int j = 1; j < ps.Length; j++)
                            {
                                if (!ps[j].IsOptional)
                                {
                                    allRemainingOptional = false;
                                    break;
                                }
                                object defVal = ps[j].DefaultValue;
                                if (defVal == null || defVal == DBNull.Value)
                                    args[j] = ps[j].ParameterType.IsValueType ? Activator.CreateInstance(ps[j].ParameterType) : null;
                                else
                                    args[j] = defVal;
                            }

                            if (allRemainingOptional)
                            {
                                _ff9PlayUpdateMethod = m;
                                _ff9PlayUpdateTemplateArgs = args;
                                break;
                            }
                        }
                    }
                }
            }

            if (_ff9PlayUpdateMethod == null || _ff9PlayUpdateTemplateArgs == null)
            {
                APBootstrap.Log("[APSpawnManager] Unequip Moonstone note: compatible ff9play.FF9Play_Update overload not found.");
                return;
            }

            object[] invokeArgs = new object[_ff9PlayUpdateTemplateArgs.Length];
            Array.Copy(_ff9PlayUpdateTemplateArgs, invokeArgs, _ff9PlayUpdateTemplateArgs.Length);
            invokeArgs[0] = player;
            _ff9PlayUpdateMethod.Invoke(null, invokeArgs);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SafeResetInventoryInternal()
        {
            ff9item.FF9Item_Init();

            // Clear vanilla starting consumables (Potion, Hi-Potion, Phoenix Down, Tent, etc.)
            FF9StateGlobal ff9Global = FF9StateSystem.Common?.FF9;
            if (ff9Global?.item != null)
            {
                ff9Global.item.Clear();
            }

            // Unequip Zidane's starting Moonstone accessory (leaving Dagger, Wrist, Leather Hat, Leather Shirt equipped)
            try
            {
                if (ff9Global?.player != null)
                {
                    PLAYER zidane = ff9Global.GetPlayer(CharacterId.Zidane);
                    if (zidane?.equip != null && zidane.equip[PLAYER.EQUIP_ACCESSORY] == RegularItem.Moonstone)
                    {
                        zidane.equip[PLAYER.EQUIP_ACCESSORY] = RegularItem.NoItem;
                        SafeFF9PlayUpdate(zidane);
                        APBootstrap.Log("[APSpawnManager] Unequipped Zidane's starting Moonstone accessory.");
                    }
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APSpawnManager] Unequip Moonstone note: {ex.Message}");
            }

            // Stock 50 Gysahl Greens and 50 Dead Peppers in starting inventory for free World Map Chocobo calling & digging
            try
            {
                APLocationInterceptor.IsInboundDelivery = true;
                StockStartingChocoboConsumables((id, count) => ff9item.FF9Item_Add_Generic(id, count));
                APBootstrap.Log("[APSpawnManager] Stocked starting inventory with 50 Gysahl Greens and 50 Dead Peppers.");
            }
            finally
            {
                APLocationInterceptor.IsInboundDelivery = false;
            }
        }

        /// <summary>
        /// Ensures only Zidane is in the party, set to Level 1 with starter Dagger and 500 gil.
        /// </summary>
        public static void InitializeSoloZidane()
        {
            try
            {
                InitializeSoloZidaneInternal();
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APSpawnManager] InitializeSoloZidane note: {ex.Message}");
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void InitializeSoloZidaneInternal()
        {
            // Initialize default character parameters and equipment
            ff9play.FF9Play_Init();

            FF9StateGlobal ff9Global = FF9StateSystem.Common?.FF9;
            if (ff9Global != null && ff9Global.player != null)
            {
                // Ensure Zidane is at configured StartingLevel (default 15)
                PLAYER zidane = ff9Global.GetPlayer(CharacterId.Zidane);
                if (zidane != null)
                {
                    ff9play.FF9Play_ChangeLevel(zidane, StartingLevel, true);
                    _initialLevelAppliedExp = zidane.exp;
                    _hasAppliedInitialLevel = true;
                }

                // Reset party slots: Slot 0 = Zidane, Slots 1-3 = None
                APPartyManager.SetPartyAuthoritative(0, CharacterId.Zidane);
                APPartyManager.SetPartyAuthoritative(1, CharacterId.NONE);
                APPartyManager.SetPartyAuthoritative(2, CharacterId.NONE);
                APPartyManager.SetPartyAuthoritative(3, CharacterId.NONE);
                APPartyManager.RecordPlayerParty(true);

                // Starting gil (configured via slot_data starting_gil, default 1500)
                if (ff9Global.party != null)
                {
                    uint initialGil = (uint)Math.Max(0, StartingGil);
                    ff9Global.party.gil = initialGil;
                    _initialGilAppliedAmount = initialGil;
                    _hasAppliedInitialGil = true;
                }
            }

            APBootstrap.Log($"[APSpawnManager] Starting party initialized: Solo Zidane Level {StartingLevel}, Gil {StartingGil}.");
        }

        /// <summary>
        /// Parses starting_level from Archipelago slot_data and queues a level sync if on a fresh New Game.
        /// </summary>
        public static void SyncStartingLevelFromSlotData(Dictionary<string, object> slotData)
        {
            if (slotData == null)
                return;

            try
            {
                if (slotData.TryGetValue("starting_level", out object rawLevel) && rawLevel != null)
                {
                    int parsed;
                    if (int.TryParse(rawLevel.ToString(), out parsed))
                    {
                        StartingLevel = parsed;
                        APBootstrap.Log($"[APSpawnManager] Synced StartingLevel={StartingLevel} from slot_data.");
                        if (_hasAppliedInitialLevel)
                        {
                            _pendingStartingLevelSync = true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APSpawnManager] SyncStartingLevelFromSlotData note: {ex.Message}");
            }
        }

        /// <summary>
        /// Parses starting_gil from Archipelago slot_data and queues a gil sync if on a fresh New Game.
        /// </summary>
        public static void SyncStartingGilFromSlotData(Dictionary<string, object> slotData)
        {
            if (slotData == null)
                return;

            try
            {
                if (slotData.TryGetValue("starting_gil", out object rawGil) && rawGil != null)
                {
                    int parsed;
                    if (int.TryParse(rawGil.ToString(), out parsed))
                    {
                        StartingGil = parsed;
                        APBootstrap.Log($"[APSpawnManager] Synced StartingGil={StartingGil} from slot_data.");
                        if (_hasAppliedInitialGil)
                        {
                            _pendingStartingGilSync = true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APSpawnManager] SyncStartingGilFromSlotData note: {ex.Message}");
            }
        }

        /// <summary>
        /// Prevents Starting Inventory checks or late starting_level / starting_gil sync from firing on loaded saves.
        /// </summary>
        public static void OnSaveLoaded()
        {
            _hasGrantedStartingChecks = true;
            _hasAppliedInitialLevel = false;
            _pendingStartingLevelSync = false;
            _hasAppliedInitialGil = false;
            _pendingStartingGilSync = false;
        }

        private static void TryApplyPendingStartingGil()
        {
            if (!_pendingStartingGilSync)
                return;

            _pendingStartingGilSync = false;
            try
            {
                TryApplyPendingStartingGilInternal();
            }
            catch
            {
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void TryApplyPendingStartingGilInternal()
        {
            if (!_hasAppliedInitialGil)
                return;

            PARTY_DATA party = FF9StateSystem.Common?.FF9?.party;
            if (party == null)
                return;

            uint targetGil = (uint)Math.Max(0, StartingGil);
            if (party.gil == _initialGilAppliedAmount && party.gil != targetGil)
            {
                party.gil = targetGil;
                _initialGilAppliedAmount = targetGil;
                APBootstrap.Log($"[APSpawnManager] Updated fresh New Game starting gil to {targetGil} from slot_data.");
            }
            else if (party.gil != _initialGilAppliedAmount)
            {
                // Player has already spent or earned gil; do not overwrite
                _hasAppliedInitialGil = false;
            }
        }

        private static void TryApplyPendingStartingLevel()
        {
            if (!_pendingStartingLevelSync)
                return;

            _pendingStartingLevelSync = false;
            try
            {
                TryApplyPendingStartingLevelInternal();
            }
            catch
            {
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void TryApplyPendingStartingLevelInternal()
        {
            if (!_hasAppliedInitialLevel)
                return;

            PLAYER zidane = FF9StateSystem.Common?.FF9?.GetPlayer(CharacterId.Zidane);
            if (zidane == null)
                return;

            if (zidane.exp == _initialLevelAppliedExp && zidane.level != StartingLevel)
            {
                ff9play.FF9Play_ChangeLevel(zidane, StartingLevel, true);
                _initialLevelAppliedExp = zidane.exp;
                APBootstrap.Log($"[APSpawnManager] Updated fresh New Game Zidane to StartingLevel={StartingLevel} from slot_data.");
            }
            else if (zidane.exp != _initialLevelAppliedExp)
            {
                // Player has already gained XP; do not overwrite level
                _hasAppliedInitialLevel = false;
            }
        }

        /// <summary>
        /// Called each frame loop from APBootstrap to verify and finalize world map spawning.
        /// </summary>
        public static void Update()
        {
            TryApplyPendingStartingLevel();
            TryApplyPendingStartingGil();

            if (!_isSpawnRequested)
                return;

            try
            {
                UpdateInternal();
            }
            catch
            {
            }
        }

        public static int GetStartingZone()
        {
            try
            {
                Dictionary<string, object> slotData = APClientManager.Instance?.SlotData;
                if (slotData != null && slotData.TryGetValue("starting_zone", out object rawZone) && rawZone != null)
                {
                    if (int.TryParse(rawZone.ToString(), out int zoneVal))
                    {
                        return Math.Max(0, Math.Min(4, zoneVal));
                    }
                }
            }
            catch
            {
            }
            return 0;
        }

        public static string GetStartingZoneName(int zone)
        {
            switch (zone)
            {
                case 1: return "Outer Continent";
                case 2: return "Forgotten Continent";
                case 3: return "Lost Continent";
                case 4: return "Salvage Archipelago";
                default: return "Mist Continent";
            }
        }

        public static Vector3 GetStartingZoneWorldAbsPos(int zone)
        {
            switch (zone)
            {
                case 1: return new Vector3(913.1f, 9.8f, -354.9f);   // Outside Conde Petie
                case 2: return new Vector3(408.5f, 3.0f, -799.5f);   // Outside Oeilvert
                case 3: return new Vector3(400.4f, 4.5f, -238.0f);   // Outside Esto Gaza
                case 4: return new Vector3(596.3f, 3.9f, -1137.9f);  // Outside Chocobo's Lagoon
                default: return new Vector3(945.1f, 3.9f, -992.8f);  // Outside Lindblum (Mist Continent)
            }
        }

        public static Vector3 GetStartingZoneVehicleWorldAbsPos(int zone)
        {
            return GetStartingZoneVehicleWorldAbsPos(zone, false);
        }

        public static Vector3 GetStartingZoneVehicleWorldAbsPos(int zone, bool isAirship)
        {
            if (isAirship)
            {
                switch (zone)
                {
                    case 1: return new Vector3(933.0f, 9.8f, -354.9f);   // Outer Continent: clear of Conde Petie spawn (913.1, 9.8, -354.9)
                    case 2: return new Vector3(428.5f, 3.0f, -799.5f);   // Forgotten Continent: clear of Oeilvert spawn (408.5, 3.0, -799.5)
                    case 3: return new Vector3(420.4f, 4.5f, -238.0f);   // Lost Continent: clear of Esto Gaza spawn (400.4, 4.5, -238.0)
                    case 4: return new Vector3(612.0f, 3.9f, -1132.0f);  // Salvage Archipelago: inland on Palmnel Island clear of spawn (596.3, 3.9, -1137.9)
                    default: return new Vector3(965.0f, 3.9f, -992.8f);  // Mist Continent: clear of Lindblum spawn (945.1, 3.9, -992.8)
                }
            }

            switch (zone)
            {
                case 1: return new Vector3(1064.0f, 0.0f, -363.5f);   // Outer Continent: Gegalrich Shores (exact F7 shoreline)
                case 2: return new Vector3(889.9f, -0.7f, -995.8f);   // Forgotten Continent: no boat shores (airship spawns beside Oeilvert via isAirship=true)
                case 3: return new Vector3(467.0f, -0.7f, -249.0f);   // Lost Continent: Qualemiera Shores ocean off Esto Gaza (past F7 sand edge 461.8, 0.1, -245.1)
                case 4: return new Vector3(620.4f, -0.7f, -1148.0f);  // Salvage Archipelago: Palmnel Island (south of F7 620.4, 0.2, -1142.8)
                default: return new Vector3(889.9f, -0.7f, -995.8f);  // Mist Continent: outside Lindblum cove
            }
        }

        private static void GrantStartingInventoryChecksOnce()
        {
            if (_hasGrantedStartingChecks)
                return;

            _hasGrantedStartingChecks = true;
            foreach (long locId in StartingInventoryLocationIds)
            {
                APLocationInterceptor.TriggerExplicitCheck(locId);
            }
        }

        /// <summary>
        /// Resets both the player and the parked ship/airship back to the configured starting_zone coordinates.
        /// Bound to F8 when on the World Map.
        /// </summary>
        public static void ResetWorldSpawnAndVehiclePositions()
        {
            try
            {
                ResetWorldSpawnAndVehiclePositionsInternal();
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APSpawnManager] ResetWorldSpawnAndVehiclePositions note: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ResetWorldSpawnAndVehiclePositionsInternal()
        {
            if (FF9StateSystem.Instance == null || FF9StateSystem.Instance.mode != 3)
                return;

            WMActor human = ff9.w_moveHumanPtr;
            if (human == null)
                return;

            if (ff9.w_moveCHRControl_No != 0)
            {
                try
                {
                    ff9.w_frameSetParameter(28, 0);
                    ff9.w_frameSetParameter(25, 0);
                }
                catch { }

                ff9.w_moveActorPtr = human;

                try
                {
                    ff9.w_frameSetParameter(1, 0);
                    ff9.w_cameraChange(0, 512);
                }
                catch { }

                ff9.w_moveCHRControl_No = 0;
                if (ff9.w_moveCHRControl != null && ff9.w_moveCHRControl.Length > 0)
                {
                    ff9.w_moveCHRControlPtr = ff9.w_moveCHRControl[0];
                }
                if (FF9StateSystem.EventState?.gEventGlobal != null && FF9StateSystem.EventState.gEventGlobal.Length > 190)
                {
                    FF9StateSystem.EventState.gEventGlobal[190] = 0;
                }

                if (human.transform != null)
                {
                    human.enabled = true;
                    if (!human.transform.gameObject.activeSelf)
                        human.transform.gameObject.SetActive(true);
                    if (human.transform.localScale.sqrMagnitude < 0.001f)
                        human.transform.localScale = Vector3.one;
                    foreach (Renderer r in human.transform.GetComponentsInChildren<Renderer>(true))
                        r.enabled = true;
                }
                if (human.originalActor != null)
                {
                    human.originalActor.flags |= 1;
                }
            }

            int startingZone = GetStartingZone();
            string zoneName = GetStartingZoneName(startingZone);
            int currentWldMap = FF9StateSystem.Common?.FF9 != null ? FF9StateSystem.Common.FF9.wldMapNo : 9003;
            bool isAirship = APEntranceManager.IsAirshipWorldMap(currentWldMap) || APEntranceManager.IsAirshipWorldMap(APEntranceManager.GetTargetWorldMapNo(currentWldMap));
            Vector3 absSpawnPos = GetStartingZoneWorldAbsPos(startingZone);

            APEntranceManager.CancelPendingWorldReturn();
            APEntranceManager.SnapAndWrapWorldActor(human, absSpawnPos);

            _resolvedSpawnVehicleAbsPos = Vector3.zero;
            _hasResolvedSpawnVehicleAbsPos = false;

            Vector3 absVehiclePos = GetStartingZoneVehicleWorldAbsPos(startingZone, isAirship);
            if (isAirship && APEntranceManager.TryFindWalkableAirshipSpawnPosOnWorldMap(absSpawnPos, out Vector3 walkableAirshipPos))
            {
                absVehiclePos = walkableAirshipPos;
                _resolvedSpawnVehicleAbsPos = walkableAirshipPos;
                _hasResolvedSpawnVehicleAbsPos = true;
            }

            APEntranceManager.SetWorldVehiclePosition(absVehiclePos, isAirship);
            human.isControllable = true;

            _forceResetSpawnOnWorldMap = true;
            _isSpawnRequested = true;
            _spawnSettleFrames = 0;
            _spawnSettleSeconds = 0f;
            _spawnConsecutiveStableSeconds = 0f;

            APBootstrap.Log($"[APSpawnManager] Reset player & vehicle to {zoneName} (player={absSpawnPos}, vehicle={absVehiclePos}).");
            APReceiver.Instance?.AddNotification($"Reset Spawn & Vehicle: {zoneName}", Color.cyan);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void UpdateInternal()
        {
            // Check if WorldMap is loaded and active
            if (FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 3)
            {
                WMActor human = ff9.w_moveHumanPtr;
                if (human != null && human.isControllable && ff9.world != null && ff9.world.FinishedLoadingBlocks && ff9.world.Blocks != null)
                {
                    int startingZone = GetStartingZone();
                    string zoneName = GetStartingZoneName(startingZone);
                    int currentWldMap = FF9StateSystem.Common?.FF9 != null ? FF9StateSystem.Common.FF9.wldMapNo : 9003;
                    bool isAirship = APEntranceManager.IsAirshipWorldMap(currentWldMap) || APEntranceManager.IsAirshipWorldMap(APEntranceManager.GetTargetWorldMapNo(currentWldMap));
                    Vector3 absSpawnPos = GetStartingZoneWorldAbsPos(startingZone);

                    if (startingZone != 0 || _forceResetSpawnOnWorldMap)
                    {
                        Vector3 preSetAbs = ff9.world.GetAbsolutePositionOf(human.pos);
                        float dx = preSetAbs.x - absSpawnPos.x;
                        float dz = preSetAbs.z - absSpawnPos.z;
                        bool preSetWithinTarget = (dx * dx + dz * dz) <= 64.0f;

                        bool userHasControl = false;
                        try
                        {
                            EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                            userHasControl = ee != null && ee.GetUserControl();
                        }
                        catch { }

                        APEntranceManager.CancelPendingWorldReturn();
                        APEntranceManager.SnapAndWrapWorldActor(human, absSpawnPos);

                        Vector3 absVehiclePos;
                        if (isAirship && _hasResolvedSpawnVehicleAbsPos)
                        {
                            absVehiclePos = _resolvedSpawnVehicleAbsPos;
                        }
                        else if (isAirship && APEntranceManager.TryFindWalkableAirshipSpawnPosOnWorldMap(absSpawnPos, out Vector3 walkableAirshipPos))
                        {
                            absVehiclePos = walkableAirshipPos;
                            _resolvedSpawnVehicleAbsPos = walkableAirshipPos;
                            _hasResolvedSpawnVehicleAbsPos = true;
                        }
                        else
                        {
                            absVehiclePos = GetStartingZoneVehicleWorldAbsPos(startingZone, isAirship);
                        }

                        APEntranceManager.SetWorldVehiclePosition(absVehiclePos, isAirship);
                        _spawnSettleFrames++;

                        if (!_hasSpawnedOnWorldMap)
                        {
                            _hasSpawnedOnWorldMap = true;
                            APBootstrap.Log($"[APSpawnManager] Player spawning on {zoneName} World Map at {human.pos} (target abs {absSpawnPos}).");
                            GrantStartingInventoryChecksOnce();
                            APReceiver.Instance.AddNotification($"Archipelago: {zoneName} (Disc 4)", Color.cyan);
                        }

                        if (APEntranceManager.ShouldReleaseWorldReturnSettle(
                            APEntranceManager.GetUnscaledDeltaTime(),
                            ref _spawnSettleSeconds,
                            ref _spawnConsecutiveStableSeconds,
                            preSetWithinTarget,
                            userHasControl))
                        {
                            _isSpawnRequested = false;
                            _forceResetSpawnOnWorldMap = false;
                            _resolvedSpawnVehicleAbsPos = Vector3.zero;
                            _hasResolvedSpawnVehicleAbsPos = false;
                            Vector3 finalAbs = ff9.world.GetAbsolutePositionOf(human.pos);
                            APBootstrap.Log($"[APSpawnManager] Settled {zoneName} World Map spawn after {_spawnSettleFrames} frames ({_spawnSettleSeconds:F2}s) at local {human.pos} (abs {finalAbs}).");
                        }
                        return;
                    }

                    Vector3 defaultVehiclePos = GetStartingZoneVehicleWorldAbsPos(startingZone, isAirship);
                    if (isAirship && _hasResolvedSpawnVehicleAbsPos)
                    {
                        defaultVehiclePos = _resolvedSpawnVehicleAbsPos;
                    }
                    else if (isAirship && APEntranceManager.TryFindWalkableAirshipSpawnPosOnWorldMap(absSpawnPos, out Vector3 walkableDefaultAirshipPos))
                    {
                        defaultVehiclePos = walkableDefaultAirshipPos;
                    }

                    _hasSpawnedOnWorldMap = true;
                    _isSpawnRequested = false;
                    _forceResetSpawnOnWorldMap = false;
                    _resolvedSpawnVehicleAbsPos = Vector3.zero;
                    _hasResolvedSpawnVehicleAbsPos = false;
                    APEntranceManager.SetWorldVehiclePosition(defaultVehiclePos, isAirship);

                    APBootstrap.Log($"[APSpawnManager] Player successfully spawned on {zoneName} World Map at {human.pos} (target abs {absSpawnPos}).");

                    // Trigger the 5 Starting Inventory Sphere 0 checks once per New Game save
                    GrantStartingInventoryChecksOnce();

                    // Show HUD banner welcome
                    APReceiver.Instance.AddNotification($"Archipelago: {zoneName} (Disc 4)", Color.cyan);
                }
            }
        }
    }
}
