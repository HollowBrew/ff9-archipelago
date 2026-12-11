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
