using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using Assets.Scripts.Common;
using Memoria.Data;
using Color = UnityEngine.Color;

namespace Memoria.Archipelago
{
    public static partial class APEntranceManager
    {
        public static string GetCustomImportantItemName(int id)
        {
            switch (id)
            {
                case 0: return "Hilda Garde 3";
                case 1: return "Blue Narciss";
                case 2: return "Cargo Ship Ticket";
                case 3: return "Protection Bell";
                case 4: return "Gizamaluke Bell";
                case 5: return "Continental Gate Key";
                case 6: return "Gulug Stone";
                case 7: return "Earth Mirror";
                case 8: return "Fire Mirror";
                case 9: return "Water Mirror";
                case 10: return "Wind Mirror";
                case 11: return "Sand Pearl";
                case 12: return "Desert Star";
                case 14: return "Progressive Alexandria Pass";
                case 15: return "Progressive Lindblum Pass";
                case 16: return "Progressive Dali Pass";
                case 17: return "Conde Petie Pass";
                case 18: return "Progressive Black Mage Pass";
                case 19: return "Madain Sari Pass";
                case 20: return "Iifa Tree Spores";
                case 21: return "Desert Palace Key";
                case 23: return "Esto Gaza Pass";
                case 24: return "Ipsen Mirror";
                case 25: return "Daguerreo Token";
                case 26: return "Memoria Shard";
                case 27: return "Progressive Treno Crest";
                case 28: return "Mayor's Key";
                case 29: return "Evil Forest Pass";
                case 32: return "Shimmering Pearl";
                default: return null;
            }
        }

        /// <summary>
        /// Custom Archipelago Key Item help/skin descriptions for Important Item IDs 0..32 (Game Item IDs 256..288).
        /// Hooked into FF9TextTool.ImportantItemHelpDescription(int id) and FF9TextTool.ImportantItemSkin(int id).
        /// </summary>
        public static string GetCustomImportantItemHelp(int id)
        {
            switch (id)
            {
                case 0: return "Archipelago Key Item: Airship pass unlocking flight across Gaia.";
                case 1: return "Archipelago Key Item: Ocean vessel pass unlocking sea travel.";
                case 2: return "Archipelago Key Item: Unlocks entrance to Alexandria.";
                case 3: return "Archipelago Key Item: Unlocks entrance to Burmecia.";
                case 4: return "Archipelago Key Item: Unlocks entrance to Gizamaluke's Grotto.";
                case 5: return "Archipelago Key Item: Unlocks South Gate (Bohden/Summit Station) and Fossil Roo (Mist <-> Outer Continent).";
                case 6: return "Archipelago Key Item: Unlocks entrance to Oeilvert.";
                case 7: return "Archipelago Key Item: Unlocks Earth Shrine and is one of the four elemental mirrors required for Crystal World.";
                case 8: return "Archipelago Key Item: Unlocks Mount Gulug and is one of the four elemental mirrors required for Crystal World.";
                case 9: return "Archipelago Key Item: Unlocks Ice Cavern and is one of the four elemental mirrors required for Crystal World.";
                case 10: return "Archipelago Key Item: Unlocks Cleyra and is one of the four elemental mirrors required for Crystal World.";
                case 11: return "Archipelago Key Item: Unlocks entrance to the Desert Palace.";
                case 12: return "Archipelago Key Item: Unlocks entrance to the Desert Palace.";
                case 14: return "Archipelago Key Item: Progressively unlocks Alexandria eras (Disc 1 -> Disc 2 -> Disc 3 -> Disc 4).";
                case 15: return "Archipelago Key Item: Progressively unlocks Lindblum eras (Disc 1 -> Disc 2 -> Disc 3).";
                case 16: return "Archipelago Key Item: Progressively unlocks Dali Village eras (Disc 1 -> Disc 4).";
                case 17: return "Archipelago Key Item: Unlocks entrance to Conde Petie and Mountain Path.";
                case 18: return "Archipelago Key Item: Progressively unlocks Black Mage Village eras (Disc 2 -> Disc 4).";
                case 19: return "Archipelago Key Item: Unlocks entrance to Madain Sari.";
                case 20: return "Archipelago Key Item: Unlocks entrance to the Iifa Tree.";
                case 21: return "Archipelago Key Item: Unlocks entrance to the Desert Palace.";
                case 23: return "Archipelago Key Item: Unlocks entrance to Esto Gaza.";
                case 24: return "Archipelago Key Item: Unlocks entrance to Ipsen's Castle.";
                case 25: return "Archipelago Key Item: Unlocks entrance to Daguerreo.";
                case 26: return "Archipelago Key Item: Unlocks entrance to Memoria.";
                case 27: return "Archipelago Key Item: Progressively unlocks Treno eras (Disc 2 -> Disc 3/4).";
                case 28: return "Archipelago Key Item: Unlocks the locked windmill door in Dali (Map 356 -> Map 358).";
                case 29: return "Archipelago Key Item: Unlocks entrance to Evil Forest.";
                case 32: return "Archipelago Key Item: Unlocks entrance to Terra, Bran Bal, and Pandemonium at Shimmering Island.";
                default: return null;
            }
        }

