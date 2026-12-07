using System;
using System.Collections.Generic;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Manages the Archipelago <c>frog_catching_multiplier</c> option for Qu's Marsh
    /// frog catching and Quale's milestone progression.
    /// Compatible with .NET 3.5 / Unity 5 legacy Mono runtime.
    /// </summary>
    public static class APFrogManager
    {
        public const int DefaultFrogCatchingMultiplier = 5;
        public const int MinFrogCatchingMultiplier = 1;
        public const int MaxFrogCatchingMultiplier = 99;
        public const short MaxFrogCount = 32767;

        public static readonly short[] QualeMilestones = new short[] { 2, 5, 9, 15, 23, 33, 45, 99 };

        private static readonly object _lock = new object();
        private static int _frogCatchingMultiplier = DefaultFrogCatchingMultiplier;

        public static int FrogCatchingMultiplier
        {
            get
            {
                lock (_lock)
                {
                    return _frogCatchingMultiplier;
                }
            }
            set
            {
                int clamped = ClampFrogCatchingMultiplier(value);
                lock (_lock)
                {
                    _frogCatchingMultiplier = clamped;
                }
            }
        }

        public static int ClampFrogCatchingMultiplier(int value)
        {
            return Math.Max(MinFrogCatchingMultiplier, Math.Min(MaxFrogCatchingMultiplier, value));
        }

        public static void Reset()
        {
            FrogCatchingMultiplier = DefaultFrogCatchingMultiplier;
        }

        /// <summary>
        /// Parses <c>frog_catching_multiplier</c> from connected Archipelago <c>slot_data</c>.
        /// </summary>
        public static void SyncFromSlotData(Dictionary<string, object> slotData)
        {
            if (slotData == null)
                return;

            if (SlotDataParser.TryGetBoolOrInt(slotData, "frog_catching_multiplier", out int rawMult))
                FrogCatchingMultiplier = rawMult;
            else
                FrogCatchingMultiplier = DefaultFrogCatchingMultiplier;

            APBootstrap.Log($"[APFrogManager] Synced slot_data: FrogCatchingMultiplier=x{FrogCatchingMultiplier}.");
        }

        /// <summary>
        /// Clamps <paramref name="increment"/> so frog catching never skips any unreached Quale
        /// milestone (2, 5, 9, 15, 23, 33, 45, 99) and never exceeds <see cref="MaxFrogCount"/>.
        /// </summary>
        public static int ClampIncrementForMilestones(short currentFrogs, int increment)
        {
            if (increment < 1)
                increment = 1;

            if (currentFrogs >= MaxFrogCount)
                return 0;

            for (int i = 0; i < QualeMilestones.Length; i++)
            {
                short milestone = QualeMilestones[i];
                if (currentFrogs < milestone)
                {
                    if (currentFrogs + increment > milestone)
                        return milestone - currentFrogs;
                    return increment;
                }
            }

            return Math.Min(increment, MaxFrogCount - currentFrogs);
        }

        /// <summary>
        /// Cecil detour injected immediately after Memoria's <c>Hacks.get_FrogCatchingIncrement()</c>
        /// inside <c>FF9StateGlobal/FrogHandler.Increment()</c>.
        /// </summary>
        public static int GetEffectiveFrogIncrement(int memoriaIncrement, int currentFrogs)
        {
            return ClampIncrementForMilestones((short)currentFrogs, FrogCatchingMultiplier);
        }

        /// <summary>
        /// Pure reference calculation returning the next frog count after applying
        /// <paramref name="increment"/> with milestone clamping.
        /// </summary>
        public static short ComputeNextFrogCount(short currentFrogs, int increment)
        {
            return (short)(currentFrogs + ClampIncrementForMilestones(currentFrogs, increment));
        }
    }
}
