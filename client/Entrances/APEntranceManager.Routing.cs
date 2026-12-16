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
        public static int FilterFrameResult(int result)
        {
            // Continuously enforce fade suppression, user control, and menu control for several frames after a blocked transition
            if (_clearFadeFrames > 0)
            {
                try { ProcessClearFadeFrame(); } catch { }
            }

            // 0. If an Era selection transition was confirmed from the GUI:
            if (_hasPendingAlexandriaTransition)
            {
                try { return ExecutePendingEraTransition(); } catch { }
            }

            // 1. If Detour_FF9ChangeMap already intercepted and rejected this transition:
            if (_transitionBlocked)
            {
                _transitionBlocked = false;
                APBootstrap.Log("[APEntranceManager] FilterFrameResult suppressed frame result from blocked transition. Returning 0 to keep World Map active.");
                return 0;
            }

            // 1b. Check if player walked into Evil Forest on the Disc 4 World Map (where vanilla WORLD03 blocks it as "Petrified. Cannot enter.")
            if (result == 0 && CheckEvilForestWorldEntrance())
            {
                return 4;
            }

            // 1c. Check if player walked into Cleyra on the Disc 4 World Map
            if (result == 0 && CheckCleyraWorldEntrance())
            {
                return 4;
            }

            // 1d. Check if player walked into Desert Palace sandpit on the Disc 4 World Map
            if (result == 0 && CheckDesertPalaceWorldEntrance())
            {
                return 4;
            }

            // 1e. Check if player entered Earth Shrine on the World Map
            if (result == 0 && CheckEarthShrineWorldEntrance())
            {
                return 4;
            }

            // 1e. Check if player is at Shimmering Island on World Maps 9003, 9007, or 9008 to enter Terra (Map 2600)
            if (result == 0 && CheckShimmeringIslandWorldEntrance())
            {
                return 4;
            }

            // 1f. Check if player flew into the Iifa Tree top portal on the World Map to enter Memoria (Map 2900)
            if (result == 0 && CheckMemoriaWorldEntrance())
            {
                return 4;
            }

            // 2. If a map jump is requested (4 = Field Map, 5 = World Map):
            if (result == 4 || result == 5)
            {
                try { return FilterFrameJumpResult(result); } catch { return result; }
            }

            return result;
        }

        public static bool ShouldRestoreControlsDuringClearFade(bool isEraPromptOpen, bool isNativeEraDialogActive)
        {
            return !isEraPromptOpen && !isNativeEraDialogActive;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ProcessClearFadeFrame()
        {
            _clearFadeFrames--;
            SafeClearFade();
            if (!ShouldRestoreControlsDuringClearFade(IsEraPromptOpen, APEraPromptUI.IsNativeEraDialogActive))
                return;
            try
            {
                EventEngine eeFade = PersistenSingleton<EventEngine>.Instance;
                if (eeFade != null && !eeFade.GetUserControl())
                {
                    eeFade.SetUserControl(true);
                }
            }
            catch
            {
            }

            try
            {
                if (UIManager.Instance != null)
                {
                    if (!UIManager.Instance.IsMenuControlEnable)
                    {
                        UIManager.Instance.SetMenuControlEnable(true);
                        UIManager.Instance.IsMenuControlEnable = true;
                    }
                    if (!UIManager.Instance.IsPlayerControlEnable)
                    {
                        UIManager.Instance.SetPlayerControlEnable(true, null);
                        UIManager.Instance.IsPlayerControlEnable = true;
                    }
                }
            }
            catch
            {
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int FilterFrameJumpResult(int result)
        {
            int targetMap = GetTargetMapNo();
            if (IsShimmeringIslandHildaGardeCutscene(targetMap, GetCurrentFieldEntrance()))
            {
                APBootstrap.Log("[APEntranceManager] FilterFrameResult intercepted World Map 9007 Shimmering Island cutscene (Map 2850, entrance=9990) -> Routing through Terra access check (Map 2600).");
                targetMap = TerraStartMapNo;
                try
                {
                    if (FF9StateSystem.World?.FF9World?.map != null)
                        FF9StateSystem.World.FF9World.map.nextMapNo = (short)TerraStartMapNo;
                    byte[] evGlob = FF9StateSystem.EventState?.gEventGlobal;
                    if (evGlob != null && evGlob.Length > 3)
                    {
                        evGlob[2] = 0;
                        evGlob[3] = 0;
                    }
                }
                catch { }
            }
            if (result == 4 && IsSilentlyDisabledWorldMapEntrance(targetMap))
            {
                APBootstrap.Log($"[APEntranceManager] FilterFrameResult silently ignored disabled World Map entrance {targetMap}.");
                CancelWorldMapTransition();
                RestoreSafePosition();
                return 0;
            }
            // Multi-era towns: Alexandria, Lindblum, Treno, Black Mage Village, Dali
            int handledEraResult;
            if (TryHandleMultiEraTownEntrance(targetMap, out handledEraResult))
            {
                return handledEraResult;
            }

            if (targetMap == 2900)
            {
                string missingMemoriaReq;
                if (!HasMemoriaAccess(out missingMemoriaReq))
                {
                    APBootstrap.Log($"[APEntranceManager] FilterFrameResult blocked Memoria (Map 2900). Missing '{missingMemoriaReq}'. Returning 0.");
                    CancelWorldMapTransition();
                    RestoreSafePosition();
                    NotifyRejection(missingMemoriaReq);
                    return 0;
                }
            }
            else if (targetMap == TerraStartMapNo)
            {
                string missingTerraReq;
                if (!HasTerraAccess(out missingTerraReq))
                {
                    APBootstrap.Log($"[APEntranceManager] FilterFrameResult blocked Terra (Map {targetMap}). Missing '{missingTerraReq}'. Returning 0.");
                    CancelWorldMapTransition();
                    RestoreSafePosition();
                    NotifyRejection(missingTerraReq);
                    return 0;
                }
            }
            else
            {
                GateInfo gate;
                if (targetMap > 0 && IsGated(targetMap, out gate))
                {
                    if (!HasAccess(gate))
                    {
                        APBootstrap.Log($"[APEntranceManager] FilterFrameResult blocked gated target map {targetMap} ({gate.LocationName}). Missing '{gate.RequiredItemName}'. Returning 0.");
                        CancelWorldMapTransition();
                        RestoreSafePosition();
                        NotifyRejection(gate.RequiredItemName);
                        return 0;
                    }
                    else
                    {
                        APBootstrap.Log($"[APEntranceManager] FilterFrameResult permitted entrance to map {targetMap} ({gate.LocationName}) using '{gate.RequiredItemName}'.");
                    }
                }
            }

            if (result == 4 && string.IsNullOrEmpty(ActiveEraTownName))
            {
                int redirectedMap = ResolveWorldMapDungeonRedirect(targetMap);
                if (redirectedMap != targetMap)
                {
                    APBootstrap.Log($"[APEntranceManager] Redirecting Disc 4 World Map entrance {targetMap} -> {redirectedMap}.");
                    targetMap = redirectedMap;
                    try
                    {
                        if (FF9StateSystem.World?.FF9World?.map != null)
                        {
                            FF9StateSystem.World.FF9World.map.nextMapNo = (short)redirectedMap;
                        }
                    }
                    catch { }
                }

                if (FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 3)
                {
                    SaveWorldReturnPos(false);
                }
                TryApplyDungeonEntryScenario(targetMap);
            }

            if (result == 4)
            {
                CancelPendingWorldReturn();
            }

            return result;
        }

        /// <summary>
        /// Maps Disc 4 World Map entrance IDs to safe playable dungeon entry maps:
        /// Ice Cavern North exit (312) -> Ice Cavern/Entrance (300) to avoid one-way Disc 1 overlook lock,
        /// Gizamaluke Burmecia-side (707) -> Gizamaluke/Entrance (701) to avoid Map 705 cutscene lock behind closed Bell Doors,
        /// Desert Palace Entrance (2212) -> Palace/Rack (2203),
        /// Ipsen's Castle Disc 4 Entrance (2501) -> I. Castle/Entrance (2500).
        /// </summary>
        public static void Detour_SetNextMap(EventEngine self, int mapNo)
        {
            APBootstrap.Log($"[APEntranceManager] Detour_SetNextMap called: mapNo={mapNo}");
            ObserveCurrentEventScenarioCounter();
            APDialogHook.Clear();

            // Intercept Alexandria Disc 1 Escape transitions into Evil Forest (e.g. Map 69 post-Bomb/Steiner -> Map 209)
            int currentFldMap = 0;
            try { currentFldMap = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0; } catch { }
            if (FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 1)
            {
                int storyRedirect = ResolveFieldStoryWarpRedirect(currentFldMap, mapNo);
                if (storyRedirect != mapNo)
                {
                    APBootstrap.Log($"[APEntranceManager] Detour_SetNextMap redirecting post-boss warp {currentFldMap} -> {mapNo} to Map {storyRedirect}.");
                    if (currentFldMap == 813 && storyRedirect == 810 && FF9StateSystem.EventState != null && FF9StateSystem.EventState.ScenarioCounter < 4210)
                    {
                        FF9StateSystem.EventState.ScenarioCounter = 4210;
                    }
                    mapNo = storyRedirect;
                }

                int? gulugEntranceOverride;
                int gulugRedirect = ResolveMountGulugSafeTransition(currentFldMap, mapNo, _mountGulugClearedInSession, out gulugEntranceOverride);
                if (gulugRedirect != mapNo)
                {
                    APBootstrap.Log($"[APEntranceManager] Detour_SetNextMap redirecting Mount Gulug transition {currentFldMap} -> {mapNo} to Map {gulugRedirect} (entrance={gulugEntranceOverride}).");
                    if (gulugEntranceOverride.HasValue)
                    {
                        WriteCurrentFieldEntrance(gulugEntranceOverride.Value);
                    }
                    mapNo = gulugRedirect;
                }

                int trenoMonsterRedirect = ResolveTrenoMonsterDoorTransition(currentFldMap, mapNo, FF9StateSystem.EventState?.gEventGlobal);
                if (trenoMonsterRedirect != mapNo)
                {
                    APBootstrap.Log($"[APEntranceManager] Detour_SetNextMap advancing Treno Weapon Shop monster room {currentFldMap} -> {mapNo} to Map {trenoMonsterRedirect}.");
                    mapNo = trenoMonsterRedirect;
                }

                int currentSc = FF9StateSystem.EventState != null ? FF9StateSystem.EventState.ScenarioCounter : 0;
                int stellaRedirect = ResolveQueenStellaRoomTransition(currentFldMap, mapNo, currentSc, ActiveEraTownName, ActiveEraScenarioCounter);
                if (stellaRedirect != mapNo)
                {
                    APBootstrap.Log($"[APEntranceManager] Detour_SetNextMap routing Queen Stella transition {currentFldMap} -> {mapNo} to Map {stellaRedirect}.");
                    mapNo = stellaRedirect;
                }

                int? cwEntranceOverride;
                string missingCwReq;
                int cwRedirect = ResolveCrystalWorldGateRedirect(currentFldMap, mapNo, out cwEntranceOverride, out missingCwReq);
                if (cwRedirect != mapNo)
                {
                    APBootstrap.Log($"[APEntranceManager] Detour_SetNextMap blocked Crystal World transition {currentFldMap} -> {mapNo}. Missing '{missingCwReq}'.");
                    if (cwEntranceOverride.HasValue)
                    {
                        WriteCurrentFieldEntrance(cwEntranceOverride.Value);
                    }
                    NotifyRejection(missingCwReq);
                    mapNo = cwRedirect;
                }

                int? cpEntranceOverride;
                string missingCpReq;
                int cpRedirect = ResolveCondePetieBackDoorGateRedirect(currentFldMap, mapNo, out cpEntranceOverride, out missingCpReq);
                if (cpRedirect != mapNo)
                {
                    APBootstrap.Log($"[APEntranceManager] Detour_SetNextMap blocked Conde Petie back door {currentFldMap} -> {mapNo}. Missing '{missingCpReq}'.");
                    if (cpEntranceOverride.HasValue)
                    {
                        WriteCurrentFieldEntrance(cpEntranceOverride.Value);
                    }
                    NotifyRejection(missingCpReq);
                    mapNo = cpRedirect;
                }
            }
            TryPrepareFestivalZaghnolTimer(mapNo);
            if (FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 1
                && ShouldInterceptAlexandriaEscapeToEvilForest(currentFldMap, mapNo, CurrentAlexandriaEra, _evilForest.SessionActive))
            {
                PrepareExitFieldToWorldState("Detour_FF9ChangeMap (Alexandria Escape -> World Map)");
                SceneDirector.Replace("WorldMap", SceneTransition.FadeOutToBlack_FadeIn, true);
                return;
            }
            if (FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 1
                && ShouldInterceptCargoShipToWorldMap(currentFldMap, mapNo))
            {
                PrepareExitFieldToWorldState("Detour_FF9ChangeMap (Cargo Ship -> World Map)");
                SceneDirector.Replace("WorldMap", SceneTransition.FadeOutToBlack_FadeIn, true);
                return;
            }
            if (FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 1
                && ShouldInterceptCrossRegionStoryWarp(currentFldMap, mapNo, _evilForest.SessionActive))
            {
                if (currentFldMap >= 2350 && currentFldMap <= 2375)
                    _mountGulugClearedInSession = true;
                PrepareExitFieldToWorldState($"Detour_FF9ChangeMap (Cross-Region Warp {currentFldMap} -> {mapNo} -> World Map)");
                SceneDirector.Replace("WorldMap", SceneTransition.FadeOutToBlack_FadeIn, true);
                return;
            }

            // Exiting to World Map: preserve 9008 when exiting Memoria / piloting Invincible; ensure ScenarioCounter is valid
            if (mapNo >= 9000)
            {
                mapNo = ResolveWorldMapExit(mapNo, "Detour_FF9ChangeMap");
            }
            else if (IsDesertPalaceFieldMap(mapNo))
            {
                APPartyManager.SwapLeaderForDesertPalace();
                APPartyManager.RefreshEnginePartyUID();
            }

            // Walking back from Mount Gulug (2350..2375) into Esto Gaza (2300..2310): restore Disc 4 ScenarioCounter (>= 11090)
            if (FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 1
                && ShouldRestoreDisc4ScenarioOnFieldTransition(currentFldMap, mapNo))
            {
                ActiveEraTownName = null;
                ActiveEraLabel = null;
                ActiveEraScenarioCounter = 0;
                try
                {
                    if (FF9StateSystem.EventState != null)
                    {
                        if (FF9StateSystem.EventState.ScenarioCounter >= 9990)
                            _mountGulugClearedInSession = true;
                        int currentSc = FF9StateSystem.EventState.ScenarioCounter;
                        ObserveWorldScenarioCounter(currentSc);
                        int disc4Counter = ResolvePreservedWorldScenarioCounter(
                            currentSc,
                            _preFieldScenarioCounter,
                            _highestWorldScenarioCounter,
                            _preFieldWorldMapNo);
                        ObserveWorldScenarioCounter(disc4Counter);
                        FF9StateSystem.EventState.ScenarioCounter = (short)disc4Counter;
                        APBootstrap.Log($"[APEntranceManager] Detour_FF9ChangeMap returning from Mount Gulug ({currentFldMap}) to Esto Gaza ({mapNo}) -> Restored Disc 4 ScenarioCounter={disc4Counter}.");
                    }
                }
                catch { }
            }

            // Alexandria: handle Disc 1 Kingdom (Map 100) vs Disc 4 Rebuilt (Map 2450)
            // Preserve active early-disc ScenarioCounter during internal room transitions inside a Group A town
            // (Sealed dungeons like Ice Cavern must allow ScenarioCounter to progress naturally across rooms.)
            if (!string.IsNullOrEmpty(ActiveEraTownName) && ActiveEraScenarioCounter > 0 && ActiveEraScenarioCounter < 11090)
            {
                if (ShouldPreserveActiveEraScenarioOnMapChange(ActiveEraTownName, ActiveEraScenarioCounter))
                {
                    APBootstrap.Log($"[APEntranceManager] Detour_FF9ChangeMap allowing Map {mapNo} for {ActiveEraTownName} ({ActiveEraLabel}, ScenarioCounter={ActiveEraScenarioCounter}).");
                    try
                    {
                        if (FF9StateSystem.EventState != null)
                        {
                            FF9StateSystem.EventState.ScenarioCounter = (short)ActiveEraScenarioCounter;
                        }
                    }
                    catch { }
                }
                else
                {
                    APBootstrap.Log($"[APEntranceManager] Detour_FF9ChangeMap allowing Map {mapNo} for sealed dungeon {ActiveEraTownName} (preserving ScenarioCounter progression).");
                }
            }
            else
            {
                // When entering from World Map (mode == 3), let FilterFrameResult intercept and show the Era Prompt
                bool isWorldMapEntry = (FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 3);
                if (!isWorldMapEntry)
                {
                    if (mapNo == 100 || mapNo == 107 || mapNo == 1850 || mapNo == 1856 || mapNo == 2050 || mapNo == 2054)
                    {
                        mapNo = 2450;
                    }
                    else if (mapNo == 550 || mapNo == 1300)
                    {
                        mapNo = 2100;
                    }
                }
            }

            try
            {
                if (FF9StateSystem.EventState != null && ShouldPromoteTrenoAuctionHouseScenario(mapNo, FF9StateSystem.EventState.ScenarioCounter))
                {
                    FF9StateSystem.EventState.ScenarioCounter = 11100;
                    APBootstrap.Log("[APEntranceManager] Detour_SetNextMap promoted Treno Auction House (Map 1909) ScenarioCounter -> 11100 for Disc 4 auction stock.");
                }
            }
            catch { }

            try
            {
                if (FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 1 && FF9StateSystem.EventState != null)
                {
                    int prevDali = FF9StateSystem.EventState.ScenarioCounter;
                    int safeDali = GetDaliFieldSafeScenarioCounter(mapNo, prevDali, ActiveEraTownName, ActiveEraScenarioCounter);
                    if (safeDali != prevDali)
                    {
                        FF9StateSystem.EventState.ScenarioCounter = (short)safeDali;
                        APBootstrap.Log($"[APEntranceManager] Detour_SetNextMap adjusted Dali Field ScenarioCounter {prevDali} -> {safeDali} for Map {mapNo}.");
                    }
                }
            }
            catch { }

            if (FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 3
                && IsShimmeringIslandHildaGardeCutscene(mapNo, GetCurrentFieldEntrance()))
            {
                APBootstrap.Log("[APEntranceManager] Detour_SetNextMap intercepted World Map 9007 Shimmering Island cutscene (Map 2850, entrance=9990) -> Routing through Terra access check (Map 2600).");
                mapNo = TerraStartMapNo;
                try
                {
                    byte[] evGlob = FF9StateSystem.EventState?.gEventGlobal;
                    if (evGlob != null && evGlob.Length > 3)
                    {
                        evGlob[2] = 0;
                        evGlob[3] = 0;
                    }
                }
                catch { }
            }

            if (FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 3
                && IsSilentlyDisabledWorldMapEntrance(mapNo))
            {
                APBootstrap.Log($"[APEntranceManager] Detour_SetNextMap silently ignored disabled World Map entrance {mapNo}.");
                _transitionBlocked = true;
                CancelWorldMapTransition();
                RestoreSafePosition();
                return;
            }

            if (mapNo == 2900)
            {
                string missingMemoriaReq;
                if (!HasMemoriaAccess(out missingMemoriaReq))
                {
                    APBootstrap.Log($"[APEntranceManager] Detour_FF9ChangeMap: Blocked Memoria (Map 2900). Missing '{missingMemoriaReq}'.");
                    _transitionBlocked = true;
                    CancelWorldMapTransition();
                    RestoreSafePosition();
                    NotifyRejection(missingMemoriaReq);
                    return;
                }
            }
            else if (mapNo == TerraStartMapNo)
            {
                string missingTerraReq;
                if (!HasTerraAccess(out missingTerraReq))
                {
                    APBootstrap.Log($"[APEntranceManager] Detour_FF9ChangeMap: Blocked Terra (Map {mapNo}). Missing '{missingTerraReq}'.");
                    _transitionBlocked = true;
                    CancelWorldMapTransition();
                    RestoreSafePosition();
                    NotifyRejection(missingTerraReq);
                    return;
                }
            }
            else
            {
                GateInfo gate;
                if (IsGated(mapNo, out gate) && !HasAccess(gate))
                {
                    APBootstrap.Log($"[APEntranceManager] Detour_FF9ChangeMap: Blocked transition to map {mapNo} ({gate.LocationName}). Missing '{gate.RequiredItemName}'.");
                    
                    // Signal FilterFrameResult to return 0 and cancel scene reload
                    _transitionBlocked = true;
                    CancelWorldMapTransition();
                    RestoreSafePosition();
                    NotifyRejection(gate.RequiredItemName);
                    return;
                }
            }

            bool isWorldMapDungeonEntry = FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 3
                && mapNo > 0 && mapNo < 9000
                && string.IsNullOrEmpty(ActiveEraTownName)
                && !IsMultiEraWorldMapEntrance(mapNo);
            if (isWorldMapDungeonEntry)
            {
                int redirectedMap = ResolveWorldMapDungeonRedirect(mapNo);
                if (redirectedMap != mapNo)
                {
                    APBootstrap.Log($"[APEntranceManager] Detour_SetNextMap redirecting World Map entrance {mapNo} -> {redirectedMap}.");
                    mapNo = redirectedMap;
                }
            }
            bool isFieldDungeonEntry = FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 1
                && ShouldApplyDungeonEntryScenarioOnFieldTransition(currentFldMap, mapNo);
            if (isWorldMapDungeonEntry || isFieldDungeonEntry)
            {
                TryApplyDungeonEntryScenario(mapNo);
            }
            if (FF9StateSystem.Instance != null && (FF9StateSystem.Instance.mode == 1 || FF9StateSystem.Instance.mode == 3) && FF9StateSystem.EventState != null)
            {
                if (ApplyQuMarshAntiRecruitState(mapNo, FF9StateSystem.EventState.gEventGlobal))
                {
                    APBootstrap.Log($"[APEntranceManager] Detour_SetNextMap applied Qu's Marsh anti-recruit state (VARL_GenBool_3247=1) for Map {mapNo}.");
                }

                byte[] evGlobal = FF9StateSystem.EventState.gEventGlobal;
                int laniByteIdx = FossilRooLaniDefeatedBoolIdx >> 3;
                int laniBitMask = 1 << (FossilRooLaniDefeatedBoolIdx & 7);
                if (currentFldMap == 1424 && mapNo != 1424 && evGlobal != null && evGlobal.Length > laniByteIdx && (evGlobal[laniByteIdx] & laniBitMask) != 0)
                {
                    _fossilRooLaniClearedInSession = true;
                }

                bool laniChecked = APLocationInterceptor.IsLocationChecked(APBossManager.GetBossLocationId(83));
                if (ShouldClearFossilRooLaniFlagOnMapEntry(mapNo, _fossilRooLaniClearedInSession, laniChecked))
                {
                    ClearFossilRooLaniCompletionFlag(evGlobal);
                    APBootstrap.Log($"[APEntranceManager] Detour_SetNextMap cleared VARL_GenBool_{FossilRooLaniDefeatedBoolIdx} (gEventGlobal[405] bit 3) for Map 1424 so Fossil Roo boss Lani spawns.");
                }
            }

            APReceiver.SyncKupoNutInventoryForMap(mapNo);
            APStellazzioManager.SyncOphiuchusInventory();
            APCoffeeManager.PollMorridTurnIn();
            APCoffeeManager.SyncCoffeeInventoryForMap(mapNo);

            if (FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 1 && FF9StateSystem.EventState != null)
            {
                int safeLindblumSc = ApplyDisc3LindblumGateState(
                    mapNo,
                    FF9StateSystem.EventState.ScenarioCounter,
                    ref _savedDisc3LindblumScenarioCounter);
                if (safeLindblumSc != FF9StateSystem.EventState.ScenarioCounter)
                {
                    FF9StateSystem.EventState.ScenarioCounter = (short)safeLindblumSc;
                    APBootstrap.Log($"[APEntranceManager] Detour_SetNextMap adjusted Disc 3 Lindblum ScenarioCounter -> {safeLindblumSc} for Map {mapNo} (Gate exit / potion quest sync).");
                }

                int prevOeilvert = FF9StateSystem.EventState.ScenarioCounter;
                int safeOeilvert = GetOeilvertSafeScenarioCounter(mapNo, prevOeilvert);
                if (safeOeilvert != prevOeilvert)
                {
                    FF9StateSystem.EventState.ScenarioCounter = (short)safeOeilvert;
                    APBootstrap.Log($"[APEntranceManager] Detour_SetNextMap adjusted Oeilvert ScenarioCounter -> {safeOeilvert} for Map {mapNo}.");
                    if (mapNo == 2258 && prevOeilvert < 9745 && safeOeilvert >= 9745)
                    {
                        APReceiver.Instance?.AddNotification("Oeilvert hologram ready (exit to Star Display for Ark)", Color.cyan);
                    }
                }

                int safeTreno = ApplyDisc2TrenoPowerBeltState(
                    mapNo,
                    FF9StateSystem.EventState.ScenarioCounter,
                    FF9StateSystem.EventState.gEventGlobal,
                    ref _savedDisc2TrenoScenarioCounter);
                if (safeTreno != FF9StateSystem.EventState.ScenarioCounter)
                {
                    FF9StateSystem.EventState.ScenarioCounter = (short)safeTreno;
                    APBootstrap.Log($"[APEntranceManager] Detour_SetNextMap adjusted Disc 2 Treno ScenarioCounter -> {safeTreno} for Map {mapNo} (Power Belt / Gate safety).");
                }

                if (ApplyCleyraSandpitState(mapNo, FF9StateSystem.EventState.ScenarioCounter, FF9StateSystem.EventState.gEventGlobal))
                {
                    APBootstrap.Log($"[APEntranceManager] Detour_SetNextMap armed Cleyra Sandpit Quina event (VARL_GenUInt8_484=3, VARL_GenBool_3884=0) for Map {mapNo} so Map 1005 ledge chests are accessible without Quina ATEs.");
                }

                if (mapNo == 2510)
                {
                    TryAdvanceIpsenMuralIfReady();
                }
            }

            try
            {
                int currentSc = FF9StateSystem.EventState != null ? FF9StateSystem.EventState.ScenarioCounter : 0;
                APReceiver.SyncLindblumPotionInventoryForMap(mapNo, currentSc);
                APReceiver.SyncAthleteQueenInventoryForMap(mapNo);
                APChocoboManager.SyncChocoboColorBeforeMapLoad();
            }
            catch { }

            InvokeOriginalChangeMap(self, mapNo);
        }

        /// <summary>
        /// Executes original EventEngine.FF9ChangeMap logic.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void InvokeOriginalChangeMap(EventEngine self, int mapNo)
        {
            if (self == null) return;

            try
            {
                FF9StateFieldSystem fld = FF9StateSystem.Field?.FF9Field;
                FF9StateBattleSystem btl = FF9StateSystem.Battle?.FF9Battle;
                FF9StateWorldSystem wld = FF9StateSystem.World?.FF9World;
                byte mode = FF9StateSystem.Instance.mode;

                switch (mode)
                {
                    case 1:
                        if (fld != null && fld.loc != null && fld.loc.map != null)
                            fld.loc.map.nextMapNo = (short)mapNo;
                        break;
                    case 2:
                        if (btl != null && btl.map != null)
                            btl.map.nextMapNo = (short)mapNo;
                        break;
                    case 3:
                        if (wld != null && wld.map != null)
                            wld.map.nextMapNo = (short)mapNo;
                        break;
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APEntranceManager] Error in InvokeOriginalChangeMap: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int GetTargetMapNo()
        {
            try
            {
                if (FF9StateSystem.World != null && FF9StateSystem.World.FF9World != null && FF9StateSystem.World.FF9World.map != null)
                {
                    return (int)FF9StateSystem.World.FF9World.map.nextMapNo;
                }
            }
            catch
            {
            }
            return 0;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SafeClearFade()
        {
            try
            {
                // Instantly clear shader fade colors
                SceneDirector.ClearFadeColor();

                // Halt SceneDirector.ServiceFade() lerping by setting _curFrame > _targetFrame
                FieldInfo curFrameField = typeof(SceneDirector).GetField("_curFrame", BindingFlags.Static | BindingFlags.NonPublic);
                FieldInfo targetFrameField = typeof(SceneDirector).GetField("_targetFrame", BindingFlags.Static | BindingFlags.NonPublic);
                if (curFrameField != null && targetFrameField != null)
                {
                    curFrameField.SetValue(null, 2f);
                    targetFrameField.SetValue(null, 1f);
                }

                // Reset SceneDirector instance state and OnGUI fullscreen quad
                SceneDirector sd = PersistenSingleton<SceneDirector>.Instance;
                if (sd != null)
                {
                    sd.IsFading = false;
                    sd.NextScene = null;
                    sd.NeedFade = false;
                    FieldInfo fadeAmountField = typeof(SceneDirector).GetField("fadeAmount", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (fadeAmountField != null)
                        fadeAmountField.SetValue(sd, 0f);
                }
            }
            catch
            {
            }
        }

        private static void SafeInvokeMethod(object target, Type type, string methodName, object[] parameters = null)
        {
            try
            {
                if (type == null) return;
                MethodInfo m = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (m != null)
                {
                    m.Invoke(target, parameters);
                }
            }
            catch
            {
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RestoreUIControls()
        {
            try
            {
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.SetPlayerControlEnable(true, null);
                    UIManager.Instance.SetMenuControlEnable(true);
                    UIManager.Instance.SetEventEnable(true);
                    UIManager.Instance.IsPlayerControlEnable = true;
                    UIManager.Instance.IsMenuControlEnable = true;

                    if (UIManager.Instance.Dialogs != null)
                    {
                        try
                        {
                            UIManager.Instance.Dialogs.CloseAll();
                            SafeInvokeMethod(UIManager.Instance.Dialogs, typeof(DialogManager), "DeactivateDialogScene");
                        }
                        catch (Exception ex)
                        {
                            APBootstrap.Log($"[APEntranceManager] DialogManager cleanup: {ex.Message}");
                        }
                    }

                    try
                    {
                        WorldHUD worldHUD = UIManager.World;
                        if (worldHUD != null)
                        {
                            if (!worldHUD.gameObject.activeSelf)
                                worldHUD.Show(null);
                            worldHUD.Loading = false;
                            worldHUD.SetMinimapPressable(true);
                            worldHUD.CurrentCharacterStateIndex = 0;
                            FieldInfo curStateField = typeof(WorldHUD).GetField("currentState", BindingFlags.Instance | BindingFlags.NonPublic);
                            if (curStateField != null)
                            {
                                int stateVal = Convert.ToInt32(curStateField.GetValue(worldHUD));
                                if (stateVal == 2)
                                {
                                    curStateField.SetValue(worldHUD, Enum.ToObject(curStateField.FieldType, 1));
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        APBootstrap.Log($"[APEntranceManager] WorldHUD reset: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APEntranceManager] RestoreUIControls UIManager note: {ex.Message}");
            }

            try
            {
                if (UIManager.Input != null)
                {
                    UIManager.Input.ResetTriggerEvent();
                    UIManager.Input.ResetKeyCode();
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APEntranceManager] UIKeyTrigger reset: {ex.Message}");
            }

            try
            {
                SafeInvokeMethod(null, typeof(EventInput), "ResetWorldTriggerButton");
            }
            catch
            {
            }

            try
            {
                EventInput.IsProcessingInput = true;
                EventInput.ClearPadMask();
            }
            catch
            {
            }

            try
            {
                if (HonoInputManager.Instance != null)
                {
                    HonoInputManager.Instance.IgnoreCheckingDirectionSources = true;
                }
            }
            catch
            {
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CancelWorldMapTransition()
        {
            try
            {
                _clearFadeFrames = 15;
                ff9.w_frameResult = 0;

                if (FF9StateSystem.World != null && FF9StateSystem.World.FF9World != null && FF9StateSystem.World.FF9World.map != null)
                {
                    short returnMap = (short)((FF9StateSystem.Common?.FF9 != null && FF9StateSystem.Common.FF9.wldMapNo >= 9000)
                        ? FF9StateSystem.Common.FF9.wldMapNo
                        : 9003);
                    FF9StateSystem.World.FF9World.map.nextMode = 3;
                    FF9StateSystem.World.FF9World.map.nextMapNo = returnMap;
                }
                if (FF9StateSystem.Instance != null)
                {
                    FF9StateSystem.Instance.mode = 3;
                    // Clear transition / shutdown bits (12289 = 0x3001)
                    FF9StateSystem.Instance.attr &= ~12289u;
                }

                SafeClearFade();

                // Restore all player movement, menu access, dialog and HUD control states
                RestoreUIControls();

                // Restore event engine user control and terminate trigger script on Object 0
                EventEngine ee = null;
                try
                {
                    ee = PersistenSingleton<EventEngine>.Instance;
                    if (ee != null)
                    {
                        ee.SetUserControl(true);

                        Obj obj0 = ee.FindObjByUID(0);
                        if (obj0 != null)
                        {
                            APBootstrap.Log($"[APEntranceManager] Object 0 status before cancel: sx={obj0.sx}, level={obj0.level}, ip={obj0.ip}");
                            // Only pop active subroutine if one was pushed (sx > 1). NEVER call Return when sx <= 1 (root)!
                            if (obj0.sx > 1)
                            {
                                ee.Return(obj0);
                                APBootstrap.Log($"[APEntranceManager] Object 0 popped to root: sx={obj0.sx}, level={obj0.level}, ip={obj0.ip}");
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    APBootstrap.Log($"[APEntranceManager] Note on EventEngine control reset: {ex.Message}");
                }

                // Restore world map state flags
                try
                {
                    ff9.w_frameMenuon = false;
                    ff9.w_cameraInter = false;
                    ff9.w_blockReady = true;
                    ff9.w_frameEventEnable = true;
                }
                catch
                {
                }

                // Restore actor movement state
                WMActor actor = ff9.w_moveActorPtr;
                if (actor == null)
                    actor = ff9.w_moveHumanPtr;

                if (actor != null)
                {
                    actor.isControllable = true;
                    actor.isMoving = false;
                    actor.moveSpeed = 0f;
                    actor.moveDirection = Vector3.zero;
                }

                SceneDirector sdInstance = PersistenSingleton<SceneDirector>.Instance;
                APBootstrap.Log(string.Format("[APEntranceManager] CancelWorldMapTransition: World Map state restored, fade cancelled, input re-enabled. mode={0}, attr=0x{1:X}, usercontrol={2}, isControllable={3}",
                    FF9StateSystem.Instance != null ? FF9StateSystem.Instance.mode.ToString() : "null",
                    FF9StateSystem.Instance != null ? FF9StateSystem.Instance.attr : 0,
                    ee != null ? ee.GetUserControl().ToString() : "null",
                    actor != null ? actor.isControllable.ToString() : "null"));
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APEntranceManager] Error cancelling transition: {ex.Message}");
            }
        }

        /// <summary>
        /// Restores the player to the safe pre-movement ground coordinates of this frame,
        /// preventing the character from penetrating the gated trigger without displacing them into mountains or cliffs.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void RestoreSafePosition()
        {
            try
            {
                WMActor actor = ff9.w_moveActorPtr;
                if (actor == null)
                    actor = ff9.w_moveHumanPtr;

                if (actor != null)
                {
                    Vector3 lastPos = new Vector3(actor.lastx, actor.lasty, actor.lastz);
                    float distSq = (actor.pos - lastPos).sqrMagnitude;

                    // Revert to the valid ground position from the beginning of this movement frame
                    if (distSq > 0.0001f && distSq < 100f)
                    {
                        Vector3 stepDir = actor.pos - lastPos;
                        stepDir.y = 0f;
                        if (stepDir.sqrMagnitude > 0.0001f)
                        {
                            // Place player 1 unit back along their incoming path to prevent resting inside the trigger
                            actor.pos = lastPos - stepDir.normalized * 1.0f;
                        }
                        else
                        {
                            actor.pos = lastPos;
                        }
                        actor.transform.position = actor.pos;
                    }

                    actor.isMoving = false;
                    actor.moveSpeed = 0f;
                    actor.moveDirection = Vector3.zero;
                    actor.isControllable = true;

                    APBootstrap.Log(string.Format("[APEntranceManager] Restored safe player position to ({0:F1}, {1:F1}, {2:F1}).",
                        actor.pos.x, actor.pos.y, actor.pos.z));
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APEntranceManager] Error restoring player position: {ex.Message}");
            }
        }

        // Keep NudgePlayerBackward as an alias for backwards compatibility
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void NudgePlayerBackward()
        {
            RestoreSafePosition();
        }

        /// <summary>
        /// Displays on-screen rejection banner and plays buzzer SFX with rate limiting.
        /// </summary>
        public static void NotifyRejection(string requiredItemName)
        {
            float now = 0f;
            try
            {
                now = Time.unscaledTime;
            }
            catch
            {
                now = (float)(DateTime.Now.Ticks / 10000000.0);
            }

            if (now - _lastRejectionNoticeTime > 2.0f)
            {
                _lastRejectionNoticeTime = now;
                PlayRejectionSnd();
                if (APReceiver.Instance != null)
                {
                    APReceiver.Instance.AddNotification($"Sealed: Requires {requiredItemName}!", Color.yellow);
                }
            }
        }

        /// <summary>
        /// Plays a rejection buzzer / cancellation sound effect.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void PlayRejectionSnd()
        {
            try
            {
                FF9Snd.ff9wldsnd_sndeffect_play(103, 0, 127, 0);
            }
            catch
            {
                try
                {
                    SoundLib.PlaySoundEffect(103, 1f, 0f, 1f);
                }
                catch
                {
                }
            }
        }

    }
}
