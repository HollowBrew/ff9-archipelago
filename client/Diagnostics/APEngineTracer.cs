using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Assets.Scripts.Common;
using UnityEngine;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Real-time engine call tracer and diagnostic logger.
    /// Intercepts and records World Map subroutines, event engine variables,
    /// movement control states, and item activations (e.g. Gysahl Greens).
    /// Safe for offline unit testing (all engine calls isolated behind try/catch and NoInlining).
    /// </summary>
    public static partial class APEngineTracer
    {
        /// <summary>
        /// Enables per-frame World Map state delta and subroutine trace logging when true.
        /// Disabled by default for release play; anti-softlock hooks remain active regardless.
        /// </summary>
        public static bool VerboseTracingEnabled { get; set; } = false;

        // Tracked state history for delta detection
        private static byte _prevEvent181 = 0;
        private static byte _prevEvent190 = 0;
        private static byte _prevEvent191 = 0;
        private static sbyte _prevControlNo = -128;
        private static string _prevMoveActorName = "";
        private static bool _prevCameraInter = false;
        private static bool _prevUserControl = false;
        private static bool _prevMovementControl = false;
        private static bool _hasPrevState = false;
        private static byte[] _prevEventGlobal = null;

        #region Injected IL Detour Handlers

        /// <summary>
        /// Injected at entry of ff9.w_frameSetParameter(int function, int value)
        /// </summary>
        public static void TraceFrameSetParameter(int function, int value)
        {
            if (!VerboseTracingEnabled)
                return;
            try
            {
                TraceFrameSetParameterInternal(function, value);
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void TraceFrameSetParameterInternal(int function, int value)
        {
            string note = "";
            switch (function)
            {
                case 1: note = " [w_movementChange]"; break;
                case 29: note = " [w_frameChocoboCall / w_movementChrInitSlice]"; break;
                case 30: note = " [w_movementChangeSP1 - Cam/Music to vehicle]"; break;
                case 31: note = " [w_movementChangeSP2 - Sync ControlNo to gEventGlobal[190]]"; break;
                case 500: note = $" [kframeChangeCharactorStatus_Debug: value={value}]"; break;
                case 501: note = $" [kframeSetWorldMapState_Debug: value={value}]"; break;
                case 502: note = $" [kframeResetWorldBlockSet_Debug: value={value}]"; break;
            }

            APBootstrap.Log($"[EngineTrace] w_frameSetParameter(func={function}, val={value}){note}");
        }

        /// <summary>
        /// Injected at entry of ff9.w_movementChange()
        /// </summary>
        public static void TraceMovementChange()
        {
            if (!VerboseTracingEnabled)
                return;
            try
            {
                TraceMovementChangeInternal();
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void TraceMovementChangeInternal()
        {
            byte g181 = FF9StateSystem.EventState?.gEventGlobal != null ? FF9StateSystem.EventState.gEventGlobal[181] : (byte)0;
            byte g190 = FF9StateSystem.EventState?.gEventGlobal != null ? FF9StateSystem.EventState.gEventGlobal[190] : (byte)0;
            byte g191 = FF9StateSystem.EventState?.gEventGlobal != null ? FF9StateSystem.EventState.gEventGlobal[191] : (byte)0;
            sbyte ctrlNo = ff9.w_moveCHRControl_No;
            string actor = ff9.w_moveActorPtr != null ? ff9.w_moveActorPtr.name : "null";
            bool camInter = ff9.w_cameraInter;

            APBootstrap.Log($"[EngineTrace] >>> w_movementChange() | ControlNo={ctrlNo}, gEvent[190]={g190}, gEvent[191]={g191}, gEvent[181]={g181}, Actor='{actor}', w_cameraInter={camInter}");
        }

        /// <summary>
        /// Injected at entry of ff9.w_movementChangeSP1()
        /// </summary>
        public static void TraceMovementChangeSP1()
        {
            if (!VerboseTracingEnabled)
                return;
            try
            {
                TraceMovementChangeSP1Internal();
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void TraceMovementChangeSP1Internal()
        {
            APBootstrap.Log($"[EngineTrace] >>> w_movementChangeSP1() | ControlNo={ff9.w_moveCHRControl_No}");
        }

        /// <summary>
        /// Injected at entry of ff9.w_movementChangeSP2()
        /// </summary>
        public static void TraceMovementChangeSP2()
        {
            if (!VerboseTracingEnabled)
                return;
            try
            {
                TraceMovementChangeSP2Internal();
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void TraceMovementChangeSP2Internal()
        {
            byte g190 = FF9StateSystem.EventState?.gEventGlobal != null ? FF9StateSystem.EventState.gEventGlobal[190] : (byte)0;
            APBootstrap.Log($"[EngineTrace] >>> w_movementChangeSP2() | ControlNo={ff9.w_moveCHRControl_No}, gEventGlobal[190]={g190}");
        }

        /// <summary>
        /// Injected at entry of ff9.w_cameraChange(int mode, int step)
        /// </summary>
        public static void TraceCameraChange(int mode, int step)
        {
            if (!VerboseTracingEnabled)
                return;
            try
            {
                TraceCameraChangeInternal(mode, step);
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void TraceCameraChangeInternal(int mode, int step)
        {
            APBootstrap.Log($"[EngineTrace] w_cameraChange(mode={mode}, step={step}) | w_cameraInter={ff9.w_cameraInter}");
        }

        /// <summary>
        /// Injected at entry of ItemUI.FF9FItem_Vegetable() (Gysahl Greens activation)
        /// </summary>
        public static void TraceVegetable()
        {
            if (!VerboseTracingEnabled)
                return;
            try
            {
                TraceVegetableInternal();
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void TraceVegetableInternal()
        {
            bool onTracks = false;
            try { onTracks = ff9.w_frameChocoboCheck(); } catch { }
            byte g181 = FF9StateSystem.EventState?.gEventGlobal != null ? FF9StateSystem.EventState.gEventGlobal[181] : (byte)0;
            byte g191 = FF9StateSystem.EventState?.gEventGlobal != null ? FF9StateSystem.EventState.gEventGlobal[191] : (byte)0;

            APBootstrap.Log($"[EngineTrace] ItemUI.FF9FItem_Vegetable() called! onTracks(w_frameChocoboCheck)={onTracks}, gEventGlobal[181]={g181}, gEventGlobal[191]={g191}");
        }

        private static int _popUnderflowCount = 0;

        /// <summary>
        /// Injected into CalcStack.pop(out int output) when topOfStackID == 0.
        /// Prevents infinite bytecode loops and logs execution context.
        /// </summary>
        public static void HandleCalcStackPopUnderflow()
        {
            try
            {
                HandleCalcStackPopUnderflowInternal();
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void HandleCalcStackPopUnderflowInternal()
        {
            _popUnderflowCount++;
            if (_popUnderflowCount <= 5 || _popUnderflowCount % 500 == 0)
            {
                string objInfo = "unknown";
                try
                {
                    if (EBin.currentObject != null)
                    {
                        string gName = EBin.currentObject.go != null ? EBin.currentObject.go.name : "noname";
                        objInfo = string.Format("'{0}' (uid={1}, cid={2}, ip={3}, sid={4})",
                            gName,
                            EBin.currentObject.uid,
                            EBin.currentObject.cid,
                            EBin.currentObject.ip,
                            EBin.currentObject.sid);
                    }
                }
                catch { }

                APBootstrap.Log(string.Format("[EngineTrace] CalcStack.pop underflow #{0}! Object={1}", _popUnderflowCount, objInfo));
            }

            // Break out of stuck bytecode expression loops so the game loop doesn't hang in a tight infinite loop
            try
            {
                EventEngine ee = EventEngine.Instance;
                if (ee != null && ee.eBin != null)
                {
                    FieldInfo fi = typeof(EBin).GetField("_exprLoop", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    if (fi != null) fi.SetValue(ee.eBin, false);
                }
            }
            catch { }
        }

        public const float WorldControlLockGraceSeconds = 1.5f;
        private static float _worldControlLostStartTime = -1f;

        internal static void ResetWorldControlLockTimer()
        {
            _worldControlLostStartTime = -1f;
        }

        private static float GetWorldControlUnscaledTime()
        {
            try
            {
                return Time.unscaledTime;
            }
            catch
            {
                return (float)(DateTime.UtcNow.Ticks / 10000000.0);
            }
        }

        /// <summary>
        /// Returns true when any World Map action script lock byte in <paramref name="mapvars"/> is active
        /// (Moogle call [30], Chocobo treasure chest [32], navigation map [35], vehicle/Chocobo animation [37],
        /// or pre-mount boarding lock [41]).
        /// </summary>
        public static bool HasActiveWorldMapScriptLock(byte[] mapvars)
        {
            if (mapvars == null)
                return false;

            if (mapvars.Length > 30 && mapvars[30] != 0)
                return true;
            if (mapvars.Length > 32 && mapvars[32] != 0)
                return true;
            if (mapvars.Length > 35 && mapvars[35] != 0)
                return true;
            if (mapvars.Length > 37 && mapvars[37] != 0)
                return true;
            if (mapvars.Length > 41 && mapvars[41] != 0)
                return true;

            return false;
        }

        /// <summary>
        /// Pure decision helper for <see cref="CheckUserControl"/>.
        /// Respects active dialogue windows, World Map vehicle/action script locks, and a short
        /// <see cref="WorldControlLockGraceSeconds"/> window before falling back to anti-softlock unfreeze.
        /// </summary>
        public static bool ShouldGrantWorldUserControl(
            bool menuOn,
            bool isBeeScene,
            bool hasEventEngine,
            bool engineUserControl,
            bool messageWindowActive,
            bool activeWorldScriptLock,
            float elapsedSinceControlLostSeconds)
        {
            if (menuOn)
                return false;
            if (isBeeScene)
                return true;
            if (!hasEventEngine)
                return true;
            if (engineUserControl)
                return true;
            if (messageWindowActive)
                return false;
            if (activeWorldScriptLock)
                return false;
            if (elapsedSinceControlLostSeconds < WorldControlLockGraceSeconds)
                return false;

            return true;
        }

        /// <summary>
        /// Detour for ff9.GetUserControl().
        /// Ensures the player retains movement control on the World Map unless a menu, dialogue,
        /// active World Map vehicle/action script, or brief engine lock grace window is active.
        /// </summary>
        public static bool CheckUserControl()
        {
            try
            {
                return CheckUserControlInternal();
            }
            catch
            {
                return true;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool CheckUserControlInternal()
        {
            // 1. If pause/status menu is open, world map movement is disabled
            if (ff9.w_frameMenuon)
            {
                ResetWorldControlLockTimer();
                return false;
            }

            // 2. BeeScene debug check
            if (FF9StateSystem.World?.IsBeeScene == true)
            {
                ResetWorldControlLockTimer();
                return true;
            }

            // 3. Check EventEngine
            EventEngine ee = EventEngine.Instance;
            if (ee == null)
            {
                ResetWorldControlLockTimer();
                return true;
            }

            if (ee.GetUserControl())
            {
                ResetWorldControlLockTimer();
                return true;
            }

            // 4. Respect active dialogue / choice / message windows and World Map script locks
            bool mesWinActive = false;
            try
            {
                mesWinActive = ETb.MesWinActive(0) || ETb.MesWinActive(1) || ETb.MesWinActive(2);
            }
            catch { }

            bool activeWorldScriptLock = false;
            try
            {
                activeWorldScriptLock = HasActiveWorldMapScriptLock(ee.GetMapVar());
            }
            catch { }

            if (mesWinActive || activeWorldScriptLock)
            {
                ResetWorldControlLockTimer();
                return false;
            }

            // 5. Allow short engine DisableMove() transitions (e.g. pre-mount turn, entrance fades) to finish
            //    before triggering the anti-softlock fallback.
            float now = GetWorldControlUnscaledTime();
            if (_worldControlLostStartTime < 0f || now < _worldControlLostStartTime)
            {
                _worldControlLostStartTime = now;
            }

            float elapsed = now - _worldControlLostStartTime;
            if (!ShouldGrantWorldUserControl(false, false, true, false, false, false, elapsed))
            {
                return false;
            }

            // Anti-softlock fallback: keep player movement enabled if EventEngine stayed locked with no active script/dialog
            try
            {
                if (!EventInput.IsMovementControl)
                {
                    EventInput.ClearPadMask();
                }
            }
            catch { }

            return true;
        }

        #endregion

        #region Per-Frame State Delta Monitoring

        /// <summary>
        /// Called from APBootstrap.Update() to monitor World Map state transitions.
        /// </summary>
        public static void Update()
        {
            if (!VerboseTracingEnabled)
                return;
            try
            {
                UpdateInternal();
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void UpdateInternal()
        {
            if (!APChocoboManager.IsOnWorldMap())
            {
                _hasPrevState = false;
                return;
            }

            byte cur181 = 0;
            byte cur190 = 0;
            byte cur191 = 0;
            if (FF9StateSystem.EventState?.gEventGlobal != null)
            {
                cur181 = FF9StateSystem.EventState.gEventGlobal[181];
                cur190 = FF9StateSystem.EventState.gEventGlobal[190];
                cur191 = FF9StateSystem.EventState.gEventGlobal[191];
            }

            sbyte curControlNo = ff9.w_moveCHRControl_No;
            string curActorName = ff9.w_moveActorPtr != null ? ff9.w_moveActorPtr.name : "null";
            bool curCameraInter = ff9.w_cameraInter;
            bool curUserControl = false;
            try { curUserControl = EventEngine.Instance != null && EventEngine.Instance.GetUserControl(); } catch { }
            bool curMovementControl = false;
            try { curMovementControl = EventInput.IsMovementControl; } catch { }

            if (!_hasPrevState)
            {
                _prevEvent181 = cur181;
                _prevEvent190 = cur190;
                _prevEvent191 = cur191;
                _prevControlNo = curControlNo;
                _prevMoveActorName = curActorName;
                _prevCameraInter = curCameraInter;
                _prevUserControl = curUserControl;
                _prevMovementControl = curMovementControl;
                _hasPrevState = true;
                return;
            }

            if (cur181 != _prevEvent181)
            {
                APBootstrap.Log($"[EngineTrace] DELTA gEventGlobal[181] (Chocobo Summon Flag): {_prevEvent181} -> {cur181}");
                _prevEvent181 = cur181;
            }

            if (cur190 != _prevEvent190)
            {
                APBootstrap.Log($"[EngineTrace] DELTA gEventGlobal[190] (Vehicle Control Index): {_prevEvent190} -> {cur190}");
                _prevEvent190 = cur190;
            }

            if (cur191 != _prevEvent191)
            {
                APBootstrap.Log($"[EngineTrace] DELTA gEventGlobal[191] (Chocobo Ability Tier): {_prevEvent191} -> {cur191}");
                _prevEvent191 = cur191;
            }

            if (curControlNo != _prevControlNo)
            {
                APBootstrap.Log($"[EngineTrace] DELTA w_moveCHRControl_No: {_prevControlNo} -> {curControlNo}");
                _prevControlNo = curControlNo;
            }

            if (curActorName != _prevMoveActorName)
            {
                APBootstrap.Log($"[EngineTrace] DELTA w_moveActorPtr: '{_prevMoveActorName}' -> '{curActorName}'");
                _prevMoveActorName = curActorName;
            }

            if (curCameraInter != _prevCameraInter)
            {
                APBootstrap.Log($"[EngineTrace] DELTA w_cameraInter: {_prevCameraInter} -> {curCameraInter}");
                _prevCameraInter = curCameraInter;
            }

            if (curUserControl != _prevUserControl)
            {
                APBootstrap.Log($"[EngineTrace] DELTA EventEngine.GetUserControl(): {_prevUserControl} -> {curUserControl}");
                _prevUserControl = curUserControl;
            }

            if (curMovementControl != _prevMovementControl)
            {
                APBootstrap.Log($"[EngineTrace] DELTA EventInput.IsMovementControl: {_prevMovementControl} -> {curMovementControl}");
                _prevMovementControl = curMovementControl;
            }

            // Full gEventGlobal delta detection across all bytes
            if (FF9StateSystem.EventState?.gEventGlobal != null)
            {
                byte[] curGlobal = FF9StateSystem.EventState.gEventGlobal;
                if (_prevEventGlobal == null || _prevEventGlobal.Length != curGlobal.Length)
                {
                    _prevEventGlobal = (byte[])curGlobal.Clone();
                }
                else
                {
                    for (int i = 0; i < curGlobal.Length; i++)
                    {
                        // Skip gEventGlobal[64..92] which store continuously changing World Map X/Y/Z/rot coordinates
                        if (i >= 64 && i <= 92)
                        {
                            _prevEventGlobal[i] = curGlobal[i];
                            continue;
                        }

                        if (curGlobal[i] != _prevEventGlobal[i])
                        {
                            APBootstrap.Log(string.Format("[EngineTrace] DELTA gEventGlobal[{0}]: {1} (0x{1:X2}) -> {2} (0x{2:X2})", i, _prevEventGlobal[i], curGlobal[i]));
                            _prevEventGlobal[i] = curGlobal[i];
                        }
                    }
                }
            }

            CheckMovementInputDiagnostics();
        }

        private static int _lastInputLogFrame = -1;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CheckMovementInputDiagnostics()
        {
            try
            {
                Vector2 axis = Vector2.zero;
                if (HonoInputManager.Instance != null)
                {
                    axis = HonoInputManager.Instance.GetAxis();
                }

                bool hasInput = Math.Abs(axis.x) > 0.1f || Math.Abs(axis.y) > 0.1f;
                if (hasInput)
                {
                    int frame = Time.frameCount;
                    if (frame - _lastInputLogFrame > 60) // Log at most once per second while moving
                    {
                        _lastInputLogFrame = frame;
                        sbyte ctrlNo = ff9.w_moveCHRControl_No;
                        short speed = ff9.w_moveCHRControlPtr != null ? ff9.w_moveCHRControlPtr.speed_move : (short)0;
                        float xzSpeed = ff9.w_moveCHRControl_XZSpeed;
                        bool move = ff9.w_moveCHRControl_Move;
                        bool userCtrl = ff9.GetUserControl();
                        bool isMoveCtrl = EventInput.IsMovementControl;
                        Vector3 pos = ff9.w_moveActorPtr != null ? ff9.w_moveActorPtr.pos : Vector3.zero;

                        APBootstrap.Log(string.Format("[EngineTrace] MoveInput: axis=({0:F2}, {1:F2}), ctrlNo={2}, speed={3}, XZSpeed={4:F2}, Move={5}, userCtrl={6}, isMoveCtrl={7}, pos={8}",
                            axis.x, axis.y, ctrlNo, speed, xzSpeed, move, userCtrl, isMoveCtrl, pos));
                    }
                }
            }
            catch { }
        }

        #endregion

    }
}
