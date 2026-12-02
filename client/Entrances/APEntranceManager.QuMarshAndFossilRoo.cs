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
        private static bool _wasInFossilRooExitTunnelZone = false;
        private static float _lastFossilRooExitTunnelTransitionTime = 0f;

        /// <summary>
        /// Returns true when the player on Fossil Roo/Exit (Map 1425) has walked past the miner
        /// into the Gargant tunnel mouth (X &lt;= 750, Z &lt;= 4600).
        /// </summary>
        public static bool IsInFossilRooExitTunnelZone(int fldMapNo, float x, float z)
        {
            return fldMapNo == 1425 && x <= 750f && z <= 4600f;
        }

        public static void TriggerEnterFossilRooFromExit()
        {
            try
            {
                float now = 0f;
                try { now = Time.unscaledTime; } catch { now = (float)(DateTime.Now.Ticks / 10000000.0); }
                if (now - _lastFossilRooExitTunnelTransitionTime < 2.0f)
                    return;
                _lastFossilRooExitTunnelTransitionTime = now;
                _wasInFossilRooExitTunnelZone = false;

                ActiveEraTownName = "Fossil Roo";
                ActiveEraLabel = "Fossil Roo";
                ActiveEraScenarioCounter = 5600;

                if (FF9StateSystem.EventState != null)
                {
                    FF9StateSystem.EventState.ScenarioCounter = 5600;
                    if (FF9StateSystem.EventState.gEventGlobal != null && FF9StateSystem.EventState.gEventGlobal.Length > 3)
                    {
                        // Reset Fossil Roo progress bytes so Map 1422 (Fossil Roo/Entrance) starts cleanly
                        // at the entrance (leading into Lani on Map 1400 and the full dungeon).
                        FF9StateSystem.EventState.gEventGlobal[2] = 0;
                        FF9StateSystem.EventState.gEventGlobal[3] = 0;
                    }
                }

                if (FF9StateSystem.Field?.FF9Field?.loc?.map != null)
                {
                    FF9StateSystem.Field.FF9Field.loc.map.nextMapNo = 1422;
                    FF9StateSystem.Field.FF9Field.loc.map.nextMode = 1;
                }

                APBootstrap.Log("[APEntranceManager] Reverse entry from Fossil Roo/Exit (Map 1425) -> Fossil Roo/Entrance (Map 1422, ScenarioCounter=5600).");
                SceneDirector.Replace("FieldMap", SceneTransition.FadeOutToBlack_FadeIn, true);
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APEntranceManager] Error entering Fossil Roo interior from Map 1425: {ex.Message}");
            }
        }

        public static void CheckFossilRooExitReverseEntrance()
        {
            try
            {
                if (FF9StateSystem.Instance == null || FF9StateSystem.Instance.mode != 1)
                {
                    _wasInFossilRooExitTunnelZone = false;
                    return;
                }

                int fldMapNo = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;
                if (fldMapNo != 1425)
                {
                    _wasInFossilRooExitTunnelZone = false;
                    return;
                }

                EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                if (ee == null || ee.gMode != 1 || !ee.GetUserControl())
                {
                    _wasInFossilRooExitTunnelZone = false;
                    return;
                }

                PosObj controlChar = ee.GetControlChar();
                if (controlChar == null)
                {
                    _wasInFossilRooExitTunnelZone = false;
                    return;
                }

                bool inZone = IsInFossilRooExitTunnelZone(fldMapNo, controlChar.pos[0], controlChar.pos[2]);
                _wasInFossilRooExitTunnelZone = inZone;

                if (inZone && IsConfirmPressed())
                {
                    TriggerEnterFossilRooFromExit();
                }
            }
            catch
            {
            }
        }

        private static readonly uint[] EmptyTriangles = new uint[0];
        private static readonly uint[] QuMarshThicketFossilRooTriangles = new uint[] { 23u };
        private static readonly uint[] QuMarshCaveFossilRooTriangles = new uint[] { 6u, 24u };

        /// <summary>
        /// Returns the walkmesh path triangles that must remain enabled in Qu's Marsh
        /// so the Mist Continent marsh path to Fossil Roo (655 -> 662 -> 663 -> 1422)
        /// stays open regardless of ScenarioCounter or Quina party membership.
        /// </summary>
        public static uint[] GetQuMarshFossilRooTrianglesToEnable(int fldMapNo, int fldLocNo, byte[] gEventGlobal)
        {
            if (fldMapNo == 655)
            {
                // Mist Continent Qu's Marsh sets VARL_GenUInt16_396 to 307 when entering the Fossil Roo thicket
                // (fldLocNo is 0x2000 from World Map or 0x0047 when walking in from Map 654).
                int continentBits = fldLocNo & 0xF000;
                if ((continentBits == 0x2000 || continentBits == 0x0000) && gEventGlobal != null && gEventGlobal.Length > 397)
                {
                    int var396 = gEventGlobal[396] | (gEventGlobal[397] << 8);
                    if (var396 == 307)
                    {
                        return QuMarshThicketFossilRooTriangles;
                    }
                }
                return EmptyTriangles;
            }

            if (fldMapNo == 663)
            {
                // Marsh/Cave disables triangles 6 and 24 when ScenarioCounter >= 5990 (Disc 3/4 cave-in).
                return QuMarshCaveFossilRooTriangles;
            }

            return EmptyTriangles;
        }

        /// <summary>
        /// Keeps the Qu's Marsh -> Fossil Roo walkmesh path open while on field maps 655 and 663.
        /// </summary>
        public static void EnsureQuMarshFossilRooAccess()
        {
            try
            {
                if (FF9StateSystem.Common?.FF9 == null || FF9StateSystem.EventState == null)
                    return;

                int fldMapNo = FF9StateSystem.Common.FF9.fldMapNo;
                if (fldMapNo != 655 && fldMapNo != 663)
                    return;

                uint[] tris = GetQuMarshFossilRooTrianglesToEnable(
                    fldMapNo,
                    FF9StateSystem.Common.FF9.fldLocNo,
                    FF9StateSystem.EventState.gEventGlobal);
                if (tris.Length == 0)
                    return;

                EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                if (ee == null || ee.gMode != 1 || ee.fieldmap == null || ee.fieldmap.walkMesh == null)
                    return;

                for (int i = 0; i < tris.Length; i++)
                {
                    ee.fieldmap.walkMesh.BGI_triSetActive(tris[i], 1u);
                }
            }
            catch
            {
            }
        }

    }
}
