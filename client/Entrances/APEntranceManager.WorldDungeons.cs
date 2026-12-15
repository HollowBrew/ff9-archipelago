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
        private static bool CheckEvilForestWorldEntrance()
        {
            try
            {
                return CheckEvilForestWorldEntranceInternal();
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Returns true when World Map script variables indicate the player touched the Evil Forest entrance trigger,
        /// including Disc 3/4 petrified state (mapvar[24] = 192 / 92 or mapvar[39] = 92) and early-disc unpetrified state (1 / 101).
        /// </summary>
        public static bool IsEvilForestWorldTrigger(byte mv24, byte mv39)
        {
            return mv24 == 1 || mv24 == 101 || mv24 == 92 || mv24 == 192 || mv39 == 1 || mv39 == 92;
        }

        /// <summary>
        /// Position-bounded Evil Forest trigger check: rejects unrelated World Map script triggers
        /// (such as Alexandria Harbor on Blue Narciss setting mapvar[39] = 1) when the player is far from Evil Forest.
        /// </summary>
        public static bool IsEvilForestWorldTriggerAtPosition(byte mv24, byte mv39, Vector3 actorAbsPos)
        {
            return IsEvilForestWorldTrigger(mv24, mv39)
                && IsHorizontallyWithinDistance(actorAbsPos, DefaultEvilForestWorldAbsPos, EvilForestScriptTriggerMaxRadius);
        }

        /// <summary>
        /// Position-bounded Cleyra trigger check: rejects unrelated World Map script triggers
        /// when the player is far from Cleyra's World Map coordinates.
        /// </summary>
        public static bool IsCleyraWorldTriggerAtPosition(byte mv24, byte mv39, Vector3 actorAbsPos)
        {
            return IsCleyraWorldTrigger(mv24, mv39)
                && IsHorizontallyWithinDistance(actorAbsPos, DefaultCleyraWorldAbsPos, CleyraScriptTriggerMaxRadius);
        }

        /// <summary>
        /// Returns true when World Map 9007 (Hilda Garde 3) tries to launch the vanilla Shimmering Island cutscene
        /// on Map 2850 (General_FieldEntrance == 9990), which softlocks without Dagger/Steiner/Eiko and bypasses Terra gating.
        /// </summary>
        public static bool IsShimmeringIslandHildaGardeCutscene(int targetMapNo, int fieldEntrance)
        {
            return targetMapNo == 2850 && fieldEntrance == 9990;
        }

        public static int GetCurrentFieldEntrance()
        {
            try
            {
                byte[] evGlob = FF9StateSystem.EventState?.gEventGlobal;
                if (evGlob != null && evGlob.Length > 3)
                    return evGlob[2] | (evGlob[3] << 8);
            }
            catch { }
            return 0;
        }

        /// <summary>
        /// Returns true when the given field map ID belongs to Evil Forest (Maps 200..269).
        /// </summary>
        public static bool IsEvilForestFieldMap(int mapNo)
        {
            return mapNo >= 200 && mapNo <= 269;
        }

        private static bool IsConfirmPressed()
        {
            if (IsEraPromptOpen)
                return false;
            try
            {
                return EventInput.GetKey(Control.Confirm, true);
            }
            catch
            {
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool CheckEvilForestWorldEntranceInternal()
        {
            if (FF9StateSystem.Instance == null || FF9StateSystem.Instance.mode != 3)
            {
                _evilForest.WasInWorldZone = false;
                return false;
            }

            // Only enter Evil Forest on foot (do not pull player in when riding a Chocobo or flying)
            WMActor actor = ff9.w_moveActorPtr;
            if (actor == null || ff9.w_moveHumanPtr == null || actor != ff9.w_moveHumanPtr)
            {
                _evilForest.WasInWorldZone = false;
                return false;
            }

            EventEngine ee = PersistenSingleton<EventEngine>.Instance;
            byte[] mapvars = ee != null ? ee.GetMapVar() : null;
            Vector3 actorAbsPos = GetWorldActorAbsolutePosition(actor);
            bool scriptTriggered = mapvars != null && mapvars.Length > 39
                && IsEvilForestWorldTriggerAtPosition(mapvars[24], mapvars[39], actorAbsPos);

            if (scriptTriggered)
            {
                _evilForestTriggerCenter = actorAbsPos;
                _hasEvilForestTriggerCenter = true;
                mapvars[24] = 100;
                mapvars[25] = 100;
                mapvars[39] = 99;
                APEraPromptUI.CloseVanillaWorldBlockDialogs();
            }

            Vector3 checkCenter = _hasEvilForestTriggerCenter ? _evilForestTriggerCenter : DefaultEvilForestWorldAbsPos;
            bool inEvilForestZone = scriptTriggered || IsHorizontallyWithinDistance(actorAbsPos, checkCenter, 10.0f);
            _evilForest.WasInWorldZone = inEvilForestZone;

            if (!inEvilForestZone || !IsConfirmPressed())
                return false;

            float now = 0f;
            try { now = Time.unscaledTime; } catch { now = (float)(DateTime.Now.Ticks / 10000000.0); }
            if (now - _evilForest.LastTransitionTime < 3.0f)
                return false;

            _evilForest.LastTransitionTime = now;

            // Evil Forest has its own key item like the other cities/dungeons
            if (!BypassGates && !HasItem(EvilForestPassItemName))
            {
                if (mapvars != null && mapvars.Length > 39)
                {
                    mapvars[24] = 100;
                    mapvars[25] = 100;
                    mapvars[39] = 99;
                }
                APEraPromptUI.CloseNativeWorldPrompt();
                if (UIManager.Instance != null && UIManager.Instance.Dialogs != null)
                {
                    UIManager.Instance.Dialogs.CloseAll();
                }
                APBootstrap.Log($"[APEntranceManager] Evil Forest locked: missing '{EvilForestPassItemName}'.");
                CancelWorldMapTransition();
                RestoreSafePosition();
                NotifyRejection(EvilForestPassItemName);
                return false;
            }

            _evilForest.SessionActive = true;
            CurrentAlexandriaEra = AlexandriaEra.None;

            if (FF9StateSystem.EventState != null && FF9StateSystem.EventState.ScenarioCounter >= 11090)
            {
                _evilForest.PreScenarioCounter = FF9StateSystem.EventState.ScenarioCounter;
            }
            if (FF9StateSystem.Common?.FF9 != null && FF9StateSystem.Common.FF9.wldMapNo >= 9000)
            {
                _evilForest.PreWorldMapNo = FF9StateSystem.Common.FF9.wldMapNo;
            }

            // Save block-wrap-invariant absolute World Map position right outside Evil Forest for when the player exits
            Vector3 lastPos = new Vector3(actor.lastx, actor.lasty, actor.lastz);
            Vector3 safeLocalPos = ComputeFallbackLocalReturnPos(actor.pos, lastPos);
            Vector3 absPos = (ff9.world != null && ff9.world.FinishedLoadingBlocks && ff9.world.Blocks != null)
                ? ff9.world.GetAbsolutePositionOf(safeLocalPos)
                : safeLocalPos;
            _evilForest.SavedAbsPos = absPos.sqrMagnitude > 0.001f ? absPos : DefaultEvilForestWorldAbsPos;
            _evilForest.HasSavedWorldPos = true;
            CancelPendingWorldReturn();

            // Clear World Map place trigger variables and close the "Petrified. Cannot enter." dialog
            if (mapvars != null && mapvars.Length > 39)
            {
                mapvars[24] = 100;
                mapvars[25] = 100;
                mapvars[39] = 99;
            }
            APEraPromptUI.CloseNativeWorldPrompt();
            if (UIManager.Instance != null && UIManager.Instance.Dialogs != null)
            {
                UIManager.Instance.Dialogs.CloseAll();
            }

            // Start Evil Forest cleanly from the beginning (Map 201 Prima Vista/Bridge, ScenarioCounter = 1900)
            // instead of skipping straight to mid-sequence Crash Site (2255)
            if (FF9StateSystem.EventState != null)
            {
                FF9StateSystem.EventState.ScenarioCounter = EvilForestStartScenarioCounter;
                if (FF9StateSystem.EventState.gEventGlobal != null && FF9StateSystem.EventState.gEventGlobal.Length > 3)
                {
                    FF9StateSystem.EventState.gEventGlobal[2] = 0;
                    FF9StateSystem.EventState.gEventGlobal[3] = 0;
                }
            }

            if (FF9StateSystem.World != null && FF9StateSystem.World.FF9World != null && FF9StateSystem.World.FF9World.map != null)
            {
                FF9StateSystem.World.FF9World.map.nextMapNo = EvilForestStartMapNo;
                FF9StateSystem.World.FF9World.map.nextMode = 1;
            }

            ff9.w_frameResult = 4;
            APBootstrap.Log($"[APEntranceManager] Unpetrified Evil Forest entrance triggered on World Map -> Entering Map {EvilForestStartMapNo} (ScenarioCounter={EvilForestStartScenarioCounter}).");
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool CheckCleyraWorldEntrance()
        {
            try
            {
                return CheckCleyraWorldEntranceInternal();
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Returns true when World Map script variables indicate the player touched the Cleyra entrance trigger
        /// (mapvar[24] = 93 / 193 or mapvar[39] = 93).
        /// </summary>
        public static bool IsCleyraWorldTrigger(byte mv24, byte mv39)
        {
            return mv24 == 93 || mv24 == 193 || mv39 == 93;
        }

        /// <summary>
        /// Returns true when the given field map ID belongs to Cleyra (Trunk 1000..1049, Town/Cathedral 1100..1150).
        /// </summary>
        public static bool IsCleyraFieldMap(int mapNo)
        {
            return (mapNo >= 1000 && mapNo <= 1049) || (mapNo >= 1100 && mapNo <= 1150);
        }

        /// <summary>
        /// Returns true when the given World Map absolute position falls inside the 32x32 cell (targetCellX, targetCellY),
        /// matching ff9.w_worldPos2Cell(x, z, out cellIdx) where cellX = cellIdx % 48 and cellY = cellIdx / 48.
        /// </summary>
        public static bool IsWorldMapCellMatch(float absX, float absZ, int targetCellX, int targetCellY)
        {
            if (absX < 0f || absZ > 0f)
                return false;

            int cellX = (int)(absX / 32f);
            int cellY = (int)(absZ / -32f);
            return cellX == targetCellX && cellY == targetCellY;
        }

        private static Vector3 GetWorldActorAbsolutePosition(WMActor actor)
        {
            if (actor == null)
                return Vector3.zero;

            if (ff9.world != null && ff9.world.FinishedLoadingBlocks && ff9.world.Blocks != null)
            {
                return ff9.world.GetAbsolutePositionOf(actor.pos);
            }

            return actor.pos;
        }

        /// <summary>
        /// Computes a local fallback return coordinate when no on-foot breadcrumb is available:
        /// steps 2.5 units back along small movement vectors, and uses <paramref name="actorPos"/>
        /// when stationary or when <paramref name="lastPos"/> is stale (>= 10 units away).
        /// </summary>
        public static Vector3 ComputeFallbackLocalReturnPos(Vector3 actorPos, Vector3 lastPos)
        {
            Vector3 stepDir = actorPos - lastPos;
            stepDir.y = 0f;
            return (stepDir.sqrMagnitude > 0.0001f && stepDir.sqrMagnitude < 100f)
                ? lastPos - stepDir.normalized * 2.5f
                : actorPos;
        }

        private static Vector3 ComputeSafeWorldReturnAbsPos(WMActor actor, Vector3 fallbackAbsPos)
        {
            Vector3 curAbs = (ff9.world != null && ff9.world.FinishedLoadingBlocks && ff9.world.Blocks != null)
                ? ff9.world.GetAbsolutePositionOf(actor.pos)
                : actor.pos;

            if (ff9.w_moveCHRControl_No == 0
                && TryGetSafeReturnPositionFromTrail(curAbs, 2.5f, 14.0f, out Vector3 trailPos))
            {
                return trailPos;
            }

            Vector3 lastPos = new Vector3(actor.lastx, actor.lasty, actor.lastz);
            Vector3 safeLocalPos = ComputeFallbackLocalReturnPos(actor.pos, lastPos);
            Vector3 absPos = (ff9.world != null && ff9.world.FinishedLoadingBlocks && ff9.world.Blocks != null)
                ? ff9.world.GetAbsolutePositionOf(safeLocalPos)
                : safeLocalPos;
            return absPos.sqrMagnitude > 0.001f ? absPos : fallbackAbsPos;
        }

        private static void EnterWorldDungeonFromMap(
            WMActor actor,
            string townName,
            int startMapNo,
            int startScenarioCounter,
            Vector3 fallbackAbsPos,
            ref Vector3 savedAbsPos,
            ref bool hasSavedPos,
            ref int preScenarioCounter,
            ref int preWorldMapNo)
        {
            CurrentAlexandriaEra = AlexandriaEra.None;

            if (FF9StateSystem.EventState != null && FF9StateSystem.EventState.ScenarioCounter >= 11090)
            {
                preScenarioCounter = FF9StateSystem.EventState.ScenarioCounter;
            }
            if (FF9StateSystem.Common?.FF9 != null && FF9StateSystem.Common.FF9.wldMapNo >= 9000)
            {
                preWorldMapNo = FF9StateSystem.Common.FF9.wldMapNo;
            }

            savedAbsPos = ComputeSafeWorldReturnAbsPos(actor, fallbackAbsPos);
            hasSavedPos = true;
            if (FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 3)
            {
                SaveWorldReturnPos(false);
            }
            CancelPendingWorldReturn();

            APEraPromptUI.CloseNativeWorldPrompt();
            if (UIManager.Instance != null && UIManager.Instance.Dialogs != null)
            {
                UIManager.Instance.Dialogs.CloseAll();
            }

            ActiveEraTownName = townName;
            ActiveEraLabel = townName;
            ActiveEraScenarioCounter = startScenarioCounter;

            if (FF9StateSystem.EventState != null)
            {
                FF9StateSystem.EventState.ScenarioCounter = (short)startScenarioCounter;
                if (FF9StateSystem.EventState.gEventGlobal != null && FF9StateSystem.EventState.gEventGlobal.Length > 3)
                {
                    FF9StateSystem.EventState.gEventGlobal[2] = 0;
                    FF9StateSystem.EventState.gEventGlobal[3] = 0;
                }
            }

            if (FF9StateSystem.World != null && FF9StateSystem.World.FF9World != null && FF9StateSystem.World.FF9World.map != null)
            {
                FF9StateSystem.World.FF9World.map.nextMapNo = (short)startMapNo;
                FF9StateSystem.World.FF9World.map.nextMode = 1;
            }

            ff9.w_frameResult = 4;
            APBootstrap.Log($"[APEntranceManager] {townName} entrance triggered on World Map -> Entering Map {startMapNo} (ScenarioCounter={startScenarioCounter}).");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool CheckCleyraWorldEntranceInternal()
        {
            if (FF9StateSystem.Instance == null || FF9StateSystem.Instance.mode != 3)
            {
                _cleyra.WasInWorldZone = false;
                return false;
            }

            WMActor actor = ff9.w_moveActorPtr;
            if (actor == null || ff9.w_moveHumanPtr == null || actor != ff9.w_moveHumanPtr)
            {
                _cleyra.WasInWorldZone = false;
                return false;
            }

            Vector3 actorAbsPos = GetWorldActorAbsolutePosition(actor);
            bool inCleyraCell = IsHorizontallyWithinDistance(actorAbsPos, DefaultCleyraWorldAbsPos, CleyraWorldTriggerRadius);
            _cleyra.WasInWorldZone = inCleyraCell;

            EventEngine ee = PersistenSingleton<EventEngine>.Instance;
            byte[] mapvars = ee != null ? ee.GetMapVar() : null;
            bool scriptTriggered = mapvars != null && mapvars.Length > 39
                && IsCleyraWorldTriggerAtPosition(mapvars[24], mapvars[39], actorAbsPos);

            if (!scriptTriggered && (!inCleyraCell || !IsConfirmPressed()))
                return false;

            float now = 0f;
            try { now = Time.unscaledTime; } catch { now = (float)(DateTime.Now.Ticks / 10000000.0); }
            if (now - _cleyra.LastTransitionTime < 3.0f)
                return false;

            _cleyra.LastTransitionTime = now;

            GateInfo gate;
            bool hasAccess = IsGated(CleyraStartMapNo, out gate)
                ? HasAccess(gate)
                : (BypassGates || HasItem(CleyraPassItemName));

            if (!hasAccess)
            {
                if (mapvars != null && mapvars.Length > 39)
                {
                    mapvars[24] = 100;
                    mapvars[25] = 100;
                    mapvars[39] = 99;
                }
                APEraPromptUI.CloseNativeWorldPrompt();
                if (UIManager.Instance != null && UIManager.Instance.Dialogs != null)
                {
                    UIManager.Instance.Dialogs.CloseAll();
                }
                APBootstrap.Log($"[APEntranceManager] Cleyra locked: missing '{CleyraPassItemName}'.");
                CancelWorldMapTransition();
                RestoreSafePosition();
                NotifyRejection(CleyraPassItemName);
                return false;
            }

            _cleyra.SessionActive = true;
            _evilForest.SessionActive = false;
            _desertPalace.SessionActive = false;
            _earthShrine.SessionActive = false;

            if (mapvars != null && mapvars.Length > 39)
            {
                mapvars[24] = 100;
                mapvars[25] = 100;
                mapvars[39] = 99;
            }

            EnterWorldDungeonFromMap(
                actor,
                "Cleyra",
                CleyraStartMapNo,
                CleyraStartScenarioCounter,
                DefaultCleyraReturnAbsPos,
                ref _cleyra.SavedAbsPos,
                ref _cleyra.HasSavedWorldPos,
                ref _cleyra.PreScenarioCounter,
                ref _cleyra.PreWorldMapNo);
            if (IsHorizontallyWithinDistance(_cleyra.SavedAbsPos, DefaultCleyraWorldAbsPos, CleyraWorldTriggerRadius + 4.0f))
            {
                _cleyra.SavedAbsPos = DefaultCleyraReturnAbsPos;
            }
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool CheckDesertPalaceWorldEntrance()
        {
            try
            {
                return CheckDesertPalaceWorldEntranceInternal();
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Returns true when the given field map ID belongs to Desert Palace (Maps 2200..2225).
        /// </summary>
        public static bool IsDesertPalaceFieldMap(int mapNo)
        {
            return mapNo >= 2200 && mapNo <= 2225;
        }

        /// <summary>
        /// Re-applies dungeon session state and party leader requirements when loading/continuing
        /// directly into a sealed dungeon map (such as Desert Palace autosaves).
        /// </summary>
        /// <summary>
        /// Returns true when <paramref name="mapNo"/> belongs to Esto Gaza (2300..2310) or Mount Gulug (2350..2375).
        /// </summary>
        public static bool IsEstoGazaOrGulugFieldMap(int mapNo)
        {
            return (mapNo >= 2300 && mapNo <= 2310) || (mapNo >= 2350 && mapNo <= 2375);
        }

        private static bool CheckDesertPalaceWorldEntranceInternal()
        {
            if (FF9StateSystem.Instance == null || FF9StateSystem.Instance.mode != 3)
                return false;

            WMActor actor = ff9.w_moveActorPtr;
            if (actor == null || ff9.w_moveHumanPtr == null || actor != ff9.w_moveHumanPtr)
            {
                _desertPalace.WasInWorldZone = false;
                return false;
            }

            Vector3 actorAbsPos = GetWorldActorAbsolutePosition(actor);
            bool inDesertCell = IsWorldMapCellMatch(actorAbsPos.x, actorAbsPos.z, DesertPalaceWorldCellX, DesertPalaceWorldCellY);
            _desertPalace.WasInWorldZone = inDesertCell;

            if (!inDesertCell || !IsConfirmPressed())
                return false;

            float now = 0f;
            try { now = Time.unscaledTime; } catch { now = (float)(DateTime.Now.Ticks / 10000000.0); }
            if (now - _desertPalace.LastTransitionTime < 3.0f)
                return false;

            _desertPalace.LastTransitionTime = now;

            GateInfo gate;
            bool hasAccess = IsGated(DesertPalaceGateMapNo, out gate) ? HasAccess(gate) : BypassGates;
            if (!hasAccess)
            {
                string missingItem = gate != null ? gate.RequiredItemName : "Desert Palace Key";
                APEraPromptUI.CloseNativeWorldPrompt();
                if (UIManager.Instance != null && UIManager.Instance.Dialogs != null)
                {
                    UIManager.Instance.Dialogs.CloseAll();
                }
                APBootstrap.Log($"[APEntranceManager] Desert Palace locked: missing '{missingItem}'.");
                CancelWorldMapTransition();
                RestoreSafePosition();
                NotifyRejection(missingItem);
                return false;
            }

            if (!BypassGates && !APPartyManager.HasDesertPalaceCandleLeader())
            {
                APEraPromptUI.CloseNativeWorldPrompt();
                if (UIManager.Instance != null && UIManager.Instance.Dialogs != null)
                {
                    UIManager.Instance.Dialogs.CloseAll();
                }
                APBootstrap.Log("[APEntranceManager] Desert Palace locked: requires Eiko, Vivi, Steiner, or Freya.");
                CancelWorldMapTransition();
                RestoreSafePosition();
                NotifyRejection("Eiko, Vivi, Steiner, or Freya");
                return false;
            }

            _desertPalace.SessionActive = true;
            _evilForest.SessionActive = false;
            _cleyra.SessionActive = false;
            _earthShrine.SessionActive = false;

            APPartyManager.SwapLeaderForDesertPalace();

            EnterWorldDungeonFromMap(
                actor,
                "Desert Palace",
                DesertPalaceStartMapNo,
                DesertPalaceStartScenarioCounter,
                DefaultDesertPalaceWorldAbsPos,
                ref _desertPalace.SavedAbsPos,
                ref _desertPalace.HasSavedWorldPos,
                ref _desertPalace.PreScenarioCounter,
                ref _desertPalace.PreWorldMapNo);
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool CheckEarthShrineWorldEntrance()
        {
            try
            {
                return CheckEarthShrineWorldEntranceInternal();
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Returns true when the given field map ID belongs to Earth Shrine (Maps 2550..2565).
        /// </summary>
        public static bool IsEarthShrineFieldMap(int mapNo)
        {
            return mapNo >= 2550 && mapNo <= 2565;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool CheckEarthShrineWorldEntranceInternal()
        {
            if (FF9StateSystem.Instance == null || FF9StateSystem.Instance.mode != 3)
            {
                _earthShrine.WasInWorldZone = false;
                return false;
            }

            WMActor actor = ff9.w_moveActorPtr;
            if (actor == null || ff9.w_moveCHRControl_No != 0)
            {
                _earthShrine.WasInWorldZone = false;
                return false;
            }

            Vector3 actorAbsPos = GetWorldActorAbsolutePosition(actor);
            bool inShrineCell = IsWorldMapCellMatch(actorAbsPos.x, actorAbsPos.z, EarthShrineWorldCellX, EarthShrineWorldCellY);
            _earthShrine.WasInWorldZone = inShrineCell;

            if (!inShrineCell || IsEraPromptOpen)
                return false;

            bool confirmPressed = false;
            try { confirmPressed = EventInput.GetKey(Control.Confirm, true); } catch { }
            if (!confirmPressed)
                return false;

            float now = 0f;
            try { now = Time.unscaledTime; } catch { now = (float)(DateTime.Now.Ticks / 10000000.0); }
            if (now - _earthShrine.LastTransitionTime < 3.0f)
                return false;

            if (!HasEarthShrineAccess(out string missingEarthMirror))
            {
                _earthShrine.LastTransitionTime = now;
                APEraPromptUI.CloseNativeWorldPrompt();
                APBootstrap.Log($"[APEntranceManager] Blocked Earth Shrine (Map {EarthShrineStartMapNo}). Missing '{missingEarthMirror}'.");
                NotifyRejection(missingEarthMirror);
                return false;
            }

            _earthShrine.LastTransitionTime = now;

            ClearAllDungeonSessionFlags();
            _earthShrine.SessionActive = true;

            EnterWorldDungeonFromMap(
                actor,
                "Earth Shrine",
                EarthShrineStartMapNo,
                EarthShrineStartScenarioCounter,
                DefaultEarthShrineWorldAbsPos,
                ref _earthShrine.SavedAbsPos,
                ref _earthShrine.HasSavedWorldPos,
                ref _earthShrine.PreScenarioCounter,
                ref _earthShrine.PreWorldMapNo);
            if (ff9.w_moveHumanPtr == null || actor != ff9.w_moveHumanPtr)
            {
                _earthShrine.SavedAbsPos = DefaultEarthShrineWorldAbsPos;
            }
            return true;
        }

        /// <summary>
        /// Returns true when the given field map ID belongs to Terra, Bran Bal, or Pandemonium (Maps 2600..2749).
        /// </summary>
        public static bool IsTerraFieldMap(int mapNo)
        {
            return mapNo >= 2600 && mapNo <= 2749;
        }

        /// <summary>
        /// Returns true when the given field map ID belongs to Memoria or Crystal World (Maps 2900..2934),
        /// excluding Chocobo sanctuaries (Maps 2950..2955).
        /// </summary>
        public static bool IsMemoriaFieldMap(int mapNo)
        {
            return mapNo >= 2900 && mapNo <= 2934;
        }

        /// <summary>
        /// Returns true when the given absolute World Map XZ position lies within Shimmering Island's trigger cells (14, 9..10).
        /// </summary>
        public static bool IsShimmeringIslandWorldCell(float absX, float absZ)
        {
            return IsWorldMapCellMatch(absX, absZ, ShimmeringIslandWorldCellX, ShimmeringIslandWorldCellY1)
                || IsWorldMapCellMatch(absX, absZ, ShimmeringIslandWorldCellX, ShimmeringIslandWorldCellY2);
        }

        /// <summary>
        /// Returns true when the active World Map control index can enter Shimmering Island:
        /// flying in Sky Chocobo (6), Hilda Garde 3 (8), or Invincible (9).
        /// Swimming in Sea/Sky Chocobo (4/5) is intentionally excluded so players can navigate
        /// and use Dead Peppers in the surrounding ocean without triggering Terra.
        /// </summary>
        public static bool IsShimmeringIslandAllowedControl(int controlNo)
        {
            return IsFlyingVehicleControl(controlNo);
        }

        /// <summary>
        /// Maps a saved pre-entry World_CurrentTransport value to a valid transport index for the target World Map ID.
        /// Keeps foot (0), Chocobo tiers (1..6), Blue Narciss (7 on 9003), and airships (8 on 9007, 9 on 9008),
        /// upgrading Blue Narciss (7) directly into Hilda Garde 3 (8) / Invincible (9) if an airship was unlocked
        /// while inside a harbor town, and upgrading 8 -> 9 if Invincible was unlocked while inside.
        /// </summary>
        private static bool CheckShimmeringIslandWorldEntrance()
        {
            try
            {
                return CheckShimmeringIslandWorldEntranceInternal();
            }
            catch
            {
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool CheckShimmeringIslandWorldEntranceInternal()
        {
            if (FF9StateSystem.Instance == null || FF9StateSystem.Instance.mode != 3)
            {
                _terra.WasInWorldZone = false;
                return false;
            }

            int wldMapNo = FF9StateSystem.Common?.FF9 != null ? FF9StateSystem.Common.FF9.wldMapNo : 0;
            if (wldMapNo != 9003 && wldMapNo != 9007 && wldMapNo != 9008)
            {
                _terra.WasInWorldZone = false;
                return false;
            }

            WMActor actor = ff9.w_moveActorPtr;
            int controlNo = ff9.w_moveCHRControl_No;
            if (actor == null || !IsShimmeringIslandAllowedControl(controlNo))
            {
                _terra.WasInWorldZone = false;
                return false;
            }

            Vector3 actorAbsPos = GetWorldActorAbsolutePosition(actor);
            bool inShimmeringCell = IsShimmeringIslandWorldCell(actorAbsPos.x, actorAbsPos.z);
            _terra.WasInWorldZone = inShimmeringCell;

            if (!inShimmeringCell || IsEraPromptOpen)
                return false;

            if (!IsConfirmPressed())
                return false;

            float now = 0f;
            try { now = Time.unscaledTime; } catch { now = (float)(DateTime.Now.Ticks / 10000000.0); }
            if (now - _terra.LastTransitionTime < 3.0f)
                return false;

            _terra.LastTransitionTime = now;

            string missingTerraReq;
            if (!HasTerraAccess(out missingTerraReq))
            {
                APEraPromptUI.CloseNativeWorldPrompt();
                APBootstrap.Log($"[APEntranceManager] Blocked Shimmering Island -> Terra (Map {TerraStartMapNo}). Missing '{missingTerraReq}'.");
                CancelWorldMapTransition();
                RestoreSafePosition();
                NotifyRejection(missingTerraReq);
                return false;
            }

            _terra.SessionActive = true;
            _memoria.SessionActive = false;
            _evilForest.SessionActive = false;
            _cleyra.SessionActive = false;
            _desertPalace.SessionActive = false;
            _earthShrine.SessionActive = false;
            _terra.PreTransport = controlNo;

            EnterWorldDungeonFromMap(
                actor,
                "Terra / Bran Bal / Pandemonium",
                TerraStartMapNo,
                TerraStartScenarioCounter,
                DefaultTerraWorldAbsPos,
                ref _terra.SavedAbsPos,
                ref _terra.HasSavedWorldPos,
                ref _terra.PreScenarioCounter,
                ref _terra.PreWorldMapNo);
            return true;
        }

        /// <summary>
        /// Ensures Disc 4 World Map ScenarioCounter (>= 11090) when loading or returning to the World Map
        /// so Disc 4 effects (such as the Memoria portal above Iifa Tree) and Disc 4 terrain blocks load properly.
        /// </summary>
        public static bool IsFlyingVehicleControl(int controlNo)
        {
            return controlNo == 6 || controlNo == 8 || controlNo == 9;
        }

        /// <summary>
        /// Returns true when an airborne actor is within the trigger cylinder of the aerial Iifa Tree Memoria portal.
        /// </summary>
        public static bool IsWithinMemoriaPortal(Vector3 actorPos, Vector3 portalPos)
        {
            float dx = actorPos.x - portalPos.x;
            float dz = actorPos.z - portalPos.z;
            if ((dx * dx + dz * dz) > 256f) // 16-unit horizontal radius
                return false;

            if (actorPos.y < 22f)
                return false;

            return Math.Abs(actorPos.y - portalPos.y) <= 22f;
        }

        /// <summary>
        /// Memoria WorldConfiguration override rules that keep the open Disc 1 World Map terrain/cities/dungeons
        /// (no Disc 4 Iifa Tree roots blocking paths, Cleyra trunk placed without sandstorm) while enabling the Memoria portal effect.
        /// </summary>
        private static bool CheckMemoriaWorldEntrance()
        {
            try
            {
                return CheckMemoriaWorldEntranceInternal();
            }
            catch
            {
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool CheckMemoriaWorldEntranceInternal()
        {
            if (FF9StateSystem.Instance == null || FF9StateSystem.Instance.mode != 3)
                return false;

            float now = 0f;
            try { now = Time.unscaledTime; } catch { now = (float)(DateTime.Now.Ticks / 10000000.0); }
            if (now - _memoria.LastTransitionTime < 2.5f)
                return false;

            if (!IsFlyingVehicleControl(ff9.w_moveCHRControl_No))
                return false;

            WMActor actor = ff9.w_moveActorPtr;
            if (actor == null || actor.transform == null)
                return false;

            Vector3 actorCheckPos;
            Vector3 portalCheckPos;
            if (ff9.world != null && ff9.world.kWorldPackEffectBlack != null)
            {
                actorCheckPos = actor.transform.position;
                portalCheckPos = ff9.world.kWorldPackEffectBlack.position;
            }
            else
            {
                actorCheckPos = (ff9.world != null) ? ff9.world.GetAbsolutePositionOf(actor.transform) : actor.pos;
                portalCheckPos = (ff9.w_effectLastPos.sqrMagnitude > 1f) ? ff9.w_effectLastPos : MemoriaPortalWorldPos;
            }

            if (!IsWithinMemoriaPortal(actorCheckPos, portalCheckPos))
                return false;

            _memoria.LastTransitionTime = now;

            string missingMemoriaReq;
            if (!HasMemoriaAccess(out missingMemoriaReq))
            {
                APBootstrap.Log($"[APEntranceManager] Aerial Memoria portal blocked: Missing '{missingMemoriaReq}'.");
                CancelWorldMapTransition();

                Vector3 away = actorCheckPos - portalCheckPos;
                away.y = 0f;
                if (away.sqrMagnitude > 0.001f)
                {
                    Vector3 pushDir = away.normalized;
                    Vector3 safePos = actor.pos + pushDir * 8.0f;
                    actor.pos = safePos;
                    actor.transform.position = safePos;
                    actor.lastx = safePos.x;
                    actor.lastz = safePos.z;
                }
                else
                {
                    RestoreSafePosition();
                }

                actor.isMoving = false;
                actor.moveSpeed = 0f;
                NotifyRejection(missingMemoriaReq);
                return false;
            }

            _memoria.SessionActive = true;
            _terra.SessionActive = false;
            _evilForest.SessionActive = false;
            _cleyra.SessionActive = false;
            _desertPalace.SessionActive = false;
            _earthShrine.SessionActive = false;
            _memoria.PreTransport = ff9.w_moveCHRControl_No;
            if (FF9StateSystem.Common?.FF9 != null && FF9StateSystem.Common.FF9.wldMapNo >= 9000)
            {
                _memoria.PreWorldMapNo = FF9StateSystem.Common.FF9.wldMapNo;
            }
            if (FF9StateSystem.EventState != null && FF9StateSystem.EventState.ScenarioCounter >= 11090)
            {
                _memoria.PreScenarioCounter = FF9StateSystem.EventState.ScenarioCounter;
            }

            Vector3 portalAway = actorCheckPos - portalCheckPos;
            portalAway.y = 0f;
            Vector3 safeDir = portalAway.sqrMagnitude > 0.001f ? portalAway.normalized : Vector3.right;
            Vector3 safeLocal = actor.pos + safeDir * 24.0f;
            if (safeLocal.y < MemoriaPortalWorldPos.y)
            {
                safeLocal.y = MemoriaPortalWorldPos.y;
            }
            Vector3 safeAbs = (ff9.world != null && ff9.world.FinishedLoadingBlocks && ff9.world.Blocks != null)
                ? ff9.world.GetAbsolutePositionOf(safeLocal)
                : safeLocal;
            _memoria.SavedAbsPos = safeAbs.sqrMagnitude > 0.001f ? safeAbs : (MemoriaPortalWorldPos + safeDir * 24.0f);
            _memoria.HasSavedWorldPos = true;
            CancelPendingWorldReturn();

            bool novaDragonDefeated = _novaDragonClearedInSession
                || APLocationInterceptor.IsLocationChecked(APBossManager.GetBossLocationId(931));
            int memoriaEntryMap = ResolveMemoriaEntryMap(novaDragonDefeated);

            if (FF9StateSystem.EventState != null)
            {
                ObserveWorldScenarioCounter(FF9StateSystem.EventState.ScenarioCounter);
                int targetCounter = ResolvePreservedWorldScenarioCounter(
                    FF9StateSystem.EventState.ScenarioCounter,
                    _memoria.PreScenarioCounter,
                    HighestWorldScenarioCounter,
                    9008);
                ObserveWorldScenarioCounter(targetCounter);
                FF9StateSystem.EventState.ScenarioCounter = (short)targetCounter;
            }

            if (FF9StateSystem.World != null && FF9StateSystem.World.FF9World != null && FF9StateSystem.World.FF9World.map != null)
            {
                FF9StateSystem.World.FF9World.map.nextMapNo = (short)memoriaEntryMap;
                FF9StateSystem.World.FF9World.map.nextMode = 1;
            }

            ff9.w_frameResult = 4;
            APBootstrap.Log($"[APEntranceManager] Airborne Iifa Tree portal triggered on World Map -> Entering Memoria (Map {memoriaEntryMap}, novaDefeated={novaDragonDefeated}).");
            return true;
        }

    }
}
