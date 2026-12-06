using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using Color = UnityEngine.Color;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Coordinates Progressive Stellazzio Coins (13 total: Aries..Pisces + Ophiuchus)
    /// and gates Ophiuchus (ID 316) in the player's inventory until both all 12 base coins
    /// have been turned in to Queen Stella (Robe of Lords) and Quan's Cave Ophiuchus has been claimed,
    /// preventing early-Ophiuchus turn-in skips in Queen Stella's script.
    /// Compatible with .NET 3.5 / Unity 5 legacy Mono runtime.
    /// </summary>
    public static class APStellazzioManager
    {
        public const long ProgressiveStellazzioItemId = 191022L;
        public const int TotalCoins = 13;
        public const int BaseCoinCount = 12;
        public const int FirstCoinGameItemId = 304;
        public const int OphiuchusGameItemId = 316;

        public const long RobeOfLordsLocationId = 19000000L + 500911003L;
        public const long HammerLocationId = 19000000L + 600911003L;
        public const long QuansCaveOphiuchusLocationId = 19000000L + 101950007L;

        public const int StellaRewardsGlobalByteOffset = 919;
        public const byte RobeOfLordsBitMask = 0x02; // VARL_GenBool_7353
        public const byte HammerBitMask = 0x01;      // VARL_GenBool_7352

        public const int QuansOphiuchusGlobalByteOffset = 946;
        public const byte QuansOphiuchusBitMask = 0x04; // VARL_GenBool_7570

        public static readonly string[] CoinNames = new string[TotalCoins]
        {
            "Aries",
            "Taurus",
            "Gemini",
            "Cancer",
            "Leo",
            "Virgo",
            "Libra",
            "Scorpio",
            "Sagittarius",
            "Capricorn",
            "Aquarius",
            "Pisces",
            "Ophiuchus",
        };

        private static bool _stellazzioSideQuestEnabled = false;
        private static int _progressiveStellazzioCount = 0;
        private static readonly object _lock = new object();

        public static bool StellazzioSideQuestEnabled
        {
            get
            {
                lock (_lock)
                {
                    return _stellazzioSideQuestEnabled;
                }
            }
            set
            {
                lock (_lock)
                {
                    _stellazzioSideQuestEnabled = value;
                }
            }
        }

        public static int ProgressiveStellazzioCount
        {
            get
            {
                lock (_lock)
                {
                    return _progressiveStellazzioCount;
                }
            }
            set
            {
                lock (_lock)
                {
                    _progressiveStellazzioCount = Math.Max(0, Math.Min(TotalCoins, value));
                }
                SyncOphiuchusInventory();
            }
        }

        public static void ResetSessionState()
        {
            lock (_lock)
            {
                _progressiveStellazzioCount = 0;
            }
        }

        public static void Reset()
        {
            lock (_lock)
            {
                _progressiveStellazzioCount = 0;
                _stellazzioSideQuestEnabled = false;
            }
        }

        /// <summary>
        /// Parses <c>stellazzio_side_quest</c> from connected Archipelago slot_data.
        /// </summary>
        public static void SyncFromSlotData(Dictionary<string, object> slotData)
        {
            if (slotData == null)
                return;

            int val;
            if (SlotDataParser.TryGetBoolOrInt(slotData, "stellazzio_side_quest", out val))
            {
                StellazzioSideQuestEnabled = val != 0;
                APBootstrap.Log($"[APStellazzioManager] Synced slot_data: StellazzioSideQuest={StellazzioSideQuestEnabled}.");
            }
        }

        public static string GetCoinName(int progressiveIndex)
        {
            if (progressiveIndex < 1 || progressiveIndex > TotalCoins)
                return $"Stellazzio #{progressiveIndex}";
            return CoinNames[progressiveIndex - 1];
        }

        public static int GetCoinGameItemId(int progressiveIndex)
        {
            if (progressiveIndex < 1 || progressiveIndex > TotalCoins)
                return -1;
            return FirstCoinGameItemId + (progressiveIndex - 1);
        }

        public static bool IsRobeOfLordsClaimed(byte[] gEventGlobal, bool robeLocationChecked)
        {
            if (robeLocationChecked)
                return true;

            return gEventGlobal != null
                && gEventGlobal.Length > StellaRewardsGlobalByteOffset
                && (gEventGlobal[StellaRewardsGlobalByteOffset] & RobeOfLordsBitMask) != 0;
        }

        public static bool IsQuansCaveOphiuchusClaimed(byte[] gEventGlobal, bool quansLocationChecked)
        {
            if (quansLocationChecked)
                return true;

            return gEventGlobal != null
                && gEventGlobal.Length > QuansOphiuchusGlobalByteOffset
                && (gEventGlobal[QuansOphiuchusGlobalByteOffset] & QuansOphiuchusBitMask) != 0;
        }

        public static bool IsHammerClaimed(byte[] gEventGlobal, bool hammerLocationChecked)
        {
            if (hammerLocationChecked)
                return true;

            return gEventGlobal != null
                && gEventGlobal.Length > StellaRewardsGlobalByteOffset
                && (gEventGlobal[StellaRewardsGlobalByteOffset] & HammerBitMask) != 0;
        }

        /// <summary>
        /// Ophiuchus (ID 316) is only held in FF9 inventory once all 13 Progressive Stellazzio
        /// have been received, all 12 base coins were turned in to Queen Stella (Robe of Lords),
        /// Quan's Cave Ophiuchus was checked, and Hammer has not yet been claimed.
        /// </summary>
        public static bool ShouldHoldOphiuchus(
            int progressiveCount,
            bool robeClaimed,
            bool quansClaimed,
            bool hammerClaimed)
        {
            return progressiveCount >= TotalCoins && robeClaimed && quansClaimed && !hammerClaimed;
        }

        /// <summary>
        /// Advances Progressive Stellazzio count by 1 and grants the corresponding coin
        /// (directly for #1..#12 Aries..Pisces, or gated via SyncOphiuchusInventory for #13 Ophiuchus).
        /// </summary>
        public static int UnlockNextCoin(out string coinName, out bool grantedNow)
        {
            int newCount;
            lock (_lock)
            {
                _progressiveStellazzioCount = Math.Min(TotalCoins, _progressiveStellazzioCount + 1);
                newCount = _progressiveStellazzioCount;
            }

            coinName = GetCoinName(newCount);
            if (newCount <= BaseCoinCount)
            {
                int gameItemId = GetCoinGameItemId(newCount);
                grantedNow = AddImportantItemSafe(gameItemId);
                return newCount;
            }

            grantedNow = SyncOphiuchusInventory();
            return newCount;
        }

        /// <summary>
        /// Synchronizes Ophiuchus (ID 316) in FF9's key-item inventory according to ShouldHoldOphiuchus.
        /// Never re-adds base coins (304..315) so turned-in coins are never duplicated.
        /// Returns true if Ophiuchus was newly added to inventory during this call.
        /// </summary>
        public static bool SyncOphiuchusInventory()
        {
            try
            {
                return SyncOphiuchusInventoryInternal();
            }
            catch
            {
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool SyncOphiuchusInventoryInternal()
        {
            byte[] gEventGlobal = FF9StateSystem.EventState?.gEventGlobal;
            bool robeClaimed = IsRobeOfLordsClaimed(
                gEventGlobal,
                APLocationInterceptor.IsLocationChecked(RobeOfLordsLocationId));
            bool quansClaimed = IsQuansCaveOphiuchusClaimed(
                gEventGlobal,
                APLocationInterceptor.IsLocationChecked(QuansCaveOphiuchusLocationId));
            bool hammerClaimed = IsHammerClaimed(
                gEventGlobal,
                APLocationInterceptor.IsLocationChecked(HammerLocationId));

            bool shouldHold = ShouldHoldOphiuchus(
                ProgressiveStellazzioCount,
                robeClaimed,
                quansClaimed,
                hammerClaimed);

            int impId = ff9item.GetImportantIdFromItemId(OphiuchusGameItemId);
            if (shouldHold)
            {
                if (!ff9item.FF9Item_IsExistImportant(impId))
                {
                    APLocationInterceptor.IsInboundDelivery = true;
                    try
                    {
                        ff9item.FF9Item_AddImportant(impId);
                        APBootstrap.Log("[APStellazzioManager] Granted Key Item 316 (Ophiuchus) after Quan's Cave and 12 base turn-ins.");
                        return true;
                    }
                    finally
                    {
                        APLocationInterceptor.IsInboundDelivery = false;
                    }
                }
            }
            else if (!hammerClaimed && ff9item.FF9Item_IsExistImportant(impId))
            {
                ff9item.FF9Item_RemoveImportant(impId);
                APBootstrap.Log("[APStellazzioManager] Held back Key Item 316 (Ophiuchus) until 12 base turn-ins and Quan's Cave are complete.");
            }

            return false;
        }

        private static bool AddImportantItemSafe(int gameItemId)
        {
            if (gameItemId <= 0)
                return false;

            try
            {
                return AddImportantItemInternal(gameItemId);
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APStellazzioManager] AddImportantItemSafe note: {ex.Message}");
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool AddImportantItemInternal(int gameItemId)
        {
            int impId = ff9item.GetImportantIdFromItemId(gameItemId);
            if (ff9item.FF9Item_IsExistImportant(impId))
                return false;

            APLocationInterceptor.IsInboundDelivery = true;
            try
            {
                ff9item.FF9Item_AddImportant(impId);
                APBootstrap.Log($"[APStellazzioManager] Granted Stellazzio Key Item {gameItemId}.");
                return true;
            }
            finally
            {
                APLocationInterceptor.IsInboundDelivery = false;
            }
        }

        public static void OnRobeOfLordsChecked()
        {
            bool quansClaimed = false;
            try
            {
                byte[] g = FF9StateSystem.EventState?.gEventGlobal;
                quansClaimed = IsQuansCaveOphiuchusClaimed(
                    g,
                    APLocationInterceptor.IsLocationChecked(QuansCaveOphiuchusLocationId));
            }
            catch
            {
                quansClaimed = APLocationInterceptor.IsLocationChecked(QuansCaveOphiuchusLocationId);
            }

            if (ProgressiveStellazzioCount >= TotalCoins && !quansClaimed)
            {
                APReceiver.Instance?.AddNotification(
                    "Talk to Queen Stella again, then visit Quan's Cave to unlock Ophiuchus!",
                    Color.cyan);
            }

            SyncOphiuchusInventory();
        }

        public static void OnQuansCaveOphiuchusChecked()
        {
            if (SyncOphiuchusInventory())
            {
                APReceiver.Instance?.AddNotification(
                    "Ophiuchus is ready! Return to Queen Stella for your final reward!",
                    Color.green);
            }
        }

        public static void OnHammerChecked()
        {
            SyncOphiuchusInventory();
        }
    }
}
