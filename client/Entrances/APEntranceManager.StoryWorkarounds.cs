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
        /// <summary>
        /// Records that Meltigemini (Battle 200 in Mount Gulug) has been defeated in the current session
        /// so subsequent visits to Mount Gulug do not re-apply the pre-boss bypass.
        /// </summary>
        public static void MarkMountGulugCleared()
        {
            _mountGulugClearedInSession = true;
        }

        /// <summary>
        /// Redirects Mount Gulug transitions that would enter Map 2362 (where Main_Loop calls
        /// Team Character 3/4 and softlocks when fewer than 4 party members are recruited) straight
        /// to Map 2363 (Gulug/Path) with entrance 80 so Ribbon and Meltigemini run cleanly.
        /// </summary>
        public static int ResolveMountGulugSafeTransition(int currentFieldMapNo, int targetMapNo, bool mountGulugCleared, out int? fieldEntranceOverride)
        {
            if (currentFieldMapNo == 2361 && targetMapNo == 2362 && !mountGulugCleared)
            {
                fieldEntranceOverride = 80;
                return 2363;
            }

            fieldEntranceOverride = null;
            return targetMapNo;
        }

        private static void WriteCurrentFieldEntrance(int fieldEntrance)
        {
            try
            {
                byte[] evGlob = FF9StateSystem.EventState?.gEventGlobal;
                if (evGlob != null && evGlob.Length > 3)
                {
                    evGlob[2] = (byte)(fieldEntrance & 0xFF);
                    evGlob[3] = (byte)((fieldEntrance >> 8) & 0xFF);
                }
            }
            catch { }
        }

        /// <summary>
        /// Returns true when the Ipsen's Castle mural (Map 2510) has all 4 elemental mirrors
        /// satisfied and ScenarioCounter should advance to 10530 so Taharka can spawn.
        /// </summary>
        public static bool ShouldAdvanceIpsenMuralScenario(int currentScenarioCounter, bool has278, bool has279, bool has280, bool has281)
        {
            return currentScenarioCounter >= 10400
                && currentScenarioCounter < 10530
                && has278 && has279 && has280 && has281;
        }

        /// <summary>
        /// Returns true when polling on Ipsen's Castle Mural Room (Map 2510) should advance ScenarioCounter
        /// to 10530 even if 0 wall mirrors spawned (because AP key passes 278..281 are already held).
        /// </summary>
        public static bool ShouldPollAdvanceIpsenMural(
            byte mode,
            int fldMapNo,
            bool hasUserControl,
            int currentScenarioCounter,
            bool has278,
            bool has279,
            bool has280,
            bool has281)
        {
            return mode == 1
                && fldMapNo == 2510
                && hasUserControl
                && ShouldAdvanceIpsenMuralScenario(currentScenarioCounter, has278, has279, has280, has281);
        }

        /// <summary>
        /// Ensures Taharka spawns in Ipsen's Castle Mural Room (Map 2510) after Main_Init has run with SC==10520
        /// even when the player already holds AP key passes 278..281 and no wall mirrors spawned.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void EnsureIpsenMuralTaharkaReady()
        {
            try
            {
                if (FF9StateSystem.Instance == null || FF9StateSystem.Instance.mode != 1)
                    return;

                int fldMapNo = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;
                if (fldMapNo != 2510)
                    return;

                EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                if (ee == null || !ee.GetUserControl())
                    return;

                if (FF9StateSystem.EventState == null)
                    return;

                int sc = FF9StateSystem.EventState.ScenarioCounter;
                if (sc < 10400 || sc >= 10530)
                    return;

                TryAdvanceIpsenMuralIfReady();
            }
            catch { }
        }

        /// <summary>
        /// Records a mirror pickup suppressed on Map 2510 (278..281) and advances ScenarioCounter
        /// to 10530 once all 4 mirrors are accounted for so Taharka spawns without granting AP keys.
        /// </summary>
        public static void OnIpsenMirrorPickedUp(int itemId)
        {
            if (itemId >= 278 && itemId <= 281)
            {
                _ipsenMirrorsCollected.Add(itemId);
            }
            TryAdvanceIpsenMuralIfReady();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void TryAdvanceIpsenMuralIfReady()
        {
            try
            {
                if (FF9StateSystem.EventState == null)
                    return;

                int sc = FF9StateSystem.EventState.ScenarioCounter;
                bool has278 = _ipsenMirrorsCollected.Contains(278) || CheckInGameItemCount(278) > 0;
                bool has279 = _ipsenMirrorsCollected.Contains(279) || CheckInGameItemCount(279) > 0;
                bool has280 = _ipsenMirrorsCollected.Contains(280) || CheckInGameItemCount(280) > 0;
                bool has281 = _ipsenMirrorsCollected.Contains(281) || CheckInGameItemCount(281) > 0;

                if (ShouldAdvanceIpsenMuralScenario(sc, has278, has279, has280, has281))
                {
                    FF9StateSystem.EventState.ScenarioCounter = 10530;
                    APBootstrap.Log("[APEntranceManager] All 4 Ipsen Mirrors collected/satisfied on Map 2510 -> ScenarioCounter set to 10530 (Taharka ready).");
                    APReceiver.Instance?.AddNotification("All 4 mirrors placed — exit the mural room to face Taharka!", Color.cyan);
                }
            }
            catch { }
        }

        /// <summary>
        /// Returns true when the Alexandria Disc 2 escape timer should be pre-armed or topped up
        /// to prevent vanilla timer Game Overs while exploring Alexandria Castle (Maps 1200..1227, SC 5000..5089).
        /// </summary>
        public static bool ShouldRefreshAlexandriaDisc2Timer(byte mode, int fldMapNo, int scenarioCounter, bool timerEnabled, float timerSeconds)
        {
            return (mode == 1 || mode == 2)
                && fldMapNo >= 1200 && fldMapNo <= 1227
                && scenarioCounter >= 5000 && scenarioCounter < 5090
                && (!timerEnabled || timerSeconds < 600f);
        }

        private static void PreArmAlexandriaDisc2TimerIfNeeded(int entryMapNo, int entryScenarioCounter)
        {
            if (entryMapNo < 1200 || entryMapNo > 1227 || entryScenarioCounter < 5000 || entryScenarioCounter >= 5090)
                return;
            try
            {
                PreArmAlexandriaDisc2TimerInternal(entryMapNo, entryScenarioCounter);
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PreArmAlexandriaDisc2TimerInternal(int entryMapNo, int entryScenarioCounter)
        {
            _alexandriaDisc2TimerManaged = true;
            bool showCountdown = entryScenarioCounter >= 5050;
            TimerUI.SetEnable(true);
            TimerUI.SetDisplay(showCountdown);
            TimerUI.SetPlay(showCountdown);
            TimerUI.SetTime(1800);
            APBootstrap.Log($"[APEntranceManager] Pre-armed Alexandria Disc 2 escape timer to 30:00 before entering Map {entryMapNo} (SC={entryScenarioCounter}, display={showCountdown}).");
        }

        /// <summary>
        /// Keeps the Alexandria Disc 2 escape timer safely above zero during castle exploration,
        /// and disables any leftover timer when the player leaves Alexandria Disc 2 (e.g. via F8).
        /// </summary>
        public static void EnsureAlexandriaDisc2TimerSafe()
        {
            try
            {
                EnsureAlexandriaDisc2TimerSafeInternal();
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void EnsureAlexandriaDisc2TimerSafeInternal()
        {
            if (FF9StateSystem.Instance == null || FF9StateSystem.Common?.FF9 == null || FF9StateSystem.EventState == null)
                return;

            byte mode = FF9StateSystem.Instance.mode;
            int fldMapNo = FF9StateSystem.Common.FF9.fldMapNo;
            int scenarioCounter = FF9StateSystem.EventState.ScenarioCounter;

            if (ShouldRefreshAlexandriaDisc2Timer(mode, fldMapNo, scenarioCounter, TimerUI.Enable, TimerUI.Time))
            {
                _alexandriaDisc2TimerManaged = true;
                bool showCountdown = scenarioCounter >= 5050;
                TimerUI.SetEnable(true);
                TimerUI.SetDisplay(showCountdown);
                TimerUI.SetPlay(showCountdown);
                TimerUI.SetTime(1800);
                APBootstrap.Log($"[APEntranceManager] Refreshed Alexandria Disc 2 escape timer to 30:00 on Map {fldMapNo} (SC={scenarioCounter}, display={showCountdown}).");
            }
            else if (_alexandriaDisc2TimerManaged
                && mode == 1
                && fldMapNo >= 1200 && fldMapNo <= 1227
                && scenarioCounter >= 5050 && scenarioCounter < 5090
                && TimerUI.Enable && !TimerUI.Play)
            {
                TimerUI.SetDisplay(true);
                TimerUI.SetPlay(true);
            }
            else if (_alexandriaDisc2TimerManaged
                && (mode == 3 || (mode == 1 && (fldMapNo < 1200 || fldMapNo > 1227)))
                && TimerUI.Enable)
            {
                _alexandriaDisc2TimerManaged = false;
                TimerUI.SetPlay(false);
                TimerUI.SetDisplay(false);
                TimerUI.SetEnable(false);
                APBootstrap.Log($"[APEntranceManager] Cleared leftover Alexandria Disc 2 escape timer outside Maps 1200..1227 (mode={mode}, fldMapNo={fldMapNo}).");
            }
        }

        /// <summary>
        /// Returns true when entering Lindblum Business District Square (Map 559) during the Festival
        /// of the Hunt (SC == 3175) with more than 04:30 (270s) left on the timer and Zaghnol unbeaten,
        /// so the timer can be fast-forwarded to 04:29 (269s) to spawn Zaghnol immediately.
        /// </summary>
        public static bool ShouldFastForwardFestivalTimerForZaghnol(
            int targetMapNo,
            int scenarioCounter,
            bool timerEnabled,
            float timerSeconds,
            bool zaghnolDefeated)
        {
            return targetMapNo == 559
                && scenarioCounter == 3175
                && timerEnabled
                && timerSeconds > 270f
                && !zaghnolDefeated;
        }

        /// <summary>
        /// Fast-forwards the Festival of the Hunt timer to 04:29 when entering Map 559 so
        /// players do not have to wait 7.5 minutes for Zaghnol to appear.
        /// </summary>
        public static void TryPrepareFestivalZaghnolTimer(int targetMapNo)
        {
            try
            {
                TryPrepareFestivalZaghnolTimerInternal(targetMapNo);
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void TryPrepareFestivalZaghnolTimerInternal(int targetMapNo)
        {
            if (FF9StateSystem.EventState == null)
                return;

            int scenarioCounter = FF9StateSystem.EventState.ScenarioCounter;
            byte[] g = FF9StateSystem.EventState.gEventGlobal;
            bool zaghnolDefeated = g != null
                && g.Length > (2593 / 8)
                && (g[2593 / 8] & (1 << (2593 % 8))) != 0;

            if (ShouldFastForwardFestivalTimerForZaghnol(targetMapNo, scenarioCounter, TimerUI.Enable, TimerUI.Time, zaghnolDefeated))
            {
                TimerUI.SetTime(269);
                APBootstrap.Log("[APEntranceManager] Fast-forwarded Festival of the Hunt timer to 04:29 on Map 559 entry so Zaghnol spawns immediately.");
                APReceiver.Instance?.AddNotification("Zaghnol spotted in the Business District Square!", Color.cyan);
            }
        }

        /// <summary>
        /// Arms the Hill of Despair (Map 2928) Necron cutscene guard when the pre-Necron
        /// party selection prompt (Menu(0, 0)) is opened.
        /// </summary>
        public static void MarkHillOfDespairPartyMenuOpened()
        {
            _hillOfDespairPartySelectOpened = true;
            _hillOfDespairLastVar40 = 0;
            _hillOfDespairVar40Since = -1f;
            APBootstrap.Log("[APEntranceManager] Hill of Despair (Map 2928) party select opened; Necron <4-party wait guard armed.");
        }

        /// <summary>
        /// Returns true when Map 2928 (Hill of Despair) is stuck in its pre-Necron cutscene
        /// waiting on <c>while (VAR_GlobUInt8_40 &lt; 4)</c> with fewer than 4 active party members.
        /// </summary>
        public static bool ShouldReleaseHillOfDespairNecronWait(
            byte mode,
            int fldMapNo,
            bool partySelectOpened,
            int activePartyCount,
            byte mapVar40,
            float stuckSeconds)
        {
            return mode == 1
                && fldMapNo == 2928
                && partySelectOpened
                && activePartyCount > 0
                && activePartyCount < 4
                && mapVar40 >= activePartyCount
                && mapVar40 < 4
                && stuckSeconds >= 0.5f;
        }

        /// <summary>
        /// Advances Map 2928's cutscene barrier (<c>mapvar[40] = 4</c>) after all present party
        /// members finish their pre-Necron animation when fewer than 4 characters are recruited.
        /// </summary>
        public static void EnsureHillOfDespairNecronSafe()
        {
            try
            {
                EnsureHillOfDespairNecronSafeInternal();
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void EnsureHillOfDespairNecronSafeInternal()
        {
            if (FF9StateSystem.Instance == null || FF9StateSystem.Common?.FF9 == null)
                return;

            byte mode = FF9StateSystem.Instance.mode;
            int fldMapNo = FF9StateSystem.Common.FF9.fldMapNo;
            if (mode != 1 || fldMapNo != 2928)
            {
                _hillOfDespairPartySelectOpened = false;
                _hillOfDespairLastVar40 = 0;
                _hillOfDespairVar40Since = -1f;
                return;
            }

            if (!_hillOfDespairPartySelectOpened)
                return;

            PLAYER[] members = FF9StateSystem.Common.FF9.party?.member;
            int activePartyCount = 0;
            if (members != null)
            {
                for (int i = 0; i < 4 && i < members.Length; i++)
                {
                    if (members[i] != null)
                        activePartyCount++;
                }
            }

            if (activePartyCount <= 0 || activePartyCount >= 4)
                return;

            EventEngine ee = PersistenSingleton<EventEngine>.Instance;
            byte[] mapvars = ee != null ? ee.GetMapVar() : null;
            if (ee == null || ee.GetUserControl() || mapvars == null || mapvars.Length <= 40)
            {
                _hillOfDespairVar40Since = -1f;
                return;
            }

            byte v40 = mapvars[40];
            if (v40 < activePartyCount || v40 >= 4)
            {
                _hillOfDespairLastVar40 = v40;
                _hillOfDespairVar40Since = -1f;
                return;
            }

            float now = UnityEngine.Time.realtimeSinceStartup;
            if (_hillOfDespairVar40Since < 0f || _hillOfDespairLastVar40 != v40)
            {
                _hillOfDespairLastVar40 = v40;
                _hillOfDespairVar40Since = now;
                return;
            }

            if (ShouldReleaseHillOfDespairNecronWait(mode, fldMapNo, _hillOfDespairPartySelectOpened, activePartyCount, v40, now - _hillOfDespairVar40Since))
            {
                mapvars[40] = 4;
                _hillOfDespairPartySelectOpened = false;
                _hillOfDespairVar40Since = -1f;
                APBootstrap.Log($"[APEntranceManager] Released Hill of Despair (Map 2928) Necron cutscene wait (mapvar[40] {v40} -> 4 for {activePartyCount}-member party).");
            }
        }

        /// <summary>
        /// Records that Nova Dragon (Battle 931 on Map 2756) has been defeated in the current session
        /// so subsequent entries into the Memoria portal jump straight to Map 2900.
        /// </summary>
        public static void MarkNovaDragonCleared()
        {
            _novaDragonClearedInSession = true;
        }

        /// <summary>
        /// Returns the Memoria entry field map: Map 2756 (Invincible Bridge / Nova Dragon) until
        /// Nova Dragon has been defeated, and Map 2900 (Memoria Entrance) thereafter.
        /// </summary>
        public static int ResolveMemoriaEntryMap(bool novaDragonDefeated)
        {
            return novaDragonDefeated ? 2900 : 2756;
        }

        /// <summary>
        /// Custom Archipelago Key Item names for Important Item IDs 0..27 (Game Item IDs 256..283).
        /// Hooked into FF9TextTool.ImportantItemName(int id).
        /// </summary>
        public static int ResolveWorldMapDungeonRedirect(int targetMapNo)
        {
            if (targetMapNo == 312)
                return 300;

            if (targetMapNo == 707)
                return 701;

            if (targetMapNo == 2212)
                return DesertPalaceStartMapNo;

            if (targetMapNo == 2501)
                return 2500;

            return targetMapNo;
        }

        /// <summary>
        /// Redirects field-to-field story warps that should keep the player inside the current dungeon
        /// instead of warping across regions (e.g. Gizamaluke post-boss Map 707 -> 800 returns to Map 704).
        /// </summary>
        public static int ResolveFieldStoryWarpRedirect(int currentFieldMapNo, int targetMapNo)
        {
            if (currentFieldMapNo == 707 && targetMapNo == 800)
                return 704;

            // Berkmea Cable Car (Map 813 -> 814 Disc 1 Zidane cutaway to Map 707): redirect straight to Summit Station Rest Stop (Map 810)
            if (currentFieldMapNo == 813 && targetMapNo == 814)
                return 810;

            // Post-Nova Dragon Invincible bridge cutscene (Map 2756 -> 2753): enter Memoria Entrance (Map 2900) directly
            if (currentFieldMapNo == 2756 && targetMapNo == 2753)
                return 2900;

            return targetMapNo;
        }

        /// <summary>
        /// Resolves Treno Disc 3/4 Weapon Shop monster room transitions (Map 1904 -> 1910)
        /// progressively across all three caged beasts using vanilla flags in gEventGlobal[918]:
        ///   bit 2 (VARL_GenBool_7346): Catoblepas defeated (Map 1910, 15000 Gil)
        ///   bit 1 (VARL_GenBool_7345): Amdusias defeated   (Map 1916, Running Shoes)
        ///   bit 0 (VARL_GenBool_7344): Behemoth defeated   (Map 1917, Circlet)
        /// </summary>
        public static int ResolveTrenoMonsterDoorTransition(int currentFieldMapNo, int targetMapNo, byte[] gEventGlobal)
        {
            if (currentFieldMapNo != 1904 || targetMapNo != 1910 || gEventGlobal == null || gEventGlobal.Length <= 918)
                return targetMapNo;

            byte flags = gEventGlobal[918];
            bool catoblepasDefeated = (flags & 0x04) != 0; // VARL_GenBool_7346
            bool amdusiasDefeated = (flags & 0x02) != 0;   // VARL_GenBool_7345

            if (!catoblepasDefeated)
                return 1910;
            if (!amdusiasDefeated)
                return 1916;
            return 1917;
        }

        /// <summary>
        /// Unifies Queen Stella's interior to Map 1911 (which contains both all 13 coin turn-in rewards
        /// and the working Main_15 12-coin loan-back script), and routes exiting back to Map 907 when
        /// the player is visiting Treno in Disc 2 so Disc 2 Treno never leaks into Disc 3 Treno (Map 1907).
        /// </summary>
        public static int ResolveQueenStellaRoomTransition(
            int currentFieldMapNo,
            int targetMapNo,
            int currentScenarioCounter,
            string activeEraTownName,
            int activeEraScenarioCounter)
        {
            if (targetMapNo == 911)
                return 1911;

            if (currentFieldMapNo == 1911 && targetMapNo == 1907)
            {
                bool isDisc2Treno =
                    (activeEraTownName == "Treno" && activeEraScenarioCounter > 0 && activeEraScenarioCounter < 7000)
                    || (currentScenarioCounter > 0 && currentScenarioCounter < 7000);
                if (isDisc2Treno)
                    return 907;
            }

            return targetMapNo;
        }

        /// <summary>
        /// Returns true when entering Disc 3/4 Treno Auction House (Map 1909) with SC below 11100
        /// so Disc 4 auction items (Ribbon, Magical Fingertip for Daguerreo Excalibur) are available.
        /// Leaving Map 1909 restores the pinned Disc 3 ScenarioCounter (7200) automatically.
        /// </summary>
        public static bool ShouldPromoteTrenoAuctionHouseScenario(int targetMapNo, int currentScenarioCounter)
        {
            return targetMapNo == 1909 && currentScenarioCounter >= 7000 && currentScenarioCounter < 11100;
        }

        /// <summary>
        /// Ensures Oeilvert maps never enter party-slot-4 cutscene softlocks when playing with fewer than 4
        /// party members or without Zidane.
        /// </summary>
        public static int GetOeilvertSafeScenarioCounter(int targetMapNo, int currentScenarioCounter)
        {
            if ((targetMapNo == 2251 || targetMapNo == 2253) && currentScenarioCounter < 9715)
                return 9715;

            if (targetMapNo == 2258 && currentScenarioCounter < 9745)
                return 9745;

            if (targetMapNo == 2259 && currentScenarioCounter >= 9790)
                return 9715;

            return currentScenarioCounter;
        }

        /// <summary>
        /// In Dali Disc 4 (ScenarioCounter=7200), Map 450 places Dali_GrandmaA blocking the field path
        /// and disables ChestA [20] (Elixir) via ChestA_11 whenever SC &lt; 2990 or SC &gt; 6990.
        /// Temporarily shifts ScenarioCounter to 6500 (Disc 2: Grandma seated, chest enabled) on Map 450
        /// and restores ActiveEraScenarioCounter (7200) when leaving Map 450 to other Dali rooms.
        /// Leaves Dali Disc 1 (SC &lt; 3000) untouched.
        /// </summary>
        public static int GetDaliFieldSafeScenarioCounter(
            int targetMapNo,
            int currentScenarioCounter,
            string activeEraTownName,
            int activeEraScenarioCounter)
        {
            bool isDaliDisc4Session = (activeEraTownName == "Dali" && activeEraScenarioCounter >= 6990)
                || (string.IsNullOrEmpty(activeEraTownName) && currentScenarioCounter >= 6990);

            if (targetMapNo == 450 && isDaliDisc4Session)
            {
                return 6500;
            }

            if (targetMapNo != 450 && targetMapNo >= 350 && targetMapNo <= 453
                && activeEraTownName == "Dali" && activeEraScenarioCounter >= 6990
                && currentScenarioCounter < 6990)
            {
                return activeEraScenarioCounter;
            }

            return currentScenarioCounter;
        }

        /// <summary>
        /// Clears the gEventGlobal progression bits that Esto Gaza (Map 2300, when General_ScenarioCounter >= 9990)
        /// prematurely sets before entering Mount Gulug, so Red Dragons and Meltigemini stay active.
        /// Bit encoding matches EBin.GetVariableValueInternal: byte[idx >> 3], bit (idx & 7).
        /// </summary>
        public static void ClearMountGulugCompletionFlags(byte[] gEventGlobal)
        {
            if (gEventGlobal == null)
                return;

            foreach (int flagIdx in MountGulugPrematureClearBoolIndices)
            {
                int byteIdx = flagIdx >> 3;
                if (byteIdx >= 0 && byteIdx < gEventGlobal.Length)
                {
                    gEventGlobal[byteIdx] = (byte)(gEventGlobal[byteIdx] & ~(1 << (flagIdx & 7)));
                }
            }
        }

        /// <summary>
        /// Records that Lani (Battle 83 on Map 1424) has been defeated in the current session so
        /// subsequent visits to Fossil Roo/Passage do not re-trigger the boss encounter.
        /// </summary>
        public static void MarkFossilRooLaniCleared()
        {
            _fossilRooLaniClearedInSession = true;
        }

        /// <summary>
        /// Clears VARL_GenBool_3243 (gEventGlobal[405] bit 3) so Lani spawns on Fossil Roo/Passage (Map 1424)
        /// even when Disc 3/4 scripts (Qu's Marsh, Esto Gaza, Map 1422/1425) set >= 5990 catch-up flags.
        /// </summary>
        public static void ClearFossilRooLaniCompletionFlag(byte[] gEventGlobal)
        {
            if (gEventGlobal == null)
                return;

            int byteIdx = FossilRooLaniDefeatedBoolIdx >> 3;
            if (byteIdx >= 0 && byteIdx < gEventGlobal.Length)
            {
                gEventGlobal[byteIdx] = (byte)(gEventGlobal[byteIdx] & ~(1 << (FossilRooLaniDefeatedBoolIdx & 7)));
            }
        }

        /// <summary>
        /// Returns true when entering Map 1424 should clear VARL_GenBool_3243 so Lani can spawn.
        /// </summary>
        public static bool ShouldClearFossilRooLaniFlagOnMapEntry(int targetMapNo, bool clearedInSession, bool bossLocationChecked)
        {
            return targetMapNo == 1424 && !clearedInSession && !bossLocationChecked;
        }

        private const int TrenoPickpocketBoolIdx = 2831;        // VARL_GenBool_2831: triggers Map 901 Main_12 (Power Belt)
        private const int TrenoFourArmedRanAwayBoolIdx = 2830; // VARL_GenBool_2830: marks Four-Armed Man vanished from Map 901
        private const int TrenoPowerBeltClaimedBoolIdx = 7348; // VARL_GenBool_7348: marks Power Belt pickup claimed in Map 901

        /// <summary>
        /// Ensures Disc 2 Treno's Bishop's House (Map 901) spawns Steiner and the Four-Armed Man and allows
        /// collecting Power Belt without needing the vanilla Dagger pickpocket ATE from Map 905, while keeping
        /// ScenarioCounter &gt;= 4455 on other Disc 2 Treno maps (such as Gate Map 908) so Steiner/Marcus exits work cleanly.
        /// </summary>
        public static int ApplyDisc2TrenoPowerBeltState(int targetMapNo, int currentScenarioCounter, byte[] gEventGlobal, ref int savedScenarioCounter)
        {
            if (targetMapNo == 901)
            {
                if (currentScenarioCounter >= 4400 && currentScenarioCounter < 5000)
                {
                    if (savedScenarioCounter <= 0)
                    {
                        savedScenarioCounter = Math.Max(currentScenarioCounter, 4455);
                    }

                    if (gEventGlobal != null)
                    {
                        int pickByte = TrenoPickpocketBoolIdx >> 3;
                        if (pickByte >= 0 && pickByte < gEventGlobal.Length)
                        {
                            gEventGlobal[pickByte] = (byte)(gEventGlobal[pickByte] | (1 << (TrenoPickpocketBoolIdx & 7)));
                        }

                        int claimedByte = TrenoPowerBeltClaimedBoolIdx >> 3;
                        bool alreadyClaimed = claimedByte >= 0 && claimedByte < gEventGlobal.Length
                            && (gEventGlobal[claimedByte] & (1 << (TrenoPowerBeltClaimedBoolIdx & 7))) != 0;

                        if (!alreadyClaimed)
                        {
                            int ranByte = TrenoFourArmedRanAwayBoolIdx >> 3;
                            if (ranByte >= 0 && ranByte < gEventGlobal.Length)
                            {
                                gEventGlobal[ranByte] = (byte)(gEventGlobal[ranByte] & ~(1 << (TrenoFourArmedRanAwayBoolIdx & 7)));
                            }
                        }
                    }

                    return 4420;
                }

                return currentScenarioCounter;
            }

            if (targetMapNo == 915)
                return currentScenarioCounter;

            if (savedScenarioCounter > 0)
            {
                int restored = Math.Max(savedScenarioCounter, 4455);
                savedScenarioCounter = 0;
                return restored;
            }

            return currentScenarioCounter;
        }

        /// <summary>
        /// While exploring Lindblum Disc 3 (Cid's Potion Quest, SC 9300..9399), Hunter's Gate (Map 2100)
        /// and Dragon's Gate (Map 2152) block World Map exits and spawn blocking soldiers whenever SC &lt; 9400.
        /// Temporarily promotes SC to 9400 on Maps 2100 and 2152 so players can enter and leave Lindblum
        /// cleanly without F8, and restores the saved Disc 3 SC (9320/9330/9350/9370) on any other Lindblum map.
        /// </summary>
        public static int ApplyDisc3LindblumGateState(int targetMapNo, int currentScenarioCounter, ref int savedScenarioCounter)
        {
            if (targetMapNo == 2100 || targetMapNo == 2152)
            {
                if (currentScenarioCounter >= 9300 && currentScenarioCounter < 9400)
                {
                    savedScenarioCounter = currentScenarioCounter;
                    return 9400;
                }

                return currentScenarioCounter;
            }

            if (targetMapNo >= 2101 && targetMapNo <= 2175)
            {
                if (savedScenarioCounter >= 9300 && savedScenarioCounter < 9400)
                {
                    int restored = savedScenarioCounter;
                    savedScenarioCounter = 0;
                    return restored;
                }

                return currentScenarioCounter;
            }

            savedScenarioCounter = 0;
            return currentScenarioCounter;
        }

        private const int QuMarshFirstMeetBoolIdx = 3247; // VARL_GenBool_3247 (gEventGlobal[405] bit 7): skips Frog_Male / Quina recruit cutscene

        /// <summary>
        /// Marks the vanilla Quina introduction sequence (VARL_GenBool_3247) as already seen
        /// before entering any Qu's Marsh map (650..663) so catching the starter frog does not
        /// launch the vanilla Quale's House Quina recruitment cutscene and force-recruit/modify party members.
        /// Returns true if the flag transitioned from 0 to 1.
        /// </summary>
        public static bool ApplyQuMarshAntiRecruitState(int targetMapNo, byte[] gEventGlobal)
        {
            if (targetMapNo < 650 || targetMapNo > 663 || gEventGlobal == null)
                return false;

            int byteIdx = QuMarshFirstMeetBoolIdx >> 3;
            if (byteIdx < 0 || byteIdx >= gEventGlobal.Length)
                return false;

            byte mask = (byte)(1 << (QuMarshFirstMeetBoolIdx & 7));
            bool wasClear = (gEventGlobal[byteIdx] & mask) == 0;
            gEventGlobal[byteIdx] = (byte)(gEventGlobal[byteIdx] | mask);
            return wasClear;
        }

        private const int CleyraQuinaAteStateByteIdx = 484;           // VARL_GenUInt8_484 (gEventGlobal[484]): 3 = Quina spawns at Map 1052 Sandpit
        private const int CleyraSandpitFallenBoolIdx = 3884;          // VARL_GenBool_3884 (gEventGlobal[485] bit 4): marks player already fell down sandpit
        private const int CleyraTrunkLedgeSilkRobeBoolIdx = 7333;     // VARL_GenBool_7333 (gEventGlobal[916] bit 5): Map 1005 ChestA [4] (Silk Robe)
        private const int CleyraTrunkLedgeMagicianShoesBoolIdx = 7334;// VARL_GenBool_7334 (gEventGlobal[916] bit 6): Map 1005 ChestA [3] (Magician Shoes)

        /// <summary>
        /// Arms the Cleyra/Sandpit (Map 1052) Quina event directly while ScenarioCounter &lt; 4725
        /// if either of the isolated Cleyra/Tree Trunk (Map 1005) sandpit-ledge chests remains unclaimed.
        /// This bypasses the vanilla Setting_OptionalQuina == 0 overwrite (VARL_GenUInt8_484 = 99) and
        /// Quina's ATE chain, while clearing VARL_GenBool_3884 if the player fell earlier without grabbing both chests.
        /// </summary>
        public static bool ApplyCleyraSandpitState(int targetMapNo, int currentScenarioCounter, byte[] gEventGlobal)
        {
            if (targetMapNo != 1052 || currentScenarioCounter >= 4725 || gEventGlobal == null)
                return false;

            if (gEventGlobal.Length <= CleyraQuinaAteStateByteIdx)
                return false;

            int silkByte = CleyraTrunkLedgeSilkRobeBoolIdx >> 3;
            int shoesByte = CleyraTrunkLedgeMagicianShoesBoolIdx >> 3;
            bool silkRobeClaimed = silkByte >= 0 && silkByte < gEventGlobal.Length
                && (gEventGlobal[silkByte] & (1 << (CleyraTrunkLedgeSilkRobeBoolIdx & 7))) != 0;
            bool magicianShoesClaimed = shoesByte >= 0 && shoesByte < gEventGlobal.Length
                && (gEventGlobal[shoesByte] & (1 << (CleyraTrunkLedgeMagicianShoesBoolIdx & 7))) != 0;

            if (silkRobeClaimed && magicianShoesClaimed)
                return false;

            bool changed = false;
            if (gEventGlobal[CleyraQuinaAteStateByteIdx] != 3)
            {
                gEventGlobal[CleyraQuinaAteStateByteIdx] = 3;
                changed = true;
            }

            int fallenByte = CleyraSandpitFallenBoolIdx >> 3;
            byte fallenMask = (byte)(1 << (CleyraSandpitFallenBoolIdx & 7));
            if (fallenByte >= 0 && fallenByte < gEventGlobal.Length && (gEventGlobal[fallenByte] & fallenMask) != 0)
            {
                gEventGlobal[fallenByte] = (byte)(gEventGlobal[fallenByte] & ~fallenMask);
                changed = true;
            }

            return changed;
        }

        public static bool IsSealedDungeonName(string areaName)
        {
            switch (areaName)
            {
                case "Ice Cavern":
                case "Gizamaluke's Grotto":
                case "Burmecia":
                case "South Gate":
                case "South/North Gate":
                case "Cleyra":
                case "Pinnacle Rocks":
                case "Fossil Roo":
                case "Conde Petie & Mountain Path":
                case "Iifa Tree":
                case "Desert Palace":
                case "Oeilvert":
                case "Esto Gaza":
                case "Mount Gulug":
                case "Ipsen's Castle":
                case "Earth Shrine":
                case "Terra / Bran Bal / Pandemonium":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Returns true when internal room transitions should pin ScenarioCounter to ActiveEraScenarioCounter
        /// (true for multi-era Group A towns, false for sealed/story dungeons whose field scripts advance ScenarioCounter).
        /// </summary>
        public static int GetDungeonEntryScenarioCounter(int targetMapNo)
        {
            if (targetMapNo >= 300 && targetMapNo <= 325)
                return 1990; // Ice Cavern

            if (targetMapNo >= 650 && targetMapNo <= 663)
                return 11100; // Qu's Marsh (keeps Mois spawned on Map 662 >= 11100 for Disc 4 Mognet without losing any checks)

            if (targetMapNo >= 700 && targetMapNo <= 720)
                return 3500; // Gizamaluke's Grotto

            if (targetMapNo >= 750 && targetMapNo <= 770)
                return 3700; // Burmecia

            if (targetMapNo >= 800 && targetMapNo <= 855)
                return 3900; // South Gate / Bohden Station

            if (targetMapNo >= 1000 && targetMapNo <= 1150)
                return CleyraStartScenarioCounter; // 4100 - Cleyra

            if (targetMapNo >= 1270 && targetMapNo <= 1290)
                return 5000; // Pinnacle Rocks

            if (targetMapNo >= 1400 && targetMapNo <= 1440)
                return 5600; // Fossil Roo

            if (targetMapNo >= 1500 && targetMapNo <= 1560)
                return 6260; // Conde Petie & Mountain Path (Sanctuary gate open -> Eiko rescue & Hilgigars + all 13 checks available)

            if ((targetMapNo >= 1650 && targetMapNo <= 1670) || (targetMapNo >= 1750 && targetMapNo <= 1770))
                return 6690; // Iifa Tree (Outer Seal Eiko barrier cutscene -> 6700 -> Soulcage)

            if (targetMapNo >= 2200 && targetMapNo <= 2225)
                return 9820; // Desert Palace (Eiko's group)

            if (targetMapNo >= 2250 && targetMapNo <= 2270)
                return 9715; // Oeilvert (post-Planetarium/door 4-member cutscenes; keeps Stiltzkin < 9745 & Ship Display active)

            if (targetMapNo >= 2300 && targetMapNo <= 2310)
                return 11090; // Esto Gaza (keep >= 11090 Disc 4 state to avoid Disc 3 cutscene crashes; well to 2350 stays open)

            if (targetMapNo >= 2350 && targetMapNo <= 2375)
                return 9900; // Mount Gulug (active Red Dragons + Meltigemini; < 9990 post-boss Lindblum warp)

            if (targetMapNo >= 2500 && targetMapNo <= 2525)
                return 10400; // Ipsen's Castle

            if (targetMapNo >= 2550 && targetMapNo <= 2565)
                return EarthShrineStartScenarioCounter; // 10660 - Earth Shrine

            if (targetMapNo >= 2600 && targetMapNo <= 2749)
                return TerraStartScenarioCounter; // 10800 - Terra / Bran Bal / Pandemonium

            if (targetMapNo >= 2750 && targetMapNo <= 2799)
                return 11100; // Invincible (keep >= 11100 Disc 4 state)

            if (targetMapNo >= 2800 && targetMapNo <= 2810)
                return 11100; // Daguerreo (Disc 4 state: Noggy Mognet relay, Weaponsmith Shop 19, Old Man Magical Fingertip)

            if (targetMapNo >= 2850 && targetMapNo <= 2854)
                return 10700; // Hilda Garde 3 (post-shrine cutscenes >= 10680, < 11090 so Erin exits cleanly to World Map 9007)

            if (targetMapNo >= 2855 && targetMapNo <= 2856)
                return 9890; // Blue Narciss (post-intro >= 9400, outside 9615..9790, < 10400 so Helmsman exits cleanly to World Map 9003)

            if (targetMapNo >= 2900 && targetMapNo <= 2934)
                return 11090; // Memoria & Crystal World (keep >= 11090)

            return 0;
        }

        private static string GetStoryDungeonName(int targetMapNo)
        {
            if (targetMapNo >= 300 && targetMapNo <= 325) return "Ice Cavern";
            if (targetMapNo >= 700 && targetMapNo <= 720) return "Gizamaluke's Grotto";
            if (targetMapNo >= 750 && targetMapNo <= 770) return "Burmecia";
            if (targetMapNo >= 800 && targetMapNo <= 855) return "South/North Gate";
            if (targetMapNo >= 1000 && targetMapNo <= 1150) return "Cleyra";
            if (targetMapNo >= 1270 && targetMapNo <= 1290) return "Pinnacle Rocks";
            if (targetMapNo >= 1400 && targetMapNo <= 1440) return "Fossil Roo";
            if (targetMapNo >= 1500 && targetMapNo <= 1560) return "Conde Petie & Mountain Path";
            if ((targetMapNo >= 1650 && targetMapNo <= 1670) || (targetMapNo >= 1750 && targetMapNo <= 1770)) return "Iifa Tree";
            if (targetMapNo >= 2200 && targetMapNo <= 2225) return "Desert Palace";
            if (targetMapNo >= 2250 && targetMapNo <= 2270) return "Oeilvert";
            if (targetMapNo >= 2300 && targetMapNo <= 2310) return "Esto Gaza";
            if (targetMapNo >= 2350 && targetMapNo <= 2375) return "Mount Gulug";
            if (targetMapNo >= 2500 && targetMapNo <= 2525) return "Ipsen's Castle";
            if (targetMapNo >= 2550 && targetMapNo <= 2565) return "Earth Shrine";
            if (targetMapNo >= 2600 && targetMapNo <= 2749) return "Terra / Bran Bal / Pandemonium";
            if (targetMapNo >= 2750 && targetMapNo <= 2799) return "Invincible";
            if (targetMapNo >= 2850 && targetMapNo <= 2854) return "Hilda Garde 3";
            if (targetMapNo >= 2855 && targetMapNo <= 2856) return "Blue Narciss";
            if (targetMapNo >= 2900 && targetMapNo <= 2934) return "Memoria";
            return null;
        }

        private static void CaptureEstoGazaWorldEntryState()
        {
            try
            {
                _estoGaza.SessionActive = true;
                if (FF9StateSystem.EventState != null && FF9StateSystem.EventState.ScenarioCounter >= 11090)
                    _estoGaza.PreScenarioCounter = FF9StateSystem.EventState.ScenarioCounter;
                if (FF9StateSystem.Common?.FF9 != null && FF9StateSystem.Common.FF9.wldMapNo >= 9000)
                    _estoGaza.PreWorldMapNo = FF9StateSystem.Common.FF9.wldMapNo;

                _estoGaza.PreTransport = ff9.w_moveCHRControl_No;
                WMActor actor = ff9.w_moveActorPtr ?? ff9.w_moveHumanPtr;
                if (actor != null)
                {
                    _estoGaza.SavedAbsPos = ComputeSafeWorldReturnAbsPos(actor, DefaultEstoGazaWorldAbsPos);
                    _estoGaza.HasSavedWorldPos = true;
                }
                else if (_estoGaza.PreTransport == 0)
                {
                    _estoGaza.SavedAbsPos = DefaultEstoGazaWorldAbsPos;
                    _estoGaza.HasSavedWorldPos = true;
                }
            }
            catch { }
        }

        private static void TryApplyDungeonEntryScenario(int targetMap)
        {
            int entryCounter = GetDungeonEntryScenarioCounter(targetMap);
            if (entryCounter <= 0)
                return;

            string dungeonName = GetStoryDungeonName(targetMap) ?? $"Dungeon {targetMap}";
            if (!string.IsNullOrEmpty(ActiveEraTownName) && ActiveEraTownName == dungeonName)
                return;

            if (FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 3)
            {
                SaveWorldReturnPos(false);
                if (IsEstoGazaOrGulugFieldMap(targetMap))
                {
                    CaptureEstoGazaWorldEntryState();
                }
            }

            if (entryCounter >= 11090)
            {
                try
                {
                    if (FF9StateSystem.EventState != null)
                    {
                        int targetCounter = Math.Max(entryCounter, GetDisc4WorldScenarioCounter(FF9StateSystem.EventState.ScenarioCounter));
                        if (FF9StateSystem.EventState.ScenarioCounter != targetCounter)
                        {
                            FF9StateSystem.EventState.ScenarioCounter = (short)targetCounter;
                        }
                    }
                }
                catch { }
                return;
            }

            ActiveEraTownName = dungeonName;
            ActiveEraLabel = dungeonName;
            ActiveEraScenarioCounter = entryCounter;
            _evilForest.SessionActive = false;

            if (dungeonName == "Cleyra")
            {
                _cleyra.SessionActive = true;
                if (FF9StateSystem.EventState != null && FF9StateSystem.EventState.ScenarioCounter >= 11090)
                    _cleyra.PreScenarioCounter = FF9StateSystem.EventState.ScenarioCounter;
                if (FF9StateSystem.Common?.FF9 != null && FF9StateSystem.Common.FF9.wldMapNo >= 9000)
                    _cleyra.PreWorldMapNo = FF9StateSystem.Common.FF9.wldMapNo;
                _cleyra.SavedAbsPos = _savedWorldReturnAbsPos;
                _cleyra.HasSavedWorldPos = _hasSavedWorldReturnPos;
            }

            try
            {
                if (FF9StateSystem.EventState != null)
                {
                    FF9StateSystem.EventState.ScenarioCounter = (short)entryCounter;
                    if (targetMap >= 2350 && targetMap <= 2375 && !_mountGulugClearedInSession)
                    {
                        ClearMountGulugCompletionFlags(FF9StateSystem.EventState.gEventGlobal);
                        APBootstrap.Log("[APEntranceManager] Cleared Esto Gaza premature Mount Gulug completion bits so Red Dragons & Meltigemini spawn.");
                    }
                }
            }
            catch { }

            APBootstrap.Log($"[APEntranceManager] Routing story dungeon {dungeonName} (Map {targetMap}) with ScenarioCounter={entryCounter}.");
        }


        public static bool ApplyMognetCentralOpenFlags(byte[] gEventGlobal)
        {
            if (gEventGlobal == null || gEventGlobal.Length <= 183)
                return false;

            bool changed = ((gEventGlobal[101] & 0x80) == 0)
                || ((gEventGlobal[95] & 0x10) == 0)
                || ((gEventGlobal[183] & 0x80) == 0);

            gEventGlobal[101] |= 0x80;
            gEventGlobal[95] |= 0x10;
            gEventGlobal[183] |= 0x80;
            return changed;
        }

    }
}