        /// <summary>
        /// Debug toggle to bypass all gates (useful for testing and sequence break verification).
        /// </summary>
        public static bool BypassGates { get; set; }

        /// <summary>
        /// Total number of registered entrance gates.
        /// </summary>
        public static int RegisteredGateCount
        {
            get
            {
                lock (_gateLock)
                {
                    return _gateTable.Count;
                }
            }
        }

        public static void InitializeGates()
        {
            lock (_gateLock)
            {
                _gateTable.Clear();

                // 1. Alexandria (Streets, Gates, Castles, Harbors across all Discs)
                int[] alexMaps = new int[] { 100, 107, 1850, 1856, 2050, 2054, 2400, 2403, 2404, 2450, 2458 };
                foreach (int m in alexMaps)
                {
                    RegisterGateInternal(m, "Alexandria", "Progressive Alexandria Pass", 270, 190270, "Alexandria Disc 1", "Alexandria Disc 2", "Alexandria Disc 3", "Alexandria Disc 4");
                }

                // 2. Lindblum (Grand Gates, Castle Base, Serpent Gate, Dragon Gate, Harbor across all Discs)
                int[] lindMaps = new int[] {
                    550, 600, 601, 602, 603, 604,
                    1300, 1350, 1351, 1352, 1353, 1354,
                    2100, 2150, 2151, 2152, 2153, 2154, 2173
                };
                foreach (int m in lindMaps)
                {
                    RegisterGateInternal(m, "Lindblum", "Progressive Lindblum Pass", 271, 190271, "Lindblum Disc 1", "Lindblum Disc 2", "Lindblum Disc 4");
                }

                // 3. Dali Village
                int[] daliMaps = new int[] { 350, 359, 450, 451 };
                foreach (int m in daliMaps)
                {
                    RegisterGateInternal(m, "Dali", "Progressive Dali Pass", 272, 190272, "Dali Disc 1", "Dali Disc 4");
                }

                // 4. Gizamaluke's Grotto (including Burmecia-side Map 707)
                int[] gizMaps = new int[] { 700, 701, 702, 706, 707 };
                foreach (int m in gizMaps)
                {
                    RegisterGateInternal(m, "Gizamaluke's Grotto", "Gizamaluke Bell", 260, 190260);
                }

                // 5. Burmecia
                int[] burmMaps = new int[] { 750, 751 };
                foreach (int m in burmMaps)
                {
                    RegisterGateInternal(m, "Burmecia", "Protection Bell", 259, 190259);
                }

                // 6. South Gate & North Gate (including Bohden Gate 801, Summit Station 810/811/812, and Misty Era Arches 850, 851, 852)
                int[] gateMaps = new int[] { 800, 801, 803, 806, 807, 808, 810, 811, 812, 813, 850, 851, 852 };
                foreach (int m in gateMaps)
                {
                    RegisterGateInternal(m, "Continental Gateway", "Continental Gate Key", 261, 190261);
                }

                // 7. Fossil Roo
                RegisterGateInternal(1400, "Fossil Roo", "Continental Gate Key", 261, 190261);
                RegisterGateInternal(1422, "Fossil Roo", "Continental Gate Key", 261, 190261);
                RegisterGateInternal(1425, "Fossil Roo", "Continental Gate Key", 261, 190261);

                // 8. Conde Petie (Mountain Path World Map entrances 1555/1557 are open; back door 1550 -> 1504 is gated)
                RegisterGateInternal(1500, "Conde Petie", "Conde Petie Pass", 273, 190273);

                // 9. Black Mage Village
                RegisterGateInternal(1450, "Black Mage Village", "Progressive Black Mage Pass", 274, 190274, "Black Mage Village Disc 2", "Black Mage Village Disc 4");
                RegisterGateInternal(3050, "Black Mage Village", "Progressive Black Mage Pass", 274, 190274, "Black Mage Village Disc 2", "Black Mage Village Disc 4");

                // 10. Madain Sari
                RegisterGateInternal(1600, "Madain Sari", "Madain Sari Pass", 275, 190275);
                RegisterGateInternal(1700, "Madain Sari", "Madain Sari Pass", 275, 190275);

                // 11. Iifa Tree
                RegisterGateInternal(1650, "Iifa Tree", "Iifa Tree Spores", 276, 190276);
                RegisterGateInternal(1750, "Iifa Tree", "Iifa Tree Spores", 276, 190276);
                RegisterGateInternal(1757, "Iifa Tree", "Iifa Tree Spores", 276, 190276);

                // 12. Oeilvert
                RegisterGateInternal(2250, "Oeilvert", "Gulug Stone", 262, 190262);
                RegisterGateInternal(2251, "Oeilvert", "Gulug Stone", 262, 190262);

                // 13. Desert Palace
                RegisterGateInternal(2200, "Desert Palace", "Desert Palace Key", 277, 190277);
                RegisterGateInternal(2206, "Desert Palace", "Desert Palace Key", 277, 190277);
                RegisterGateInternal(2212, "Desert Palace", "Desert Palace Key", 277, 190277);

                // 14. Mount Gulug
                RegisterGateInternal(2350, "Mount Gulug", "Fire Mirror", 264, 190264);

                // 15. Esto Gaza
                RegisterGateInternal(2300, "Esto Gaza", "Esto Gaza Pass", 279, 190279);

                // 16. Ipsen's Castle
                RegisterGateInternal(2500, "Ipsen's Castle", "Ipsen Mirror", 280, 190280);
                RegisterGateInternal(2501, "Ipsen's Castle", "Ipsen Mirror", 280, 190280);
                RegisterGateInternal(2502, "Ipsen's Castle", "Ipsen Mirror", 280, 190280);

                // 17. Daguerreo
                RegisterGateInternal(2800, "Daguerreo", "Daguerreo Token", 281, 190281);

                // 18. Memoria
                RegisterGateInternal(2900, "Memoria", "Memoria Shard", 282, 190282);

                // 19. Treno
                RegisterGateInternal(900, "Treno", "Progressive Treno Crest", 283, 190283, "Treno Disc 2", "Treno Disc 3");
                RegisterGateInternal(908, "Treno", "Progressive Treno Crest", 283, 190283, "Treno Disc 2", "Treno Disc 3");
                RegisterGateInternal(1900, "Treno", "Progressive Treno Crest", 283, 190283, "Treno Disc 2", "Treno Disc 3");
                RegisterGateInternal(1908, "Treno", "Progressive Treno Crest", 283, 190283, "Treno Disc 2", "Treno Disc 3");

                // 20. Ice Cavern
                RegisterGateInternal(300, "Ice Cavern", "Water Mirror", 265, 190265);
                RegisterGateInternal(306, "Ice Cavern", "Water Mirror", 265, 190265);
                RegisterGateInternal(312, "Ice Cavern", "Water Mirror", 265, 190265);

                // 21. Cleyra
                RegisterGateInternal(1000, "Cleyra", "Wind Mirror", 266, 190266);
                RegisterGateInternal(1050, "Cleyra", "Wind Mirror", 266, 190266);

                // 22. Terra / Bran Bal / Pandemonium (also requires flight at Shimmering Island)
                RegisterGateInternal(TerraStartMapNo, "Terra / Bran Bal / Pandemonium", "Shimmering Pearl", 288, 190288);

                // 23. Earth Shrine (Earth Guardian)
                RegisterGateInternal(EarthShrineStartMapNo, "Earth Shrine", "Earth Mirror", 263, 190263);
            }

            APBootstrap.Log($"[APEntranceManager] Initialized {RegisteredGateCount} gated entrance mapping rules.");
        }

