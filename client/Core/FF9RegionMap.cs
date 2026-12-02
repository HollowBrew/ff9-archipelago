namespace Memoria.Archipelago
{
    /// <summary>
    /// Single source of truth mapping FF9 Field Map IDs to APWorld location zones and
    /// sphere-accessibility region names in <c>world/regions.py</c>.
    /// </summary>
    internal static class FF9RegionMap
    {
        /// <summary>
        /// Maps real FF9 Field Map IDs to logical APWorld Zones (used for location grouping and UI display).
        /// </summary>
        public static string GetZoneForMapId(int mapId)
        {
            if (mapId <= 0) return null;

            // Alexandria & Prima Vista & Red Rose (50..165, 1152, 1200..1227, 1800..1867, 2000..2055, 2400..2459, 3000, 3005, 3010)
            if ((mapId >= 50 && mapId <= 165) ||
                mapId == 1152 ||
                (mapId >= 1200 && mapId <= 1227) ||
                (mapId >= 1800 && mapId <= 1867) ||
                (mapId >= 2000 && mapId <= 2055) ||
                (mapId >= 2400 && mapId <= 2459) ||
                mapId == 3000 || mapId == 3005 || mapId == 3010)
            {
                return "Alexandria";
            }

            // Evil Forest & Crash Site (200..209, 250..265)
            if ((mapId >= 200 && mapId <= 209) || (mapId >= 250 && mapId <= 265))
                return "Evil Forest";

            // Ice Cavern (300..311)
            if (mapId >= 300 && mapId <= 311)
                return "Ice Cavern";

            // Village of Dali, Underground & Observatory (312, 350..457)
            if (mapId == 312 || (mapId >= 350 && mapId <= 457))
                return "Dali";

            // Lindblum (550..620, 1300..1375, 2100..2175, 3006)
            if ((mapId >= 550 && mapId <= 620) ||
                (mapId >= 1300 && mapId <= 1375) ||
                (mapId >= 2100 && mapId <= 2175) ||
                mapId == 3006)
            {
                return "Lindblum";
            }

            // Qu's Marsh (650..663)
            if (mapId >= 650 && mapId <= 663)
                return "Qu's Marsh";

            // Gizamaluke's Grotto (700..707)
            if (mapId >= 700 && mapId <= 707)
                return "Gizamaluke Grotto";

            // Burmecia (750..767, 3004)
            if ((mapId >= 750 && mapId <= 767) || mapId == 3004)
                return "Burmecia";

            // Cleyra (1000..1115 except 1050..1061 South Gate)
            if ((mapId >= 1000 && mapId < 1050) || (mapId >= 1062 && mapId <= 1115))
                return "Cleyra";

            // South Gate / Bohden Arch / Treno Arch (800..855, 1050..1061)
            if ((mapId >= 800 && mapId <= 855) || (mapId >= 1050 && mapId <= 1061))
                return "South Gate";

            // North Gate / Melbourne Arch (500..507, 856)
            if ((mapId >= 500 && mapId <= 507) || mapId == 856)
                return "North Gate";

            // Treno (900..918, 1900..1917)
            if ((mapId >= 900 && mapId <= 918) || (mapId >= 1900 && mapId <= 1917))
                return "Treno";

            // Pinnacle Rocks (1250..1256)
            if (mapId >= 1250 && mapId <= 1256)
                return "Pinnacle Rocks";

            // Fossil Roo & Gargan Roo (950..957, 1400..1425)
            if ((mapId >= 950 && mapId <= 957) || (mapId >= 1400 && mapId <= 1425))
                return "Fossil Roo";

            // Black Mage Village (1450..1461, 3050..3059)
            if ((mapId >= 1450 && mapId <= 1461) || (mapId >= 3050 && mapId <= 3059))
                return "Black Mage Village";

            // Conde Petie & Mountain Path (1500..1557)
            if (mapId >= 1500 && mapId <= 1557)
                return "Conde Petie";

            // Madain Sari (1600..1608, 1700..1707)
            if ((mapId >= 1600 && mapId <= 1608) || (mapId >= 1700 && mapId <= 1707))
                return "Madain Sari";

            // Iifa Tree (1650..1665, 1750..1760, 3001)
            if ((mapId >= 1650 && mapId <= 1665) || (mapId >= 1750 && mapId <= 1760) || mapId == 3001)
                return "Iifa Tree";

            // Quan's Dwelling (1950..1953)
            if (mapId >= 1950 && mapId <= 1953)
                return "Quan's Dwelling";

            // Desert Palace (2200..2222)
            if (mapId >= 2200 && mapId <= 2222)
                return "Desert Palace";

            // Oeilvert (2250..2260)
            if (mapId >= 2250 && mapId <= 2260)
                return "Oeilvert";

            // Esto Gaza (2300..2305)
            if (mapId >= 2300 && mapId <= 2305)
                return "Esto Gaza";

            // Mount Gulug (2350..2365)
            if (mapId >= 2350 && mapId <= 2365)
                return "Mount Gulug";

            // Ipsen's Castle & Four Shrines (2500..2554)
            if (mapId >= 2500 && mapId <= 2554)
                return "Ipsen Castle";

            // Terra, Bran Bal & Pandemonium (2600..2609, 2650..2659, 2700..2715)
            if ((mapId >= 2600 && mapId <= 2609) || (mapId >= 2650 && mapId <= 2659) || (mapId >= 2700 && mapId <= 2715))
                return "Terra";

            // Daguerreo (2800..2803)
            if (mapId >= 2800 && mapId <= 2803)
                return "Daguerreo";

            // Memoria & Crystal World (2900..2934)
            if (mapId >= 2900 && mapId <= 2934)
                return "Memoria";

            // Airships & Mognet Central (2753, 2853, 3100)
            if (mapId == 2753 || mapId == 2853 || mapId == 3100)
                return "Airship Travel";

            // Chocobo Sanctuaries (2950..2955)
            if (mapId == 2950) return "Chocobo Forest";
            if (mapId == 2951) return "Chocobo Lagoon";
            if (mapId == 2952) return "Chocobo Air Garden";
            if (mapId == 2953 || mapId == 2955) return "Chocobo Paradise";
            if (mapId == 2954) return "Chocobo Sanctuary";

            return null;
        }

        /// <summary>
        /// Resolves a canonical FF9 field map ID and ScenarioCounter to the matching APWorld region name in <c>world/regions.py</c>.
        /// </summary>
        public static string ResolveRegionForFieldMap(int fldMapNo, int scenarioCounter)
        {
            if (fldMapNo <= 0)
                return null;

            if (fldMapNo >= 50 && fldMapNo <= 167) return "Alexandria (Disc 1)";
            if (fldMapNo >= 200 && fldMapNo <= 269) return "Evil Forest";
            if (fldMapNo >= 300 && fldMapNo <= 311) return "Ice Cavern";
            if (fldMapNo == 312 || (fldMapNo >= 350 && fldMapNo <= 454))
            {
                if (fldMapNo >= 400 && fldMapNo <= 409)
                    return "Dali (Disc 1)";
                if (fldMapNo == 353 || fldMapNo == 357 || fldMapNo == 358)
                    return "Dali (Disc 4)";
                return scenarioCounter >= 6000 ? "Dali (Disc 4)" : "Dali (Disc 1)";
            }
            if (fldMapNo >= 455 && fldMapNo <= 457) return "Nolrich Heights";
            if (fldMapNo >= 500 && fldMapNo <= 507) return "Dali (Disc 1)";
            if (fldMapNo == 852 || fldMapNo == 856) return "Gunitas Basin";
            if (fldMapNo >= 550 && fldMapNo <= 620) return "Lindblum (Disc 1)";
            if (fldMapNo >= 1300 && fldMapNo <= 1370) return "Lindblum (Disc 2)";
            if ((fldMapNo >= 2100 && fldMapNo <= 2175) || fldMapNo == 3006) return "Lindblum (Disc 4)";
            if ((fldMapNo >= 650 && fldMapNo <= 656) || (fldMapNo >= 660 && fldMapNo <= 663)) return "Lachenta Wetlands";
            if (fldMapNo == 657) return "Donna Plains";
            if (fldMapNo == 658) return "Blairsurpass Plains";
            if (fldMapNo == 659) return "Lanar Island";
            if (fldMapNo >= 700 && fldMapNo <= 707) return "Gizamaluke Grotto";
            if ((fldMapNo >= 750 && fldMapNo <= 769) || fldMapNo == 3004) return "Burmecia";
            if (fldMapNo >= 800 && fldMapNo <= 816) return "Bohden Heights";
            if (fldMapNo == 850 || fldMapNo == 854 || fldMapNo == 2950) return "King Ed Plains";
            if (fldMapNo == 851 || fldMapNo == 855) return "Daines-Horse Basin";
            if (fldMapNo == 853) return "Zamo Basin";
            if (fldMapNo >= 900 && fldMapNo <= 953) return "Treno (Disc 2)";
            if (fldMapNo >= 1900 && fldMapNo <= 1917) return "Treno (Disc 3)";
            if ((fldMapNo >= 954 && fldMapNo <= 957) || (fldMapNo >= 1400 && fldMapNo <= 1425)) return "Fossil Roo";
            if (fldMapNo >= 1000 && fldMapNo <= 1115) return "Cleyra";
            if ((fldMapNo >= 1150 && fldMapNo <= 1256) || fldMapNo == 3010) return "Alexandria (Disc 2)";
            if (fldMapNo >= 1450 && fldMapNo <= 1464) return "Black Mage Village (Disc 2)";
            if (fldMapNo >= 3050 && fldMapNo <= 3059) return "Black Mage Village (Disc 4)";
            if (fldMapNo >= 1500 && fldMapNo <= 1557) return "Conde Petie";
            if ((fldMapNo >= 1600 && fldMapNo <= 1610) || (fldMapNo >= 1700 && fldMapNo <= 1707)) return "Madain Sari";
            if ((fldMapNo >= 1650 && fldMapNo <= 1665) || (fldMapNo >= 1750 && fldMapNo <= 1760) || fldMapNo == 3001) return "Iifa Tree";
            if ((fldMapNo >= 1800 && fldMapNo <= 1867) || (fldMapNo >= 2000 && fldMapNo <= 2055)) return "Alexandria (Disc 3)";
            if (fldMapNo >= 1950 && fldMapNo <= 1953) return "Bentini Heights";
            if (fldMapNo >= 2200 && fldMapNo <= 2222) return "Desert Palace";
            if (fldMapNo >= 2250 && fldMapNo <= 2261) return "Oeilvert";
            if (fldMapNo >= 2300 && fldMapNo <= 2305) return "Esto Gaza";
            if (fldMapNo >= 2350 && fldMapNo <= 2365) return "Mount Gulug";
            if ((fldMapNo >= 2400 && fldMapNo <= 2459) || fldMapNo == 3000 || fldMapNo == 3005) return "Alexandria (Disc 4)";
            if (fldMapNo >= 2500 && fldMapNo <= 2554) return "Ipsen Castle";
            if (fldMapNo >= 2600 && fldMapNo <= 2720) return "Terra";
            if ((fldMapNo >= 2750 && fldMapNo <= 2755) || (fldMapNo >= 2850 && fldMapNo <= 2856) ||
                (fldMapNo >= 2952 && fldMapNo <= 2955) || fldMapNo == 3100) return "Airship Travel";
            if (fldMapNo >= 2800 && fldMapNo <= 2803) return "Daguerreo";
            if (fldMapNo == 2756 || (fldMapNo >= 2900 && fldMapNo <= 2921)) return "Memoria";
            if (fldMapNo >= 2922 && fldMapNo <= 2934) return "Crystal World";
            if (fldMapNo == 2951) return "Palmnell Island";

            return GetZoneForMapId(fldMapNo);
        }
    }
}
