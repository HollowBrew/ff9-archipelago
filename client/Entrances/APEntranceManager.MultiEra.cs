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
        private static int ExecutePendingEraTransition()
        {
            _hasPendingAlexandriaTransition = false;
            _clearFadeFrames = 0;
            ActiveEraTownName = _pendingEraTownName;
            ActiveEraLabel = _pendingEraLabel;
            ActiveEraScenarioCounter = _pendingAlexandriaEraScenarioCounter;

            if (ActiveEraTownName == "Alexandria")
            {
                CurrentAlexandriaEra = (_pendingAlexandriaEraMap == 100)
                    ? AlexandriaEra.Disc1Kingdom
                    : ((_pendingAlexandriaEraMap == 1850 || _pendingAlexandriaEraMap == 1807) ? AlexandriaEra.Disc3Kingdom : AlexandriaEra.Disc4Rebuilt);
            }
            else
            {
                CurrentAlexandriaEra = AlexandriaEra.None;
            }
            ClearAllDungeonSessionFlags();

            try
            {
                if (FF9StateSystem.EventState != null)
                {
                    int entrySc = ApplyDisc3LindblumGateState(
                        _pendingAlexandriaEraMap,
                        _pendingAlexandriaEraScenarioCounter,
                        ref _savedDisc3LindblumScenarioCounter);
                    FF9StateSystem.EventState.ScenarioCounter = (short)entrySc;
                    APReceiver.SyncLindblumPotionInventoryForMap(_pendingAlexandriaEraMap, entrySc);
                    APReceiver.SyncAthleteQueenInventoryForMap(_pendingAlexandriaEraMap);
                    APChocoboManager.SyncChocoboColorBeforeMapLoad();
                    if (CurrentAlexandriaEra == AlexandriaEra.Disc1Kingdom)
                    {
                        ResetAlexandriaDisc1ScenarioFlags(FF9StateSystem.EventState.gEventGlobal);
                        APPartyManager.RestoreStagePlayCharacterPresets(force: true);
                    }
                    WriteCurrentFieldEntrance(_pendingEraFieldEntrance);
                    PreArmAlexandriaDisc2TimerIfNeeded(_pendingAlexandriaEraMap, entrySc);
                }
                if (FF9StateSystem.World != null && FF9StateSystem.World.FF9World != null && FF9StateSystem.World.FF9World.map != null)
                {
                    FF9StateSystem.World.FF9World.map.nextMapNo = (short)_pendingAlexandriaEraMap;
                    FF9StateSystem.World.FF9World.map.nextMode = 1;
                }
            }
            catch { }

            ff9.w_frameResult = 4;
            APBootstrap.Log($"[APEntranceManager] FilterFrameResult executing native World Map jump to {ActiveEraTownName} Map {_pendingAlexandriaEraMap} (ScenarioCounter={_pendingAlexandriaEraScenarioCounter}, FieldEntrance={_pendingEraFieldEntrance}).");
            return 4;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryHandleMultiEraTownEntrance(int targetMap, out int frameResult)
        {
            frameResult = 0;

            // Group A multi-era towns: Alexandria, Lindblum, Dali Village, Treno, Black Mage Village, Madain Sari, Burmecia, Ipsen's Castle, Iifa Tree
            string townName;
            TownEraOption[] configuredOptions;
            string requiredItemName;
            if (TryGetMultiEraTownConfig(targetMap, out townName, out configuredOptions, out requiredItemName))
            {
                var optionList = configuredOptions != null ? new List<TownEraOption>(configuredOptions) : new List<TownEraOption>();
                return OpenOrRouteTownEra(townName, requiredItemName, optionList, out frameResult);
            }

            // South Gate (800, 806, 807, 808)
            if (targetMap == 800 || targetMap == 806 || targetMap == 807 || targetMap == 808)
            {
                if (!BypassGates && !HasItem("Continental Gate Key"))
                {
                    CancelWorldMapTransition();
                    RestoreSafePosition();
                    NotifyRejection("Continental Gate Key");
                    frameResult = 0;
                    return true;
                }

                var options = new List<TownEraOption>
                {
                    new TownEraOption("Disc 2: Bohden Gate & Summit Station", "Gate Pass, Shop & Black Waltz 3", 801, 3900),
                    new TownEraOption("Disc 3/4: Bohden Gate (Ladder Chest & Station)", "", 801, 11090)
                };
                return OpenOrRouteTownEra("South Gate", "Continental Gate Key", options, out frameResult);
            }

            // S. Gate/Bohden Arch (850 Misty & 854 Clear share identical vanilla chest flags -> route directly to Clear Era 854)
            if (targetMap == 850 || targetMap == 854)
            {
                var options = new List<TownEraOption>
                {
                    new TownEraOption("Disc 4: Clear Era", "", 854, 11090)
                };
                return OpenOrRouteTownEra("Bohden Arch", "Continental Gate Key", options, out frameResult);
            }

            // N. Gate/Burm. Arch (851 Misty & 855 Clear share identical vanilla chest flags -> route directly to Clear Era 855)
            if (targetMap == 851 || targetMap == 855)
            {
                var options = new List<TownEraOption>
                {
                    new TownEraOption("Disc 4: Clear Era", "", 855, 11090)
                };
                return OpenOrRouteTownEra("Burmecia Arch", "Continental Gate Key", options, out frameResult);
            }

            // N. Gate/Melda Arch (852 Misty & 856 Clear share identical vanilla chest flags -> route directly to Clear Era 856)
            if (targetMap == 852 || targetMap == 856)
            {
                var options = new List<TownEraOption>
                {
                    new TownEraOption("Disc 4: Clear Era", "", 856, 11090)
                };
                return OpenOrRouteTownEra("Melda Arch", "Continental Gate Key", options, out frameResult);
            }

            return false;
        }

        private static bool OpenOrRouteTownEra(string townName, string requiredItem, List<TownEraOption> options, out int frameResult)
        {
            if (options == null || options.Count == 0)
            {
                APBootstrap.Log($"[APEntranceManager] {townName} locked: missing '{requiredItem}'.");
                CancelWorldMapTransition();
                RestoreSafePosition();
                NotifyRejection(requiredItem);
                frameResult = 0;
                return true;
            }

            if (options.Count > 1)
            {
                PromptTownName = townName;
                PromptEraOptions = options.ToArray();
                APBootstrap.Log($"[APEntranceManager] {townName}: opening Era Selection prompt ({options.Count} eras).");
                CancelWorldMapTransition();
                RestoreSafePosition();
                SaveWorldReturnPos(true);
                APEraPromptUI.TryOpenNativeEraDialog(townName, PromptEraOptions);
                frameResult = 0;
                return true;
            }

            // Single era unlocked: route directly
            TownEraOption opt = options[0];
            if (FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 3)
            {
                SaveWorldReturnPos(false);
            }
            ActiveEraTownName = townName;
            ActiveEraLabel = $"{townName} ({opt.Label})";
            ActiveEraScenarioCounter = opt.ScenarioCounter;
            if (townName == "Alexandria")
            {
                CurrentAlexandriaEra = (opt.EntryMapNo == 100)
                    ? AlexandriaEra.Disc1Kingdom
                    : ((opt.EntryMapNo == 1850 || opt.EntryMapNo == 1807) ? AlexandriaEra.Disc3Kingdom : AlexandriaEra.Disc4Rebuilt);
            }
            else
            {
                CurrentAlexandriaEra = AlexandriaEra.None;
            }
            _lastExitedTownName = townName;
            ClearAllDungeonSessionFlags();
            try
            {
                if (FF9StateSystem.World?.FF9World?.map != null)
                {
                    FF9StateSystem.World.FF9World.map.nextMapNo = (short)opt.EntryMapNo;
                }
                if (FF9StateSystem.EventState != null)
                {
                    int entrySc = ApplyDisc3LindblumGateState(
                        opt.EntryMapNo,
                        opt.ScenarioCounter,
                        ref _savedDisc3LindblumScenarioCounter);
                    FF9StateSystem.EventState.ScenarioCounter = (short)entrySc;
                    APReceiver.SyncLindblumPotionInventoryForMap(opt.EntryMapNo, entrySc);
                    APReceiver.SyncAthleteQueenInventoryForMap(opt.EntryMapNo);
                    APChocoboManager.SyncChocoboColorBeforeMapLoad();
                    if (CurrentAlexandriaEra == AlexandriaEra.Disc1Kingdom)
                    {
                        ResetAlexandriaDisc1ScenarioFlags(FF9StateSystem.EventState.gEventGlobal);
                        APPartyManager.RestoreStagePlayCharacterPresets(force: true);
                    }
                    WriteCurrentFieldEntrance(opt.FieldEntrance);
                    PreArmAlexandriaDisc2TimerIfNeeded(opt.EntryMapNo, entrySc);
                }
            }
            catch { }

            APBootstrap.Log($"[APEntranceManager] Entering {townName} {opt.Label} (Map {opt.EntryMapNo}, ScenarioCounter={opt.ScenarioCounter}).");
            frameResult = 4;
            return false; // Let FilterFrameResult continue to gate check & return result
        }

        public static bool ShouldPreserveActiveEraScenarioOnMapChange(string activeEraTownName, int activeEraScenarioCounter)
        {
            if (string.IsNullOrEmpty(activeEraTownName) || activeEraScenarioCounter <= 0 || activeEraScenarioCounter >= 11090)
                return false;

            // Disc 1 Alexandria Kingdom progresses ScenarioCounter across rooms (Ticket Booth -> Puck -> Steeple -> Play -> Castle Escape)
            if (activeEraTownName == "Alexandria" && activeEraScenarioCounter < 2000)
                return false;

            // Disc 1 (3110+), Disc 2 (5598 -> 5600 -> 5660 -> 5670 -> 5680), & Disc 3 Cid's Potion Quest (9320 -> 9330 -> 9350 -> 9370) progress ScenarioCounter across rooms
            if (activeEraTownName == "Lindblum" && (activeEraScenarioCounter < 6000 || (activeEraScenarioCounter >= 9300 && activeEraScenarioCounter < 9400)))
                return false;

            // Disc 1 Dali progresses ScenarioCounter across rooms (359 -> Inn 2600 -> Shop 2610 -> Underground 2650+)
            if (activeEraTownName == "Dali" && activeEraScenarioCounter < 3000)
                return false;

            // Disc 2 Alexandria Castle Rescue progresses ScenarioCounter across rooms (5030 -> 5100 -> 5200 -> Gargan Roo -> Pinnacle Rocks 5400)
            if (activeEraTownName == "Alexandria" && activeEraScenarioCounter >= 5000 && activeEraScenarioCounter < 6000)
                return false;

            // Disc 3 Royal Alexandria (6900..7200) and Bahamut Attack (8000..8800) progress ScenarioCounter across rooms
            if (activeEraTownName == "Alexandria" && activeEraScenarioCounter >= 6000 && activeEraScenarioCounter < 9000)
                return false;

            // Disc 2 Treno (starting at 4455 post-gate cutscene) must advance through Tot/Supersoft (4460 -> 4470) into Gargan Roo (4500)
            if (activeEraTownName == "Treno" && activeEraScenarioCounter >= 4450 && activeEraScenarioCounter < 5000)
                return false;

            // Disc 2 Madain Sari progresses ScenarioCounter across rooms (6590 -> 6600 -> 6610 -> 6615 -> 6640 -> 6850)
            if (activeEraTownName == "Madain Sari" && activeEraScenarioCounter < 11090)
                return false;

            // Disc 2 Black Mage Village intro sequence (< 6212) advances across rooms (Pond 6208 -> Inn 6210 -> Entrance 6212);
            // populated Disc 2 Village (>= 6212) stays pinned across internal transitions.
            if (activeEraTownName == "Black Mage Village" && activeEraScenarioCounter < 6212)
                return false;

            return !IsSealedDungeonName(activeEraTownName);
        }

        /// <summary>
        /// Returns the appropriate story ScenarioCounter when entering a single-era story dungeon
        /// from the Disc 4 World Map, or >= 11090 for endgame Memoria/Crystal World.
        /// Returns 0 for maps that do not require a ScenarioCounter override.
        /// </summary>
        public static bool TryGetMultiEraTownConfig(int targetMap, out string townName, out TownEraOption[] options, out string requiredItemName)
        {
            townName = null;
            options = null;
            requiredItemName = null;
            int disc4Counter = GetDisc4WorldScenarioCounter(_preFieldScenarioCounter);

            // 1. Alexandria (Maps 100..164 Disc 1, Maps 1201..1227 Disc 2, Maps 1802..1866 & 2000..2055 Disc 3, Maps 2400..2458 Disc 4, Harbor 2403)
            if (targetMap == 100 || targetMap == 107 || targetMap == 1201 || targetMap == 1212 || targetMap == 1807 || targetMap == 1850 || targetMap == 1856 || targetMap == 2050 || targetMap == 2054 || targetMap == 2403 || targetMap == 2450 || targetMap == 2458)
            {
                townName = "Alexandria";
                requiredItemName = "Progressive Alexandria Pass";
                bool hasDisc1 = HasItem("Alexandria Disc 1");
                bool hasDisc2 = HasItem("Alexandria Disc 2");
                bool hasDisc3 = HasItem("Alexandria Disc 3");
                bool hasDisc4 = HasItem("Alexandria Disc 4");

                var list = new List<TownEraOption>();
                if (hasDisc1)
                {
                    list.Add(new TownEraOption("Disc 1: Alexandria Kingdom", "Vivi Opening / Steeple / Castle / Rooftops", 100, 100));
                }
                if (hasDisc2)
                {
                    list.Add(new TownEraOption("Disc 2: Castle Rescue", "Library Tantarian / Rescue Garnet / Beatrix / Escape", 1212, 5050, 334));
                }
                if (hasDisc3)
                {
                    list.Add(new TownEraOption("Disc 3: Royal Alexandria", "Hippaul Racing / Doctor Tot / Stiltzkin Steeple", 1850, 6900));
                    list.Add(new TownEraOption("Disc 3: Bahamut Attack", "Pluto Knights / Mistodons / Library Tantarian", 1807, 8000));
                }
                if (hasDisc4)
                {
                    list.Add(new TownEraOption("Disc 4: Rebuilt Alexandria", "Endgame Streets / Castle Courtyard / Stiltzkin / Mognet", 2450, Math.Max(disc4Counter, 11100)));
                }
                options = list.ToArray();
                return true;
            }

            // 2. Lindblum (Maps 550..611 Disc 1, Maps 1300..1355 Disc 2, Maps 2100..2173 Disc 4, Harbor 2173)
            if (targetMap == 550 || targetMap == 602 || targetMap == 1300 || targetMap == 1352 || targetMap == 2100 || targetMap == 2152 || targetMap == 2173)
            {
                townName = "Lindblum";
                requiredItemName = "Progressive Lindblum Pass";
                bool hasDisc1 = HasItem("Lindblum Disc 1");
                bool hasDisc2 = HasItem("Lindblum Disc 2");
                bool hasDisc4 = HasItem("Lindblum Disc 4");

                var list = new List<TownEraOption>();
                if (hasDisc1)
                {
                    list.Add(new TownEraOption("Disc 1: Pre-Attack Lindblum", "Festival of the Hunt / Full Castle & Districts", 550, 3110));
                }
                if (hasDisc2)
                {
                    list.Add(new TownEraOption("Disc 2: Occupied Lindblum", "Post-Atomos Attack / Ruined Districts & Castle", 1300, 5598));
                }
                if (hasDisc4)
                {
                    list.Add(new TownEraOption("Disc 3: Cid's Potion Quest", "Collect 3 Potions for Regent Cid", 2100, 9320));
                    list.Add(new TownEraOption("Disc 4: Rebuilt Lindblum", "Endgame Synthesis / Hideout / Guest Room", 2100, disc4Counter));
                }
                options = list.ToArray();
                return true;
            }

            // 3. Dali Village (Maps 350..408 Disc 1 Underground, Maps 350..451 Disc 3/4 Key/Windmill)
            if (targetMap == 350 || targetMap == 359 || targetMap == 450 || targetMap == 451)
            {
                townName = "Dali";
                requiredItemName = "Progressive Dali Pass";
                bool hasDisc1 = HasItem("Dali Disc 1");
                bool hasDisc4 = HasItem("Dali Disc 4");

                var list = new List<TownEraOption>();
                if (hasDisc1)
                {
                    list.Add(new TownEraOption("Disc 1: Dali & Underground", "Inn / Windmill Hatch Open / Underground Factory", 359, 2500));
                }
                if (hasDisc4)
                {
                    list.Add(new TownEraOption("Disc 4: Endgame Dali", "Windmill Stopped / Mayor's House Search / 30,000 Gil Cage / Field", 350, 7200));
                }
                options = list.ToArray();
                return true;
            }

            // 4. Treno (Maps 900..951 Disc 2, Maps 1900..1917 Disc 3/4)
            if (targetMap == 900 || targetMap == 901 || targetMap == 908 || targetMap == 1900 || targetMap == 1901 || targetMap == 1908)
            {
                townName = "Treno";
                requiredItemName = "Progressive Treno Crest";
                bool hasDisc2 = HasItem("Treno Disc 2");
                bool hasDisc3 = HasItem("Treno Disc 3");

                var list = new List<TownEraOption>();
                if (hasDisc2 && APLocationMapper.HasRegisteredLocationsInMapRange(900, 965))
                {
                    list.Add(new TownEraOption("Disc 2: Dark City Treno", "Doctor Tot Tower / Supersoft / Gargan Roo / Queen Stella", 900, 4455));
                }
                if (hasDisc3 && APLocationMapper.HasRegisteredLocationsInMapRange(1900, 1920))
                {
                    list.Add(new TownEraOption("Disc 3: Card Tournament Treno", "Card Stadium Tournament / Tot Cards / Endgame Stella", 1900, 7200));
                    if (APCardManager.CardSanityEnabled)
                    {
                        list.Add(new TownEraOption("Disc 4: Endgame Treno & Card Masters", "All 10 Disc 4 Card Stadium Masters / Endgame Treno", 1900, Math.Max(disc4Counter, 11100)));
                    }
                }
                options = list.ToArray();
                return true;
            }

            // 5. Black Mage Village (Maps 1450..1464 Disc 2, Maps 3050..3059 Disc 4)
            if (targetMap == 1450 || targetMap == 3050)
            {
                townName = "Black Mage Village";
                requiredItemName = "Progressive Black Mage Pass";
                bool hasDisc2 = HasItem("Black Mage Village Disc 2");
                bool hasDisc4 = HasItem("Black Mage Village Disc 4");

                var list = new List<TownEraOption>();
                if (hasDisc2 && APLocationMapper.HasRegisteredLocationsInMapRange(1450, 1465))
                {
                    list.Add(new TownEraOption("Disc 2: Populated Village", "Original Black Mage Shops, Rooftop & Inn", 1450, 6212));
                }
                if (hasDisc4 && APLocationMapper.HasRegisteredLocationsInMapRange(3050, 3065))
                {
                    list.Add(new TownEraOption("Disc 4: Genome & Mage Village", "Endgame Synthesis, Item Shop & Mogryo Mognet", 3050, Math.Max(disc4Counter, 11100)));
                }
                options = list.ToArray();
                return true;
            }

            // 6. Madain Sari (Maps 1600..1608 Disc 2, Maps 1700..1707 Disc 3/4)
            if (targetMap == 1600 || targetMap == 1700)
            {
                townName = "Madain Sari";
                requiredItemName = "Madain Sari Pass";
                if (!HasItem("Madain Sari Pass")) return true;

                var list = new List<TownEraOption>();
                if (APLocationMapper.HasRegisteredLocationsInMapRange(1600, 1615))
                {
                    list.Add(new TownEraOption("Disc 2: Eiko's Home (First Visit)", "Kitchen / Moogle & Path / Eidolon Wall / Secret Room", 1600, 6590));
                    list.Add(new TownEraOption("Disc 2: Return Visit (Scarlet Hair)", "Lani Kidnaps Eiko / Boss: Scarlet Hair / Eidolon Wall", 1600, 6795));
                }
                if (APLocationMapper.HasRegisteredLocationsInMapRange(1700, 1715))
                {
                    list.Add(new TownEraOption("Disc 4: Later Madain Sari", "Return Visit / Lani & Secret Room", 1700, disc4Counter));
                }
                options = list.ToArray();
                return true;
            }

            // 7. Burmecia (Maps 750..770: Disc 1 Story/Stiltzkin/Beatrix at SC=3700 vs Disc 4 Atla Mognet at SC=11100)
            if (targetMap == 750 || targetMap == 751 || targetMap == 752)
            {
                townName = "Burmecia";
                requiredItemName = "Protection Bell";
                if (!HasItem("Protection Bell")) return true;

                var list = new List<TownEraOption>();
                list.Add(new TownEraOption("Disc 1: Burmecia Invasion", "Stiltzkin / Beatrix Boss / All Story Chests", 750, 3700));
                list.Add(new TownEraOption("Disc 4: Burmecia Vault (Mognet)", "Atla Disc 4 Mognet Central Delivery", 750, Math.Max(disc4Counter, 11100)));
                options = list.ToArray();
                return true;
            }

            // 8. Ipsen's Castle (Maps 2500..2525: Disc 3 Taharka/Full Dungeon at SC=10400 vs Disc 4 Kumool Mognet at SC=11100)
            if (targetMap == 2500 || targetMap == 2501 || targetMap == 2502)
            {
                townName = "Ipsen's Castle";
                requiredItemName = "Ipsen Mirror";
                if (!HasItem("Ipsen Mirror")) return true;

                var list = new List<TownEraOption>();
                list.Add(new TownEraOption("Disc 3: Ipsen's Castle", "Taharka Boss / Inverted Weapons / Full Dungeon", 2500, 10400));
                list.Add(new TownEraOption("Disc 4: Ipsen's Castle (Mognet)", "Kumool Disc 4 Mognet Central Delivery", 2500, Math.Max(disc4Counter, 11100)));
                options = list.ToArray();
                return true;
            }

            // 9. Iifa Tree (Maps 1650..1663, 1750..1759: Disc 2 First Visit at SC=6690 vs Disc 2 Return at SC=6890)
            if (targetMap == 1650 || targetMap == 1750 || targetMap == 1757)
            {
                townName = "Iifa Tree";
                requiredItemName = "Iifa Tree Spores";
                if (!HasItem("Iifa Tree Spores")) return true;

                var list = new List<TownEraOption>();
                list.Add(new TownEraOption("Disc 2: First Visit (Soulcage)", "Eiko Breaks Seal / Inner Roots / Soulcage Boss", 1650, 6690));
                list.Add(new TownEraOption("Disc 2: Return (Kuja & Aquamarine)", "Amarant Tree Climb / Kuja / Mistodons / Aquamarine", 1757, 6890));
                options = list.ToArray();
                return true;
            }

            return false;
        }

        public static bool IsMultiEraWorldMapEntrance(int targetMapNo)
        {
            if (targetMapNo == 800 || targetMapNo == 806 || targetMapNo == 807 || targetMapNo == 808
                || targetMapNo == 850 || targetMapNo == 851 || targetMapNo == 852
                || targetMapNo == 854 || targetMapNo == 855 || targetMapNo == 856)
            {
                return true;
            }

            return TryGetMultiEraTownConfig(targetMapNo, out _, out _, out _);
        }

        public static void SelectTownEraOption(TownEraOption option)
        {
            string town = PromptTownName ?? "Alexandria";
            PromptTownName = null;
            PromptEraOptions = null;

            _pendingEraTownName = town;
            _pendingEraLabel = option.Label;
            _pendingAlexandriaEraMap = option.EntryMapNo;
            _pendingAlexandriaEraScenarioCounter = option.ScenarioCounter;
            _pendingEraFieldEntrance = option.FieldEntrance;
            _hasPendingAlexandriaTransition = true;
            APBootstrap.Log($"[APEntranceManager] Era selected for {town}: '{option.Label}'. Queued native World Map jump to Map {option.EntryMapNo} (ScenarioCounter={option.ScenarioCounter}, FieldEntrance={option.FieldEntrance})...");
        }

        /// <summary>
        /// Backwards-compatible wrapper for Alexandria Era selection.
        /// </summary>
        public static void SelectAlexandriaEra(AlexandriaEra era)
        {
            int map = (era == AlexandriaEra.Disc1Kingdom) ? 100 : (era == AlexandriaEra.Disc3Kingdom ? 1850 : 2450);
            int sc = (era == AlexandriaEra.Disc1Kingdom) ? 100 : (era == AlexandriaEra.Disc3Kingdom ? 6900 : GetDisc4WorldScenarioCounter(_preFieldScenarioCounter));
            PromptTownName = "Alexandria";
            SelectTownEraOption(new TownEraOption(era.ToString(), "", map, sc));
        }

    }
}
