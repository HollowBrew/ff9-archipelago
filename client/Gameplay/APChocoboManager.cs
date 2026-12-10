using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Assets.Scripts.Common;
using UnityEngine;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Legacy placeholder to maintain interface stability.
    /// Visual and animation handling is natively managed by FF9's WMActor / obj5_WM.
    /// </summary>
    public class APChocoboVisual : MonoBehaviour
    {
        public void Initialize(WMActor player) { }
    }

    /// <summary>
    /// Coordinates Progressive Chocobo tiers, abilities, mounting/calling mechanics,
    /// and terrain traversal on the World Map using native FF9 vehicle systems.
    /// Compatible with .NET 3.5 / Unity 5 legacy Mono runtime.
    /// </summary>
    public static class APChocoboManager
    {
        // Tier 0: None
        // Tier 1: Field / Yellow (ground riding, avoids random encounters)
        // Tier 2: Reef / Light Blue (cross shallow ocean / reefs)
        // Tier 3: Mountain / Red (scale mountains & high cliffs)
        // Tier 4: Sea / Dark Blue (deep ocean traversal across continents)
        // Tier 5: Sky / Gold (fly from forests, land anywhere)
        public const int GysahlGreensItemId = 251;
        public const int DeadPepperItemId = 252;
        public const int StartingConsumableCount = 50;

        public const long ChocographLocationBaseId = 99000000L; // BaseLocationId (19000000) + 80000000
        public const long DeadPepperLocationBaseId = ChocographLocationBaseId + 100L; // 99000100
        public const int TotalChocographs = 24;
        public const int TotalDeadPepperSpots = 8;
        public const int WorldChestFoundStartOffset = 184; // gEventGlobal[184..186] (Chocobo_WorldChestFound)
        public const int ChocographFoundStartOffset = 187; // gEventGlobal[187..189] (Chocobo_ChocographFound)
        public const int HotColdPointsByteOffset = 112; // gEventGlobal[112..114] (Chocobo_HotColdPoints, Int24)
        public const int MaxPointsFlagByteOffset = 111; // gEventGlobal[111] bit 0 (Chocobo_MaxPoints)
        public const byte MaxPointsFlagBitMask = 0x01;
        public const int ParadiseQuestStateByteOffset = 132; // VAR_GenUInt8_132
        public const byte ParadiseCompletedStateValue = 40; // Map 2954 completion/goodbye cutscene finished
        public const int FatChocoboChocographCardsByteOffset = 115; // VAR_GenInt24_115 (gEventGlobal[115..117])
        public const int FatChocoboDeadPepperCardsByteOffset = 118; // VAR_GenInt16_118 (gEventGlobal[118..119])
        public const int AllFatChocoboChocographCardsMask = 0xE34024; // Bits 2,5,14,16,17,21,22,23 (cards 595,598,564,584,581,593,586,578)
        public const int AllFatChocoboDeadPepperCardsMask = 0x01D6; // Bits 1,2,4,6,7,8 (cards 596,575,611,594,592,597)
        public const int MaxHotColdPoints = 99999;
        public const int DefaultChocoboPointsMultiplier = 10;
        public const int MinChocoboPointsMultiplier = 1;
        public const int MaxChocoboPointsMultiplier = 50;

        // Relocated Shimmering Island ocean Dead Pepper dive spot (Spot 7: VARL_GenBool_1465 = gEventGlobal[183] bit 1)
        // Placed in open water just south of Shimmering Island so Disc 1-3 island geometry does not block it.
        public const int ShimmeringIslandDiveFoundByteOffset = 183;
        public const byte ShimmeringIslandDiveFoundBitMask = 0x02;
        public const byte ShimmeringIslandDiveSpotId = 7;
        public static readonly Vector3 ShimmeringIslandDiveAbsPos = new Vector3(452.1f, -1.3f, -338.0f);
        public const float ShimmeringIslandDiveRadius = 16.0f;

        public readonly struct DeadPepperCheckDefinition
        {
            public readonly int Id;
            public readonly string Name;
            public readonly int ByteOffset;
            public readonly byte BitMask;
            public readonly byte SpotId;

            public DeadPepperCheckDefinition(int id, string name, int byteOffset, byte bitMask, byte spotId)
            {
                Id = id;
                Name = name;
                ByteOffset = byteOffset;
                BitMask = bitMask;
                SpotId = spotId;
            }
        }

        // Must stay in 1:1 parity with world/locations.py DEAD_PEPPER_CHECKS.
        public static readonly DeadPepperCheckDefinition[] DeadPepperChecks = new DeadPepperCheckDefinition[TotalDeadPepperSpots]
        {
            new DeadPepperCheckDefinition(1, "Dead Pepper Crack: Forgotten Continent NE", 183, 0x40, 2),
            new DeadPepperCheckDefinition(2, "Dead Pepper Crack: Forgotten Continent NW", 183, 0x20, 3),
            new DeadPepperCheckDefinition(3, "Dead Pepper Crack: Lost Continent North", 183, 0x08, 5),
            new DeadPepperCheckDefinition(4, "Dead Pepper Dive: Shimmering Island", 183, 0x02, 7),
            new DeadPepperCheckDefinition(5, "Dead Pepper Dive: Southern Ocean", 183, 0x01, 8),
            new DeadPepperCheckDefinition(6, "Dead Pepper Dive: Quan's Dwelling", 182, 0x80, 9),
            new DeadPepperCheckDefinition(7, "Dead Pepper Dive: Eastern Ocean", 182, 0x40, 10),
            new DeadPepperCheckDefinition(8, "Dead Pepper Dive: Northern Ocean", 182, 0x20, 11),
        };

        // Must stay in 1:1 parity with world/locations.py CHOCOGRAPH_CHECKS.
        public static readonly string[] ChocographNames = new string[TotalChocographs]
        {
            "Streamside",
            "Between Mountains",
            "Uncultivated Land",
            "Healing Shore",
            "Abandoned Beach",
            "Cold Field",
            "Forgotten Lagoon",
            "Faraway Lagoon",
            "Abandoned Lagoon",
            "Bird's-Eye Lagoon",
            "Small Beach",
            "Dawn Lagoon",
            "Forbidden Forest",
            "Green Plains",
            "Dusk Plains",
            "Forgotten Plains",
            "Sea at Dusk",
            "Ocean",
            "Cold Lagoon",
            "Mist Ocean",
            "Outer Island",
            "Outer Island 2",
            "Fairy Island",
            "Forgotten Island",
        };

        private static int _chocoboTier = 0;
        private static int _progressiveChocographCount = 0;
        private static bool _chocoboSideQuestEnabled = false;
        private static bool _fatChocoboBonusCardsGranted = false;
        private static int _chocoboPointsMultiplier = DefaultChocoboPointsMultiplier;
        private static readonly object _lock = new object();

        public static bool FatChocoboBonusCardsGranted
        {
            get
            {
                lock (_lock)
                {
                    return _fatChocoboBonusCardsGranted;
                }
            }
            set
            {
                lock (_lock)
                {
                    _fatChocoboBonusCardsGranted = value;
                }
            }
        }

        public static int ChocoboPointsMultiplier
        {
            get
            {
                lock (_lock)
                {
                    return _chocoboPointsMultiplier;
                }
            }
            set
            {
                int clamped = ClampChocoboPointsMultiplier(value);
                lock (_lock)
                {
                    _chocoboPointsMultiplier = clamped;
                }
            }
        }

        public static int ClampChocoboPointsMultiplier(int value)
        {
            return Math.Max(MinChocoboPointsMultiplier, Math.Min(MaxChocoboPointsMultiplier, value));
        }

        public static bool IsChocoboSanctuaryMap(int fldMapNo)
        {
            return fldMapNo == 2950 || fldMapNo == 2951 || fldMapNo == 2952;
        }

        public static bool IsChocoboColorSensitiveMap(int fldMapNo)
        {
            return IsChocoboSanctuaryMap(fldMapNo) || fldMapNo == 2953;
        }

        public static bool IsHotColdMinigameActive(int fldMapNo, int fieldEntrance)
        {
            return IsChocoboSanctuaryMap(fldMapNo) && fieldEntrance == 2;
        }

        public static bool ShouldDeferChocoboColorWrite(byte mode, int fldMapNo)
        {
            return mode == 1 && IsChocoboColorSensitiveMap(fldMapNo);
        }

        public static int ReadHotColdPoints(byte[] gEventGlobal)
        {
            if (gEventGlobal == null || gEventGlobal.Length <= HotColdPointsByteOffset + 2)
                return 0;

            return gEventGlobal[HotColdPointsByteOffset]
                | (gEventGlobal[HotColdPointsByteOffset + 1] << 8)
                | (gEventGlobal[HotColdPointsByteOffset + 2] << 16);
        }

        /// <summary>
        /// Scales positive <c>Chocobo_HotColdPoints</c> increments by <paramref name="multiplier"/>
        /// while leaving Mene shop purchases (negative delta) and resets untouched.
        /// Clamps to <see cref="MaxHotColdPoints"/> and sets <c>Chocobo_MaxPoints</c> when reached.
        /// </summary>
        public static int ApplyHotColdPointsMultiplier(
            byte[] gEventGlobal,
            int newValue,
            int multiplier,
            out int rawDelta,
            out int scaledDelta)
        {
            rawDelta = 0;
            scaledDelta = 0;

            if (gEventGlobal == null || gEventGlobal.Length <= HotColdPointsByteOffset + 2)
                return newValue;

            int clampedMult = ClampChocoboPointsMultiplier(multiplier);
            if (clampedMult <= 1)
                return newValue;

            int oldValue = ReadHotColdPoints(gEventGlobal);
            int delta = newValue - oldValue;
            if (delta <= 0)
                return newValue;

            long adjusted = (long)oldValue + (long)delta * clampedMult;
            if (adjusted >= MaxHotColdPoints)
            {
                adjusted = MaxHotColdPoints;
                gEventGlobal[MaxPointsFlagByteOffset] |= MaxPointsFlagBitMask;
            }

            rawDelta = delta;
            scaledDelta = (int)(adjusted - oldValue);
            return (int)adjusted;
        }

        /// <summary>
        /// Cecil prefix detour on <c>EBin.SetVariableValueInternal</c>: intercepts global
        /// <c>Chocobo_HotColdPoints</c> (<c>ofs == 112</c>, <c>Int24/UInt24</c>) writes on
        /// Chocobo Hot &amp; Cold sanctuary maps and scales positive point gains.
        /// </summary>
        public static int AdjustEventVariableWrite(byte[] buffer, int ofs, int varType, int value, int bufferOffset)
        {
            if (ofs != HotColdPointsByteOffset || bufferOffset != 0 || (varType != 2 && varType != 3))
                return value;

            int mult = ChocoboPointsMultiplier;
            if (mult <= 1)
                return value;

            try
            {
                return AdjustEventVariableWriteInternal(buffer, value, mult);
            }
            catch
            {
                return value;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int AdjustEventVariableWriteInternal(byte[] buffer, int value, int mult)
        {
            byte[] g = FF9StateSystem.EventState?.gEventGlobal;
            if (g == null || !ReferenceEquals(buffer, g))
                return value;

            int fldMapNo = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;
            if (!IsChocoboSanctuaryMap(fldMapNo))
                return value;

            int adjusted = ApplyHotColdPointsMultiplier(g, value, mult, out int rawDelta, out int scaledDelta);
            if (rawDelta > 0 && adjusted != value)
            {
                APBootstrap.Log($"[APChocoboManager] Hot & Cold points scaled ({mult}x): +{rawDelta} -> +{scaledDelta} (Total: {adjusted}).");
                APReceiver.Instance?.AddNotification($"Hot & Cold: +{scaledDelta:N0} pts ({mult}x)", Color.yellow);
            }
            return adjusted;
        }

        public static bool ChocoboSideQuestEnabled
        {
            get
            {
                lock (_lock)
                {
                    return _chocoboSideQuestEnabled;
                }
            }
            set
            {
                lock (_lock)
                {
                    _chocoboSideQuestEnabled = value;
                }
                SyncChocographState();
            }
        }

        public static int ProgressiveChocographCount
        {
            get
            {
                lock (_lock)
                {
                    return _progressiveChocographCount;
                }
            }
            set
            {
                lock (_lock)
                {
                    _progressiveChocographCount = Math.Max(0, Math.Min(TotalChocographs, value));
                }
                SyncChocographState();
            }
        }

        public static int ChocoboTier
        {
            get
            {
                lock (_lock)
                {
                    return _chocoboTier;
                }
            }
            set
            {
                lock (_lock)
                {
                    _chocoboTier = Math.Max(0, Math.Min(5, value));
                }
                SyncChocoboState();
            }
        }

        /// <summary>
        /// Awakens Choco so Choco answers Gysahl Greens.
        /// Note: Direct mutations to gEventGlobal[101] and MapVar[37] reverted to prevent
        /// world map location trigger corruption. True awakening event flag will be set
        /// once confirmed via APEngineTracer delta logging in Chocobo's Forest.
        /// </summary>
        public static void AwakenChoco()
        {
            try
            {
                AwakenChocoInternal();
            }
            catch (Exception ex)
            {
                APBootstrap.Log(string.Format("[APChocoboManager] AwakenChoco note: {0}", ex.Message));
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AwakenChocoInternal()
        {
            if (FF9StateSystem.EventState?.gEventGlobal != null)
            {
                byte[] g = FF9StateSystem.EventState.gEventGlobal;
                if (g.Length > 177)
                {
                    // Native Chocobo Forest / Mene Awakening Flags:
                    // gEventGlobal[177] bit 7 (0x80): Choco active/summonable state
                    // gEventGlobal[166] bit 1 (0x02): Chocobo Forest scene state
                    // gEventGlobal[140] bit 3 (0x08): Chocobo minigame state
                    // gEventGlobal[139] bit 0 (0x01): Mene introduction state
                    // gEventGlobal[134] bit 0 (0x01): Chocobo Forest visited flag
                    g[177] |= 0x80;
                    g[166] |= 0x02;
                    g[140] |= 0x08;
                    g[139] |= 0x01;
                    g[134] |= 0x01;

                    // Native parked coordinates outside Chocobo's Forest (bytes 83-91).
                    // If these 9 bytes are all zero, the World Map event script treats Choco
                    // as unplaced and does not spawn obj5_WM.
                    if (g[83] == 0 && g[84] == 0 && g[85] == 0 && g[86] == 0 && g[87] == 0)
                    {
                        g[83] = 0xD2; // 210
                        g[84] = 0x3E; // 62
                        g[85] = 0x04; // 4
                        g[86] = 0x97; // 151
                        g[87] = 0xF0; // 240
                        g[88] = 0xFB; // 251
                        g[89] = 0x48; // 72
                        g[90] = 0xFC; // 252
                        g[91] = 0x04; // 4
                        APBootstrap.Log("[APChocoboManager] Initialized default Choco parked coordinates at Chocobo's Forest (gEventGlobal[83..91]).");
                    }

                    // Ensure gEventGlobal[191] is at least 1 when WorldMap loads so EVT_WORLD_WORLD03's
                    // Init script instantiates obj5_WM (uid=5, w_moveChocoboPtr).
                    // Actual Gysahl Greens summoning remains gated on APChocoboManager.ChocoboTier >= 1.
                    byte mode = FF9StateSystem.Instance != null ? FF9StateSystem.Instance.mode : (byte)0;
                    int fldMapNo = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;
                    if (g.Length > 191 && g[191] == 0 && !ShouldDeferChocoboColorWrite(mode, fldMapNo))
                    {
                        g[191] = (byte)Math.Max(1, ChocoboTier);
                    }

                    APBootstrap.Log("[APChocoboManager] Pre-awakened Choco: Set gEventGlobal flags [177]|=0x80, [166]|=0x02, [140]|=0x08, [139]|=0x01, [134]|=0x01.");
                }
            }
        }

        /// <summary>
        /// Clears per-save Chocobo tier and Chocograph count while preserving session slot_data flags.
        /// </summary>
        public static void ResetSessionState()
        {
            lock (_lock)
            {
                _chocoboTier = 0;
                _progressiveChocographCount = 0;
                _fatChocoboBonusCardsGranted = false;
            }
        }

        public static void Reset()
        {
            lock (_lock)
            {
                _chocoboTier = 0;
                _progressiveChocographCount = 0;
                _chocoboSideQuestEnabled = false;
                _fatChocoboBonusCardsGranted = false;
                _chocoboPointsMultiplier = DefaultChocoboPointsMultiplier;
            }
        }

        public static long GetChocographLocationId(int chocographId)
        {
            return ChocographLocationBaseId + chocographId;
        }

        public static string GetChocographLocationName(int chocographId)
        {
            if (chocographId < 1 || chocographId > TotalChocographs)
                return $"Chocograph #{chocographId}";
            return $"Chocograph #{chocographId}: {ChocographNames[chocographId - 1]}";
        }

        public static bool TryGetChocographLocationName(long locationId, out string name)
        {
            long offset = locationId - ChocographLocationBaseId;
            if (offset >= 1 && offset <= TotalChocographs)
            {
                name = GetChocographLocationName((int)offset);
                return true;
            }
            name = null;
            return false;
        }

        public static long GetDeadPepperLocationId(int pepperId)
        {
            return DeadPepperLocationBaseId + pepperId;
        }

        public static bool TryGetDeadPepperLocationName(long locationId, out string name)
        {
            long offset = locationId - DeadPepperLocationBaseId;
            if (offset >= 1 && offset <= TotalDeadPepperSpots)
            {
                name = DeadPepperChecks[offset - 1].Name;
                return true;
            }
            name = null;
            return false;
        }

        /// <summary>
        /// Parses <c>chocobo_side_quest</c> and <c>chocobo_points_multiplier</c> from connected Archipelago slot_data.
        /// </summary>
        public static void SyncFromSlotData(Dictionary<string, object> slotData)
        {
            if (slotData == null)
                return;

            int val;
            bool hasSideQuest = SlotDataParser.TryGetBoolOrInt(slotData, "chocobo_side_quest", out val);
            if (hasSideQuest)
            {
                ChocoboSideQuestEnabled = val != 0;
            }

            if (SlotDataParser.TryGetBoolOrInt(slotData, "chocobo_points_multiplier", out int rawPointsMult))
                ChocoboPointsMultiplier = rawPointsMult;
            else
                ChocoboPointsMultiplier = DefaultChocoboPointsMultiplier;

            if (hasSideQuest)
            {
                APBootstrap.Log($"[APChocoboManager] Synced slot_data: ChocoboSideQuest={ChocoboSideQuestEnabled}, PointsMult=x{ChocoboPointsMultiplier}.");
            }
            else
            {
                APBootstrap.Log($"[APChocoboManager] Synced slot_data: PointsMult=x{ChocoboPointsMultiplier}.");
            }
        }

        public static int UnlockNextChocograph()
        {
            int newCount;
            lock (_lock)
            {
                _progressiveChocographCount = Math.Min(TotalChocographs, _progressiveChocographCount + 1);
                newCount = _progressiveChocographCount;
            }

            SyncChocographState();
            return newCount;
        }

        public static int GetProgressiveChocographMask(int count)
        {
            if (count <= 0)
                return 0;
            if (count >= TotalChocographs)
                return 0xFFFFFF;
            return (1 << count) - 1;
        }

        /// <summary>
        /// Updates <c>gEventGlobal[187..189]</c> (Chocobo_ChocographFound):
        /// - When <paramref name="sideQuestEnabled"/> is true, mirrors the lower <paramref name="progressiveCount"/>
        ///   bits strictly so Hot &amp; Cold cannot grant unreceived Chocographs.
        /// - When <paramref name="sideQuestEnabled"/> is false, ORs any received <paramref name="progressiveCount"/>
        ///   bits and sets bit 0 (Streamside) once <paramref name="chocoboTier"/> >= 1 so the World Map Triangle
        ///   "Feed him a Dead Pepper" menu is accessible while preserving natural Hot &amp; Cold finds.
        /// </summary>
        public static void ApplyChocographFoundMask(byte[] gEventGlobal, bool sideQuestEnabled, int progressiveCount, int chocoboTier)
        {
            if (gEventGlobal == null || gEventGlobal.Length <= ChocographFoundStartOffset + 2)
                return;

            if (sideQuestEnabled)
            {
                int mask = GetProgressiveChocographMask(progressiveCount);
                gEventGlobal[ChocographFoundStartOffset] = (byte)(mask & 0xFF);
                gEventGlobal[ChocographFoundStartOffset + 1] = (byte)((mask >> 8) & 0xFF);
                gEventGlobal[ChocographFoundStartOffset + 2] = (byte)((mask >> 16) & 0xFF);
            }
            else
            {
                int mask = GetProgressiveChocographMask(progressiveCount);
                if (chocoboTier >= 1)
                    mask |= 0x01;

                if (mask != 0)
                {
                    gEventGlobal[ChocographFoundStartOffset] |= (byte)(mask & 0xFF);
                    gEventGlobal[ChocographFoundStartOffset + 1] |= (byte)((mask >> 8) & 0xFF);
                    gEventGlobal[ChocographFoundStartOffset + 2] |= (byte)((mask >> 16) & 0xFF);
                }
            }
        }

        public static int ReadWorldChestFoundMask(byte[] gEventGlobal)
        {
            if (gEventGlobal == null || gEventGlobal.Length <= WorldChestFoundStartOffset + 2)
                return 0;

            return gEventGlobal[WorldChestFoundStartOffset]
                | (gEventGlobal[WorldChestFoundStartOffset + 1] << 8)
                | (gEventGlobal[WorldChestFoundStartOffset + 2] << 16);
        }

        /// <summary>
        /// Evaluates a 24-bit <c>Chocobo_WorldChestFound</c> mask and triggers explicit AP checks
        /// for any newly dug Chocograph chests when <paramref name="sideQuestEnabled"/> is true.
        /// </summary>
        public static int EvaluateWorldChestMask(int worldChestMask, bool sideQuestEnabled)
        {
            if (!sideQuestEnabled || worldChestMask == 0)
                return 0;

            int triggered = 0;
            for (int i = 0; i < TotalChocographs; i++)
            {
                if (((worldChestMask >> i) & 1) == 0)
                    continue;

                int chocographId = i + 1;
                long locationId = GetChocographLocationId(chocographId);
                if (APLocationInterceptor.IsLocationChecked(locationId))
                    continue;

                APLocationInterceptor.TriggerExplicitCheck(locationId, 0);
                triggered++;
            }

            return triggered;
        }

        public static void SyncChocographState()
        {
            try
            {
                SyncChocographStateInternal();
            }
            catch (Exception ex)
            {
                APBootstrap.Log(string.Format("[APChocoboManager] SyncChocographState note: {0}", ex.Message));
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SyncChocographStateInternal()
        {
            byte[] g = FF9StateSystem.EventState?.gEventGlobal;
            if (g == null)
                return;

            ApplyChocographFoundMask(g, ChocoboSideQuestEnabled, ProgressiveChocographCount, ChocoboTier);
        }

        public static int PollWorldChestChecks()
        {
            if (!ChocoboSideQuestEnabled)
                return 0;

            try
            {
                return PollWorldChestChecksInternal();
            }
            catch
            {
                return 0;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int PollWorldChestChecksInternal()
        {
            byte[] g = FF9StateSystem.EventState?.gEventGlobal;
            if (g == null)
                return 0;

            int mask = ReadWorldChestFoundMask(g);
            return EvaluateWorldChestMask(mask, ChocoboSideQuestEnabled);
        }

        /// <summary>
        /// Evaluates whether a World Map <c>AddItem</c> call belongs to an active Chocograph chest dig
        /// (<c>VAR_GlobUInt8_32 == 1</c>) rather than a World Map Dead Pepper crack/dive treasure.
        /// </summary>
        public static bool ShouldInterceptWorldChocographReward(bool sideQuestEnabled, int hintMapId, byte[] gEventGlobal, byte[] mapvars)
        {
            if (!sideQuestEnabled || hintMapId < 1 || hintMapId > TotalChocographs)
                return false;

            if (mapvars == null || mapvars.Length <= 32 || mapvars[32] != 1)
                return false;

            int chestMask = ReadWorldChestFoundMask(gEventGlobal);
            return ((chestMask >> (hintMapId - 1)) & 1) != 0;
        }

        /// <summary>
        /// Arms the relocated Shimmering Island ocean dive trigger (<c>VAR_GlobUInt8_36 = 7</c>,
        /// <c>VAR_GlobUInt8_33 = 2</c>) when riding Sea/Sky Chocobo on water near <see cref="ShimmeringIslandDiveAbsPos"/>.
        /// </summary>
        public static bool TryApplyShimmeringIslandDiveSpot(Vector3 actorAbsPos, int controlNo, byte[] gEventGlobal, byte[] mapvars)
        {
            if (controlNo != 4 && controlNo != 5)
                return false;

            if (gEventGlobal == null || gEventGlobal.Length <= ShimmeringIslandDiveFoundByteOffset)
                return false;

            if ((gEventGlobal[ShimmeringIslandDiveFoundByteOffset] & ShimmeringIslandDiveFoundBitMask) != 0)
                return false;

            if (mapvars == null || mapvars.Length <= 37)
                return false;

            float dx = actorAbsPos.x - ShimmeringIslandDiveAbsPos.x;
            float dz = actorAbsPos.z - ShimmeringIslandDiveAbsPos.z;
            if (dx * dx + dz * dz > ShimmeringIslandDiveRadius * ShimmeringIslandDiveRadius)
                return false;

            mapvars[36] = ShimmeringIslandDiveSpotId;
            mapvars[33] = 2;
            if (mapvars[37] == 7 && mapvars[34] == 0)
            {
                mapvars[34] = 2;
            }
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void UpdateShimmeringIslandDiveSpot()
        {
            int wldMapNo = FF9StateSystem.Common?.FF9?.wldMapNo ?? 0;
            if (wldMapNo != 9003 && wldMapNo != 9007 && wldMapNo != 9008)
                return;

            WMActor actor = ff9.w_moveActorPtr;
            if (actor == null)
                return;

            Vector3 actorAbsPos = (ff9.world != null && ff9.world.FinishedLoadingBlocks && ff9.world.Blocks != null)
                ? ff9.world.GetAbsolutePositionOf(actor.pos)
                : actor.pos;

            byte[] g = FF9StateSystem.EventState?.gEventGlobal;
            byte[] mapvars = PersistenSingleton<EventEngine>.Instance?.GetMapVar();
            TryApplyShimmeringIslandDiveSpot(actorAbsPos, ff9.w_moveCHRControl_No, g, mapvars);
        }

        /// <summary>
        /// Intercepts vanilla <c>AddItem</c> calls from <c>World_Chest_39</c> when digging up a Chocograph
        /// chest on the World Map (Map 0): dispatches the Chocograph AP check immediately and suppresses
        /// all 4 vanilla chest items when <see cref="ChocoboSideQuestEnabled"/> is true.
        /// </summary>
        public static bool TryHandleWorldChocographRewardIntercept(int itemId)
        {
            if (!ChocoboSideQuestEnabled)
                return false;

            try
            {
                return TryHandleWorldChocographRewardInterceptInternal();
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Evaluates <c>gEventGlobal[182..183]</c> (<c>VARL_GenBool_1461..1470</c>) and triggers AP checks
        /// for any newly collected Dead Pepper crack or ocean dive spot when <paramref name="sideQuestEnabled"/> is true.
        /// </summary>
        public static int EvaluateDeadPepperFlags(byte[] gEventGlobal, bool sideQuestEnabled)
        {
            if (!sideQuestEnabled || gEventGlobal == null || gEventGlobal.Length <= 183)
                return 0;

            int triggered = 0;
            for (int i = 0; i < DeadPepperChecks.Length; i++)
            {
                DeadPepperCheckDefinition spot = DeadPepperChecks[i];
                if ((gEventGlobal[spot.ByteOffset] & spot.BitMask) == 0)
                    continue;

                long locationId = GetDeadPepperLocationId(spot.Id);
                if (APLocationInterceptor.IsLocationChecked(locationId))
                    continue;

                APLocationInterceptor.TriggerExplicitCheck(locationId, 0);
                triggered++;
            }

            return triggered;
        }

        public static int PollDeadPepperChecks()
        {
            if (!ChocoboSideQuestEnabled)
                return 0;

            try
            {
                return PollDeadPepperChecksInternal();
            }
            catch
            {
                return 0;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int PollDeadPepperChecksInternal()
        {
            byte[] g = FF9StateSystem.EventState?.gEventGlobal;
            return EvaluateDeadPepperFlags(g, ChocoboSideQuestEnabled);
        }

        /// <summary>
        /// Returns true when a World Map <c>AddItem</c> call belongs to an active Dead Pepper crack/dive
        /// reward (<c>mapvars[37] == 6 || 7</c> with matching spot bit in <c>gEventGlobal[182..183]</c>,
        /// or Quan's Dwelling dive event map <c>9012</c> with <c>VARL_GenBool_1463</c> set).
        /// </summary>
        public static bool ShouldInterceptDeadPepperReward(bool sideQuestEnabled, int wldMapNo, byte[] gEventGlobal, byte[] mapvars)
        {
            if (!sideQuestEnabled || gEventGlobal == null || gEventGlobal.Length <= 183)
                return false;

            if (wldMapNo == 9012)
                return (gEventGlobal[182] & 0x80) != 0;

            if (mapvars == null || mapvars.Length <= 37)
                return false;

            if (mapvars[37] != 6 && mapvars[37] != 7)
                return false;

            byte spotId = mapvars[36];
            for (int i = 0; i < DeadPepperChecks.Length; i++)
            {
                DeadPepperCheckDefinition spot = DeadPepperChecks[i];
                if (spot.SpotId == spotId)
                    return (gEventGlobal[spot.ByteOffset] & spot.BitMask) != 0;
            }

            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryHandleWorldChocographRewardInterceptInternal()
        {
            if (!IsOnWorldMap())
                return false;

            int hintMapId = FF9StateSystem.Common?.FF9?.hintmap_id ?? 0;
            int wldMapNo = FF9StateSystem.Common?.FF9?.wldMapNo ?? 0;
            byte[] g = FF9StateSystem.EventState?.gEventGlobal;
            byte[] mapvars = PersistenSingleton<EventEngine>.Instance?.GetMapVar();
            if (ShouldInterceptWorldChocographReward(ChocoboSideQuestEnabled, hintMapId, g, mapvars))
            {
                EvaluateWorldChestMask(ReadWorldChestFoundMask(g), true);
                return true;
            }

            if (ShouldInterceptDeadPepperReward(ChocoboSideQuestEnabled, wldMapNo, g, mapvars))
            {
                EvaluateDeadPepperFlags(g, true);
                return true;
            }

            return false;
        }

        public static int Upgrade()
        {
            int newTier;
            lock (_lock)
            {
                _chocoboTier = Math.Min(5, _chocoboTier + 1);
                newTier = _chocoboTier;
            }

            SyncChocoboState();
            return newTier;
        }

        public static string GetTierName(int tier)
        {
            switch (tier)
            {
                case 1: return "Field (Yellow)";
                case 2: return "Reef (Light Blue)";
                case 3: return "Mountain (Red)";
                case 4: return "Sea (Dark Blue)";
                case 5: return "Sky (Gold)";
                default: return "None";
            }
        }

        /// <summary>
        /// Synchronizes Chocobo tier into FF9's global event memory (gEventGlobal[191]).
        /// </summary>
        public static void SyncChocoboState()
        {
            try
            {
                SyncChocoboStateInternal();
            }
            catch (Exception ex)
            {
                APBootstrap.Log(string.Format("[APChocoboManager] Sync note: {0}", ex.Message));
            }
        }

        /// <summary>
        /// Flushes any deferred <c>gEventGlobal[191]</c> Chocobo tier update right before transitioning
        /// to a new field or World Map so Hot &amp; Cold / Dream World scripts initialize with the new color.
        /// </summary>
        public static void SyncChocoboColorBeforeMapLoad()
        {
            try
            {
                SyncChocoboColorBeforeMapLoadInternal();
            }
            catch (Exception ex)
            {
                APBootstrap.Log(string.Format("[APChocoboManager] SyncChocoboColorBeforeMapLoad note: {0}", ex.Message));
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SyncChocoboColorBeforeMapLoadInternal()
        {
            int tier = ChocoboTier;
            if (tier <= 0)
                return;

            byte[] g = FF9StateSystem.EventState?.gEventGlobal;
            if (g != null && g.Length > 191 && g[191] != (byte)tier)
            {
                g[191] = (byte)tier;
                APBootstrap.Log(string.Format("[APChocoboManager] Synced deferred gEventGlobal[191] = {0} ({1}) before map load.", tier, GetTierName(tier)));
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SyncChocoboStateInternal()
        {
            int tier = ChocoboTier;
            if (tier <= 0) return;

            byte mode = FF9StateSystem.Instance != null ? FF9StateSystem.Instance.mode : (byte)0;
            int fldMapNo = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;
            bool deferColorWrite = ShouldDeferChocoboColorWrite(mode, fldMapNo);

            // 1. Update FF9 global event memory for Chocobo ability tier (1-5 in save data)
            if (FF9StateSystem.EventState?.gEventGlobal != null && FF9StateSystem.EventState.gEventGlobal.Length > 191)
            {
                if (deferColorWrite)
                {
                    APBootstrap.Log(string.Format("[APChocoboManager] Deferred gEventGlobal[191] write (tier {0} - {1}) while on Chocobo map {2}; will apply on next map transition.", tier, GetTierName(tier), fldMapNo));
                }
                else
                {
                    FF9StateSystem.EventState.gEventGlobal[191] = (byte)tier;
                    APBootstrap.Log(string.Format("[APChocoboManager] Updated gEventGlobal[191] = {0} ({1})", tier, GetTierName(tier)));
                }
            }

            // Ensure Choco is always pre-awakened without requiring a visit to Chocobo's Forest
            AwakenChoco();

            // 2. Sync ChocographFound bitmask (unlocks progressive Chocographs or Dead Pepper menu bit 0)
            SyncChocographState();

            // 3. Update obj5_WM's actor index & mesh textures on the World Map if present
            UpdateWorldMapChocoboActor(tier);

            // 4. Live update vehicle control if currently riding a ground Chocobo (1..5) on the World Map
            if (IsOnWorldMap() && ff9.w_moveCHRControl_No >= 1 && ff9.w_moveCHRControl_No <= 5)
            {
                try
                {
                    if (FF9StateSystem.EventState?.gEventGlobal != null)
                    {
                        FF9StateSystem.EventState.gEventGlobal[190] = (byte)tier;
                    }
                    ff9.w_moveCHRControl_No = (sbyte)tier;
                    if (ff9.w_moveCHRControl != null && tier < ff9.w_moveCHRControl.Length)
                    {
                        ff9.w_moveCHRControlPtr = ff9.w_moveCHRControl[tier];
                    }
                    ff9.w_movementChange();
                    ff9.w_movementChrInitSlice();
                }
                catch { }
            }
        }

        /// <summary>
        /// Updates the World Map Chocobo actor (obj5_WM / w_moveChocoboPtr) to match the given tier (1..5)
        /// and refreshes its material textures via ff9.w_movementMapConstructor().
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void UpdateWorldMapChocoboActor(int tier)
        {
            if (tier < 1 || tier > 5) return;
            try
            {
                if (!IsOnWorldMap()) return;
                WMActor choco = ff9.w_moveChocoboPtr;
                if (choco != null && choco.originalActor != null)
                {
                    byte targetIndex = (byte)(tier + 2); // 3=ChoNml, 4=ChoShl, 5=ChoMnt, 6=ChoSea, 7=ChoSky
                    if (choco.originalActor.index != targetIndex)
                    {
                        choco.originalActor.index = targetIndex;
                        ff9.w_movementMapConstructor();
                        APBootstrap.Log(string.Format("[APChocoboManager] Updated obj5_WM originalActor.index = {0} ({1}) and refreshed textures.", targetIndex, GetTierName(tier)));
                    }
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log(string.Format("[APChocoboManager] UpdateWorldMapChocoboActor note: {0}", ex.Message));
            }
        }

        /// <summary>
        /// Detour for ff9.w_frameChocoboCheck().
        /// Allows calling Chocobo with Gysahl Greens from ANYWHERE on the World Map,
        /// not just when standing on Chocobo footprints.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool Detour_w_frameChocoboCheck()
        {
            try
            {
                if (!IsOnWorldMap())
                    return false;

                // Player must have unlocked at least Tier 1 Chocobo
                int tier = ChocoboTier;
                if (tier <= 0)
                    return false;

                // Cannot summon while already riding a vehicle
                if (ff9.w_moveCHRControl_No != 0 || IsRidingChocobo())
                    return false;

                // Cannot summon while already in the middle of a summon
                if (FF9StateSystem.EventState?.gEventGlobal != null && FF9StateSystem.EventState.gEventGlobal[181] != 0)
                    return false;

                WMActor player = ff9.w_moveHumanPtr ?? ff9.w_moveActorPtr;
                if (player != null && player.originalActor != null && !player.originalActor.IsPlayerCharacterIndex)
                    return false;

                // Ensure Choco is awakened and synced to current tier before native summon script runs
                AwakenChoco();

                if (FF9StateSystem.EventState?.gEventGlobal != null)
                {
                    FF9StateSystem.EventState.gEventGlobal[191] = (byte)tier;
                }

                UpdateWorldMapChocoboActor(tier);

                return true;
            }
            catch (Exception ex)
            {
                APBootstrap.Log(string.Format("[APChocoboManager] Detour_w_frameChocoboCheck note: {0}", ex.Message));
                return false;
            }
        }

        /// <summary>
        /// Populates Fat Chocobo's 14-card recovery vault in <c>gEventGlobal[115..119]</c>
        /// once Chocobo's Paradise is completed (<c>VAR_GenUInt8_132 == 40</c>) when
        /// <paramref name="sideQuestEnabled"/> is true and not yet granted.
        /// </summary>
        public static bool ApplyFatChocoboBonusCards(byte[] gEventGlobal, bool sideQuestEnabled, bool alreadyGranted)
        {
            if (!sideQuestEnabled || alreadyGranted || gEventGlobal == null || gEventGlobal.Length <= ParadiseQuestStateByteOffset)
                return false;

            if (gEventGlobal[ParadiseQuestStateByteOffset] != ParadiseCompletedStateValue)
                return false;

            gEventGlobal[FatChocoboChocographCardsByteOffset] |= (byte)(AllFatChocoboChocographCardsMask & 0xFF);
            gEventGlobal[FatChocoboChocographCardsByteOffset + 1] |= (byte)((AllFatChocoboChocographCardsMask >> 8) & 0xFF);
            gEventGlobal[FatChocoboChocographCardsByteOffset + 2] |= (byte)((AllFatChocoboChocographCardsMask >> 16) & 0xFF);
            gEventGlobal[FatChocoboDeadPepperCardsByteOffset] |= (byte)(AllFatChocoboDeadPepperCardsMask & 0xFF);
            gEventGlobal[FatChocoboDeadPepperCardsByteOffset + 1] |= (byte)((AllFatChocoboDeadPepperCardsMask >> 8) & 0xFF);
            return true;
        }

        public static bool EnsureFatChocoboBonusCardsUnlocked()
        {
            if (!ChocoboSideQuestEnabled || FatChocoboBonusCardsGranted)
                return false;

            try
            {
                return EnsureFatChocoboBonusCardsUnlockedInternal();
            }
            catch
            {
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool EnsureFatChocoboBonusCardsUnlockedInternal()
        {
            byte[] g = FF9StateSystem.EventState?.gEventGlobal;
            if (!ApplyFatChocoboBonusCards(g, ChocoboSideQuestEnabled, FatChocoboBonusCardsGranted))
                return false;

            FatChocoboBonusCardsGranted = true;
            APBootstrap.Log("[APChocoboManager] Chocobo's Paradise completed (VAR_GenUInt8_132 == 40): unlocked Fat Chocobo's 14 bonus Tetra Master cards in gEventGlobal[115..119].");
            APReceiver.Instance?.AddNotification("Fat Chocobo unlocked 14 bonus cards in Chocobo's Paradise!", Color.cyan);
            return true;
        }

        /// <summary>
        /// Global frame update hook invoked every frame from APBootstrap.OnGameLoopUpdate.
        /// Ensures that when the player mounts Choco natively on the World Map, the active
        /// ground Chocobo control state (1..5) and actor model match the unlocked ChocoboTier.
        /// </summary>
        public static void Update()
        {
            try
            {
                EnsureFatChocoboBonusCardsUnlocked();

                if (!IsOnWorldMap())
                    return;

                SyncChocographState();
                PollWorldChestChecks();
                PollDeadPepperChecks();
                UpdateShimmeringIslandDiveSpot();

                int tier = ChocoboTier;
                if (tier <= 0)
                    return;

                byte[] g = FF9StateSystem.EventState?.gEventGlobal;
                if (g != null && g.Length > 191 && g[191] != (byte)tier)
                {
                    g[191] = (byte)tier;
                    APBootstrap.Log(string.Format("[APChocoboManager] Synced gEventGlobal[191] = {0} ({1}) on World Map.", tier, GetTierName(tier)));
                }

                // Keep obj5_WM's model texture synced to the unlocked tier
                if (ff9.w_moveChocoboPtr != null && ff9.w_moveChocoboPtr.originalActor != null)
                {
                    byte targetIndex = (byte)(tier + 2);
                    if (ff9.w_moveChocoboPtr.originalActor.index != targetIndex)
                    {
                        UpdateWorldMapChocoboActor(tier);
                    }
                }

                // If riding a ground Chocobo (1..5) whose tier doesn't match ChocoboTier, sync it
                // (Note: 6 is flying Gold Chocobo, 7 is Blue Narciss, 8 is Hilda Garde 3, 9 is Invincible)
                if (ff9.w_moveCHRControl_No >= 1 && ff9.w_moveCHRControl_No <= 5 && ff9.w_moveCHRControl_No != tier)
                {
                    if (FF9StateSystem.EventState?.gEventGlobal != null)
                    {
                        FF9StateSystem.EventState.gEventGlobal[190] = (byte)tier;
                        FF9StateSystem.EventState.gEventGlobal[191] = (byte)tier;
                    }
                    ff9.w_moveCHRControl_No = (sbyte)tier;
                    if (ff9.w_moveCHRControl != null && tier < ff9.w_moveCHRControl.Length)
                    {
                        ff9.w_moveCHRControlPtr = ff9.w_moveCHRControl[tier];
                    }
                    ff9.w_movementChange();
                    ff9.w_movementChrInitSlice();
                    APBootstrap.Log(string.Format("[APChocoboManager] Synced active ground Chocobo control to tier {0} ({1}).", tier, GetTierName(tier)));
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log(string.Format("[APChocoboManager] Update note: {0}", ex.Message));
            }
        }

        public static bool IsOnWorldMap()
        {
            try
            {
                return CheckIsOnWorldMapInternal();
            }
            catch
            {
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool CheckIsOnWorldMapInternal()
        {
            if (FF9StateSystem.Instance == null || FF9StateSystem.Instance.mode != 3) return false;
            if (FF9StateSystem.Common?.FF9 == null) return false;
            return FF9StateSystem.Common.FF9.wldMapNo != 0;
        }

        public static bool IsRidingChocobo()
        {
            try
            {
                return CheckIsRidingChocoboInternal();
            }
            catch
            {
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool CheckIsRidingChocoboInternal()
        {
            return EventCollision.IsRidingChocobo();
        }

        /// <summary>
        /// Mounts the player onto the native World Map Chocobo at the specified tier (1..5).
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void MountNativeChocobo(int tier)
        {
            if (!IsOnWorldMap()) return;
            tier = Math.Max(1, Math.Min(5, tier));

            try
            {
                // 1. Sync tier & vehicle state in global event memory (1..5 = Chocobo tiers, NOT 7 which is Blue Narciss)
                if (FF9StateSystem.EventState?.gEventGlobal != null)
                {
                    FF9StateSystem.EventState.gEventGlobal[190] = (byte)tier;
                    FF9StateSystem.EventState.gEventGlobal[191] = (byte)tier;
                    FF9StateSystem.EventState.gEventGlobal[181] = 0;
                }

                UpdateWorldMapChocoboActor(tier);

                // 2. Teleport Choco actor next to player if it exists in the world
                WMActor player = ff9.w_moveHumanPtr ?? ff9.w_moveActorPtr;
                if (player != null && ff9.w_moveChocoboPtr != null)
                {
                    ff9.w_moveChocoboPtr.pos = player.pos;
                    ff9.w_moveChocoboPtr.lastx = player.pos.x;
                    ff9.w_moveChocoboPtr.lasty = player.pos.y;
                    ff9.w_moveChocoboPtr.lastz = player.pos.z;
                }

                // 3. Set movement control number (1..5)
                ff9.w_moveCHRControl_No = (sbyte)tier;
                if (ff9.w_moveCHRControl != null && tier < ff9.w_moveCHRControl.Length)
                {
                    ff9.w_moveCHRControlPtr = ff9.w_moveCHRControl[tier];
                }

                // 4. Native w_movementChange to apply vehicle state & physics
                try
                {
                    ff9.w_frameSetParameter(1, tier);
                }
                catch { }

                try
                {
                    ff9.w_movementChrInitSlice();
                }
                catch { }

                APBootstrap.Log(string.Format("[APChocoboManager] Mounted native Chocobo tier {0} ({1}).", tier, GetTierName(tier)));
                APReceiver.Instance.AddNotification(string.Format("Mounted {0} Chocobo!", GetTierName(tier)), Color.green);
            }
            catch (Exception ex)
            {
                APBootstrap.Log(string.Format("[APChocoboManager] MountNativeChocobo error: {0}", ex.Message));
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void SummonNativeChocobo(int tier)
        {
            tier = Math.Max(1, Math.Min(5, tier));
            string tierName = GetTierName(tier);
            APBootstrap.Log(string.Format("[APChocoboManager] Summoning native Chocobo tier {0} ({1}) via gEventGlobal[181]...", tier, tierName));

            AwakenChoco();

            // 1. Ensure global event memory and obj5_WM actor are configured for this tier
            if (FF9StateSystem.EventState?.gEventGlobal != null)
            {
                FF9StateSystem.EventState.gEventGlobal[191] = (byte)tier;
                FF9StateSystem.EventState.gEventGlobal[181] = 1; // Native Chocobo Summon flag!
            }

            UpdateWorldMapChocoboActor(tier);

            // 2. Play native Gysahl Greens / Chocobo call SFX
            try
            {
                FF9Sfx.FF9SFX_Play(106);
            }
            catch { }

            // 3. Screen wipe (same wipe as ItemUI.WaitForFade)
            try
            {
                global::Assets.Scripts.Common.SceneDirector.FF9Wipe_FadeInEx(12);
            }
            catch { }

            APReceiver.Instance.AddNotification(string.Format("Called {0} Chocobo!", tierName), Color.green);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void DismountNative()
        {
            APBootstrap.Log("[APChocoboManager] Dismounting native Chocobo back to on-foot...");

            WMActor player = ff9.w_moveHumanPtr;
            if (player == null)
            {
                WMWorld wmWorld = Singleton<WMWorld>.Instance;
                if (wmWorld?.ActorList != null)
                {
                    for (ObjList cur = wmWorld.ActorList; cur != null; cur = cur.next)
                    {
                        if (cur.obj is Actor act && act.wmActor != null)
                        {
                            if (cur.obj.index == 1 || cur.obj.index == 2 || act.wmActor.name.ToLowerInvariant().Contains("zidane"))
                            {
                                player = act.wmActor;
                                break;
                            }
                        }
                    }
                }
            }

            try
            {
                ff9.w_frameSetParameter(28, 0); // Prepare get-off
                ff9.w_frameSetParameter(25, 0);
            }
            catch { }

            if (player != null)
            {
                ff9.w_moveActorPtr = player;
            }

            try
            {
                ff9.w_frameSetParameter(1, 0); // w_movementChange to on-foot
                ff9.w_cameraChange(0, 512);    // reset camera
            }
            catch { }

            if (FF9StateSystem.EventState?.gEventGlobal != null)
            {
                FF9StateSystem.EventState.gEventGlobal[190] = 0; // on-foot
            }
            ff9.w_moveCHRControl_No = 0;
            if (ff9.w_moveCHRControl != null && ff9.w_moveCHRControl.Length > 0)
            {
                ff9.w_moveCHRControlPtr = ff9.w_moveCHRControl[0];
            }

            try
            {
                EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                if (ee != null)
                {
                    if (player?.originalActor != null)
                    {
                        EventContext ctx = APEngineTracer.GetEventContext(ee);
                        if (ctx != null)
                        {
                            ctx.controlUID = player.originalActor.uid;
                            ctx.usercontrol = 1;
                        }
                    }
                    byte[] mapvars = ee.GetMapVar();
                    if (mapvars != null && mapvars.Length > 41)
                    {
                        mapvars[37] = 0;
                        mapvars[41] = 0;
                    }
                }
            }
            catch { }

            APEngineTracer.ForceUnfreeze();
            APReceiver.Instance.AddNotification("Dismounted Chocobo.", Color.white);
            APBootstrap.Log("[APChocoboManager] Native dismount complete.");
        }
    }
}
