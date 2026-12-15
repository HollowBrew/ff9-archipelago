using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using Assets.Scripts.Common;
using Color = UnityEngine.Color;

namespace Memoria.Archipelago
{
    public static partial class APEntranceManager
    {
        private static int ResolveWorldMapExit(int mapNo, string callerName)
        {
            if (mapNo < 9000)
                return mapNo;

            int currentFldMap = 0;
            int currentTransport = 0;
            int currentSc = 0;
            try
            {
                currentFldMap = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;
                if (FF9StateSystem.EventState != null)
                {
                    currentSc = FF9StateSystem.EventState.ScenarioCounter;
                    ObserveWorldScenarioCounter(currentSc);
                }
                byte[] evGlob = FF9StateSystem.EventState?.gEventGlobal;
                if (evGlob != null && evGlob.Length > 190)
                {
                    currentTransport = evGlob[190];
                }
            }
            catch { }

            if (_returningToWorldMap)
            {
                int returnMap = GetTargetWorldMapNo(_preFieldWorldMapNo);
                if (!string.IsNullOrEmpty(ActiveEraTownName))
                    _lastExitedTownName = ActiveEraTownName;
                ClearActiveEraState();
                try
                {
                    if (FF9StateSystem.EventState != null)
                    {
                        int preservedCounter = ResolvePreservedWorldScenarioCounter(
                            currentSc,
                            _preFieldScenarioCounter,
                            _highestWorldScenarioCounter,
                            returnMap);
                        ObserveWorldScenarioCounter(preservedCounter);
                        if (FF9StateSystem.EventState.ScenarioCounter != preservedCounter)
                        {
                            FF9StateSystem.EventState.ScenarioCounter = (short)preservedCounter;
                            ff9.w_frameScenePtr = (ushort)preservedCounter;
                        }
                    }
                }
                catch { }
                APBootstrap.Log($"[APEntranceManager] {callerName} preserving pre-configured return to World Map {returnMap}.");
                return returnMap;
            }

            if (_estoGaza.Returning)
            {
                int returnMap = GetTargetWorldMapNo(_estoGaza.PreWorldMapNo);
                APBootstrap.Log($"[APEntranceManager] {callerName} preserving pre-configured Esto Gaza return to World Map {returnMap}.");
                return returnMap;
            }

            if (IsEvilForestFieldMap(currentFldMap) || (_evilForest.SessionActive && currentFldMap == 0))
            {
                mapNo = GetTargetWorldMapNo(_evilForest.PreWorldMapNo);
                ClearAllDungeonSessionFlags();
                _evilForest.Returning = true;
                _evilForest.ReturnSettleFrames = 0;
                _returningToWorldMap = false;
                _worldReturnSettleFrames = 0;
                _lastExitedTownName = "World Map";
                _savedDisc2TrenoScenarioCounter = 0;
                CurrentAlexandriaEra = AlexandriaEra.None;
                ActiveEraTownName = null; 
                ActiveEraScenarioCounter = 0;
                int restoredCounter = ResolvePreservedWorldScenarioCounter(currentSc, _evilForest.PreScenarioCounter, _highestWorldScenarioCounter, mapNo);
                if (FF9StateSystem.EventState != null)
                {
                    FF9StateSystem.EventState.ScenarioCounter = (short)restoredCounter;
                    ff9.w_frameScenePtr = (ushort)restoredCounter;
                    if (FF9StateSystem.EventState.gEventGlobal != null && FF9StateSystem.EventState.gEventGlobal.Length > 190)
                    {
                        FF9StateSystem.EventState.gEventGlobal[190] = 0;
                    }
                }
                APBootstrap.Log($"[APEntranceManager] {callerName} exiting Evil Forest (fromMap={currentFldMap}) -> World Map {mapNo} (ScenarioCounter={restoredCounter}).");
                return mapNo;
            }

            if (IsCleyraFieldMap(currentFldMap) || (_cleyra.SessionActive && currentFldMap == 0))
            {
                mapNo = GetTargetWorldMapNo(_cleyra.PreWorldMapNo);
                ClearAllDungeonSessionFlags();
                _cleyra.Returning = true;
                _cleyra.WasInWorldZone = true;
                _cleyra.ReturnSettleFrames = 0;
                _returningToWorldMap = false;
                _worldReturnSettleFrames = 0;
                _lastExitedTownName = "World Map";
                _savedDisc2TrenoScenarioCounter = 0;
                CurrentAlexandriaEra = AlexandriaEra.None;
                ActiveEraTownName = null;
                ActiveEraLabel = null;
                ActiveEraScenarioCounter = 0;
                int restoredCounter = ResolvePreservedWorldScenarioCounter(currentSc, _cleyra.PreScenarioCounter, _highestWorldScenarioCounter, mapNo);
                if (FF9StateSystem.EventState != null)
                {
                    FF9StateSystem.EventState.ScenarioCounter = (short)restoredCounter;
                    ff9.w_frameScenePtr = (ushort)restoredCounter;
                    if (FF9StateSystem.EventState.gEventGlobal != null && FF9StateSystem.EventState.gEventGlobal.Length > 190)
                    {
                        FF9StateSystem.EventState.gEventGlobal[190] = 0;
                    }
                }
                APBootstrap.Log($"[APEntranceManager] {callerName} exiting Cleyra (fromMap={currentFldMap}) -> World Map {mapNo} (ScenarioCounter={restoredCounter}).");
                return mapNo;
            }

            if (IsDesertPalaceFieldMap(currentFldMap) || (_desertPalace.SessionActive && currentFldMap == 0))
            {
                APPartyManager.RestoreLeaderAfterDesertPalace();
                mapNo = GetTargetWorldMapNo(_desertPalace.PreWorldMapNo);
                ClearAllDungeonSessionFlags();
                _desertPalace.Returning = true;
                _desertPalace.WasInWorldZone = true;
                _desertPalace.ReturnSettleFrames = 0;
                _returningToWorldMap = false;
                _worldReturnSettleFrames = 0;
                _lastExitedTownName = "World Map";
                _savedDisc2TrenoScenarioCounter = 0;
                CurrentAlexandriaEra = AlexandriaEra.None;
                ActiveEraTownName = null;
                ActiveEraLabel = null;
                ActiveEraScenarioCounter = 0;
                int restoredCounter = ResolvePreservedWorldScenarioCounter(currentSc, _desertPalace.PreScenarioCounter, _highestWorldScenarioCounter, mapNo);
                if (FF9StateSystem.EventState != null)
                {
                    FF9StateSystem.EventState.ScenarioCounter = (short)restoredCounter;
                    ff9.w_frameScenePtr = (ushort)restoredCounter;
                    if (FF9StateSystem.EventState.gEventGlobal != null && FF9StateSystem.EventState.gEventGlobal.Length > 190)
                    {
                        FF9StateSystem.EventState.gEventGlobal[190] = 0;
                    }
                }
                APBootstrap.Log($"[APEntranceManager] {callerName} exiting Desert Palace (fromMap={currentFldMap}) -> World Map {mapNo} (ScenarioCounter={restoredCounter}).");
                return mapNo;
            }

            if (IsEarthShrineFieldMap(currentFldMap) || (_earthShrine.SessionActive && currentFldMap == 0))
            {
                mapNo = GetTargetWorldMapNo(_earthShrine.PreWorldMapNo);
                ClearAllDungeonSessionFlags();
                _earthShrine.Returning = true;
                _earthShrine.ReturnSettleFrames = 0;
                _returningToWorldMap = false;
                _worldReturnSettleFrames = 0;
                _lastExitedTownName = "World Map";
                _savedDisc2TrenoScenarioCounter = 0;
                CurrentAlexandriaEra = AlexandriaEra.None;
                ActiveEraTownName = null;
                ActiveEraLabel = null;
                ActiveEraScenarioCounter = 0;
                int restoredCounter = ResolvePreservedWorldScenarioCounter(currentSc, _earthShrine.PreScenarioCounter, _highestWorldScenarioCounter, mapNo);
                if (FF9StateSystem.EventState != null)
                {
                    FF9StateSystem.EventState.ScenarioCounter = (short)restoredCounter;
                    ff9.w_frameScenePtr = (ushort)restoredCounter;
                    if (FF9StateSystem.EventState.gEventGlobal != null && FF9StateSystem.EventState.gEventGlobal.Length > 190)
                    {
                        FF9StateSystem.EventState.gEventGlobal[190] = 0;
                    }
                }
                APBootstrap.Log($"[APEntranceManager] {callerName} exiting Earth Shrine (fromMap={currentFldMap}) -> World Map {mapNo} (ScenarioCounter={restoredCounter}).");
                return mapNo;
            }

            if (IsEstoGazaOrGulugFieldMap(currentFldMap) || (_estoGaza.SessionActive && currentFldMap == 0))
            {
                mapNo = GetTargetWorldMapNo(_estoGaza.PreWorldMapNo);
                ClearAllDungeonSessionFlags();
                _estoGaza.Returning = true;
                _estoGaza.ReturnSettleFrames = 0;
                _returningToWorldMap = false;
                _worldReturnSettleFrames = 0;
                _lastExitedTownName = "World Map";
                _savedDisc2TrenoScenarioCounter = 0;
                CurrentAlexandriaEra = AlexandriaEra.None;
                ActiveEraTownName = null;
                ActiveEraLabel = null;
                ActiveEraScenarioCounter = 0;
                int restoredCounter = ResolvePreservedWorldScenarioCounter(currentSc, _estoGaza.PreScenarioCounter, _highestWorldScenarioCounter, mapNo);
                int restoredTransport = ResolveRestoredWorldTransport(_estoGaza.PreTransport > 0 ? _estoGaza.PreTransport : currentTransport, mapNo);
                _estoGaza.PreTransport = restoredTransport;
                if (FF9StateSystem.EventState != null)
                {
                    FF9StateSystem.EventState.ScenarioCounter = (short)restoredCounter;
                    ff9.w_frameScenePtr = (ushort)restoredCounter;
                    if (FF9StateSystem.EventState.gEventGlobal != null && FF9StateSystem.EventState.gEventGlobal.Length > 190)
                    {
                        FF9StateSystem.EventState.gEventGlobal[190] = (byte)restoredTransport;
                    }
                }
                APBootstrap.Log($"[APEntranceManager] {callerName} exiting Esto Gaza / Mount Gulug (fromMap={currentFldMap}) -> World Map {mapNo} (ScenarioCounter={restoredCounter}, transport={restoredTransport}).");
                return mapNo;
            }

            if (IsTerraFieldMap(currentFldMap) || (_terra.SessionActive && currentFldMap == 0))
            {
                mapNo = GetTargetWorldMapNo(_terra.PreWorldMapNo);
                ClearAllDungeonSessionFlags();
                _terra.Returning = true;
                _terra.WasInWorldZone = true;
                _terra.ReturnSettleFrames = 0;
                _returningToWorldMap = false;
                _worldReturnSettleFrames = 0;
                _lastExitedTownName = "World Map";
                _savedDisc2TrenoScenarioCounter = 0;
                CurrentAlexandriaEra = AlexandriaEra.None;
                ActiveEraTownName = null;
                ActiveEraLabel = null;
                ActiveEraScenarioCounter = 0;
                int restoredCounter = ResolvePreservedWorldScenarioCounter(currentSc, _terra.PreScenarioCounter, _highestWorldScenarioCounter, mapNo);
                int restoredTransport = ResolveAerialDungeonReturnTransport(_terra.PreTransport, currentTransport, mapNo);
                _terra.PreTransport = restoredTransport;
                if (FF9StateSystem.EventState != null)
                {
                    FF9StateSystem.EventState.ScenarioCounter = (short)restoredCounter;
                    ff9.w_frameScenePtr = (ushort)restoredCounter;
                    if (FF9StateSystem.EventState.gEventGlobal != null && FF9StateSystem.EventState.gEventGlobal.Length > 190)
                    {
                        FF9StateSystem.EventState.gEventGlobal[190] = (byte)restoredTransport;
                    }
                }
                APBootstrap.Log($"[APEntranceManager] {callerName} exiting Terra (fromMap={currentFldMap}) -> World Map {mapNo} (ScenarioCounter={restoredCounter}, transport={restoredTransport}).");
                return mapNo;
            }

            if (IsMemoriaFieldMap(currentFldMap) || (_memoria.SessionActive && currentFldMap == 0))
            {
                mapNo = GetTargetWorldMapNo(_memoria.PreWorldMapNo);
                ClearAllDungeonSessionFlags();
                _memoria.Returning = _memoria.HasSavedWorldPos;
                _memoria.ReturnSettleFrames = 0;
                _returningToWorldMap = false;
                _worldReturnSettleFrames = 0;
                _lastExitedTownName = "World Map";
                _savedDisc2TrenoScenarioCounter = 0;
                CurrentAlexandriaEra = AlexandriaEra.None;
                ActiveEraTownName = null;
                ActiveEraLabel = null;
                ActiveEraScenarioCounter = 0;
                int restoredCounter = ResolvePreservedWorldScenarioCounter(currentSc, _memoria.PreScenarioCounter, _highestWorldScenarioCounter, mapNo);
                ObserveWorldScenarioCounter(restoredCounter);
                int restoredTransport = ResolveAerialDungeonReturnTransport(_memoria.PreTransport, currentTransport, mapNo);
                _memoria.PreTransport = restoredTransport;
                if (FF9StateSystem.EventState != null)
                {
                    FF9StateSystem.EventState.ScenarioCounter = (short)restoredCounter;
                    ff9.w_frameScenePtr = (ushort)restoredCounter;
                    if (FF9StateSystem.EventState.gEventGlobal != null && FF9StateSystem.EventState.gEventGlobal.Length > 190)
                    {
                        FF9StateSystem.EventState.gEventGlobal[190] = (byte)restoredTransport;
                    }
                }
                APBootstrap.Log($"[APEntranceManager] {callerName} exiting Memoria (fromMap={currentFldMap}) -> World Map {mapNo} (ScenarioCounter={restoredCounter}, transport={restoredTransport}).");
                return mapNo;
            }

            bool exitingAlexandriaDisc1 = CurrentAlexandriaEra == AlexandriaEra.Disc1Kingdom
                || (currentFldMap >= 50 && currentFldMap <= 199);
            ClearAllDungeonSessionFlags();
            if (exitingAlexandriaDisc1 && FF9StateSystem.EventState != null)
            {
                ResetAlexandriaDisc1ScenarioFlags(FF9StateSystem.EventState.gEventGlobal);
                APPartyManager.RestoreStagePlayCharacterPresets(force: true);
            }

            if (mapNo == 9012)
            {
                _returningToWorldMap = false;
                _worldReturnSettleFrames = 0;
                APBootstrap.Log($"[APEntranceManager] {callerName} preserving World Map 9012 (Quan's Dwelling Chocobo Dive) fromMap={currentFldMap}.");
                return 9012;
            }

            if (ShouldUseNativeWorldExitPosition(currentFldMap, mapNo))
            {
                mapNo = GetTargetWorldMapNo(9003);
                _returningToWorldMap = false;
                _worldReturnSettleFrames = 0;
                _savedDisc2TrenoScenarioCounter = 0;
                CurrentAlexandriaEra = AlexandriaEra.None;
                ActiveEraTownName = null;
                ActiveEraLabel = null;
                ActiveEraScenarioCounter = 0;
                int restoredCounter = ResolvePreservedWorldScenarioCounter(currentSc, _preFieldScenarioCounter, _highestWorldScenarioCounter, mapNo);
                ObserveWorldScenarioCounter(restoredCounter);
                if (FF9StateSystem.EventState != null)
                {
                    FF9StateSystem.EventState.ScenarioCounter = (short)restoredCounter;
                    ff9.w_frameScenePtr = (ushort)restoredCounter;
                    if (FF9StateSystem.EventState.gEventGlobal != null && FF9StateSystem.EventState.gEventGlobal.Length > 190)
                    {
                        FF9StateSystem.EventState.gEventGlobal[190] = 0;
                    }
                }
                APBootstrap.Log($"[APEntranceManager] {callerName} exiting far-side dungeon exit (fromMap={currentFldMap}) -> World Map {mapNo} at native exit coords (ScenarioCounter={restoredCounter}).");
                return mapNo;
            }

            if (mapNo == 9008 && ShouldKeepWorld9008(currentFldMap, currentTransport))
            {
                _returningToWorldMap = false;
                _worldReturnSettleFrames = 0;
                CurrentAlexandriaEra = AlexandriaEra.None;
                ActiveEraTownName = null;
                ActiveEraLabel = null;
                ActiveEraScenarioCounter = 0;
                APBootstrap.Log($"[APEntranceManager] {callerName} keeping World Map 9008 (Invincible) for fromMap={currentFldMap}, transport={currentTransport}.");
            }
            else
            {
                bool fromMultiEraTown = (mapNo == 9008)
                    ? (ShouldReturnOutsideAlexandria(currentFldMap, CurrentAlexandriaEra) || !string.IsNullOrEmpty(ActiveEraTownName))
                    : (CurrentAlexandriaEra != AlexandriaEra.None || !string.IsNullOrEmpty(ActiveEraTownName));

                if (mapNo == 9008 || fromMultiEraTown)
                {
                    if (!string.IsNullOrEmpty(ActiveEraTownName))
                        _lastExitedTownName = ActiveEraTownName;
                    _returningToWorldMap = fromMultiEraTown;
                    _worldReturnSettleFrames = 0;
                    CurrentAlexandriaEra = AlexandriaEra.None;
                    ActiveEraTownName = null;
                    ActiveEraLabel = null;
                    ActiveEraScenarioCounter = 0;
                }

                int resolvedMap = ResolveWorldMapExitTarget(mapNo, currentFldMap, currentTransport);
                if (resolvedMap != mapNo)
                {
                    APBootstrap.Log($"[APEntranceManager] {callerName} remapping World Map {mapNo} -> {resolvedMap} (fromMap={currentFldMap}, transport={currentTransport}, returningFromMultiEra={fromMultiEraTown}).");
                    mapNo = resolvedMap;
                }
            }

            try
            {
                if (FF9StateSystem.EventState != null)
                {
                    int currentCounter = FF9StateSystem.EventState.ScenarioCounter;
                    ObserveWorldScenarioCounter(currentCounter);
                    int restored = ResolvePreservedWorldScenarioCounter(
                        currentCounter,
                        _preFieldScenarioCounter,
                        _highestWorldScenarioCounter,
                        mapNo);
                    ObserveWorldScenarioCounter(restored);
                    if (currentCounter != restored)
                    {
                        FF9StateSystem.EventState.ScenarioCounter = (short)restored;
                        ff9.w_frameScenePtr = (ushort)restored;
                        APBootstrap.Log($"[APEntranceManager] {callerName} restored ScenarioCounter={restored} for World Map {mapNo}.");
                    }

                    if (FF9StateSystem.EventState.gEventGlobal != null && FF9StateSystem.EventState.gEventGlobal.Length > 190)
                    {
                        int sourceTransport = _returningToWorldMap ? _preFieldTransport : currentTransport;
                        int restoredTransport = ResolveRestoredWorldTransport(sourceTransport, mapNo);
                        if (FF9StateSystem.EventState.gEventGlobal[190] != (byte)restoredTransport)
                        {
                            FF9StateSystem.EventState.gEventGlobal[190] = (byte)restoredTransport;
                            APBootstrap.Log($"[APEntranceManager] {callerName} updated World_CurrentTransport {currentTransport} -> {restoredTransport} for World Map {mapNo}.");
                        }
                    }
                }
            }
            catch { }

            return mapNo;
        }

