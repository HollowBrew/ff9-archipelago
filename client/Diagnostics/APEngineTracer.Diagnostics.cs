using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Assets.Scripts.Common;
using UnityEngine;

namespace Memoria.Archipelago
{
    public static partial class APEngineTracer
    {
        #region Diagnostics & Item Helper

        /// <summary>
        /// Grants 99 Gysahl Greens directly into player inventory for testing tracks.
        /// </summary>
        public static void GiveGysahlGreens(int count = 99)
        {
            try
            {
                GiveGysahlGreensInternal(count);
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[EngineTrace] GiveGysahlGreens error: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void GiveGysahlGreensInternal(int count)
        {
            try
            {
                APLocationInterceptor.IsInboundDelivery = true;
                ff9item.FF9Item_Add_Generic(251, count);
                APBootstrap.Log($"[EngineTrace] Stocked {count} Gysahl Greens (Item ID 251) into inventory.");
                if (APReceiver.Instance != null)
                {
                    APReceiver.Instance.AddNotification($"Stocked {count} Gysahl Greens!", Color.green);
                }
            }
            finally
            {
                APLocationInterceptor.IsInboundDelivery = false;
            }
        }

        /// <summary>
        /// Dumps an exhaustive diagnostic snapshot of the World Map and movement engine state.
        /// </summary>
        public static void DumpEngineSnapshot()
        {
            try
            {
                DumpEngineSnapshotInternal();
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[EngineTrace] DumpEngineSnapshot error: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void DumpEngineSnapshotInternal()
        {
            APBootstrap.Log("==================================================================");
            APBootstrap.Log("[EngineTrace] ===== WORLD MAP & ENGINE STATE DIAGNOSTIC SNAPSHOT =====");
            APBootstrap.Log("==================================================================");

            // 1. World Map Scene
            int mapNo = 0;
            int mode = 0;
            try
            {
                mapNo = FF9StateSystem.Common?.FF9 != null ? FF9StateSystem.Common.FF9.wldMapNo : -1;
                mode = FF9StateSystem.Instance != null ? FF9StateSystem.Instance.mode : -1;
            }
            catch { }
            APBootstrap.Log($"[EngineTrace] MapNo={mapNo}, Mode={mode}, IsOnWorldMap={APChocoboManager.IsOnWorldMap()}");
            try
            {
                int fldMapNo = FF9StateSystem.Common?.FF9 != null ? FF9StateSystem.Common.FF9.fldMapNo : -1;
                int fldLocNo = FF9StateSystem.Common?.FF9 != null ? FF9StateSystem.Common.FF9.fldLocNo : -1;
                int var396 = 0;
                if (FF9StateSystem.EventState?.gEventGlobal != null && FF9StateSystem.EventState.gEventGlobal.Length > 397)
                    var396 = FF9StateSystem.EventState.gEventGlobal[396] | (FF9StateSystem.EventState.gEventGlobal[397] << 8);
                APBootstrap.Log($"[EngineTrace] Field: fldMapNo={fldMapNo}, fldLocNo=0x{fldLocNo:X4} ({fldLocNo}), var396={var396}");
                WorldHUD wh = UIManager.World;
                if (wh != null)
                {
                    var curField = typeof(WorldHUD).GetField("currentState", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    object curState = curField != null ? curField.GetValue(wh) : "?";
                    APBootstrap.Log($"[EngineTrace] WorldHUD: currentState={curState}, enabled={wh.enabled}, active={wh.gameObject.activeInHierarchy}, Loading={wh.Loading}, CurrentCharacterStateIndex={wh.CurrentCharacterStateIndex}");
                    foreach (string fn in new[] { "isSelectEnable", "enableMapButton", "controlPointEnable" })
                    {
                        var fi = typeof(WorldHUD).GetField(fn, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                        APBootstrap.Log($"[EngineTrace] WorldHUD.{fn}={(fi != null ? fi.GetValue(wh) : "?")}");
                    }
                }
                APBootstrap.Log($"[EngineTrace] ff9 flags: w_frameMenuOpen={ff9.w_frameMenuOpen}, w_frameMenuon={ff9.w_frameMenuon}, w_frameEventEnable={ff9.w_frameEventEnable}, w_frameInternalSwitchEnable={ff9.w_frameInternalSwitchEnable}, w_frameEncountEnable={ff9.w_frameEncountEnable}, w_naviActive={ff9.w_naviActive}, w_naviMode={ff9.w_naviMode}");
                UIManager um = UIManager.Instance;
                if (um != null)
                {
                    APBootstrap.Log($"[EngineTrace] UIManager: State={um.State}, IsMenuControlEnable={um.IsMenuControlEnable}, IsPlayerControlEnable={um.IsPlayerControlEnable}, BypassGates={APEntranceManager.BypassGates}");
                }
            }
            catch { }

            // 2. Global Event Array
            byte g181 = 0, g190 = 0, g191 = 0;
            if (FF9StateSystem.EventState?.gEventGlobal != null)
            {
                g181 = FF9StateSystem.EventState.gEventGlobal[181];
                g190 = FF9StateSystem.EventState.gEventGlobal[190];
                g191 = FF9StateSystem.EventState.gEventGlobal[191];
            }
            APBootstrap.Log($"[EngineTrace] gEventGlobal: [181 ChocoSummon]={g181}, [190 VehicleType]={g190}, [191 ChocoTier]={g191}");

            // 3. Movement Control System
            sbyte controlNo = ff9.w_moveCHRControl_No;
            bool flgFly = ff9.w_moveCHRControlPtr != null && ff9.w_moveCHRControlPtr.flg_fly;
            byte ctrlType = ff9.w_moveCHRControlPtr != null ? ff9.w_moveCHRControlPtr.type : (byte)255;
            short speed = ff9.w_moveCHRControlPtr != null ? ff9.w_moveCHRControlPtr.speed_move : (short)0;
            float xzSpeed = ff9.w_moveCHRControl_XZSpeed;
            bool isMove = ff9.w_moveCHRControl_Move;
            APBootstrap.Log($"[EngineTrace] Control: No={controlNo}, type={ctrlType}, speed={speed}, flg_fly={flgFly}, XZSpeed={xzSpeed}, Move={isMove}");

            // 4. Movement Lock Flags
            bool blockReady = ff9.w_blockReady;
            bool cameraInter = ff9.w_cameraInter;
            bool menuOn = ff9.w_frameMenuon;
            int naviMode = ff9.w_naviMode;
            bool userCtrl = false;
            byte ctxUserCtrl = 0;
            byte ctxCtrlUid = 0;
            try
            {
                if (EventEngine.Instance != null)
                {
                    userCtrl = EventEngine.Instance.GetUserControl();
                    EventContext ctx = GetEventContext(EventEngine.Instance);
                    if (ctx != null)
                    {
                        ctxUserCtrl = ctx.usercontrol;
                        ctxCtrlUid = ctx.controlUID;
                    }
                }
            }
            catch { }

            bool isMovementCtrl = false;
            try { isMovementCtrl = EventInput.IsMovementControl; } catch { }

            APBootstrap.Log($"[EngineTrace] Gates: blockReady={blockReady}, cameraInter={cameraInter}, menuOn={menuOn}, naviMode={naviMode}");
            APBootstrap.Log($"[EngineTrace] Input: GetUserControl()={userCtrl}, ctx.usercontrol={ctxUserCtrl}, ctx.controlUID={ctxCtrlUid}, EventInput.IsMovementControl={isMovementCtrl}");

            // 5. Actor Pointers
            LogActor("w_moveActorPtr", ff9.w_moveActorPtr);
            LogActor("w_moveHumanPtr", ff9.w_moveHumanPtr);
            LogActor("w_moveChocoboPtr", ff9.w_moveChocoboPtr);
            LogActor("w_movePlanePtr", ff9.w_movePlanePtr);
            try
            {
                WMActor human = ff9.w_moveHumanPtr ?? ff9.w_moveActorPtr;
                if (human != null && ff9.world != null && ff9.world.FinishedLoadingBlocks && ff9.world.Blocks != null)
                {
                    Vector3 abs = ff9.world.GetAbsolutePositionOf(human.pos);
                    APBootstrap.Log(string.Format("[EngineTrace] Player absolute (Gaia) position: ({0:F1}, {1:F1}, {2:F1}) [local ({3:F1}, {4:F1}, {5:F1})]", abs.x, abs.y, abs.z, human.pos.x, human.pos.y, human.pos.z));
                }
            }
            catch { }

            // 6. Terrain Track Check
            bool onTracks = false;
            try { onTracks = ff9.w_frameChocoboCheck(); } catch { }
            APBootstrap.Log($"[EngineTrace] Terrain: w_frameChocoboCheck() [standing on Chocobo Tracks]={onTracks}");

            // 7. Inventory Gysahl Greens Count
            int greensCount = 0;
            try
            {
                if (FF9StateSystem.Common?.FF9?.item != null)
                {
                    foreach (FF9ITEM item in FF9StateSystem.Common.FF9.item)
                    {
                        if ((int)item.id == 251) greensCount += item.count;
                    }
                }
            }
            catch { }
            APBootstrap.Log($"[EngineTrace] Inventory: Gysahl Greens count = {greensCount}");

            // 8. Actor List in WMWorld
            try
            {
                WMWorld wmWorld = Singleton<WMWorld>.Instance;
                if (wmWorld?.ActorList != null)
                {
                    int actorCount = 0;
                    for (ObjList cur = wmWorld.ActorList; cur != null; cur = cur.next)
                    {
                        if (cur.obj is Actor a && a.wmActor != null)
                        {
                            actorCount++;
                            APBootstrap.Log($"[EngineTrace] WMWorld.ActorList[{actorCount}]: name='{a.wmActor.name}', index={a.index}, uid={a.uid}, cid={a.cid}, pos={a.wmActor.pos}");
                        }
                    }
                }
            }
            catch { }

            APBootstrap.Log("==================================================================");
        }

        public static EventContext GetEventContext(EventEngine ee)
        {
            if (ee == null) return null;
            try
            {
                FieldInfo fi = typeof(EventEngine).GetField("_context", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (fi != null) return fi.GetValue(ee) as EventContext;
            }
            catch { }
            return ee.sEventContext0;
        }

        private static void LogActor(string label, WMActor actor)
        {
            if (actor == null)
            {
                APBootstrap.Log($"[EngineTrace] {label}: null");
                return;
            }

            byte index = actor.originalActor != null ? actor.originalActor.index : (byte)255;
            byte uid = actor.originalActor != null ? actor.originalActor.uid : (byte)255;
            byte cid = actor.originalActor != null ? actor.originalActor.cid : (byte)255;
            Vector3 pos = Vector3.zero;
            try { pos = actor.pos; } catch { }

            APBootstrap.Log($"[EngineTrace] {label}: name='{actor.name}', index={index}, uid={uid}, cid={cid}, pos={pos}");
        }

        /// <summary>
        /// Attempts to unstick/unfreeze the player by clearing input masks and resetting control flags.
        /// </summary>
        public static void ForceUnfreeze()
        {
            try
            {
                ForceUnfreezeInternal();
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[EngineTrace] ForceUnfreeze error: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ForceUnfreezeInternal()
        {
            APBootstrap.Log("[EngineTrace] Executing ForceUnfreeze emergency unstick routine...");

            try
            {
                // 1. Clear pad mask on player and re-enable movement control
                EventInput.ClearPadMask();
            }
            catch { }

            ResetWorldControlLockTimer();

            try
            {
                // 2. Enable usercontrol in EventEngine context
                if (EventEngine.Instance != null)
                {
                    EventContext ctx = GetEventContext(EventEngine.Instance);
                    if (ctx != null)
                    {
                        ctx.usercontrol = 1;
                    }
                    if (APChocoboManager.IsOnWorldMap())
                    {
                        byte[] mapvars = EventEngine.Instance.GetMapVar();
                        if (mapvars != null && mapvars.Length > 41)
                        {
                            mapvars[37] = 0;
                            mapvars[41] = 0;
                        }
                    }
                }
            }
            catch { }

            try
            {
                // 3. Clear camera interpolations and menu flags
                ff9.w_cameraInter = false;
                ff9.w_cameraSmoothX = false;
                ff9.w_cameraSmoothY = false;
                ff9.w_cameraSmoothZ = false;
                ff9.w_frameMenuon = false;
            }
            catch { }

            try
            {
                // 4. Force movement basic operation sync
                ff9.w_movementChrInitSlice();
            }
            catch { }

            APBootstrap.Log("[EngineTrace] ForceUnfreeze complete.");
            if (APReceiver.Instance != null)
            {
                APReceiver.Instance.AddNotification("Input Unfrozen!", Color.cyan);
            }
        }

        #endregion

    }
}