        public static void RegisterGate(int mapId, string locationName, string requiredItemName, int gameItemId = 0, long apItemId = 0, params string[] alternatives)
        {
            lock (_gateLock)
            {
                RegisterGateInternal(mapId, locationName, requiredItemName, gameItemId, apItemId, alternatives);
            }
        }

        private static void RegisterGateInternal(int mapId, string locationName, string requiredItemName, int gameItemId, long apItemId, params string[] alternatives)
        {
            _gateTable[mapId] = new GateInfo(mapId, locationName, requiredItemName, gameItemId, apItemId, alternatives);
        }

        /// <summary>
        /// Checks whether a map ID has gating restrictions.
        /// </summary>
        public static bool IsGated(int mapId, out GateInfo gate)
        {
            lock (_gateLock)
            {
                return _gateTable.TryGetValue(mapId, out gate);
            }
        }

        /// <summary>
        /// Checks whether the player currently satisfies the access condition for a gate.
        /// Inspects unlocked set, APReceiver history, and in-game inventory.
        /// </summary>
        public static bool HasAccess(GateInfo gate)
        {
            if (gate == null) return true;
            if (BypassGates) return true;

            // 1. Primary item: check unlocked items set
            lock (_gateLock)
            {
                if (_unlockedItems.Contains(gate.RequiredItemName))
                    return true;

                foreach (string alt in gate.AlternativeItemNames)
                {
                    if (_unlockedItems.Contains(alt))
                        return true;
                }
            }

            // 2. Primary item: check APReceiver delivered history
            if (APReceiver.Instance != null)
            {
                if (APReceiver.Instance.HasReceivedItem(gate.RequiredItemName))
                    return true;

                if (gate.APItemId > 0 && APReceiver.Instance.HasReceivedItem(gate.APItemId))
                    return true;

                foreach (string alt in gate.AlternativeItemNames)
                {
                    if (APReceiver.Instance.HasReceivedItem(alt))
                        return true;
                }
            }

            // 3. In-game inventory: check ff9item counts
            if (gate.GameItemId > 0)
            {
                try
                {
                    if (CheckInGameItemCount(gate.GameItemId) > 0)
                        return true;
                }
                catch
                {
                }
            }

            return false;
        }

