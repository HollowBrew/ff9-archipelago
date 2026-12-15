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
        public const float OnFootTrailSampleSpacing = 1.0f;
        public const float OnFootTrailTeleportResetDistance = 20.0f;
        public const int OnFootTrailMaxPoints = 64;
        private static readonly List<Vector3> _onFootWorldTrail = new List<Vector3>(OnFootTrailMaxPoints);
        private static Vector3 _safeOnFootWorldAbsPos = Vector3.zero;
        private static bool _hasSafeOnFootWorldPos = false;

        public static bool HasSafeOnFootWorldPosition => _hasSafeOnFootWorldPos;
        public static Vector3 SafeOnFootWorldPosition => _safeOnFootWorldAbsPos;

        /// <summary>
        /// Clears the recorded on-foot World Map breadcrumb trail so boarding a vehicle,
        /// changing scenes, or teleporting can never synthesize a return coordinate from a prior continent.
        /// </summary>
        public static void ClearOnFootWorldTrail()
        {
            _onFootWorldTrail.Clear();
            _safeOnFootWorldAbsPos = Vector3.zero;
            _hasSafeOnFootWorldPos = false;
        }

        /// <summary>
        /// Appends a genuine visited on-foot World Map coordinate to the breadcrumb trail and
        /// updates the safe ejection position using only real visited ground points.
        /// </summary>
        public static void RecordOnFootWorldPosition(Vector3 curAbs)
        {
            if (curAbs.sqrMagnitude <= 0.001f)
                return;

            if (_onFootWorldTrail.Count > 0)
            {
                Vector3 last = _onFootWorldTrail[_onFootWorldTrail.Count - 1];
                float dx = curAbs.x - last.x;
                float dz = curAbs.z - last.z;
                float distSq = dx * dx + dz * dz;
                if (distSq > OnFootTrailTeleportResetDistance * OnFootTrailTeleportResetDistance)
                {
                    _onFootWorldTrail.Clear();
                }
                else if (distSq < OnFootTrailSampleSpacing * OnFootTrailSampleSpacing)
                {
                    if (!_hasSafeOnFootWorldPos)
                    {
                        _safeOnFootWorldAbsPos = curAbs;
                        _hasSafeOnFootWorldPos = true;
                    }
                    return;
                }
            }

            if (_onFootWorldTrail.Count >= OnFootTrailMaxPoints)
            {
                _onFootWorldTrail.RemoveAt(0);
            }
            _onFootWorldTrail.Add(curAbs);

            if (TryGetSafeReturnPositionFromTrail(curAbs, 8.0f, 20.0f, out Vector3 safeEjectPos))
            {
                _safeOnFootWorldAbsPos = safeEjectPos;
                _hasSafeOnFootWorldPos = true;
            }
            else
            {
                _safeOnFootWorldAbsPos = curAbs;
                _hasSafeOnFootWorldPos = true;
            }
        }

        /// <summary>
        /// Selects a genuine visited on-foot breadcrumb behind <paramref name="curAbs"/>
        /// (preferring the most recent visited point within [<paramref name="minBackDist"/>, <paramref name="maxBackDist"/>],
        /// or falling back to the earliest visited point in the current walk within <paramref name="maxBackDist"/>
        /// when the player stepped straight from a vehicle into a gate). Never synthesizes unvisited coordinates.
        /// </summary>
        public static bool TryGetSafeReturnPositionFromTrail(Vector3 curAbs, float minBackDist, float maxBackDist, out Vector3 safePos)
        {
            safePos = Vector3.zero;
            if (_onFootWorldTrail.Count == 0)
                return false;

            float minDistSq = minBackDist * minBackDist;
            float maxDistSq = maxBackDist * maxBackDist;

            for (int i = _onFootWorldTrail.Count - 1; i >= 0; i--)
            {
                Vector3 p = _onFootWorldTrail[i];
                float dx = curAbs.x - p.x;
                float dz = curAbs.z - p.z;
                float distSq = dx * dx + dz * dz;
                if (distSq >= minDistSq && distSq <= maxDistSq)
                {
                    safePos = p;
                    return true;
                }
            }

            for (int i = 0; i < _onFootWorldTrail.Count; i++)
            {
                Vector3 p = _onFootWorldTrail[i];
                float dx = curAbs.x - p.x;
                float dz = curAbs.z - p.z;
                float distSq = dx * dx + dz * dz;
                if (distSq <= maxDistSq)
                {
                    safePos = p;
                    return true;
                }
            }

            return false;
        }

        public static int ResolveRestoredWorldTransport(int savedTransport, int targetWorldMapNo)
        {
            if (savedTransport <= 0)
                return 0;

            if (savedTransport >= 1 && savedTransport <= 6)
                return savedTransport;

            if (savedTransport == 7)
            {
                if (targetWorldMapNo == 9003)
                    return 7;
                if (targetWorldMapNo == 9007)
                    return 8;
                if (targetWorldMapNo == 9008)
                    return 9;
                return 0;
            }

            if (savedTransport == 8 || savedTransport == 9)
            {
                if (targetWorldMapNo == 9008)
                    return 9;
                if (targetWorldMapNo == 9007)
                    return 8;
                return 0;
            }

            return 0;
        }

        /// <summary>
        /// Resolves the World Map transport index when exiting an aerial-only dungeon
        /// (Shimmering Island / Terra or the Memoria portal above Iifa Tree).
        /// Preserves a saved or current flying vehicle (6 = Sky Chocobo, 8 = Hilda Garde 3, 9 = Invincible),
        /// and guarantees a flying fallback matching <paramref name="targetWorldMapNo"/> (9 on 9008,
        /// 8 on 9007, 6 on 9003) so the player never spawns on foot atop impassable mountain terrain
        /// (e.g. after reloading a save inside Terra).
        /// </summary>
        public static int ResolveAerialDungeonReturnTransport(int savedTransport, int currentTransport, int targetWorldMapNo)
        {
            int candidate = savedTransport > 0 ? savedTransport : currentTransport;
            int resolved = ResolveRestoredWorldTransport(candidate, targetWorldMapNo);
            if (IsFlyingVehicleControl(resolved))
                return resolved;

            if (targetWorldMapNo == 9008)
                return 9;
            if (targetWorldMapNo == 9007)
                return 8;
            if (targetWorldMapNo == 9003)
                return 6;
            return resolved;
        }

        public const float AirshipUpgradeHoverAltitude = 30.0f;

        /// <summary>
        /// Lifts a low-altitude or default entry coordinate (e.g. sea-level Blue Narciss savedTransport == 7,
        /// or a ground-level fallback when savedTransport == 0 is restored into a flying vehicle) to a safe
        /// hovering altitude when restored into a flying airship/vehicle, keeping the horizontal XZ entry
        /// position so the vehicle never clips water or mountain terrain.
        /// </summary>
        public static Vector3 ResolveRestoredWorldReturnAbsPos(Vector3 savedAbsPos, int savedTransport, int effectiveTransport)
        {
            if ((savedTransport == 0 || savedTransport == 7) && IsFlyingVehicleControl(effectiveTransport) && savedAbsPos.y < AirshipUpgradeHoverAltitude)
            {
                return new Vector3(savedAbsPos.x, AirshipUpgradeHoverAltitude, savedAbsPos.z);
            }

            return savedAbsPos;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int GetDisc4WorldScenarioCounter(int currentCounter)
        {
            return currentCounter < 11090 ? 11090 : currentCounter;
        }

        /// <summary>
        /// Resolves the World Map / Memoria ScenarioCounter to apply across exits and transitions,
        /// preserving any Disc 4 / Memoria progression (>= 11090) observed so Memoria's scenario is never rewound.
        /// </summary>
        public static int ResolvePreservedWorldScenarioCounter(
            int currentScenarioCounter,
            int savedScenarioCounter,
            int highestObservedScenarioCounter,
            int targetWorldMapNo)
        {
            int best = GetRestoredWorldScenarioCounter(savedScenarioCounter, targetWorldMapNo);
            if (currentScenarioCounter >= 11090 && currentScenarioCounter < 30000 && currentScenarioCounter > best)
                best = currentScenarioCounter;
            if (highestObservedScenarioCounter >= 11090 && highestObservedScenarioCounter < 30000 && highestObservedScenarioCounter > best)
                best = highestObservedScenarioCounter;
            return best;
        }

        /// <summary>
        /// Returns true when the active World Map control index corresponds to a flying vehicle:
        /// Sky Chocobo (6), Hilda Garde 3 (8), or Invincible (9).
        /// </summary>
        public static void UpdateWorldReturnPosition()
        {
            try
            {
                if (FF9StateSystem.Instance == null || FF9StateSystem.Instance.mode != 3)
                    return;

                if (!_evilForest.Returning && !_cleyra.Returning && !_desertPalace.Returning && !_earthShrine.Returning && !_estoGaza.Returning && !_terra.Returning && !_memoria.Returning && !_returningToWorldMap)
                {
                    LogPostRestoreDrift();
                    return;
                }

                if (FF9StateSystem.EventState != null)
                {
                    int currentSc = FF9StateSystem.EventState.ScenarioCounter;
                    ObserveWorldScenarioCounter(currentSc);
                    int currentWld = FF9StateSystem.Common?.FF9?.wldMapNo ?? 9003;
                    int preserved = ResolvePreservedWorldScenarioCounter(
                        currentSc,
                        _preFieldScenarioCounter,
                        _highestWorldScenarioCounter,
                        currentWld);
                    if (currentSc < preserved)
                    {
                        FF9StateSystem.EventState.ScenarioCounter = (short)preserved;
                    }
                }

                if (_evilForest.Returning && _evilForest.HasSavedWorldPos)
                {
                    Vector3 absTargetPos = _evilForest.SavedAbsPos.sqrMagnitude > 0.001f
                        ? _evilForest.SavedAbsPos
                        : DefaultEvilForestWorldAbsPos;
                    ApplySavedWorldReturnPosition(absTargetPos, ref _evilForest.Returning, ref _evilForest.ReturnSettleFrames, "Evil Forest");
                    return;
                }

                if (_cleyra.Returning && _cleyra.HasSavedWorldPos)
                {
                    Vector3 absTargetPos = _cleyra.SavedAbsPos.sqrMagnitude > 0.001f
                        ? _cleyra.SavedAbsPos
                        : DefaultCleyraWorldAbsPos;
                    ApplySavedWorldReturnPosition(absTargetPos, ref _cleyra.Returning, ref _cleyra.ReturnSettleFrames, "Cleyra");
                    return;
                }

                if (_desertPalace.Returning && _desertPalace.HasSavedWorldPos)
                {
                    Vector3 absTargetPos = _desertPalace.SavedAbsPos.sqrMagnitude > 0.001f
                        ? _desertPalace.SavedAbsPos
                        : DefaultDesertPalaceWorldAbsPos;
                    ApplySavedWorldReturnPosition(absTargetPos, ref _desertPalace.Returning, ref _desertPalace.ReturnSettleFrames, "Desert Palace");
                    return;
                }

                if (_earthShrine.Returning && _earthShrine.HasSavedWorldPos)
                {
                    Vector3 absTargetPos = _earthShrine.SavedAbsPos.sqrMagnitude > 0.001f
                        ? _earthShrine.SavedAbsPos
                        : DefaultEarthShrineWorldAbsPos;
                    ApplySavedWorldReturnPosition(absTargetPos, ref _earthShrine.Returning, ref _earthShrine.ReturnSettleFrames, "Earth Shrine");
                    return;
                }

                if (_estoGaza.Returning)
                {
                    Vector3 absTargetPos = (_estoGaza.HasSavedWorldPos && _estoGaza.SavedAbsPos.sqrMagnitude > 0.001f)
                        ? _estoGaza.SavedAbsPos
                        : DefaultEstoGazaWorldAbsPos;
                    ApplySavedWorldReturnPosition(absTargetPos, ref _estoGaza.Returning, ref _estoGaza.ReturnSettleFrames, "Esto Gaza", _estoGaza.PreTransport);
                    return;
                }

                if (_terra.Returning)
                {
                    int currentWldMapNo = FF9StateSystem.Common?.FF9?.wldMapNo ?? 9008;
                    int currentTransport = 0;
                    try
                    {
                        byte[] evGlob = FF9StateSystem.EventState?.gEventGlobal;
                        if (evGlob != null && evGlob.Length > 190)
                            currentTransport = evGlob[190];
                    }
                    catch { }

                    int terraTransport = ResolveAerialDungeonReturnTransport(_terra.PreTransport, currentTransport, currentWldMapNo);
                    _terra.PreTransport = terraTransport;

                    Vector3 absTargetPos = (_terra.HasSavedWorldPos && _terra.SavedAbsPos.sqrMagnitude > 0.001f)
                        ? _terra.SavedAbsPos
                        : DefaultTerraWorldAbsPos;
                    if (IsFlyingVehicleControl(terraTransport) && absTargetPos.y < AirshipUpgradeHoverAltitude)
                    {
                        absTargetPos = new Vector3(absTargetPos.x, AirshipUpgradeHoverAltitude, absTargetPos.z);
                    }
                    ApplySavedWorldReturnPosition(absTargetPos, ref _terra.Returning, ref _terra.ReturnSettleFrames, "Terra", terraTransport);
                    return;
                }

                if (_memoria.Returning && _memoria.HasSavedWorldPos)
                {
                    Vector3 absTargetPos = _memoria.SavedAbsPos.sqrMagnitude > 0.001f
                        ? _memoria.SavedAbsPos
                        : MemoriaPortalWorldPos + new Vector3(24.0f, 0f, 0f);
                    ApplySavedWorldReturnPosition(absTargetPos, ref _memoria.Returning, ref _memoria.ReturnSettleFrames, "Memoria", _memoria.PreTransport);
                    return;
                }

                if (_returningToWorldMap)
                {
                    Vector3 absTargetPos = (_hasSavedWorldReturnPos && _savedWorldReturnAbsPos.sqrMagnitude > 0.001f)
                        ? _savedWorldReturnAbsPos
                        : DefaultWorldReturnAbsPos;
                    string label = string.IsNullOrEmpty(_lastExitedTownName) ? "World Map" : _lastExitedTownName;
                    ApplySavedWorldReturnPosition(absTargetPos, ref _returningToWorldMap, ref _worldReturnSettleFrames, label, _preFieldTransport);
                    return;
                }
            }
            catch
            {
            }
        }

        public const float WorldReturnMinSettleSeconds = 0.75f;
        public const float WorldReturnMinStableSeconds = 0.30f;
        public const float WorldReturnMaxSettleSeconds = 2.50f;
        public const float PostRestoreDriftWindowSeconds = 2.00f;
        public const float PostRestoreLogIntervalSeconds = 0.50f;
        public const float WorldReturnMaxDeltaTime = 0.10f;

        public const int PostRestoreMaxResnaps = 3;
        public const float PostRestoreSingleFrameJumpDistSq = 64f; // > 8 units in a single frame
        private static float _activeReturnSettleSeconds = 0f;
        private static float _activeReturnStableSeconds = 0f;
        private static float _postRestoreRemainingSeconds = 0f;
        private static float _postRestoreNextLogSeconds = 0f;
        private static bool _postRestoreLoggedInitial = false;
        private static Vector3 _postRestoreTarget;
        private static Vector3 _postRestoreAbsTarget;
        private static Vector3 _postRestoreLastAbsPos;
        private static bool _postRestoreHasLastAbsPos = false;
        private static bool _postRestorePlayerWalked = false;
        private static int _postRestoreResnapCount = 0;
        private static string _postRestoreLabel = "";

        /// <summary>
        /// Returns Unity's unscaled frame delta time, falling back to 1/60s in offline unit tests.
        /// </summary>
        public static float GetUnscaledDeltaTime()
        {
            try
            {
                return GetUnityUnscaledDeltaTime();
            }
            catch
            {
                return 1f / 60f;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static float GetUnityUnscaledDeltaTime()
        {
            float dt = Time.unscaledDeltaTime;
            return dt > 0f ? dt : (1f / 60f);
        }

        private static bool IsWorldReturnSettling()
        {
            return _returningToWorldMap
                || _evilForest.Returning
                || _cleyra.Returning
                || _desertPalace.Returning
                || _earthShrine.Returning
                || _estoGaza.Returning
                || _terra.Returning
                || _memoria.Returning;
        }

        /// <summary>
        /// Cancels any active field-to-world return settle or post-restore drift re-snap
        /// (e.g. when the player presses F8 on the World Map to reset to their starting zone).
        /// </summary>
        public static void CancelPendingWorldReturn()
        {
            _returningToWorldMap = false;
            _worldReturnSettleFrames = 0;
            _evilForest.Returning = false;
            _evilForest.ReturnSettleFrames = 0;
            _cleyra.Returning = false;
            _cleyra.ReturnSettleFrames = 0;
            _desertPalace.Returning = false;
            _desertPalace.ReturnSettleFrames = 0;
            _earthShrine.Returning = false;
            _earthShrine.ReturnSettleFrames = 0;
            _estoGaza.Returning = false;
            _estoGaza.ReturnSettleFrames = 0;
            _terra.Returning = false;
            _terra.ReturnSettleFrames = 0;
            _memoria.Returning = false;
            _memoria.ReturnSettleFrames = 0;
            _activeReturnSettleSeconds = 0f;
            _activeReturnStableSeconds = 0f;
            _postRestoreRemainingSeconds = 0f;
            _postRestoreNextLogSeconds = 0f;
            _postRestoreLoggedInitial = false;
            _postRestoreHasLastAbsPos = false;
            _postRestorePlayerWalked = false;
            _postRestoreResnapCount = 0;
            ClearOnFootWorldTrail();
        }

        /// <summary>
        /// Evaluates whether a World Map return position has survived long enough without engine snap-back
        /// to release the settle lock (legacy frame-count overload preserved for backwards compatibility).
        /// </summary>
        public static bool ShouldReleaseWorldReturnSettle(int settleFrames, ref int consecutiveStableFrames, bool preSetWithinTarget, bool userHasControl)
        {
            if (preSetWithinTarget && userHasControl)
                consecutiveStableFrames++;
            else
                consecutiveStableFrames = 0;

            return settleFrames >= 45 && consecutiveStableFrames >= 15;
        }

        /// <summary>
        /// FPS-independent World Map settle release guard: clamps per-frame deltaTime so loading hitches
        /// cannot skip the window, and requires real elapsed wall-clock time so 144/240+ FPS monitors do not
        /// release before FF9's 20 TPS World Map init script finishes placing the actor.
        /// </summary>
        public static bool ShouldReleaseWorldReturnSettle(
            float deltaTime,
            ref float settleElapsedSeconds,
            ref float consecutiveStableSeconds,
            bool preSetWithinTarget,
            bool userHasControl)
        {
            float dt = deltaTime < 0f ? 0f : (deltaTime > WorldReturnMaxDeltaTime ? WorldReturnMaxDeltaTime : deltaTime);
            settleElapsedSeconds += dt;
            if (preSetWithinTarget && userHasControl)
                consecutiveStableSeconds += dt;
            else
                consecutiveStableSeconds = 0f;

            return (settleElapsedSeconds >= WorldReturnMinSettleSeconds
                && consecutiveStableSeconds >= WorldReturnMinStableSeconds)
                || settleElapsedSeconds >= WorldReturnMaxSettleSeconds;
        }

        /// <summary>
        /// Returns true when a post-restore World Map actor position has jumped suddenly in a single frame
        /// before the player walked away on foot (catching Alexandria Disc 1's ~21-unit snap-back without
        /// yanking walking players back to exits or fighting unwalkable engine corrections indefinitely).
        /// </summary>
        public static bool ShouldResnapPostRestoreDrift(float horizDistSq, bool isFlying, bool isMoving)
        {
            return ShouldResnapPostRestoreDrift(horizDistSq, horizDistSq, isFlying, isMoving, false, 0);
        }

        public static bool ShouldResnapPostRestoreDrift(
            float horizDistSq,
            float frameDeltaHorizDistSq,
            bool isFlying,
            bool isMoving,
            bool playerWalkedAway,
            int resnapCount)
        {
            if (isFlying || playerWalkedAway || resnapCount >= PostRestoreMaxResnaps)
                return false;

            if (frameDeltaHorizDistSq < PostRestoreSingleFrameJumpDistSq)
                return false;

            return horizDistSq > 3600f || (!isMoving && horizDistSq > 225f);
        }

        /// <summary>
        /// Diagnostic and safety net: for ~2.0 real seconds after a World Map return placement is released
        /// (FPS-independent), log where the engine leaves the player (local + absolute) and re-snap only if a
        /// delayed spawn script teleports the actor in a single-frame jump before the player walks away.
        /// </summary>
        private static void LogPostRestoreDrift()
        {
            if (_postRestoreRemainingSeconds <= 0f)
                return;

            float dt = GetUnscaledDeltaTime();
            if (dt < 0f) dt = 0f;
            if (dt > WorldReturnMaxDeltaTime) dt = WorldReturnMaxDeltaTime;
            _postRestoreRemainingSeconds -= dt;
            if (_postRestoreRemainingSeconds < 0f)
                _postRestoreRemainingSeconds = 0f;

            WMActor actor = ff9.w_moveActorPtr ?? ff9.w_moveHumanPtr;
            if (actor == null || actor.transform == null || ff9.world == null)
                return;

            Vector3 abs = ff9.world.GetAbsolutePositionOf(actor.pos);
            Vector3 d = abs - _postRestoreAbsTarget;
            float horizDistSq = d.x * d.x + d.z * d.z;
            Vector3 prevAbs = _postRestoreHasLastAbsPos ? _postRestoreLastAbsPos : _postRestoreAbsTarget;
            Vector3 frameDelta = abs - prevAbs;
            float frameDeltaHorizDistSq = frameDelta.x * frameDelta.x + frameDelta.z * frameDelta.z;

            if (!_postRestorePlayerWalked
                && frameDeltaHorizDistSq < PostRestoreSingleFrameJumpDistSq
                && horizDistSq > 4f
                && (actor.isMoving || frameDeltaHorizDistSq > 0.01f))
            {
                _postRestorePlayerWalked = true;
            }

            if (ShouldResnapPostRestoreDrift(
                horizDistSq,
                frameDeltaHorizDistSq,
                IsFlyingVehicleControl(ff9.w_moveCHRControl_No),
                actor.isMoving,
                _postRestorePlayerWalked,
                _postRestoreResnapCount))
            {
                _postRestoreResnapCount++;
                Vector3 reTarget;
                ff9.world.SetAbsolutePositionOf(out reTarget, _postRestoreAbsTarget);
                if (reTarget.sqrMagnitude >= 0.001f)
                {
                    ApplyAndWrapWorldActorPosition(actor, _postRestoreAbsTarget, ref reTarget);
                    _postRestoreLastAbsPos = _postRestoreAbsTarget;
                    _postRestoreHasLastAbsPos = true;
                    APBootstrap.Log(string.Format(
                        "[APEntranceManager] PostRestore({0}) caught late snap-back ({1}/{2}, drift ({3:F1}, {4:F1}, {5:F1})), re-snapped to abs ({6:F1}, {7:F1}, {8:F1}).",
                        _postRestoreLabel, _postRestoreResnapCount, PostRestoreMaxResnaps, d.x, d.y, d.z,
                        _postRestoreAbsTarget.x, _postRestoreAbsTarget.y, _postRestoreAbsTarget.z));
                }
                return;
            }

            _postRestoreLastAbsPos = abs;
            _postRestoreHasLastAbsPos = true;

            bool shouldLog = false;
            if (!_postRestoreLoggedInitial)
            {
                _postRestoreLoggedInitial = true;
                shouldLog = true;
            }
            else if (_postRestoreRemainingSeconds <= 0f)
            {
                shouldLog = true;
            }
            else if (_postRestoreRemainingSeconds <= _postRestoreNextLogSeconds)
            {
                _postRestoreNextLogSeconds = _postRestoreRemainingSeconds - PostRestoreLogIntervalSeconds;
                shouldLog = true;
            }

            if (!shouldLog)
                return;

            APBootstrap.Log(string.Format(
                "[APEntranceManager] PostRestore({0}) t-{1:F2}s: actor local ({2:F1}, {3:F1}, {4:F1}) abs ({5:F1}, {6:F1}, {7:F1}); requested abs ({8:F1}, {9:F1}, {10:F1}); drift ({11:F1}, {12:F1}, {13:F1}).",
                _postRestoreLabel, _postRestoreRemainingSeconds, actor.pos.x, actor.pos.y, actor.pos.z, abs.x, abs.y, abs.z,
                _postRestoreAbsTarget.x, _postRestoreAbsTarget.y, _postRestoreAbsTarget.z, d.x, d.y, d.z));
        }

        private static readonly MethodInfo _wmWorldWrapMethod =
            typeof(WMWorld).GetMethod("Wrap", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        private static readonly PropertyInfo _smoothFrameWorldSkipProp =
            typeof(WMWorld).Assembly.GetType("Memoria.SmoothFrameUpdater_World")?.GetProperty("Skip", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        /// <summary>
        /// Clears Memoria's 60 FPS SmoothFrameUpdater_World interpolation cache for an actor (and optionally all world actors/camera)
        /// so SmoothFrameUpdater_World.Apply / ResetState does not snap the actor back to its pre-teleport position on the next frame.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void SyncWorldActorSmoothPosition(WMActor actor, Vector3 localPos, bool resetAllActors = false)
        {
            try
            {
                if (actor != null)
                {
                    actor._smoothUpdateRegistered = false;
                    actor._smoothUpdatePosPrevious = localPos;
                    actor._smoothUpdatePosActual = localPos;
                }
                if (resetAllActors && _smoothFrameWorldSkipProp != null)
                {
                    _smoothFrameWorldSkipProp.SetValue(null, 2, null);
                }
            }
            catch { }
        }

        private static void ApplyAndWrapWorldActorPosition(WMActor actor, Vector3 absTargetPos, ref Vector3 localTargetPos)
        {
            actor.pos = localTargetPos;
            actor.transform.position = localTargetPos;

            try
            {
                if (ff9.world != null && _wmWorldWrapMethod != null && (ff9.world.Settings == null || ff9.world.Settings.WrapWorld))
                {
                    for (int i = 0; i < 16; i++)
                    {
                        object res = _wmWorldWrapMethod.Invoke(ff9.world, null);
                        if (res is bool wrappedDone && wrappedDone)
                            break;
                    }
                    Vector3 wrappedTarget;
                    ff9.world.SetAbsolutePositionOf(out wrappedTarget, absTargetPos);
                    if (wrappedTarget.sqrMagnitude >= 0.001f)
                    {
                        if (localTargetPos.y > wrappedTarget.y && IsFlyingVehicleControl(ff9.w_moveCHRControl_No))
                        {
                            wrappedTarget.y = localTargetPos.y;
                        }
                        localTargetPos = wrappedTarget;
                        actor.pos = localTargetPos;
                        actor.transform.position = localTargetPos;
                    }
                }
            }
            catch { }

            actor.lastx = localTargetPos.x;
            actor.lasty = localTargetPos.y;
            actor.lastz = localTargetPos.z;
            SyncWorldActorSmoothPosition(actor, localTargetPos, resetAllActors: true);
        }

        private static WMActor GetWorldVehicleActor(int transport)
        {
            if (transport >= 1 && transport <= 6)
                return ff9.w_moveChocoboPtr;
            if (transport == 7 || transport == 8 || transport == 9)
                return ff9.w_movePlanePtr ?? ff9.w_moveActorPtr;
            return ff9.w_moveHumanPtr ?? ff9.w_moveActorPtr;
        }

        private static void ResetWorldActorSlice(WMActor actor, float groundHeight, bool callInitSlice, bool callFixBug)
        {
            try
            {
                byte idx = actor != null && actor.originalActor != null ? actor.originalActor.index : (byte)255;
                if (ff9.w_moveCHRStatus != null && idx < ff9.w_moveCHRStatus.Length && ff9.w_moveCHRStatus[idx] != null)
                {
                    ff9.s_moveCHRStatus status = ff9.w_moveCHRStatus[idx];
                    status.ground_height = groundHeight;
                    status.slice_height = 0f;
                    status.slice_type = 0;
                }
                if (callInitSlice)
                    ff9.w_movementChrInitSlice();
                if (callFixBug)
                    ff9.w_movementChrFixBug();
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APEntranceManager] InitSlice note: {ex.Message}");
            }
        }

        /// <summary>
        /// Converts an absolute Gaia World Map coordinate to local block coordinates, wraps WMWorld blocks
        /// around the target continent, and snaps the actor + transform + last-position fields.
        /// </summary>
        public static bool SnapAndWrapWorldActor(WMActor actor, Vector3 absTargetPos)
        {
            try
            {
                return SnapAndWrapWorldActorInternal(actor, absTargetPos);
            }
            catch
            {
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool SnapAndWrapWorldActorInternal(WMActor actor, Vector3 absTargetPos)
        {
            if (actor == null || actor.transform == null || ff9.world == null || !ff9.world.FinishedLoadingBlocks || ff9.world.Blocks == null)
                return false;

            Vector3 localTargetPos;
            ff9.world.SetAbsolutePositionOf(out localTargetPos, absTargetPos);
            if (localTargetPos.sqrMagnitude < 0.001f)
                return false;

            ApplyAndWrapWorldActorPosition(actor, absTargetPos, ref localTargetPos);
            actor.isMoving = false;
            actor.moveSpeed = 0f;
            ResetWorldActorSlice(actor, localTargetPos.y, true, false);
            return true;
        }

        /// <summary>
        /// Places the World Map ship/airship actor (ff9.w_movePlanePtr / obj6_WM) at the given
        /// absolute Gaia coordinate (and updates saved hidden-vehicle coordinates if currently gated).
        /// Should be called after the player actor has wrapped WMWorld blocks to the target continent.
        /// </summary>
        public static bool SetWorldVehiclePosition(Vector3 absVehiclePos)
        {
            if (absVehiclePos.sqrMagnitude > 0.001f)
            {
                _trackedVehicleAbsPos = absVehiclePos;
                _hasTrackedVehicleAbsPos = true;
                _adoptNativeVehiclePosOnNextSync = false;
                _savedPlaneAbsPos = absVehiclePos;
            }

            try
            {
                return SetWorldVehiclePositionInternal(absVehiclePos);
            }
            catch
            {
                return false;
            }
        }

        public static bool SetWorldVehiclePosition(Vector3 absVehiclePos, bool isAirship)
        {
            _trackedVehicleWasAirship = isAirship;
            return SetWorldVehiclePosition(absVehiclePos);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool SetWorldVehiclePositionInternal(Vector3 absVehiclePos)
        {
            if (ff9.world == null || !ff9.world.FinishedLoadingBlocks || ff9.world.Blocks == null)
                return false;

            Vector3 localVehiclePos;
            ff9.world.SetAbsolutePositionOf(out localVehiclePos, absVehiclePos);
            if (localVehiclePos.sqrMagnitude < 0.001f)
                return false;

            _savedPlaneLocalPos = localVehiclePos;

            WMActor plane = ff9.w_movePlanePtr;
            if (plane == null)
                return false;

            if (_hasHiddenPlane && _hiddenPlanePtr == plane)
            {
                if (plane.originalActor?.pos != null && plane.originalActor.pos.Length >= 3)
                {
                    plane.originalActor.pos[0] = absVehiclePos.x * 256f;
                    plane.originalActor.pos[1] = absVehiclePos.y * 256f;
                    plane.originalActor.pos[2] = absVehiclePos.z * 256f;
                }
                return true;
            }

            plane.pos = localVehiclePos;
            if (plane.transform != null)
                plane.transform.position = localVehiclePos;
            plane.lastx = localVehiclePos.x;
            plane.lasty = localVehiclePos.y;
            plane.lastz = localVehiclePos.z;
            plane.isMoving = false;
            plane.moveSpeed = 0f;
            SyncWorldActorSmoothPosition(plane, localVehiclePos, resetAllActors: false);
            ResetWorldActorSlice(plane, localVehiclePos.y, true, false);
            return true;
        }

        private static void ApplySavedWorldReturnPosition(Vector3 absTargetPos, ref bool activeFlag, ref int settleFrames, string regionLabel, int restoredTransport = 0)
        {
            if (ff9.world == null || !ff9.world.FinishedLoadingBlocks || ff9.world.Blocks == null)
                return;

            int currentWldMapNo = FF9StateSystem.Common?.FF9?.wldMapNo ?? 9003;
            int effectiveTransport = ResolveRestoredWorldTransport(restoredTransport, currentWldMapNo);
            absTargetPos = ResolveRestoredWorldReturnAbsPos(absTargetPos, restoredTransport, effectiveTransport);

            WMActor actor = GetWorldVehicleActor(effectiveTransport);
            if (actor == null || actor.transform == null)
                return;

            Vector3 preSetAbs = ff9.world.GetAbsolutePositionOf(actor.pos);
            bool preSetWithinTarget = IsHorizontallyWithinDistance(preSetAbs, absTargetPos, 4.0f);

            Vector3 targetPos;
            ff9.world.SetAbsolutePositionOf(out targetPos, absTargetPos);
            if (targetPos.sqrMagnitude < 0.001f)
                return;

            if (IsFlyingVehicleControl(effectiveTransport) && targetPos.y < absTargetPos.y)
            {
                targetPos.y = absTargetPos.y;
            }

            // Restore active vehicle control (or foot = 0)
            ff9.w_moveActorPtr = actor;
            ff9.w_moveCHRControl_No = (sbyte)effectiveTransport;
            if (ff9.w_moveCHRControl != null && effectiveTransport >= 0 && effectiveTransport < ff9.w_moveCHRControl.Length)
            {
                ff9.w_moveCHRControlPtr = ff9.w_moveCHRControl[effectiveTransport];
            }
            if (FF9StateSystem.EventState != null && FF9StateSystem.EventState.gEventGlobal != null && FF9StateSystem.EventState.gEventGlobal.Length > 190)
            {
                FF9StateSystem.EventState.gEventGlobal[190] = (byte)effectiveTransport;
            }

            // When returning on foot, move any overlapping Chocobo aside so Zidane doesn't spawn inside it
            if (effectiveTransport == 0 && ff9.w_moveChocoboPtr != null && IsHorizontallyWithinDistance(ff9.w_moveChocoboPtr.pos, targetPos, 10f))
            {
                Vector3 chocoParkPos = new Vector3(targetPos.x, targetPos.y, targetPos.z - 20f);
                ff9.w_moveChocoboPtr.pos = chocoParkPos;
                if (ff9.w_moveChocoboPtr.transform != null)
                {
                    ff9.w_moveChocoboPtr.transform.position = chocoParkPos;
                }
                ff9.w_moveChocoboPtr.lastx = chocoParkPos.x;
                ff9.w_moveChocoboPtr.lasty = chocoParkPos.y;
                ff9.w_moveChocoboPtr.lastz = chocoParkPos.z;
            }

            ApplyAndWrapWorldActorPosition(actor, absTargetPos, ref targetPos);
            actor.isMoving = false;
            actor.moveSpeed = 0f;
            actor.isControllable = true;

            if (effectiveTransport == 0 && _hasTrackedVehicleAbsPos)
            {
                if (IsAirshipWorldMap(currentWldMapNo) && !_trackedVehicleWasAirship)
                {
                    _trackedVehicleAbsPos = ResolveFirstAirshipSpawnAbsPos(
                        APSpawnManager.GetStartingZone(),
                        absTargetPos,
                        _trackedVehicleAbsPos,
                        currentWldMapNo,
                        currentWldMapNo,
                        _trackedVehicleWasAirship);
                    _trackedVehicleWasAirship = true;
                }
                SetWorldVehiclePosition(_trackedVehicleAbsPos);
            }

            bool blocksReadyAfterWrap = ff9.world == null || ff9.world.FinishedLoadingBlocks;
            if (!IsFlyingVehicleControl(effectiveTransport) && blocksReadyAfterWrap)
            {
                ResetWorldActorSlice(actor, targetPos.y, true, false);
            }

            bool userHasControl = true;
            try
            {
                EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                if (ee != null && !ee.GetUserControl())
                {
                    ee.SetUserControl(true);
                }
                if (ee != null)
                {
                    userHasControl = ee.GetUserControl();
                }
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.SetPlayerControlEnable(true, null);
                    UIManager.Instance.IsPlayerControlEnable = true;
                    if (effectiveTransport <= 6)
                    {
                        UIManager.Instance.SetMenuControlEnable(true);
                        UIManager.Instance.IsMenuControlEnable = true;
                    }
                }
            }
            catch { }

            if (settleFrames == 0)
            {
                _activeReturnSettleSeconds = 0f;
                _activeReturnStableSeconds = 0f;
            }

            settleFrames++;
            if (ShouldReleaseWorldReturnSettle(GetUnscaledDeltaTime(), ref _activeReturnSettleSeconds, ref _activeReturnStableSeconds, preSetWithinTarget, userHasControl))
            {
                int settledFrameCount = settleFrames;
                float settledSeconds = _activeReturnSettleSeconds;
                activeFlag = false;
                settleFrames = 0;
                _activeReturnSettleSeconds = 0f;
                _activeReturnStableSeconds = 0f;
                _postRestoreRemainingSeconds = PostRestoreDriftWindowSeconds;
                _postRestoreNextLogSeconds = PostRestoreDriftWindowSeconds - PostRestoreLogIntervalSeconds;
                _postRestoreLoggedInitial = false;
                _postRestoreTarget = targetPos;
                _postRestoreAbsTarget = absTargetPos;
                _postRestoreLastAbsPos = absTargetPos;
                _postRestoreHasLastAbsPos = true;
                _postRestorePlayerWalked = false;
                _postRestoreResnapCount = 0;
                _postRestoreLabel = regionLabel;
                APBootstrap.Log(string.Format("[APEntranceManager] Restored World Map position outside {0} after {1} frames ({2:F2}s) at local ({3:F1}, {4:F1}, {5:F1}) [abs ({6:F1}, {7:F1}, {8:F1})].",
                    regionLabel, settledFrameCount, settledSeconds, targetPos.x, targetPos.y, targetPos.z, absTargetPos.x, absTargetPos.y, absTargetPos.z));
            }
        }

        /// <summary>
        /// Detour entry point replacing EventEngine.SetNextMap(int MapNo).
        /// Protects both field map and world map transition requests while leaving battle scene transitions
        /// (EventEngine.SetBattleScene -> FF9ChangeMap) untouched.
        /// </summary>
        public static int GetRestoredWorldScenarioCounter(int savedCounter, int targetWorldMapNo)
        {
            int minCounter = (targetWorldMapNo == 9008) ? 11100 : 11090;
            return savedCounter < minCounter ? minCounter : savedCounter;
        }

        /// <summary>
        /// Returns true when two World Map positions lie within <paramref name="radius"/> horizontally on XZ,
        /// ignoring Y altitude differences.
        /// </summary>
        public static bool IsHorizontallyWithinDistance(Vector3 a, Vector3 b, float radius)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return (dx * dx + dz * dz) < (radius * radius);
        }

        /// <summary>
        /// Clears all unlocked items and resets gate registry to defaults.
        /// </summary>
        private static void SaveWorldReturnPos(bool afterRestore = false)
        {
            try
            {
                if (CurrentAlexandriaEra == AlexandriaEra.None)
                {
                    if (FF9StateSystem.EventState != null && FF9StateSystem.EventState.ScenarioCounter >= 11090)
                    {
                        _preFieldScenarioCounter = FF9StateSystem.EventState.ScenarioCounter;
                    }
                    if (FF9StateSystem.Common?.FF9 != null && FF9StateSystem.Common.FF9.wldMapNo >= 9000)
                    {
                        _preFieldWorldMapNo = GetTargetWorldMapNo(FF9StateSystem.Common.FF9.wldMapNo);
                    }
                    _preFieldTransport = ff9.w_moveCHRControl_No;
                }

                WMActor actor = ff9.w_moveActorPtr ?? ff9.w_moveHumanPtr;
                if (actor != null && ff9.world != null && ff9.world.FinishedLoadingBlocks && ff9.world.Blocks != null)
                {
                    Vector3 absPos = afterRestore
                        ? ff9.world.GetAbsolutePositionOf(actor.pos)
                        : ComputeSafeWorldReturnAbsPos(actor, DefaultWorldReturnAbsPos);
                    if (absPos.sqrMagnitude > 0.001f)
                    {
                        _savedWorldReturnAbsPos = absPos;
                        _hasSavedWorldReturnPos = true;
                        APBootstrap.Log(string.Format(
                            "[APEntranceManager] Saved pre-Alexandria abs pos ({0:F1}, {1:F1}, {2:F1}), ScenarioCounter={3}, wldMapNo={4}.",
                            absPos.x, absPos.y, absPos.z, _preFieldScenarioCounter, _preFieldWorldMapNo));
                        return;
                    }
                }

                _savedWorldReturnAbsPos = DefaultWorldReturnAbsPos;
                _hasSavedWorldReturnPos = true;
            }
            catch { }
        }
    }
}
