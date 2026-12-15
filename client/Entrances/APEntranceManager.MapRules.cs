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
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ResetAlexandriaDisc1ScenarioFlags(byte[] gEventGlobal, bool preserveBrahneFlag = true)
        {
            if (gEventGlobal == null)
                return;

            int[] zeroBytes = new int[] { 303, 464, 465, 467, 468, 469, 470, 471, 472 };
            foreach (int idx in zeroBytes)
            {
                if (idx >= 0 && idx < gEventGlobal.Length)
                    gEventGlobal[idx] = 0;
            }

            int[] clearBits = new int[]
            {
                3784, 3794, 3795, 3796, 3797, 3798, 3799,
                3811, 3815, 3840,
                3848, 3849, 3850, 3851, 3852, 3853, 3854, 3855
            };
            foreach (int bitIdx in clearBits)
            {
                int byteIdx = bitIdx >> 3;
                int mask = ~(1 << (bitIdx & 7));
                if (byteIdx >= 0 && byteIdx < gEventGlobal.Length)
                    gEventGlobal[byteIdx] = (byte)(gEventGlobal[byteIdx] & mask);
            }

            if (!preserveBrahneFlag)
            {
                int brahneByteIdx = 3793 >> 3;
                int brahneMask = ~(1 << (3793 & 7));
                if (brahneByteIdx >= 0 && brahneByteIdx < gEventGlobal.Length)
                    gEventGlobal[brahneByteIdx] = (byte)(gEventGlobal[brahneByteIdx] & brahneMask);
            }
        }

        /// <summary>
        /// Returns true when the given field map ID belongs to Alexandria (Disc 1, Disc 2, Disc 3, or Disc 4).
        /// </summary>
        public static bool IsAlexandriaFieldMap(int mapNo)
        {
            return (mapNo >= 50 && mapNo <= 199)
                || (mapNo >= 1200 && mapNo <= 1249)
                || (mapNo >= 1800 && mapNo <= 1899)
                || (mapNo >= 2000 && mapNo <= 2099)
                || (mapNo >= 2400 && mapNo <= 2499);
        }

        /// <summary>
        /// Returns true when an Alexandria Disc 1 Escape sequence attempts to transition into Evil Forest
        /// (such as Map 209 post-Bomb/Steiner crash FMV from Map 69, or Maps 200..208), so the split redirects back to the World Map.
        /// </summary>
        public static bool ShouldInterceptAlexandriaEscapeToEvilForest(int currentFieldMapNo, int targetMapNo, AlexandriaEra era, bool inEvilForestSession = false)
        {
            // The Evil Forest sequence itself legitimately hops through shared A. Castle maps (e.g. Map 204 <-> Map 153 hallway
            // during the Vivi cutscene); never treat those hops as an Alexandria escape.
            if (inEvilForestSession)
                return false;

            if (!IsEvilForestFieldMap(targetMapNo))
                return false;

            if (currentFieldMapNo > 0 && IsEvilForestFieldMap(currentFieldMapNo))
                return false;

            return era == AlexandriaEra.Disc1Kingdom || IsAlexandriaFieldMap(currentFieldMapNo);
        }

        public static bool IsCargoShipFieldMap(int mapNo)
        {
            return mapNo >= 500 && mapNo <= 507;
        }

        public static bool IsLindblumFieldMap(int mapNo)
        {
            return (mapNo >= 550 && mapNo <= 699)
                || (mapNo >= 1300 && mapNo <= 1399)
                || (mapNo >= 2100 && mapNo <= 2199)
                || mapNo == 3006;
        }

        /// <summary>
        /// Returns true when the Disc 1 Dali/Cargo Ship sequence attempts to transition onto the
        /// Cargo Ship event world map (9001) or into Lindblum (e.g. Map 503 -> Map 614 L. Castle/Airship Dock)
        /// after Black Waltz 3 / FMV, so the split redirects back to the Gaia World Map.
        /// </summary>
        public static bool ShouldInterceptCargoShipToWorldMap(int currentFieldMapNo, int targetMapNo)
        {
            if (!IsCargoShipFieldMap(currentFieldMapNo))
                return false;

            return targetMapNo == 9001 || IsLindblumFieldMap(targetMapNo);
        }

        /// <summary>
        /// Maps a field Map ID to its logical Archipelago region bucket for cross-region story warp prevention.
        /// Returns null for unmapped/utility maps.
        /// </summary>
        public static string GetFieldRegionBucket(int mapNo)
        {
            if (mapNo <= 0 || mapNo >= 9000)
                return null;

            if ((mapNo >= 50 && mapNo <= 199)
                || (mapNo >= 1200 && mapNo <= 1249)
                || (mapNo >= 1800 && mapNo <= 1899)
                || (mapNo >= 2000 && mapNo <= 2099)
                || (mapNo >= 2400 && mapNo <= 2499))
                return "Alexandria";

            if (mapNo >= 200 && mapNo <= 269)
                return "Evil Forest";

            if (mapNo >= 300 && mapNo <= 325)
                return "Ice Cavern";

            if (mapNo >= 350 && mapNo <= 457)
                return "Dali";

            if (mapNo >= 500 && mapNo <= 520)
                return "Cargo Ship";

            if ((mapNo >= 550 && mapNo <= 620)
                || (mapNo >= 1300 && mapNo <= 1375)
                || (mapNo >= 2100 && mapNo <= 2165)
                || mapNo == 3006)
                return "Lindblum";

            if (mapNo >= 700 && mapNo <= 720)
                return "Gizamaluke's Grotto";

            if (mapNo >= 750 && mapNo <= 770)
                return "Burmecia";

            if (mapNo >= 800 && mapNo <= 860)
                return "South/North Gate";

            if ((mapNo >= 900 && mapNo <= 965)
                || (mapNo >= 1900 && mapNo <= 1920))
                return "Treno & Gargan Roo";

            if (mapNo >= 1000 && mapNo <= 1175)
                return "Cleyra & Red Rose";

            if (mapNo >= 1250 && mapNo <= 1290)
                return "Pinnacle Rocks";

            if (mapNo >= 1400 && mapNo <= 1440)
                return "Fossil Roo";

            if ((mapNo >= 1450 && mapNo <= 1465)
                || (mapNo >= 3050 && mapNo <= 3065))
                return "Black Mage Village";

            if (mapNo >= 1500 && mapNo <= 1560)
                return "Conde Petie & Mountain Path";

            if ((mapNo >= 1600 && mapNo <= 1615)
                || (mapNo >= 1700 && mapNo <= 1715))
                return "Madain Sari";

            if ((mapNo >= 1650 && mapNo <= 1670)
                || (mapNo >= 1750 && mapNo <= 1770))
                return "Iifa Tree";

            if (mapNo >= 2200 && mapNo <= 2225)
                return "Desert Palace";

            if (mapNo >= 2250 && mapNo <= 2270)
                return "Oeilvert";

            if (mapNo >= 2300 && mapNo <= 2310)
                return "Esto Gaza";

            if (mapNo >= 2350 && mapNo <= 2375)
                return "Mount Gulug";

            if (mapNo >= 2500 && mapNo <= 2599)
                return "Ipsen's Castle & Shrines";

            if (mapNo >= 2600 && mapNo <= 2749)
                return "Terra / Bran Bal / Pandemonium";

            if (mapNo >= 2750 && mapNo <= 2799)
                return "Invincible";

            if (mapNo >= 2800 && mapNo <= 2849)
                return "Daguerreo";

            if (mapNo >= 2850 && mapNo <= 2899)
                return "Hilda Garde 3";

            if (mapNo >= 2900 && mapNo <= 2934)
                return "Memoria & Crystal World";

            if (mapNo >= 2950 && mapNo <= 2955)
                return "Chocobo Sanctuaries";

            return null;
        }

        /// <summary>
        /// Returns true when a field script requests a transition from one region bucket into a different
        /// region bucket (targetMapNo &lt; 9000), excluding legitimate shared-hallway cutscenes (e.g. Evil Forest
        /// Vivi cutscene hops into Alexandria Map 153) and Dali -> Cargo Ship progression.
        /// </summary>
        public static bool ShouldInterceptCrossRegionStoryWarp(int currentFieldMapNo, int targetMapNo, bool inEvilForestSession = false)
        {
            if (currentFieldMapNo <= 0 || targetMapNo <= 0 || targetMapNo >= 9000)
                return false;

            // Earth Shrine post-boss transition into Water Shrine cutscene (2553 -> 2551):
            // return directly to the World Map instead of looping through the Water Shrine cutscene.
            if (IsEarthShrineFieldMap(currentFieldMapNo) && targetMapNo == 2551)
                return true;

            // Desert Palace post-boss teleporter after Valia Pira (2222 -> 2211):
            // return directly to the World Map instead of running the Kuja escape cutscene.
            if (currentFieldMapNo == 2222 && targetMapNo == 2211)
                return true;

            string currentRegion = GetFieldRegionBucket(currentFieldMapNo);
            string targetRegion = GetFieldRegionBucket(targetMapNo);
            if (currentRegion == null || targetRegion == null || currentRegion == targetRegion)
                return false;

            // Evil Forest Vivi cutscene legitimately hops through shared A. Castle hallway (Map 153)
            if (inEvilForestSession &&
                ((currentRegion == "Evil Forest" && targetRegion == "Alexandria")
                 || (currentRegion == "Alexandria" && targetRegion == "Evil Forest")))
            {
                return false;
            }

            // Disc 1 Dali Underground/Field legitimately boards the Cargo Ship to reach Black Waltz 3
            if (currentRegion == "Dali" && targetRegion == "Cargo Ship")
                return false;

            // Disc 2 Cleyra / Treno -> Disc 2 Alexandria Castle Rescue -> Gargan Roo -> Pinnacle Rocks
            // Allow Cleyra (< 1150) -> Alexandria (1200..1249) for the Zorn & Thorn cutscene, and returning to Red Rose,
            // but intercept Red Rose (>= 1150) -> Alexandria (1200..1249) so Cleyra ends after Red Rose.
            if (currentRegion == "Cleyra & Red Rose" && currentFieldMapNo < 1150 && targetRegion == "Alexandria" && targetMapNo >= 1200 && targetMapNo <= 1249)
                return false;
            if (currentRegion == "Alexandria" && currentFieldMapNo >= 1200 && currentFieldMapNo <= 1249 && targetRegion == "Cleyra & Red Rose")
                return false;
            if (currentRegion == "Treno & Gargan Roo" && targetRegion == "Alexandria" && targetMapNo >= 1200 && targetMapNo <= 1249)
                return false;
            if (currentRegion == "Alexandria" && currentFieldMapNo >= 1200 && currentFieldMapNo <= 1249 && targetRegion == "Treno & Gargan Roo" && targetMapNo >= 950 && targetMapNo <= 965)
                return false;
            if (currentRegion == "Treno & Gargan Roo" && currentFieldMapNo >= 950 && currentFieldMapNo <= 965 && targetRegion == "Pinnacle Rocks")
                return false;

            // Allow walking freely between Esto Gaza (2300..2310) and Mount Gulug (2350..2375)
            if ((currentRegion == "Esto Gaza" && targetRegion == "Mount Gulug")
                || (currentRegion == "Mount Gulug" && targetRegion == "Esto Gaza"))
                return false;

            // Allow post-Nova Dragon Invincible bridge cutscene (Map 2756/2753) to enter Memoria Entrance (Map 2900)
            if ((currentFieldMapNo == 2756 || currentFieldMapNo == 2753) && targetMapNo == 2900)
                return false;

            // Disc 2 Occupied Lindblum -> Brahne's Fleet cutscene (Map 1660) -> L. Castle Hallway (1363) -> Dragon's Gate (1352)
            if ((currentFieldMapNo >= 1300 && currentFieldMapNo <= 1375 && targetMapNo == 1660)
                || (currentFieldMapNo == 1660 && targetMapNo >= 1300 && targetMapNo <= 1375))
                return false;

            // Pandemonium post-Garland cutscene (Map 2715 -> Map 2055 -> Map 2716 Kuja Battle 891)
            if ((currentFieldMapNo == 2715 && targetMapNo == 2055)
                || (currentFieldMapNo == 2055 && targetMapNo == 2716))
                return false;

            return true;
        }

        /// <summary>
        /// Returns true when a field-to-field transition enters a story dungeon from a Disc 4 hub
        /// (Esto Gaza 2300..2310 -> Mount Gulug 2350..2375, or Qu's Marsh 650..663 -> Fossil Roo 1400..1425)
        /// and must rewind ScenarioCounter so story bosses (Red Dragons, Meltigemini, Lani) spawn.
        /// </summary>
        public static bool ShouldApplyDungeonEntryScenarioOnFieldTransition(int currentFieldMapNo, int targetMapNo)
        {
            if (currentFieldMapNo >= 2300 && currentFieldMapNo <= 2310
                && targetMapNo >= 2350 && targetMapNo <= 2375)
                return true;

            if (currentFieldMapNo >= 650 && currentFieldMapNo <= 663
                && targetMapNo >= 1400 && targetMapNo <= 1425)
                return true;

            return false;
        }

        /// <summary>
        /// Returns true when a field-to-field transition walks back out of Mount Gulug (2350..2375)
        /// into Esto Gaza (2300..2310) or out of Fossil Roo (1400..1425) into Qu's Marsh (650..663)
        /// so Disc 4 ScenarioCounter (&gt;= 11090) can be restored.
        /// </summary>
        public static bool ShouldRestoreDisc4ScenarioOnFieldTransition(int currentFieldMapNo, int targetMapNo)
        {
            if (currentFieldMapNo >= 2350 && currentFieldMapNo <= 2375
                && targetMapNo >= 2300 && targetMapNo <= 2310)
                return true;

            if (currentFieldMapNo >= 1400 && currentFieldMapNo <= 1425
                && targetMapNo >= 650 && targetMapNo <= 663)
                return true;

            return false;
        }

        /// <summary>
        /// Determines whether a World Map 9008 -> 9003 exit originated from Alexandria (where Vanilla's 9008
        /// spawn drops the party in bay water) rather than another Disc 4 dungeon such as Quan's Cave (1950).
        /// </summary>
        public static bool ShouldReturnOutsideAlexandria(int currentFieldMapNo, AlexandriaEra era)
        {
            return era != AlexandriaEra.None || IsAlexandriaFieldMap(currentFieldMapNo);
        }

        /// <summary>
        /// Returns true when exiting to World Map 9008 (World_Invincible) must keep map 9008 instead of
        /// remapping to 9003 (World_Blue_Narciss), because 9003 lacks World_Invincible handlers for transport 9
        /// (for example exiting Memoria 2901 -> 9008).
        /// </summary>
        public static bool ShouldKeepWorld9008(int currentFieldMapNo, int currentTransport)
        {
            return currentTransport == 9
                || currentFieldMapNo == 2900
                || currentFieldMapNo == 2901
                || currentFieldMapNo == 2750
                || currentFieldMapNo == 2752;
        }

        /// <summary>
        /// Returns true when exiting a dungeon or tunnel through a native World Map exit
        /// (Ice Cavern North 311/312, Gizamaluke North 707, Fossil Roo 1425, Conde Petie 1500, or Mountain Path 1555/1557 -> World Map)
        /// so the player emerges outside the exit they walked through rather than snapping back to their entry point.
        /// </summary>
        public static bool ShouldUseNativeWorldExitPosition(int currentFieldMapNo, int requestedWorldMapNo)
        {
            return currentFieldMapNo == 311
                || currentFieldMapNo == 312
                || currentFieldMapNo == 707
                || currentFieldMapNo == 1425
                || currentFieldMapNo == 1500
                || currentFieldMapNo == 1555
                || currentFieldMapNo == 1557;
        }

        /// <summary>
        /// Returns true for World Map entrances that are intentionally disabled and must be silently non-interactive:
        /// far-side exits of one-way tunnels (Ice Cavern North 311/312, Gizamaluke North 707, Fossil Roo 1425)
        /// and the Desert Palace side entrance (2212).
        /// </summary>
        public static bool IsSilentlyDisabledWorldMapEntrance(int targetMapNo)
        {
            return targetMapNo == 311
                || targetMapNo == 312
                || targetMapNo == 707
                || targetMapNo == 1425
                || targetMapNo == 2212;
        }

        /// <summary>
        /// Resolves any field-to-world transition target map ID (>= 9000) to the active AP World Map:
        /// preserves 9001 (Cargo Ship event map), 9012 (Quan's Dwelling cliff dive event map),
        /// and 9008 when <see cref="ShouldKeepWorld9008"/> holds;
        /// remaps all other World Map IDs (9000, 9002..9011, etc.) via <see cref="GetTargetWorldMapNo"/>.
        /// </summary>
        public static int ResolveWorldMapExitTarget(int requestedMapNo, int currentFieldMapNo, int currentTransport)
        {
            if (requestedMapNo < 9000 || requestedMapNo == 9001 || requestedMapNo == 9012)
                return requestedMapNo;

            if (requestedMapNo == 9008 && ShouldKeepWorld9008(currentFieldMapNo, currentTransport))
                return 9008;

            return GetTargetWorldMapNo(requestedMapNo);
        }

    }
}