        /// <summary>
        /// Checks whether the player currently possesses a specific key item by name
        /// across memory unlock set, APReceiver history, and in-game item inventory.
        /// </summary>
        public static bool HasItem(string itemName)
        {
            return HasItem(itemName, allowBypass: true);
        }

        /// <summary>
        /// Checks whether the player currently possesses a specific key item by name,
        /// optionally ignoring <see cref="BypassGates"/> (for victory checks).
        /// </summary>
        public static bool HasItem(string itemName, bool allowBypass)
        {
            if (string.IsNullOrEmpty(itemName)) return false;
            if (allowBypass && BypassGates) return true;

            lock (_gateLock)
            {
                if (_unlockedItems.Contains(itemName))
                    return true;
            }

            if (APReceiver.Instance != null && APReceiver.Instance.HasReceivedItem(itemName))
                return true;

            return false;
        }

        /// <summary>
        /// Checks whether the player satisfies the Memoria entrance rule matching world/rules.py:
        /// Memoria Shard AND (Invincible OR Sky Chocobo).
        /// </summary>
        public static bool HasMemoriaAccess(out string missingRequirement)
        {
            if (BypassGates)
            {
                missingRequirement = null;
                return true;
            }

            bool hasShard = HasItem("Memoria Shard");
            if (!hasShard)
            {
                try { hasShard = CheckInGameItemCount(282) > 0; } catch { }
            }

            if (!hasShard)
            {
                missingRequirement = "Memoria Shard";
                return false;
            }

            bool hasInvincible = HasItem("Invincible");
            bool hasGoldenChocobo = HasItem("Sky Chocobo") || HasItem("Golden Chocobo");
            if (!hasInvincible && !hasGoldenChocobo)
            {
                missingRequirement = "Invincible (or Golden Chocobo)";
                return false;
            }

            missingRequirement = null;
            return true;
        }