        /// <summary>
        /// Opens the Mognet Central mountain crack on Cazedil Plains so players can walk directly into
        /// Map 3100 on foot without requiring a Dead Pepper:
        /// - gEventGlobal[101] |= 0x80 (Chocobo_MognetFound = 1; WorldPlace.MognetCentral alternate form)
        /// - gEventGlobal[95]  |= 0x10 (VARL_GenBool_764 = 1; world map crack visual)
        /// - gEventGlobal[183] |= 0x80 (VARL_GenBool_1471 = 1; skips Dead Pepper prompt in Main_x33_y3_T1)
        /// </summary>
        public static int FilterServiceEventsResult(int result)
        {
            if (result == 4 || result == 5)
            {
                try
                {
                    if (FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 1)
                    {
                        FF9StateFieldMap map = FF9StateSystem.Field?.FF9Field?.loc?.map;
                        int currentFldMap = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;
                        if (map != null)
                        {
                            int storyRedirect = ResolveFieldStoryWarpRedirect(currentFldMap, map.nextMapNo);
                            if (storyRedirect != map.nextMapNo)
                            {
                                APBootstrap.Log($"[APEntranceManager] FilterServiceEventsResult redirecting post-boss warp {currentFldMap} -> {map.nextMapNo} to Map {storyRedirect}.");
                                if (currentFldMap == 813 && storyRedirect == 810 && FF9StateSystem.EventState != null && FF9StateSystem.EventState.ScenarioCounter < 4210)
                                {
                                    FF9StateSystem.EventState.ScenarioCounter = 4210;
                                }
                                map.nextMapNo = (short)storyRedirect;
                            }

                            int? gulugEntranceOverride;
                            int gulugRedirect = ResolveMountGulugSafeTransition(currentFldMap, map.nextMapNo, _mountGulugClearedInSession, out gulugEntranceOverride);
                            if (gulugRedirect != map.nextMapNo)
                            {
                                APBootstrap.Log($"[APEntranceManager] FilterServiceEventsResult redirecting Mount Gulug transition {currentFldMap} -> {map.nextMapNo} to Map {gulugRedirect} (entrance={gulugEntranceOverride}).");
                                if (gulugEntranceOverride.HasValue)
                                {
                                    WriteCurrentFieldEntrance(gulugEntranceOverride.Value);
                                }
                                map.nextMapNo = (short)gulugRedirect;
                            }

                            int trenoMonsterRedirect = ResolveTrenoMonsterDoorTransition(currentFldMap, map.nextMapNo, FF9StateSystem.EventState?.gEventGlobal);
                            if (trenoMonsterRedirect != map.nextMapNo)
                            {
                                APBootstrap.Log($"[APEntranceManager] FilterServiceEventsResult advancing Treno Weapon Shop monster room {currentFldMap} -> {map.nextMapNo} to Map {trenoMonsterRedirect}.");
                                map.nextMapNo = (short)trenoMonsterRedirect;
                            }

                            int currentSc = FF9StateSystem.EventState != null ? FF9StateSystem.EventState.ScenarioCounter : 0;
                            int stellaRedirect = ResolveQueenStellaRoomTransition(currentFldMap, map.nextMapNo, currentSc, ActiveEraTownName, ActiveEraScenarioCounter);
                            if (stellaRedirect != map.nextMapNo)
                            {
                                APBootstrap.Log($"[APEntranceManager] FilterServiceEventsResult routing Queen Stella transition {currentFldMap} -> {map.nextMapNo} to Map {stellaRedirect}.");
                                map.nextMapNo = (short)stellaRedirect;
                            }

                            int? cwEntranceOverride;
                            string missingCwReq;
                            int cwRedirect = ResolveCrystalWorldGateRedirect(currentFldMap, map.nextMapNo, out cwEntranceOverride, out missingCwReq);
                            if (cwRedirect != map.nextMapNo)
                            {
                                APBootstrap.Log($"[APEntranceManager] FilterServiceEventsResult blocked Crystal World transition {currentFldMap} -> {map.nextMapNo}. Missing '{missingCwReq}'.");
                                if (cwEntranceOverride.HasValue)
                                {
                                    WriteCurrentFieldEntrance(cwEntranceOverride.Value);
                                }
                                NotifyRejection(missingCwReq);
                                map.nextMapNo = (short)cwRedirect;
                            }

                            int? cpEntranceOverride;
                            string missingCpReq;
                            int cpRedirect = ResolveCondePetieBackDoorGateRedirect(currentFldMap, map.nextMapNo, out cpEntranceOverride, out missingCpReq);
                            if (cpRedirect != map.nextMapNo)
                            {
                                APBootstrap.Log($"[APEntranceManager] FilterServiceEventsResult blocked Conde Petie back door {currentFldMap} -> {map.nextMapNo}. Missing '{missingCpReq}'.");
                                if (cpEntranceOverride.HasValue)
                                {
                                    WriteCurrentFieldEntrance(cpEntranceOverride.Value);
                                }
                                NotifyRejection(missingCpReq);
                                map.nextMapNo = (short)cpRedirect;
                            }

                            if (FF9StateSystem.EventState != null)
                            {
                                int prevOeilvert = FF9StateSystem.EventState.ScenarioCounter;
                                int safeOeilvert = GetOeilvertSafeScenarioCounter(map.nextMapNo, prevOeilvert);
                                if (safeOeilvert != prevOeilvert)
                                {
                                    FF9StateSystem.EventState.ScenarioCounter = (short)safeOeilvert;
                                    APBootstrap.Log($"[APEntranceManager] FilterServiceEventsResult adjusted Oeilvert ScenarioCounter -> {safeOeilvert} for Map {map.nextMapNo}.");
                                    if (map.nextMapNo == 2258 && prevOeilvert < 9745 && safeOeilvert >= 9745)
                                    {
                                        APReceiver.Instance?.AddNotification("Oeilvert hologram ready (exit to Star Display for Ark)", Color.cyan);
                                    }
                                }

                                int prevDali = FF9StateSystem.EventState.ScenarioCounter;
                                int safeDali = GetDaliFieldSafeScenarioCounter(map.nextMapNo, prevDali, ActiveEraTownName, ActiveEraScenarioCounter);
                                if (safeDali != prevDali)
                                {
                                    FF9StateSystem.EventState.ScenarioCounter = (short)safeDali;
                                    APBootstrap.Log($"[APEntranceManager] FilterServiceEventsResult adjusted Dali Field ScenarioCounter {prevDali} -> {safeDali} for Map {map.nextMapNo}.");
                                }
                            }

                            TryPrepareFestivalZaghnolTimer(map.nextMapNo);
                        }
                        if (map != null && ShouldInterceptAlexandriaEscapeToEvilForest(currentFldMap, map.nextMapNo, CurrentAlexandriaEra, _evilForest.SessionActive))
                        {
                            map.nextMapNo = (short)PrepareExitFieldToWorldState("FilterServiceEventsResult (Alexandria Escape -> World Map)");
                        }
                        if (map != null && ShouldInterceptCargoShipToWorldMap(currentFldMap, map.nextMapNo))
                        {
                            map.nextMapNo = (short)PrepareExitFieldToWorldState("FilterServiceEventsResult (Cargo Ship -> World Map)");
                        }
                        if (map != null && ShouldInterceptCrossRegionStoryWarp(currentFldMap, map.nextMapNo, _evilForest.SessionActive))
                        {
                            if (currentFldMap >= 2350 && currentFldMap <= 2375)
                                _mountGulugClearedInSession = true;
                            map.nextMapNo = (short)PrepareExitFieldToWorldState($"FilterServiceEventsResult (Cross-Region Warp {currentFldMap} -> {map.nextMapNo} -> World Map)");
                        }
                        if (map != null && ShouldApplyDungeonEntryScenarioOnFieldTransition(currentFldMap, map.nextMapNo)
                            && ActiveEraTownName != GetStoryDungeonName(map.nextMapNo))
                        {
                            TryApplyDungeonEntryScenario(map.nextMapNo);
                        }
                        if (result == 4 && map != null && map.nextMapNo >= 9000)
                        {
                            map.nextMapNo = (short)ResolveWorldMapExit(map.nextMapNo, "FilterServiceEventsResult");
                            APBootstrap.Log($"[APEntranceManager] FilterServiceEventsResult converting FLOW_STATE_JUMP_FIELD (4) -> FLOW_STATE_JUMP_WORLD_MAP (5) for target World Map {map.nextMapNo}.");
                            return 5;
                        }
                    }
                }
                catch
                {
                }
            }
            return result;
        }
    }
}
