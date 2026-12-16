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
        public static string GetRequiredVehicleItem(int controlNo)
        {
            if (controlNo == 7)
                return "Blue Narciss";
            if (controlNo == 8)
                return "Hilda Garde 3";
            if (controlNo == 9)
                return "Invincible";
            return null;
        }

        /// <summary>
        /// Enforces World Map vehicle gating so the player cannot pilot Blue Narciss or Hilda Garde 3 / Invincible
        /// without having unlocked the corresponding Archipelago key item.
        /// </summary>
        public static void EnforceVehicleAccessOnWorldMap()
        {
            try
            {
                EnforceVehicleAccessOnWorldMapInternal();
            }
            catch
            {
            }
        }

        private static WMActor _hiddenPlanePtr = null;
        private static WMActor _lastSyncedPlanePtr = null;
        private static bool _hasHiddenPlane = false;
        private static Vector3 _savedPlaneAbsPos = Vector3.zero;
        private static Vector3 _savedPlaneLocalPos = Vector3.zero;
        private static byte _savedPlaneFlags = 1;
        private static Vector3 _trackedVehicleAbsPos = Vector3.zero;
        private static bool _hasTrackedVehicleAbsPos = false;
        private static bool _trackedVehicleWasAirship = false;
        private static bool _adoptNativeVehiclePosOnNextSync = false;
        private static readonly FieldInfo _worldHudPlanePointerField =
            typeof(WorldHUD).GetField("miniMapPlanePointer", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>
        /// Returns true only for the two playable airship World Maps: 9007 (Hilda Garde 3) and 9008 (Invincible).
        /// Prevents non-airship World Maps >= 9007 (such as 9009, 9010, 9011, 9012) from being misclassified as airships.
        /// </summary>
        public static bool IsAirshipWorldMap(int worldMapNo)
        {
            return worldMapNo == 9007 || worldMapNo == 9008;
        }

        /// <summary>
        /// Returns the playable AP World Map ID to load based on unlocked airships:
        /// 9008 (World_Invincible) when Invincible is unlocked,
        /// 9007 (World_Hilda_Garde_3) when Hilda Garde 3 is unlocked,
        /// otherwise 9003 (World_Blue_Narciss, which hides Blue Narciss when locked).
        /// </summary>
        public static int GetTargetWorldMapNo(int preferredMapNo = 9003)
        {
            if (HasItem("Invincible", allowBypass: false))
                return 9008;
            if (HasItem("Hilda Garde 3", allowBypass: false))
                return 9007;
            return 9003;
        }

        private static float _lastAirshipWorldSwitchTime = -10f;

        /// <summary>
        /// Returns true when the World Map vehicle actor (Blue Narciss / Hilda Garde 3 / Invincible)
        /// should stay hidden because its unlock item has not been received yet.
        /// Keeps the vehicle hidden both on foot (controlNo == 0) and while riding any Chocobo (1..6).
        /// </summary>
        public static bool ShouldHideWorldVehicle(string requiredVehicleItem, bool bypassGates, bool hasItem, int controlNo)
        {
            return !string.IsNullOrEmpty(requiredVehicleItem)
                && !bypassGates
                && !hasItem
                && controlNo <= 6;
        }

        public const float AirshipMinSeparationFromPlayer = 18.0f;
        public static readonly float[] AirshipSpawnCandidateRadii = new float[] { 18.0f, 14.0f, 22.0f, 12.0f };
        public static readonly float[] ChocoboParkCandidateRadii = new float[] { 8.0f, 10.0f, 6.0f, 12.0f };
        public const float ChocoboOverlapTriggerRadius = 5.0f;

        public delegate bool WorldWalkableGroundSampler(Vector3 absPos, out float groundY);

        /// <summary>
        /// Searches concentric rings around <paramref name="originAbsPos"/> for a destination reachable
        /// along an unbroken line of walkable ground steps using <paramref name="groundSampler"/>.
        /// When <paramref name="preferredDirection"/> is non-zero, angles closest to it are tested first.
        /// </summary>
        public static bool TryFindWalkableRingPosition(
            Vector3 originAbsPos,
            float[] candidateRadii,
            WorldWalkableGroundSampler groundSampler,
            out Vector3 safeAbsPos,
            Vector3 preferredDirection = default(Vector3),
            float maxStepHeightDelta = 4.0f,
            float sampleStepLength = 2.0f,
            int angleSteps = 16)
        {
            safeAbsPos = Vector3.zero;
            if (originAbsPos.sqrMagnitude <= 0.001f
                || candidateRadii == null
                || candidateRadii.Length == 0
                || groundSampler == null
                || angleSteps <= 0
                || sampleStepLength <= 0f)
            {
                return false;
            }

            float startY = groundSampler(originAbsPos, out float sampledStartY)
                ? sampledStartY
                : originAbsPos.y;

            bool hasPreferredDir = (preferredDirection.x * preferredDirection.x + preferredDirection.z * preferredDirection.z) > 0.0001f;
            double baseAngle = hasPreferredDir ? Math.Atan2(preferredDirection.z, preferredDirection.x) : 0.0;

            foreach (float radius in candidateRadii)
            {
                if (radius <= 0f)
                    continue;

                int stepCount = Math.Max(1, (int)Math.Ceiling(radius / sampleStepLength));
                for (int i = 0; i < angleSteps; i++)
                {
                    int angleOffset = hasPreferredDir
                        ? ((i == 0) ? 0 : (((i & 1) == 1) ? ((i + 1) / 2) : -(i / 2)))
                        : i;
                    double rad = baseAngle + angleOffset * (Math.PI * 2.0 / angleSteps);
                    float dx = (float)Math.Cos(rad) * radius;
                    float dz = (float)Math.Sin(rad) * radius;

                    bool clearPath = true;
                    float prevY = startY;
                    for (int step = 1; step <= stepCount; step++)
                    {
                        float t = (float)step / stepCount;
                        var sampleAbs = new Vector3(originAbsPos.x + dx * t, prevY, originAbsPos.z + dz * t);
                        if (!groundSampler(sampleAbs, out float stepY)
                            || Math.Abs(stepY - prevY) > maxStepHeightDelta)
                        {
                            clearPath = false;
                            break;
                        }
                        prevY = stepY;
                    }

                    if (clearPath)
                    {
                        safeAbsPos = new Vector3(originAbsPos.x + dx, prevY, originAbsPos.z + dz);
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Resolves a nearby walkable park position for an overlapping Chocobo within
        /// <see cref="ChocoboOverlapTriggerRadius"/> of <paramref name="playerAbsPos"/>.
        /// Returns false and leaves <paramref name="parkAbsPos"/> at <paramref name="chocoAbsPos"/>
        /// if Choco is not overlapping or no walkable ring candidate is available.
        /// </summary>
        public static bool TryResolveChocoboOverlapParkAbsPos(
            Vector3 playerAbsPos,
            Vector3 chocoAbsPos,
            WorldWalkableGroundSampler groundSampler,
            out Vector3 parkAbsPos)
        {
            parkAbsPos = chocoAbsPos;
            if (playerAbsPos.sqrMagnitude <= 0.001f || chocoAbsPos.sqrMagnitude <= 0.001f || groundSampler == null)
                return false;

            if (!IsHorizontallyWithinDistance(chocoAbsPos, playerAbsPos, ChocoboOverlapTriggerRadius))
                return false;

            Vector3 preferredDir = new Vector3(chocoAbsPos.x - playerAbsPos.x, 0f, chocoAbsPos.z - playerAbsPos.z);
            if (TryFindWalkableRingPosition(playerAbsPos, ChocoboParkCandidateRadii, groundSampler, out Vector3 candidatePos, preferredDir))
            {
                parkAbsPos = candidatePos;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Resolves where the World Map vehicle should be positioned when transitioning onto or upgrading to an airship map (9007/9008).
        /// Already-parked airships (<paramref name="trackedVehicleWasAirship"/> == true) keep their exact coordinates unchanged.
        /// First-time airship unlocks relocate away from the player or starting-zone ocean spot.
        /// </summary>
        public static Vector3 ResolveAirshipUpgradeVehiclePos(
            int startingZone,
            Vector3 playerAbsPos,
            Vector3 currentVehicleAbsPos,
            int prevWorldMapNo,
            int nextWorldMapNo,
            bool trackedVehicleWasAirship)
        {
            if (!IsAirshipWorldMap(nextWorldMapNo))
                return currentVehicleAbsPos;

            Vector3 boatDefaultPos = APSpawnManager.GetStartingZoneVehicleWorldAbsPos(startingZone, false);
            bool needsRelocate = !trackedVehicleWasAirship
                || !IsAirshipWorldMap(prevWorldMapNo)
                || currentVehicleAbsPos.sqrMagnitude <= 0.001f
                || IsHorizontallyWithinDistance(currentVehicleAbsPos, boatDefaultPos, 4.0f);

            if (!needsRelocate)
                return currentVehicleAbsPos;

            if (playerAbsPos.sqrMagnitude > 0.001f)
                return new Vector3(playerAbsPos.x + AirshipMinSeparationFromPlayer, playerAbsPos.y, playerAbsPos.z);

            return APSpawnManager.GetStartingZoneVehicleWorldAbsPos(startingZone, true);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TrySampleWalkableWorldGroundHeight(Vector3 absPos, uint[] humanLimit, ff9.s_moveCHRCache cache, out float groundY)
        {
            groundY = absPos.y;
            try
            {
                if (ff9.world == null || !ff9.world.FinishedLoadingBlocks || ff9.world.Blocks == null || humanLimit == null)
                    return false;

                ff9.world.SetAbsolutePositionOf(out Vector3 localPos, absPos);
                if (localPos.sqrMagnitude < 0.001f)
                    return false;

                int topoId = 0;
                if (!ff9.w_cellHit(ref localPos, ref topoId, out int pno, cache, out float height))
                    return false;
                if (pno < 0 || topoId <= 0)
                    return false;
                if (!ff9.w_movementCheckTopographID(humanLimit, topoId))
                    return false;

                groundY = height;
                return true;
            }
            catch
            {
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryFindWalkableRingPosOnWorldMap(
            Vector3 originAbsPos,
            float[] candidateRadii,
            out Vector3 safeAbsPos,
            Vector3 preferredDirection = default(Vector3))
        {
            safeAbsPos = Vector3.zero;
            try
            {
                if (originAbsPos.sqrMagnitude <= 0.001f)
                    return false;
                if (ff9.world == null || !ff9.world.FinishedLoadingBlocks || ff9.world.Blocks == null)
                    return false;
                if (ff9.w_moveCHRControl == null || ff9.w_moveCHRControl.Length == 0 || ff9.w_moveCHRControl[0]?.limit == null)
                    return false;

                uint[] humanLimit = ff9.w_moveCHRControl[0].limit;
                var cache = new ff9.s_moveCHRCache();
                return TryFindWalkableRingPosition(
                    originAbsPos,
                    candidateRadii,
                    (Vector3 sampleAbs, out float groundY) => TrySampleWalkableWorldGroundHeight(sampleAbs, humanLimit, cache, out groundY),
                    out safeAbsPos,
                    preferredDirection);
            }
            catch
            {
            }
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryFindWalkableAirshipSpawnPosOnWorldMap(Vector3 playerAbsPos, out Vector3 safeAbsPos)
        {
            return TryFindWalkableRingPosOnWorldMap(playerAbsPos, AirshipSpawnCandidateRadii, out safeAbsPos);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryRelocateOverlappingChocoboOnWorldMap(Vector3 playerAbsPos)
        {
            try
            {
                WMActor choco = ff9.w_moveChocoboPtr;
                if (choco == null
                    || ff9.world == null
                    || !ff9.world.FinishedLoadingBlocks
                    || ff9.world.Blocks == null
                    || ff9.w_moveCHRControl == null
                    || ff9.w_moveCHRControl.Length == 0
                    || ff9.w_moveCHRControl[0]?.limit == null)
                {
                    return false;
                }

                Vector3 chocoAbsPos = ff9.world.GetAbsolutePositionOf(choco.pos);
                if (chocoAbsPos.sqrMagnitude <= 0.001f
                    || !IsHorizontallyWithinDistance(chocoAbsPos, playerAbsPos, ChocoboOverlapTriggerRadius))
                {
                    return false;
                }

                uint[] humanLimit = ff9.w_moveCHRControl[0].limit;
                var cache = new ff9.s_moveCHRCache();
                if (!TryResolveChocoboOverlapParkAbsPos(
                    playerAbsPos,
                    chocoAbsPos,
                    (Vector3 sampleAbs, out float groundY) => TrySampleWalkableWorldGroundHeight(sampleAbs, humanLimit, cache, out groundY),
                    out Vector3 safeChocoAbsPos))
                {
                    return false;
                }

                ff9.world.SetAbsolutePositionOf(out Vector3 chocoLocalPos, safeChocoAbsPos);
                if (chocoLocalPos.sqrMagnitude < 0.001f)
                    return false;

                choco.pos = chocoLocalPos;
                if (choco.transform != null)
                    choco.transform.position = chocoLocalPos;
                choco.lastx = chocoLocalPos.x;
                choco.lasty = chocoLocalPos.y;
                choco.lastz = chocoLocalPos.z;
                choco.isMoving = false;
                choco.moveSpeed = 0f;
                SyncWorldActorSmoothPosition(choco, chocoLocalPos, resetAllActors: false);
                ResetWorldActorSlice(choco, chocoLocalPos.y, true, false);
                APBootstrap.Log($"[APEntranceManager] Relocated overlapping Chocobo from abs {chocoAbsPos} to walkable abs {safeChocoAbsPos}.");
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Resolves the initial airship spawn coordinate on a first-time unlock (!trackedVehicleWasAirship):
        /// scans a ring around Zidane with 2-unit line-of-walk walkmesh checks via ff9.w_cellHit so the airship
        /// cannot spawn in water, on mountains, or across rivers/cliffs, falling back to ResolveAirshipUpgradeVehiclePos.
        /// Already-parked airships (trackedVehicleWasAirship == true) keep their exact coordinates unchanged.
        /// </summary>
        private static Vector3 ResolveFirstAirshipSpawnAbsPos(
            int startingZone,
            Vector3 playerAbsPos,
            Vector3 currentVehicleAbsPos,
            int prevWorldMapNo,
            int nextWorldMapNo,
            bool trackedVehicleWasAirship)
        {
            if (!IsAirshipWorldMap(nextWorldMapNo))
                return currentVehicleAbsPos;

            Vector3 boatDefaultPos = APSpawnManager.GetStartingZoneVehicleWorldAbsPos(startingZone, false);
            bool needsRelocate = !trackedVehicleWasAirship
                || !IsAirshipWorldMap(prevWorldMapNo)
                || currentVehicleAbsPos.sqrMagnitude <= 0.001f
                || IsHorizontallyWithinDistance(currentVehicleAbsPos, boatDefaultPos, 4.0f);

            if (!needsRelocate)
                return currentVehicleAbsPos;

            if (playerAbsPos.sqrMagnitude > 0.001f && TryFindWalkableAirshipSpawnPosOnWorldMap(playerAbsPos, out Vector3 ringPos))
                return ringPos;

            return ResolveAirshipUpgradeVehiclePos(
                startingZone,
                playerAbsPos,
                currentVehicleAbsPos,
                prevWorldMapNo,
                nextWorldMapNo,
                trackedVehicleWasAirship);
        }

        public static void GetTrackedVehicleState(out bool hasPos, out float x, out float y, out float z, out bool wasAirship)
        {
            hasPos = _hasTrackedVehicleAbsPos && _trackedVehicleAbsPos.sqrMagnitude > 0.001f;
            x = hasPos ? _trackedVehicleAbsPos.x : 0f;
            y = hasPos ? _trackedVehicleAbsPos.y : 0f;
            z = hasPos ? _trackedVehicleAbsPos.z : 0f;
            wasAirship = _trackedVehicleWasAirship;
        }

        public static void RestoreTrackedVehicleState(float x, float y, float z, bool wasAirship)
        {
            Vector3 restored = new Vector3(x, y, z);
            if (restored.sqrMagnitude > 0.001f)
            {
                _trackedVehicleAbsPos = restored;
                _hasTrackedVehicleAbsPos = true;
                _trackedVehicleWasAirship = wasAirship;
                _adoptNativeVehiclePosOnNextSync = false;
                _lastSyncedPlanePtr = null;
            }
            else
            {
                AdoptNativeVehiclePosOnNextWorldMapLoad();
            }
        }

        public static void AdoptNativeVehiclePosOnNextWorldMapLoad()
        {
            _trackedVehicleAbsPos = Vector3.zero;
            _hasTrackedVehicleAbsPos = false;
            _trackedVehicleWasAirship = false;
            _adoptNativeVehiclePosOnNextSync = true;
            _lastSyncedPlanePtr = null;
        }

        public static bool ShouldCaptureWorldReturnOnAirshipUpgrade(bool spawnRequested)
        {
            return !spawnRequested;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SyncVehiclePresenceOnWorldMap()
        {
            WMActor plane = ff9.w_movePlanePtr;
            int wldMapNo = FF9StateSystem.Common?.FF9 != null ? FF9StateSystem.Common.FF9.wldMapNo : 0;
            if (wldMapNo == 9001 || wldMapNo == 9012)
                return;

            int desiredWorldMap = GetTargetWorldMapNo(wldMapNo);

            if (!_hasTrackedVehicleAbsPos)
            {
                bool initAirship = IsAirshipWorldMap(wldMapNo) || IsAirshipWorldMap(desiredWorldMap);
                if (_adoptNativeVehiclePosOnNextSync)
                {
                    if (plane != null && ff9.world != null && ff9.world.FinishedLoadingBlocks && ff9.world.Blocks != null)
                    {
                        _adoptNativeVehiclePosOnNextSync = false;
                        Vector3 nativeAbs = ff9.world.GetAbsolutePositionOf(plane.pos);
                        if (nativeAbs.sqrMagnitude > 0.001f)
                        {
                            _trackedVehicleAbsPos = nativeAbs;
                            _hasTrackedVehicleAbsPos = true;
                            _trackedVehicleWasAirship = IsAirshipWorldMap(wldMapNo);
                            APBootstrap.Log($"[APEntranceManager] Adopted native World Map vehicle position {nativeAbs} (map={wldMapNo}, airship={_trackedVehicleWasAirship}).");
                        }
                    }
                }
                if (!_hasTrackedVehicleAbsPos && !_adoptNativeVehiclePosOnNextSync)
                {
                    _trackedVehicleAbsPos = APSpawnManager.GetStartingZoneVehicleWorldAbsPos(APSpawnManager.GetStartingZone(), initAirship);
                    _hasTrackedVehicleAbsPos = true;
                    _trackedVehicleWasAirship = initAirship;
                }
            }

            if (ff9.w_moveCHRControl_No >= 7 && ff9.w_moveCHRControl_No <= 9 && plane != null
                && ff9.world != null && ff9.world.FinishedLoadingBlocks && ff9.world.Blocks != null)
            {
                Vector3 liveAbs = ff9.world.GetAbsolutePositionOf(plane.pos);
                if (liveAbs.sqrMagnitude > 0.001f)
                {
                    _trackedVehicleAbsPos = liveAbs;
                    _hasTrackedVehicleAbsPos = true;
                    _trackedVehicleWasAirship = ff9.w_moveCHRControl_No >= 8 || IsAirshipWorldMap(wldMapNo);
                    _adoptNativeVehiclePosOnNextSync = false;
                }
            }

            // Upgrade World Map when Progressive Airship unlocks Hilda Garde 3 (9007) or Invincible (9008),
            // whether received one at a time or all at once (e.g. Stiltzkin bundle).
            if (wldMapNo >= 9000 && wldMapNo != 9001 && desiredWorldMap != wldMapNo && ff9.w_moveCHRControl_No == 0)
            {
                float now = 0f;
                try { now = Time.unscaledTime; } catch { now = (float)(DateTime.Now.Ticks / 10000000.0); }
                if (now - _lastAirshipWorldSwitchTime >= 3.0f && ff9.w_moveHumanPtr != null)
                {
                    _lastAirshipWorldSwitchTime = now;
                    bool captureReturn = ShouldCaptureWorldReturnOnAirshipUpgrade(APSpawnManager.IsSpawnRequested);
                    if (captureReturn)
                    {
                        _savedWorldReturnAbsPos = GetWorldActorAbsolutePosition(ff9.w_moveHumanPtr);
                        _hasSavedWorldReturnPos = _savedWorldReturnAbsPos.sqrMagnitude > 0.001f;
                        _returningToWorldMap = _hasSavedWorldReturnPos;
                    }
                    else
                    {
                        CancelPendingWorldReturn();
                        APSpawnManager.ResetSpawnSettleProgress();
                        APSpawnManager.IsSpawnRequested = true;
                    }
                    _worldReturnSettleFrames = 0;
                    _preFieldWorldMapNo = desiredWorldMap;
                    _preFieldTransport = 0;
                    int startingZone = APSpawnManager.GetStartingZone();
                    if (!_hasTrackedVehicleAbsPos)
                    {
                        _trackedVehicleAbsPos = APSpawnManager.GetStartingZoneVehicleWorldAbsPos(startingZone, IsAirshipWorldMap(desiredWorldMap));
                        _hasTrackedVehicleAbsPos = true;
                        _adoptNativeVehiclePosOnNextSync = false;
                    }
                    Vector3 anchorHumanAbs = captureReturn
                        ? _savedWorldReturnAbsPos
                        : APSpawnManager.GetStartingZoneWorldAbsPos(startingZone);
                    _trackedVehicleAbsPos = ResolveFirstAirshipSpawnAbsPos(
                        startingZone,
                        anchorHumanAbs,
                        _trackedVehicleAbsPos,
                        wldMapNo,
                        desiredWorldMap,
                        _trackedVehicleWasAirship);
                    _trackedVehicleWasAirship = IsAirshipWorldMap(desiredWorldMap);

                    int currentSc = FF9StateSystem.EventState != null ? FF9StateSystem.EventState.ScenarioCounter : 11090;
                    ObserveWorldScenarioCounter(currentSc);
                    int restoredSc = ResolvePreservedWorldScenarioCounter(
                        currentSc,
                        _preFieldScenarioCounter,
                        _highestWorldScenarioCounter,
                        desiredWorldMap);
                    ObserveWorldScenarioCounter(restoredSc);
                    if (FF9StateSystem.EventState != null)
                    {
                        FF9StateSystem.EventState.ScenarioCounter = (short)restoredSc;
                    }
                    ff9.w_frameScenePtr = (ushort)restoredSc;

                    if (FF9StateSystem.Common?.FF9 != null)
                    {
                        FF9StateSystem.Common.FF9.wldMapNo = (short)desiredWorldMap;
                    }
                    if (FF9StateSystem.World?.FF9World?.map != null)
                    {
                        FF9StateSystem.World.FF9World.map.nextMapNo = (short)desiredWorldMap;
                        FF9StateSystem.World.FF9World.map.nextMode = 1;
                    }
                    try
                    {
                        if (UIManager.Instance != null && UIManager.Instance.State == UIManager.UIState.WorldHUD)
                        {
                            // Reset State away from WorldHUD so ff9.w_frameMainRoutine's ChangeUIState(WorldHUD)
                            // executes WorldHUD.Show() and clears WorldHUD.Loading=false after the WorldMap->WorldMap reload.
                            UIManager.Instance.State = UIManager.UIState.Initial;
                        }
                    }
                    catch { }
                    APBootstrap.Log($"[APEntranceManager] Airship upgrade unlocked -> Switching World Map {wldMapNo} -> {desiredWorldMap} (ScenarioCounter={restoredSc}).");
                    SceneDirector.Replace("WorldMap", SceneTransition.FadeOutToBlack_FadeIn, true);
                    return;
                }
            }

            string requiredVehicleItem = null;
            if (wldMapNo == 9003)
                requiredVehicleItem = "Blue Narciss";
            else if (wldMapNo == 9008)
                requiredVehicleItem = "Invincible";
            else if (wldMapNo == 9007)
                requiredVehicleItem = "Hilda Garde 3";

            bool shouldHideVehicle = ShouldHideWorldVehicle(
                requiredVehicleItem,
                BypassGates,
                !string.IsNullOrEmpty(requiredVehicleItem) && HasItem(requiredVehicleItem),
                ff9.w_moveCHRControl_No);

            if (plane == null)
            {
                _hiddenPlanePtr = null;
                _hasHiddenPlane = false;
                _lastSyncedPlanePtr = null;
                return;
            }

            if (plane != _lastSyncedPlanePtr && ff9.w_moveCHRControl_No == 0
                && ff9.world != null && ff9.world.FinishedLoadingBlocks && ff9.world.Blocks != null)
            {
                _lastSyncedPlanePtr = plane;
                if (!shouldHideVehicle)
                {
                    if (IsAirshipWorldMap(wldMapNo) && !_trackedVehicleWasAirship)
                    {
                        Vector3 humanAbs = ff9.w_moveHumanPtr != null ? GetWorldActorAbsolutePosition(ff9.w_moveHumanPtr) : Vector3.zero;
                        _trackedVehicleAbsPos = ResolveFirstAirshipSpawnAbsPos(
                            APSpawnManager.GetStartingZone(),
                            humanAbs,
                            _trackedVehicleAbsPos,
                            wldMapNo,
                            wldMapNo,
                            _trackedVehicleWasAirship);
                        _hasTrackedVehicleAbsPos = true;
                        _trackedVehicleWasAirship = true;
                    }
                    if (_hasTrackedVehicleAbsPos && _trackedVehicleAbsPos.sqrMagnitude > 0.001f)
                    {
                        SetWorldVehiclePosition(_trackedVehicleAbsPos);
                    }
                }
            }

            if (shouldHideVehicle)
            {
                if (_hiddenPlanePtr != plane || !_hasHiddenPlane)
                {
                    _hiddenPlanePtr = plane;
                    _hasHiddenPlane = true;
                    _savedPlaneLocalPos = plane.pos;
                    if (_hasTrackedVehicleAbsPos && _trackedVehicleAbsPos.sqrMagnitude > 0.001f)
                    {
                        _savedPlaneAbsPos = _trackedVehicleAbsPos;
                    }
                    else if (ff9.world != null && ff9.world.FinishedLoadingBlocks && ff9.world.Blocks != null)
                    {
                        _savedPlaneAbsPos = ff9.world.GetAbsolutePositionOf(plane.pos);
                    }
                    else
                    {
                        _savedPlaneAbsPos = Vector3.zero;
                    }
                    _savedPlaneFlags = plane.originalActor != null ? plane.originalActor.flags : (byte)1;
                    APBootstrap.Log($"[APEntranceManager] Disabled vehicle on World Map {wldMapNo} (missing '{requiredVehicleItem}').");
                }

                Vector3 offMapPos = new Vector3(0f, -9999f, 0f);
                if (_hasTrackedVehicleAbsPos && _trackedVehicleAbsPos.sqrMagnitude > 0.001f
                    && ff9.world != null && ff9.world.FinishedLoadingBlocks && ff9.world.Blocks != null)
                {
                    Vector3 convertedOffMap;
                    ff9.world.SetAbsolutePositionOf(out convertedOffMap, _trackedVehicleAbsPos);
                    if (convertedOffMap.sqrMagnitude > 0.001f)
                    {
                        offMapPos = new Vector3(convertedOffMap.x, -9999f, convertedOffMap.z);
                    }
                }
                if (plane.pos.y > -5000f)
                {
                    plane.pos = offMapPos;
                    if (plane.transform != null)
                        plane.transform.position = offMapPos;
                    plane.lastx = offMapPos.x;
                    plane.lasty = offMapPos.y;
                    plane.lastz = offMapPos.z;
                    SyncWorldActorSmoothPosition(plane, offMapPos, resetAllActors: false);
                }
                if (plane.transform != null && plane.transform.gameObject.activeSelf)
                {
                    plane.transform.gameObject.SetActive(false);
                }
                if (plane.originalActor != null)
                {
                    // Clear flagShow (1) and set flagCollInhC (2) | flagCollInhNC (4) | flagTalkInh (8)
                    plane.originalActor.flags = (byte)((plane.originalActor.flags & ~1) | 2 | 4 | 8);
                }
                try
                {
                    if (UIManager.World != null && _worldHudPlanePointerField != null)
                    {
                        Component pointerComp = _worldHudPlanePointerField.GetValue(UIManager.World) as Component;
                        if (pointerComp != null && pointerComp.gameObject != null && pointerComp.gameObject.activeSelf)
                        {
                            pointerComp.gameObject.SetActive(false);
                        }
                    }
                }
                catch { }
            }
            else if (_hasHiddenPlane && _hiddenPlanePtr == plane)
            {
                Vector3 targetAbs = (_hasTrackedVehicleAbsPos && _trackedVehicleAbsPos.sqrMagnitude > 0.001f)
                    ? _trackedVehicleAbsPos
                    : _savedPlaneAbsPos;
                Vector3 restorePos = _savedPlaneLocalPos;
                if (targetAbs.sqrMagnitude > 0.001f && ff9.world != null && ff9.world.FinishedLoadingBlocks && ff9.world.Blocks != null)
                {
                    Vector3 converted;
                    ff9.world.SetAbsolutePositionOf(out converted, targetAbs);
                    if (converted.sqrMagnitude > 0.001f)
                    {
                        restorePos = converted;
                    }
                }

                if (plane.transform != null && !plane.transform.gameObject.activeSelf)
                {
                    plane.transform.gameObject.SetActive(true);
                }
                if (plane.originalActor != null)
                {
                    plane.originalActor.flags = (byte)(_savedPlaneFlags | 1);
                }
                plane.pos = restorePos;
                if (plane.transform != null)
                    plane.transform.position = restorePos;
                plane.lastx = restorePos.x;
                plane.lasty = restorePos.y;
                plane.lastz = restorePos.z;
                SyncWorldActorSmoothPosition(plane, restorePos, resetAllActors: false);
                try { ff9.w_movementChrInitSlice(); } catch { }

                _hiddenPlanePtr = null;
                _hasHiddenPlane = false;
                APBootstrap.Log($"[APEntranceManager] Restored vehicle on World Map {wldMapNo}.");
            }
        }

        private static readonly ushort[] _world9008RestoredEntranceTags = new ushort[]
        {
            0x872D, // Iifa Tree (1650/1757; note: World 9008 case 48/0x30)
            0x876D, // Mountain Path (1557)
            0x8869, // Mountain Path (1555)
            0x8A71, // Conde Petie (1500)
            0x8B71, // Conde Petie (1500)
            0x976D, // Cleyra (1000)
            0x9771, // Cleyra (1000)
            0x977D, // South Gate - Bohden Arch (851/855)
            0x9785, // South Gate - Treno Arch (852/856)
            0x9831, // Oeilvert (2250)
            0x986D, // Cleyra (1000)
            0x9871, // Cleyra (1000)
            0x9889, // Observatory Mountain (455)
            0x9895, // Evil Forest (300)
            0x9931, // Oeilvert (2250)
            0x9B91, // North Gate - Burmecia Arch (806)
            0x9B95, // South Gate - Burmecia Gate (853)
            0x9C8D, // South Gate (800)
            0x9C95, // North Gate - Melda Arch (807)
            0x9D8D, // South Gate - Dali Gate (850/854)
            0xA275, // Pinnacle Rocks (1256)
        };

        private static readonly byte[] _world9008RestoredEntranceCases = new byte[]
        {
            0x30, // 0x872D -> Case 48
            0x23, // 0x876D -> Mountain Path (case 35)
            0x24, // 0x8869 -> Mountain Path (case 36)
            0x21, // 0x8A71 -> Conde Petie (case 33)
            0x21, // 0x8B71 -> Conde Petie (case 33)
            0x13, // 0x976D -> Cleyra (case 19)
            0x13, // 0x9771 -> Cleyra (case 19)
            0x10, // 0x977D -> South Gate - Bohden Arch (case 16)
            0x0F, // 0x9785 -> South Gate - Treno Arch (case 15)
            0x2A, // 0x9831 -> Oeilvert (case 42)
            0x13, // 0x986D -> Cleyra (case 19)
            0x13, // 0x9871 -> Cleyra (case 19)
            0x0D, // 0x9889 -> Observatory Mountain (case 13)
            0x04, // 0x9895 -> Evil Forest (case 4)
            0x2A, // 0x9931 -> Oeilvert (case 42)
            0x09, // 0x9B91 -> North Gate - Burmecia Arch (case 9)
            0x07, // 0x9B95 -> South Gate - Burmecia Gate (case 7)
            0x0A, // 0x9C8D -> South Gate (case 10)
            0x08, // 0x9C95 -> North Gate - Melda Arch (case 8)
            0x0B, // 0x9D8D -> South Gate - Dali Gate (case 11)
            0x17, // 0xA275 -> Pinnacle Rocks (case 23)
        };

        // Far-side entrances of one-way tunnels and Desert Palace side entrance (Map 2212) disabled on World Maps 9003/9007/9008.
        private static readonly ushort[] _disabledWorldMapEntranceTags = new ushort[]
        {
            0x8895, // Desert Palace side entrance (2212)
            0x8C71, // Fossil Roo (1425)
            0x9979, // Gizamaluke North (707, Main_x30_y25_T1)
            0x997D, // Gizamaluke North (707, Main_x31_y25_T1)
            0x9A91, // Ice Cavern North (312/311, Main_x36_y26_T1)
        };

        /// <summary>
        /// Patches EVT_WORLD_WORLD08.eb's Object 0 (Entry 0) bytecode buffer to restore the 21 active town/dungeon
        /// cell trigger functions (Conde Petie, Mountain Path, South/North Gate, Observatory Mountain, Pinnacle Rocks, Oeilvert,
        /// Cleyra, Evil Forest) that Square Soft stripped on Disc 4 (9008), and restores the Iifa Tree on-foot entrance case (0x25).
        /// </summary>
        public static byte[] BuildPatchedWorld9008Obj0EbData(byte[] orig)
        {
            if (orig == null || orig.Length < 240)
                return orig;

            int origCount = orig[1];
            if (origCount != 59)
                return orig;

            int addedCount = _world9008RestoredEntranceTags.Length;
            int tableShift = addedCount * 4;
            int origTableEnd = 2 + origCount * 4;
            if (orig.Length < origTableEnd)
                return orig;

            // Calculate size of appended stubs (all 19 entries use the 29-byte standard trigger stub)
            int stubsLength = addedCount * 29;

            byte[] patched = new byte[orig.Length + tableShift + stubsLength];
            patched[0] = orig[0];
            patched[1] = (byte)(origCount + addedCount);

            // 1. Copy existing 59 function table entries, shifting each offset by +tableShift
            for (int i = 0; i < origCount; i++)
            {
                int srcPos = 2 + i * 4;
                ushort tag = (ushort)(orig[srcPos] | (orig[srcPos + 1] << 8));
                ushort off = (ushort)(orig[srcPos + 2] | (orig[srcPos + 3] << 8));
                ushort newOff = (ushort)(off + tableShift);
                patched[srcPos] = (byte)(tag & 0xFF);
                patched[srcPos + 1] = (byte)((tag >> 8) & 0xFF);
                patched[srcPos + 2] = (byte)(newOff & 0xFF);
                patched[srcPos + 3] = (byte)((newOff >> 8) & 0xFF);
            }

            // 2. Copy original function bodies to patched[origTableEnd + tableShift ..]
            int bodyStart = origTableEnd + tableShift;
            int origBodyLen = orig.Length - origTableEnd;
            Buffer.BlockCopy(orig, origTableEnd, patched, bodyStart, origBodyLen);

            // 3. Patch Iifa Tree on-foot case in copied body: 05 D5 27 7D 5B 00 2C 7F -> 05 D5 27 7D 25 00 2C 7F
            for (int i = bodyStart; i <= bodyStart + origBodyLen - 8; i++)
            {
                if (patched[i] == 0x05 && patched[i + 1] == 0xD5 && patched[i + 2] == 0x27 &&
                    patched[i + 3] == 0x7D && patched[i + 4] == 0x5B && patched[i + 5] == 0x00 &&
                    patched[i + 6] == 0x2C && patched[i + 7] == 0x7F)
                {
                    patched[i + 4] = 0x25;
                }
            }

            // 4. Append the 19 restored cell trigger functions and write their table entries
            int writeCursor = bodyStart + origBodyLen;
            for (int i = 0; i < addedCount; i++)
            {
                ushort tag = _world9008RestoredEntranceTags[i];
                byte caseIndex = _world9008RestoredEntranceCases[i];
                ushort newOff = (ushort)(writeCursor - 2); // Offset is relative to ebData[2]

                int tblPos = 2 + (origCount + i) * 4;
                patched[tblPos] = (byte)(tag & 0xFF);
                patched[tblPos + 1] = (byte)((tag >> 8) & 0xFF);
                patched[tblPos + 2] = (byte)(newOff & 0xFF);
                patched[tblPos + 3] = (byte)((newOff >> 8) & 0xFF);

                // Standard WORLD07 cell trigger stub (29 bytes):
                // if (mapvar[0x18] == 100 && !gEventGlobal[0xBE]) { mapvar[0x27] = caseIndex; REQ(0, 6, 11); } RETURN;
                byte[] stub = new byte[]
                {
                    0x05, 0xD5, 0x18, 0x7D, 0x64, 0x00, 0x20, 0xD4, 0xBE, 0x0E, 0x27, 0x7F,
                    0x02, 0x0D, 0x00,
                    0x05, 0xD5, 0x27, 0x7D, caseIndex, 0x00, 0x2C, 0x7F,
                    0x10, 0x00, 0x06, 0x01, 0x0B,
                    0x04
                };
                Buffer.BlockCopy(stub, 0, patched, writeCursor, stub.Length);
                writeCursor += stub.Length;
            }

            return patched;
        }

        /// <summary>
        /// Replaces the first opcode of disabled World Map entrance cell handlers with RETURN (0x04) in-place
        /// so walking onto those cells is silently non-interactive without fade or input lock.
        /// </summary>
        public static int DisableWorldMapEntranceTagsInEbData(byte[] ebData)
        {
            if (ebData == null || ebData.Length < 6)
                return 0;

            int count = ebData[1];
            int tableEnd = 2 + count * 4;
            if (ebData.Length < tableEnd)
                return 0;

            int disabledCount = 0;
            for (int i = 0; i < count; i++)
            {
                int pos = 2 + i * 4;
                ushort tag = (ushort)(ebData[pos] | (ebData[pos + 1] << 8));
                bool isDisabledTag = false;
                for (int j = 0; j < _disabledWorldMapEntranceTags.Length; j++)
                {
                    if (_disabledWorldMapEntranceTags[j] == tag)
                    {
                        isDisabledTag = true;
                        break;
                    }
                }
                if (!isDisabledTag)
                    continue;

                ushort off = (ushort)(ebData[pos + 2] | (ebData[pos + 3] << 8));
                int ip = 2 + off;
                if (ip >= tableEnd && ip < ebData.Length && ebData[ip] != 0x04)
                {
                    ebData[ip] = 0x04;
                    disabledCount++;
                }
            }

            return disabledCount;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void EnsureWorld9008EntrancesPatched()
        {
            try
            {
                int wldMapNo = FF9StateSystem.Common?.FF9 != null ? FF9StateSystem.Common.FF9.wldMapNo : 0;
                if (wldMapNo != 9003 && wldMapNo != 9007 && wldMapNo != 9008)
                    return;

                if (ff9.world == null || !ff9.world.FinishedLoadingBlocks)
                    return;

                EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                if (ee == null)
                    return;

                Obj obj0 = ee.FindObjByUID(0);
                if (obj0 == null || obj0.ebData == null || obj0.ebData.Length < 6)
                    return;

                // Only patch when Obj 0 is not mid-subroutine call so its call stack return offsets don't need rebasing
                if (obj0.sx != 0)
                    return;

                if (wldMapNo == 9008 && obj0.ebData.Length >= 240 && obj0.ebData[1] == 59)
                {
                    int oldTableEnd = 2 + 59 * 4;
                    int tableShift = _world9008RestoredEntranceTags.Length * 4;
                    byte[] patched = BuildPatchedWorld9008Obj0EbData(obj0.ebData);
                    if (patched != null && patched != obj0.ebData)
                    {
                        obj0.ebData = patched;
                        obj0.currentByte = patched;
                        if (ee.allObjsEBData != null && ee.allObjsEBData.Count > 0)
                        {
                            ee.allObjsEBData[0] = patched;
                        }
                        if (obj0.ip >= oldTableEnd && obj0.ip != ee.nil)
                        {
                            obj0.ip += tableShift;
                        }
                        APBootstrap.Log($"[APEntranceManager] Patched World Map 9008 Obj0.ebData (59 -> {patched[1]} functions) to restore active town/dungeon entrances.");
                    }
                }

                int disabledCount = DisableWorldMapEntranceTagsInEbData(obj0.ebData);
                if (disabledCount > 0)
                {
                    APBootstrap.Log($"[APEntranceManager] Disabled {disabledCount} one-way/side entrance cell handler(s) in World Map {wldMapNo} Obj0.ebData.");
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APEntranceManager] EnsureWorld9008EntrancesPatched note: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void EnforceVehicleAccessOnWorldMapInternal()
        {
            if (FF9StateSystem.Instance == null || FF9StateSystem.Instance.mode != 3)
            {
                ClearOnFootWorldTrail();
                return;
            }

            EnsureWorld9008EntrancesPatched();
            SyncVehiclePresenceOnWorldMap();

            WMActor human = ff9.w_moveHumanPtr;
            EventEngine ee = PersistenSingleton<EventEngine>.Instance;
            bool userHasControl = (ee == null || ee.GetUserControl());

            // 1. While safely on foot with user control (and not mid-return settle), record actual visited
            //    ground positions into the breadcrumb trail. Never update while !userHasControl or while settling.
            if (ff9.w_moveCHRControl_No == 0)
            {
                if (human != null && human.isControllable && userHasControl && !IsWorldReturnSettling()
                    && ff9.world != null && ff9.world.FinishedLoadingBlocks && ff9.world.Blocks != null)
                {
                    Vector3 curAbs = ff9.world.GetAbsolutePositionOf(human.pos);
                    RecordOnFootWorldPosition(curAbs);
                }
                return;
            }

            string reqItem = GetRequiredVehicleItem(ff9.w_moveCHRControl_No);
            if (string.IsNullOrEmpty(reqItem) || BypassGates || HasItem(reqItem))
            {
                // Legitimately riding a Chocobo or unlocked vehicle: clear the old on-foot trail so
                // dismounting on another continent starts a fresh trail from the new landing spot.
                ClearOnFootWorldTrail();
                return;
            }

            APBootstrap.Log($"[APEntranceManager] Blocked boarding vehicle controlNo={ff9.w_moveCHRControl_No}: Missing '{reqItem}'.");

            try
            {
                ff9.w_frameSetParameter(28, 0); // Prepare get-off
                ff9.w_frameSetParameter(25, 0);
            }
            catch { }

            if (human != null)
            {
                ff9.w_moveActorPtr = human;
            }

            try
            {
                ff9.w_frameSetParameter(1, 0); // Switch movement back to on-foot
                ff9.w_cameraChange(0, 512);    // Reset camera back to Zidane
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

            if (human != null && human.transform != null)
            {
                human.enabled = true;
                if (!human.transform.gameObject.activeSelf)
                {
                    human.transform.gameObject.SetActive(true);
                }
                if (human.transform.localScale.sqrMagnitude < 0.001f)
                {
                    human.transform.localScale = Vector3.one;
                }
                foreach (Renderer r in human.transform.GetComponentsInChildren<Renderer>(true))
                {
                    r.enabled = true;
                }
                if (human.originalActor != null)
                {
                    human.originalActor.flags |= 1;
                }

                Vector3 targetPos = human.pos;
                if (_hasSafeOnFootWorldPos && ff9.world != null && ff9.world.FinishedLoadingBlocks && ff9.world.Blocks != null)
                {
                    Vector3 converted;
                    ff9.world.SetAbsolutePositionOf(out converted, _safeOnFootWorldAbsPos);
                    if (converted.sqrMagnitude > 0.001f)
                    {
                        targetPos = converted;
                    }
                }

                human.pos = targetPos;
                human.transform.position = targetPos;
                human.lastx = targetPos.x;
                human.lasty = targetPos.y;
                human.lastz = targetPos.z;
                human.isMoving = false;
                human.moveSpeed = 0f;
                human.moveDirection = Vector3.zero;
                human.isControllable = true;

                try
                {
                    byte idx = human.originalActor != null ? human.originalActor.index : (byte)255;
                    if (ff9.w_moveCHRStatus != null && idx < ff9.w_moveCHRStatus.Length && ff9.w_moveCHRStatus[idx] != null)
                    {
                        ff9.w_moveCHRStatus[idx].ground_height = targetPos.y;
                        ff9.w_moveCHRStatus[idx].slice_height = 0f;
                        ff9.w_moveCHRStatus[idx].slice_type = 0;
                    }
                    ff9.w_movementChrInitSlice();
                    ff9.w_movementChrFixBug();
                }
                catch { }
            }

            try
            {
                if (ee != null)
                {
                    ee.SetUserControl(true);
                    if (human?.originalActor != null)
                    {
                        EventContext ctx = APEngineTracer.GetEventContext(ee);
                        if (ctx != null)
                        {
                            ctx.controlUID = human.originalActor.uid;
                            ctx.usercontrol = 1;
                        }
                    }
                    byte[] mapvars = ee.GetMapVar();
                    if (mapvars != null && mapvars.Length > 41)
                    {
                        mapvars[37] = 0;
                        mapvars[41] = 0;
                    }
                }
            }
            catch { }

            RestoreUIControls();
            APEngineTracer.ForceUnfreeze();
            NotifyRejection(reqItem);
        }

        public static readonly string[] UnblockedWorldEnvironmentRules = new string[]
        {
            "Disc4 [Condition=false]",
            "Effect Memoria [Condition=true]",
            "Place Cleyra [Condition=true]",
            "Effect SandStorm [Condition=false]",
        };

        /// <summary>
        /// Applies <see cref="UnblockedWorldEnvironmentRules"/> directly via Memoria.WorldConfiguration.LoadWorldEnvironmentFile
        /// so the unblocked WorldDisc1 terrain + visible Memoria orb work even if the Archipelago mod folder is disabled.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool ApplyUnblockedWorldMapEnvironment()
        {
            try
            {
                Assembly gameAsm = typeof(WMWorld).Assembly;
                Type wcType = gameAsm.GetType("Memoria.WorldConfiguration");
                if (wcType == null)
                    return false;

                MethodInfo loadEnvMethod = wcType.GetMethod(
                    "LoadWorldEnvironmentFile",
                    BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public,
                    null,
                    new Type[] { typeof(string) },
                    null);
                if (loadEnvMethod == null)
                    return false;

                bool allApplied = true;
                for (int i = 0; i < UnblockedWorldEnvironmentRules.Length; i++)
                {
                    object ok = loadEnvMethod.Invoke(null, new object[] { UnblockedWorldEnvironmentRules[i] });
                    if (!(ok is bool) || !(bool)ok)
                        allApplied = false;
                }
                return allApplied;
            }
            catch
            {
                return false;
            }
        }

    }
}