        private static bool HasItemOrInGameCount(string itemName, int gameItemId)
        {
            if (HasItem(itemName))
                return true;

            try
            {
                return CheckInGameItemCount(gameItemId) > 0;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Checks whether the player owns all 4 Elemental Mirrors (plus Ozma defeated when the
        /// <c>DefeatOzmaAndNecron</c> goal is active) required to cross
        /// Memoria/Gate to Space (Map 2919) into Crystal World (Maps 2920/2921).
        /// </summary>
        public static bool HasCrystalWorldAccess(out string missingRequirement)
        {
            if (BypassGates)
            {
                missingRequirement = null;
                return true;
            }

            bool hasAllMirrors = HasItemOrInGameCount("Earth Mirror", 263)
                && HasItemOrInGameCount("Fire Mirror", 264)
                && HasItemOrInGameCount("Water Mirror", 265)
                && HasItemOrInGameCount("Wind Mirror", 266);

            bool missingOzma = APGoalManager.RequiresOzmaForCrystalWorld && !APGoalManager.IsOzmaDefeated();

            if (!hasAllMirrors || missingOzma)
            {
                var missingParts = new List<string>();
                if (!hasAllMirrors)
                    missingParts.Add("4 Elemental Mirrors");
                if (missingOzma)
                    missingParts.Add("Defeat Ozma");

                missingRequirement = string.Join(" & ", missingParts.ToArray());
                return false;
            }

            missingRequirement = null;
            return true;
        }

        /// <summary>
        /// Returns true when <paramref name="targetMapNo"/> is a Crystal World entry map (2920 or 2921).
        /// </summary>
        public static bool IsCrystalWorldEntryMap(int targetMapNo)
        {
            return targetMapNo == 2920 || targetMapNo == 2921;
        }

        /// <summary>
        /// Gates the field-to-field transition from Memoria/Gate to Space (Map 2919) into Crystal World
        /// (Maps 2920/2921) behind all 4 Elemental Mirrors, redirecting back to Map 2919 entrance 10000 when locked.
        /// </summary>
        public static int ResolveCrystalWorldGateRedirect(
            int currentFieldMapNo,
            int targetMapNo,
            out int? entranceOverride,
            out string missingRequirement)
        {
            if (currentFieldMapNo == 2919 && IsCrystalWorldEntryMap(targetMapNo) && !HasCrystalWorldAccess(out missingRequirement))
            {
                entranceOverride = 10000;
                return 2919;
            }

            entranceOverride = null;
            missingRequirement = null;
            return targetMapNo;
        }

        /// <summary>
        /// Gates the Mountain Path back door into Conde Petie (Map 1550 -> 1504) behind Conde Petie Pass,
        /// redirecting back to Map 1550 entrance 1 when locked so players can freely enter Mountain Path
        /// from both World Map sides (1555/1557) without bypassing Conde Petie Pass.
        /// </summary>
        public static int ResolveCondePetieBackDoorGateRedirect(
            int currentFieldMapNo,
            int targetMapNo,
            out int? entranceOverride,
            out string missingRequirement)
        {
            if (currentFieldMapNo == 1550 && targetMapNo == 1504 && !BypassGates && !HasItem("Conde Petie Pass"))
            {
                entranceOverride = 1;
                missingRequirement = "Conde Petie Pass";
                return 1550;
            }

            entranceOverride = null;
            missingRequirement = null;
            return targetMapNo;
        }

        private static readonly string[] PartyUnlockItemNames = new string[]
        {
            "Unlock Vivi",
            "Unlock Garnet",
            "Unlock Steiner",
            "Unlock Freya",
            "Unlock Quina",
            "Unlock Eiko",
            "Unlock Amarant",
            "Unlock Beatrix",
            "Unlock Cinna",
            "Unlock Marcus",
            "Unlock Blank",
        };

        /// <summary>
        /// Returns true when the player has at least one recruited ally alongside Zidane (2+ total party members).
        /// </summary>
        public static bool HasSecondPartyMember()
        {
            if (APReceiver.Instance != null && APReceiver.Instance.GetRecruitedCharacters().Count >= 2)
                return true;

            foreach (string unlockItem in PartyUnlockItemNames)
            {
                if (HasItem(unlockItem, allowBypass: false))
                    return true;
            }

            try
            {
                return CountActivePartyMembersSafe() >= 2;
            }
            catch
            {
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int CountActivePartyMembersSafe()
        {
            PLAYER[] members = FF9StateSystem.Common?.FF9?.party?.member;
            if (members == null)
                return 0;

            int count = 0;
            for (int i = 0; i < 4 && i < members.Length; i++)
            {
                if (members[i] != null)
                    count++;
            }
            return count;
        }

        /// <summary>
        /// Checks whether the player satisfies the Terra entrance rule matching world/rules.py:
        /// Shimmering Pearl AND flight (Progressive Airship OR Sky Chocobo) AND at least 2 party members.
        /// </summary>
        public static bool HasTerraAccess(out string missingRequirement)
        {
            if (BypassGates)
            {
                missingRequirement = null;
                return true;
            }

            bool hasPearl = HasItem("Shimmering Pearl");
            if (!hasPearl)
            {
                try { hasPearl = CheckInGameItemCount(288) > 0; } catch { }
            }

            if (!hasPearl)
            {
                missingRequirement = "Shimmering Pearl";
                return false;
            }

            bool hasAirship = HasItem("Hilda Garde 3") || HasItem("Invincible");
            bool hasSkyChocobo = APChocoboManager.ChocoboTier >= 5
                || HasItem("Sky Chocobo")
                || HasItem("Golden Chocobo");
            if (!hasAirship && !hasSkyChocobo)
            {
                missingRequirement = "Flight (Progressive Airship or Sky Chocobo)";
                return false;
            }

            if (!HasSecondPartyMember())
            {
                missingRequirement = "At least 2 Party Members";
                return false;
            }

            missingRequirement = null;
            return true;
        }

        /// <summary>
        /// Checks whether the player owns the Earth Mirror required to enter Earth Shrine.
        /// </summary>
        public static bool HasEarthShrineAccess(out string missingRequirement)
        {
            if (BypassGates)
            {
                missingRequirement = null;
                return true;
            }

            bool hasEarthMirror = HasItem("Earth Mirror");
            if (!hasEarthMirror)
            {
                try { hasEarthMirror = CheckInGameItemCount(263) > 0; } catch { }
            }

            if (!hasEarthMirror)
            {
                missingRequirement = "Earth Mirror";
                return false;
            }

            missingRequirement = null;
            return true;
        }

        /// <summary>
        /// Returns the required key item name for the given World Map vehicle control index
        /// (7 = Blue Narciss, 8 = Hilda Garde 3, 9 = Invincible), or null for on-foot / Chocobo.
        /// </summary>
        private static int CheckInGameItemCount(int id)
        {
            return ff9item.FF9Item_GetCount_Generic(id);
        }

        /// <summary>
        /// Detour hook called at the end of ff9.w_frameMainRoutine to evaluate world map transitions.
        /// If a transition was blocked by Detour_FF9ChangeMap or is directed to a locked map,
        /// it cancels the transition, resets w_frameResult = 0, and returns 0 to completely prevent SceneDirector.Replace.
        /// </summary>
        private static int _progressiveAirshipCount = 0;
        private static int _progressiveAlexandriaCount = 0;
        private static int _progressiveLindblumCount = 0;
        private static int _progressiveDaliCount = 0;
        private static int _progressiveTrenoCount = 0;
        private static int _progressiveBlackMageCount = 0;

        private static bool IsNotableKeyItemForLogging(string itemName)
        {
            if (string.IsNullOrEmpty(itemName))
                return false;

            if (itemName.StartsWith("Progressive ", StringComparison.Ordinal))
                return true;

            if (itemName == "Blue Narciss"
                || itemName == "Airship"
                || itemName == "Hilda Garde 3"
                || itemName == "Invincible"
                || itemName == "Alexandria Pass"
                || itemName == "Lindblum Pass"
                || itemName == "Dali Pass"
                || itemName == "Treno Crest"
                || itemName == "Black Mage Pass"
                || itemName == "Mayor's Key"
                || itemName == "Kupo Nut"
                || itemName == "Superslick"
                || itemName.EndsWith(" Mirror", StringComparison.Ordinal)
                || itemName.EndsWith(" Bell", StringComparison.Ordinal)
                || itemName.EndsWith(" Pass", StringComparison.Ordinal)
                || itemName.EndsWith(" Key", StringComparison.Ordinal)
                || itemName.EndsWith(" Crest", StringComparison.Ordinal)
                || itemName.EndsWith(" Token", StringComparison.Ordinal)
                || itemName.EndsWith(" Stone", StringComparison.Ordinal)
                || itemName.EndsWith(" Spores", StringComparison.Ordinal)
                || itemName.EndsWith(" Shard", StringComparison.Ordinal)
                || itemName.EndsWith(" Pearl", StringComparison.Ordinal))
            {
                return true;
            }

            foreach (var gate in _gateTable.Values)
            {
                if (string.Equals(gate.RequiredItemName, itemName, StringComparison.Ordinal))
                    return true;
                if (gate.AlternativeItemNames != null)
                {
                    foreach (string alt in gate.AlternativeItemNames)
                    {
                        if (string.Equals(alt, itemName, StringComparison.Ordinal))
                            return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Grants a key item directly in memory (for testing and Archipelago sync).
        /// </summary>
        public static void UnlockItem(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return;
            bool shouldLog;
            lock (_gateLock)
            {
                _unlockedItems.Add(itemName);
                if (itemName == "Progressive Airship")
                {
                    _progressiveAirshipCount++;
                    if (_progressiveAirshipCount >= 1)
                        _unlockedItems.Add("Hilda Garde 3");
                    if (_progressiveAirshipCount >= 2)
                        _unlockedItems.Add("Invincible");
                }
                else if (itemName == "Progressive Alexandria Pass" || itemName == "Alexandria Pass")
                {
                    _progressiveAlexandriaCount++;
                    if (_progressiveAlexandriaCount >= 1)
                        _unlockedItems.Add("Alexandria Disc 1");
                    if (_progressiveAlexandriaCount >= 2)
                        _unlockedItems.Add("Alexandria Disc 2");
                    if (_progressiveAlexandriaCount >= 3)
                        _unlockedItems.Add("Alexandria Disc 3");
                    if (_progressiveAlexandriaCount >= 4)
                        _unlockedItems.Add("Alexandria Disc 4");
                }
                else if (itemName == "Progressive Lindblum Pass" || itemName == "Lindblum Pass")
                {
                    _progressiveLindblumCount++;
                    if (_progressiveLindblumCount >= 1)
                        _unlockedItems.Add("Lindblum Disc 1");
                    if (_progressiveLindblumCount >= 2)
                        _unlockedItems.Add("Lindblum Disc 2");
                    if (_progressiveLindblumCount >= 3)
                        _unlockedItems.Add("Lindblum Disc 4");
                }
                else if (itemName == "Progressive Dali Pass" || itemName == "Dali Pass")
                {
                    _progressiveDaliCount++;
                    if (_progressiveDaliCount >= 1)
                        _unlockedItems.Add("Dali Disc 1");
                    if (_progressiveDaliCount >= 2)
                        _unlockedItems.Add("Dali Disc 4");
                }
                else if (itemName == "Progressive Treno Crest" || itemName == "Treno Crest")
                {
                    _progressiveTrenoCount++;
                    if (_progressiveTrenoCount >= 1)
                        _unlockedItems.Add("Treno Disc 2");
                    if (_progressiveTrenoCount >= 2)
                        _unlockedItems.Add("Treno Disc 3");
                }
                else if (itemName == "Progressive Black Mage Pass" || itemName == "Black Mage Pass")
                {
                    _progressiveBlackMageCount++;
                    if (_progressiveBlackMageCount >= 1)
                        _unlockedItems.Add("Black Mage Village Disc 2");
                    if (_progressiveBlackMageCount >= 2)
                        _unlockedItems.Add("Black Mage Village Disc 4");
                }
                shouldLog = IsNotableKeyItemForLogging(itemName);
            }
            if (shouldLog)
            {
                APBootstrap.Log($"[APEntranceManager] Key item unlocked: '{itemName}'");
            }
        }

        /// <summary>
        /// Clears unlocked key items & progressive counters before rebuilding state from AP sync history on load.
        /// </summary>
        public static void ResetUnlockedKeyItems()
        {
            lock (_gateLock)
            {
                _unlockedItems.Clear();
                _progressiveAirshipCount = 0;
                _progressiveAlexandriaCount = 0;
                _progressiveLindblumCount = 0;
                _progressiveDaliCount = 0;
                _progressiveTrenoCount = 0;
                _progressiveBlackMageCount = 0;
            }
        }

        /// <summary>
        /// Revokes a key item from memory.
        /// </summary>
        public static void LockItem(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return;
            lock (_gateLock)
            {
                _unlockedItems.Remove(itemName);
                if (itemName == "Progressive Alexandria Pass" || itemName == "Alexandria Pass")
                {
                    _progressiveAlexandriaCount = 0;
                    _unlockedItems.Remove("Alexandria Disc 1");
                    _unlockedItems.Remove("Alexandria Disc 2");
                    _unlockedItems.Remove("Alexandria Disc 3");
                    _unlockedItems.Remove("Alexandria Disc 4");
                }
                else if (itemName == "Progressive Lindblum Pass" || itemName == "Lindblum Pass")
                {
                    _progressiveLindblumCount = 0;
                    _unlockedItems.Remove("Lindblum Disc 1");
                    _unlockedItems.Remove("Lindblum Disc 2");
                    _unlockedItems.Remove("Lindblum Disc 4");
                }
                else if (itemName == "Progressive Dali Pass" || itemName == "Dali Pass")
                {
                    _progressiveDaliCount = 0;
                    _unlockedItems.Remove("Dali Disc 1");
                    _unlockedItems.Remove("Dali Disc 4");
                }
                else if (itemName == "Progressive Treno Crest" || itemName == "Treno Crest")
                {
                    _progressiveTrenoCount = 0;
                    _unlockedItems.Remove("Treno Disc 2");
                    _unlockedItems.Remove("Treno Disc 3");
                }
                else if (itemName == "Progressive Black Mage Pass" || itemName == "Black Mage Pass")
                {
                    _progressiveBlackMageCount = 0;
                    _unlockedItems.Remove("Black Mage Village Disc 2");
                    _unlockedItems.Remove("Black Mage Village Disc 4");
                }
            }
            APBootstrap.Log($"[APEntranceManager] Key item revoked: '{itemName}'");
        }
    }
}
