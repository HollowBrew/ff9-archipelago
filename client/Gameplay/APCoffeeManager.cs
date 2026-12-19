using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using Color = UnityEngine.Color;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Coordinates Morrid's Rare Coffee Side Quest (3x Progressive Rare Coffee: Moccha, Kirman, Burman)
    /// and safely manages FF9 Key Item slot 285 (Moccha Coffee / Evil Forest Pass collision) plus
    /// slots 286/287 on Observatory Mountain (Maps 455..457) so Morrid's turn-in completes cleanly
    /// without ever consuming the player's Evil Forest Pass.
    /// Compatible with .NET 3.5 / Unity 5 legacy Mono runtime.
    /// </summary>
    public static class APCoffeeManager
    {
        public const long ProgressiveRareCoffeeItemId = 191023L;
        public const int TotalCoffees = 3;
        public const int MocchaCoffeeGameItemId = 285;
        public const int KirmanCoffeeGameItemId = 286;
        public const int BurmanCoffeeGameItemId = 287;
        public const long MorridRewardLocationId = 19000000L + 457004L;

        public static readonly string[] CoffeeNames = new string[TotalCoffees]
        {
            "Moccha Coffee",
            "Kirman Coffee",
            "Burman Coffee",
        };

        private static bool _coffeeSideQuestEnabled = false;
        private static int _progressiveRareCoffeeCount = 0;
        private static bool _turnInArmed = false;
        private static readonly object _lock = new object();

        public static bool CoffeeSideQuestEnabled
        {
            get
            {
                lock (_lock)
                {
                    return _coffeeSideQuestEnabled;
                }
            }
            set
            {
                lock (_lock)
                {
                    _coffeeSideQuestEnabled = value;
                }
            }
        }

        public static int ProgressiveRareCoffeeCount
        {
            get
            {
                lock (_lock)
                {
                    return _progressiveRareCoffeeCount;
                }
            }
            set
            {
                lock (_lock)
                {
                    _progressiveRareCoffeeCount = Math.Max(0, Math.Min(TotalCoffees, value));
                }
                SyncCoffeeInventoryForCurrentMap();
            }
        }

        public static bool TurnInArmed
        {
            get
            {
                lock (_lock)
                {
                    return _turnInArmed;
                }
            }
        }

        public static void ResetSessionState()
        {
            lock (_lock)
            {
                _progressiveRareCoffeeCount = 0;
                _turnInArmed = false;
            }
        }

        public static void Reset()
        {
            lock (_lock)
            {
                _progressiveRareCoffeeCount = 0;
                _turnInArmed = false;
                _coffeeSideQuestEnabled = false;
            }
        }

        /// <summary>
        /// Parses <c>coffee_side_quest</c> from connected Archipelago slot_data.
        /// </summary>
        public static void SyncFromSlotData(Dictionary<string, object> slotData)
        {
            if (slotData == null)
                return;

            int val;
            if (SlotDataParser.TryGetBoolOrInt(slotData, "coffee_side_quest", out val))
            {
                CoffeeSideQuestEnabled = val != 0;
                APBootstrap.Log($"[APCoffeeManager] Synced slot_data: CoffeeSideQuest={CoffeeSideQuestEnabled}.");
            }
        }

        public static string GetCoffeeName(int progressiveIndex)
        {
            if (progressiveIndex < 1 || progressiveIndex > TotalCoffees)
                return $"Rare Coffee #{progressiveIndex}";
            return CoffeeNames[progressiveIndex - 1];
        }

        public static int GetCoffeeGameItemId(int progressiveIndex)
        {
            switch (progressiveIndex)
            {
                case 1: return MocchaCoffeeGameItemId;
                case 2: return KirmanCoffeeGameItemId;
                case 3: return BurmanCoffeeGameItemId;
                default: return -1;
            }
        }

        public static bool IsObservatoryMountainMap(int mapId)
        {
            return mapId >= 455 && mapId <= 457;
        }

        public static bool ShouldArmMorridTurnIn(int mapId, int progressiveCoffeeCount, bool morridRewardChecked)
        {
            return IsObservatoryMountainMap(mapId)
                && progressiveCoffeeCount >= TotalCoffees
                && !morridRewardChecked;
        }

        /// <summary>
        /// Determines whether colliding/quest FF9 key item slot (285/286/287) should be held in inventory.
        /// Slot 285 is Evil Forest Pass outside Observatory Mountain turn-in, and Moccha Coffee during armed turn-in.
        /// </summary>
        public static bool ShouldHoldCoffeeSlot(int gameItemId, bool armTurnIn, bool ownsEvilForestPass)
        {
            if (gameItemId == MocchaCoffeeGameItemId)
                return armTurnIn ? true : ownsEvilForestPass;

            if (gameItemId == KirmanCoffeeGameItemId || gameItemId == BurmanCoffeeGameItemId)
                return armTurnIn;

            return false;
        }

        /// <summary>
        /// Returns true once Morrid's script consumes all three coffee key items (285, 286, 287)
        /// while the player is on Observatory Mountain and the turn-in was armed.
        /// </summary>
        public static bool IsTurnInConsumed(
            bool turnInArmed,
            int mapId,
            bool morridRewardChecked,
            bool has285,
            bool has286,
            bool has287)
        {
            return turnInArmed
                && IsObservatoryMountainMap(mapId)
                && !morridRewardChecked
                && !has285
                && !has286
                && !has287;
        }

        /// <summary>
        /// Advances Progressive Rare Coffee count by 1 (clamped at 3) and syncs inventory on Observatory Mountain.
        /// </summary>
        public static int UnlockNextCoffee(out string coffeeName, out bool readyForMorrid)
        {
            int newCount;
            lock (_lock)
            {
                _progressiveRareCoffeeCount = Math.Min(TotalCoffees, _progressiveRareCoffeeCount + 1);
                newCount = _progressiveRareCoffeeCount;
            }

            coffeeName = GetCoffeeName(newCount);
            readyForMorrid = newCount >= TotalCoffees;
            SyncCoffeeInventoryForCurrentMap();
            return newCount;
        }

        /// <summary>
        /// Synchronizes key item slots 285/286/287 for <paramref name="mapId"/> so Morrid's turn-in works
        /// on Observatory Mountain (Maps 455..457) while preserving Evil Forest Pass (285) everywhere else.
        /// </summary>
        public static void SyncCoffeeInventoryForMap(int mapId)
        {
            bool morridChecked = APLocationInterceptor.IsLocationChecked(MorridRewardLocationId);
            bool arm = ShouldArmMorridTurnIn(mapId, ProgressiveRareCoffeeCount, morridChecked);
            bool ownsEvilForestPass = APEntranceManager.HasItem(APEntranceManager.EvilForestPassItemName, allowBypass: false);

            SyncImportantItemBitSafe(MocchaCoffeeGameItemId, ShouldHoldCoffeeSlot(MocchaCoffeeGameItemId, arm, ownsEvilForestPass));
            SyncImportantItemBitSafe(KirmanCoffeeGameItemId, ShouldHoldCoffeeSlot(KirmanCoffeeGameItemId, arm, ownsEvilForestPass));
            SyncImportantItemBitSafe(BurmanCoffeeGameItemId, ShouldHoldCoffeeSlot(BurmanCoffeeGameItemId, arm, ownsEvilForestPass));

            lock (_lock)
            {
                _turnInArmed = arm;
            }
        }

        /// <summary>
        /// Synchronizes key item slots 285/286/287 for whichever field map is currently loaded.
        /// </summary>
        public static void SyncCoffeeInventoryForCurrentMap()
        {
            int mapId = ResolveCurrentMapIdSafe();
            SyncCoffeeInventoryForMap(mapId);
        }

        /// <summary>
        /// Polls whether Morrid has consumed the three rare coffees on Observatory Mountain (Maps 455..457),
        /// dispatches the Archipelago check, and restores Evil Forest Pass (285) if owned.
        /// </summary>
        public static void PollMorridTurnIn()
        {
            bool armed;
            lock (_lock)
            {
                armed = _turnInArmed;
            }
            if (!armed)
                return;

            int mapId = ResolveCurrentMapIdSafe();
            bool morridChecked = APLocationInterceptor.IsLocationChecked(MorridRewardLocationId);
            bool has285;
            bool has286;
            bool has287;
            if (!TryQueryCoffeeItemBits(out has285, out has286, out has287))
                return;

            if (!IsTurnInConsumed(armed, mapId, morridChecked, has285, has286, has287))
                return;

            lock (_lock)
            {
                _turnInArmed = false;
            }

            if (!CoffeeSideQuestEnabled || !APLocationInterceptor.IsLocationEnabled(MorridRewardLocationId))
                return;

            APLocationInterceptor.TriggerExplicitCheck(MorridRewardLocationId, mapId, playSfx: true);

            bool ownsEvilForestPass = APEntranceManager.HasItem(APEntranceManager.EvilForestPassItemName, allowBypass: false);
            SyncImportantItemBitSafe(MocchaCoffeeGameItemId, ownsEvilForestPass);

            APReceiver.Instance?.AddNotification("Morrid brewed your Rare Coffees! Mini-Prima Vista check sent!", Color.green);
            APBootstrap.Log($"[APCoffeeManager] Morrid turn-in detected on Map {mapId}; dispatched check {MorridRewardLocationId} and restored Evil Forest Pass={ownsEvilForestPass}.");
        }

        private static int ResolveCurrentMapIdSafe()
        {
            try
            {
                return ResolveCurrentMapIdInternal();
            }
            catch
            {
                return 0;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int ResolveCurrentMapIdInternal()
        {
            int mode = FF9StateSystem.Instance != null ? (int)FF9StateSystem.Instance.mode : 0;
            int fldMapNo = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;
            return APLocationInterceptor.ResolveMapIdForMode(mode, fldMapNo);
        }

        private static bool TryQueryCoffeeItemBits(out bool has285, out bool has286, out bool has287)
        {
            try
            {
                return TryQueryCoffeeItemBitsInternal(out has285, out has286, out has287);
            }
            catch
            {
                has285 = false;
                has286 = false;
                has287 = false;
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryQueryCoffeeItemBitsInternal(out bool has285, out bool has286, out bool has287)
        {
            has285 = ff9item.FF9Item_IsExistImportant(ff9item.GetImportantIdFromItemId(MocchaCoffeeGameItemId));
            has286 = ff9item.FF9Item_IsExistImportant(ff9item.GetImportantIdFromItemId(KirmanCoffeeGameItemId));
            has287 = ff9item.FF9Item_IsExistImportant(ff9item.GetImportantIdFromItemId(BurmanCoffeeGameItemId));
            return true;
        }

        private static void SyncImportantItemBitSafe(int gameItemId, bool shouldHold)
        {
            try
            {
                SyncImportantItemBitInternal(gameItemId, shouldHold);
            }
            catch
            {
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SyncImportantItemBitInternal(int gameItemId, bool shouldHold)
        {
            int impId = ff9item.GetImportantIdFromItemId(gameItemId);
            if (shouldHold)
            {
                if (!ff9item.FF9Item_IsExistImportant(impId))
                {
                    APLocationInterceptor.IsInboundDelivery = true;
                    try
                    {
                        ff9item.FF9Item_AddImportant(impId);
                    }
                    finally
                    {
                        APLocationInterceptor.IsInboundDelivery = false;
                    }
                }
            }
            else if (ff9item.FF9Item_IsExistImportant(impId))
            {
                ff9item.FF9Item_RemoveImportant(impId);
            }
        }
    }
}
