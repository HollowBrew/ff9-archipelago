using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Memoria.Data;
using UnityEngine;
using Color = UnityEngine.Color;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Tracks Card Sanity (<c>card_sanity</c>) progress across all 100 unique Tetra Master card species (0..99),
    /// drives 100% boosted battle card drops (<c>boosted_card_drops</c>), and injects Namingway (97) into
    /// Memoria's Rare and Dark Phantom decks so all 100 unique cards are repeatably obtainable.
    /// </summary>
    public static class APCardManager
    {
        public const long CardLocationBaseId = APLocationMapper.BaseLocationId + 70000000L;
        public const int TotalUniqueCards = 100;
        public const int NamingwayCardId = 97;

        // Exact 100 TetraMasterCardId entries (0..99) — must stay in 1:1 parity with world/locations.py CARD_SANITY_CHECKS.
        public static readonly string[] CardNames = new string[TotalUniqueCards]
        {
            "Goblin",
            "Fang",
            "Skeleton",
            "Flan",
            "Zaghnol",
            "Lizard Man",
            "Zombie",
            "Bomb",
            "Ironite",
            "Sahagin",
            "Yeti",
            "Mimic",
            "Wyerd",
            "Mandragora",
            "Crawler",
            "Sand Scorpion",
            "Nymph",
            "Sand Golem",
            "Zuu",
            "Dragonfly",
            "Carrion Worm",
            "Cerberus",
            "Antlion",
            "Cactuar",
            "Gimme Cat",
            "Ragtimer",
            "Hedgehog Pie",
            "Ralvuimago",
            "Ochu",
            "Troll",
            "Blazer Beetle",
            "Abomination",
            "Zemzelett",
            "Stroper",
            "Tantarian",
            "Grand Dragon",
            "Feather Circle",
            "Hecteyes",
            "Ogre",
            "Armstrong",
            "Ash",
            "Wraith",
            "Gargoyle",
            "Vepal",
            "Grimlock",
            "Tonberry",
            "Veteran",
            "Garuda",
            "Malboro",
            "Mover",
            "Abadon",
            "Behemoth",
            "Iron Man",
            "Nova Dragon",
            "Ozma",
            "Hades",
            "Holy",
            "Meteor",
            "Flare",
            "Shiva",
            "Ifrit",
            "Ramuh",
            "Atomos",
            "Odin",
            "Leviathan",
            "Bahamut",
            "Ark",
            "Fenrir",
            "Madeen",
            "Alexander",
            "Excalibur II",
            "Ultima Weapon",
            "Masamune",
            "Elixir",
            "Dark Matter",
            "Ribbon",
            "Tiger Racket",
            "Save the Queen",
            "Genji",
            "Mythril Sword",
            "Blue Narciss",
            "Hilda Garde 3",
            "Invincible",
            "Cargo Ship",
            "Hilda Garde 1",
            "Red Rose",
            "Theater Ship",
            "Viltgance",
            "Chocobo",
            "Fat Chocobo",
            "Mog",
            "Frog",
            "Oglop",
            "Alexandria",
            "Lindblum",
            "Two Moons",
            "Gargant",
            "Namingway",
            "Boco",
            "Airship",
        };

        private static readonly object _lock = new object();
        private static readonly HashSet<int> _collectedCards = new HashSet<int>();

        public static bool CardSanityEnabled { get; set; } = false;
        public static bool BoostedCardDropsEnabled { get; set; } = true;

        public static int CollectedCardCount
        {
            get
            {
                lock (_lock)
                {
                    return _collectedCards.Count;
                }
            }
        }

        public static long GetCardLocationId(int cardId)
        {
            return CardLocationBaseId + cardId;
        }

        public static string GetCardLocationName(int cardId)
        {
            if (cardId < 0 || cardId >= TotalUniqueCards)
                return string.Format("Card Collected: Card {0}", cardId);

            return string.Format("Card Collected: {0}", CardNames[cardId]);
        }

        public static bool TryGetCardLocationName(long locationId, out string name)
        {
            if (locationId >= CardLocationBaseId && locationId < CardLocationBaseId + TotalUniqueCards)
            {
                int cardId = (int)(locationId - CardLocationBaseId);
                name = GetCardLocationName(cardId);
                return true;
            }

            name = null;
            return false;
        }

        public static bool HasCollectedCard(int cardId)
        {
            if (cardId < 0 || cardId >= TotalUniqueCards)
                return false;

            lock (_lock)
            {
                return _collectedCards.Contains(cardId);
            }
        }

        public static bool HasAllUniqueCards()
        {
            return CollectedCardCount >= TotalUniqueCards;
        }

        /// <summary>
        /// Resets both collected cards and slot_data flags back to defaults (for tests).
        /// </summary>
        public static void Reset()
        {
            lock (_lock)
            {
                _collectedCards.Clear();
                CardSanityEnabled = false;
                BoostedCardDropsEnabled = true;
            }
        }

        /// <summary>
        /// Clears collected unique card tracking while preserving slot_data configuration
        /// (called on New Game or sidecarless save load).
        /// </summary>
        public static void ResetCollectedCards()
        {
            lock (_lock)
            {
                _collectedCards.Clear();
            }
        }

        /// <summary>
        /// Parses <c>card_sanity</c> and <c>boosted_card_drops</c> from connected Archipelago slot_data.
        /// </summary>
        public static void SyncFromSlotData(Dictionary<string, object> slotData)
        {
            if (slotData == null)
                return;

            lock (_lock)
            {
                int val;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "card_sanity", out val))
                    CardSanityEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "boosted_card_drops", out val))
                    BoostedCardDropsEnabled = val != 0;

                APBootstrap.Log($"[APCardManager] Synced slot_data: CardSanity={CardSanityEnabled}, BoostedCardDrops={BoostedCardDropsEnabled}.");
            }
        }

        /// <summary>
        /// Returns a sorted snapshot of all permanently collected unique card IDs (0..99).
        /// </summary>
        public static List<int> GetCollectedCardIds()
        {
            List<int> list;
            lock (_lock)
            {
                list = new List<int>(_collectedCards);
            }
            list.Sort();
            return list;
        }

        /// <summary>
        /// Restores permanently collected unique card IDs from a loaded sidecar save and
        /// unions any card checks already present in <see cref="APLocationInterceptor"/>.
        /// </summary>
        public static void RestoreCollectedCards(IEnumerable<int> cardIds)
        {
            lock (_lock)
            {
                _collectedCards.Clear();
                if (cardIds != null)
                {
                    foreach (int id in cardIds)
                    {
                        if (id >= 0 && id < TotalUniqueCards)
                            _collectedCards.Add(id);
                    }
                }
            }

            foreach (long locId in APLocationInterceptor.GetCheckedLocations())
            {
                if (locId >= CardLocationBaseId && locId < CardLocationBaseId + TotalUniqueCards)
                {
                    int cardId = (int)(locId - CardLocationBaseId);
                    lock (_lock)
                    {
                        _collectedCards.Add(cardId);
                    }
                }
            }
        }

        /// <summary>
        /// Records obtaining a Tetra Master card species (0..99). On first obtainment while
        /// <see cref="CardSanityEnabled"/> is true, dispatches the corresponding AP check and shows a toast.
        /// </summary>
        public static bool RecordCardObtained(int cardId)
        {
            if (APEngineTracer.IsBattleAuditRunning || !CardSanityEnabled)
                return false;

            if (cardId < 0 || cardId >= TotalUniqueCards)
                return false;

            bool isNew;
            int totalCount;
            lock (_lock)
            {
                isNew = _collectedCards.Add(cardId);
                totalCount = _collectedCards.Count;
            }

            if (!isNew)
                return false;

            long locationId = GetCardLocationId(cardId);
            string cardName = CardNames[cardId];
            APBootstrap.Log($"[APCardManager] New unique card collected: '{cardName}' (ID={cardId}, {totalCount}/{TotalUniqueCards}) -> Location {locationId}.");
            APLocationInterceptor.TriggerExplicitCheck(locationId, playSfx: true);

            try
            {
                if (APReceiver.Instance != null)
                {
                    if (totalCount >= TotalUniqueCards)
                    {
                        APReceiver.Instance.AddNotification("All 100 Tetra Master cards collected! Crystal World card seal unlocked!", Color.green);
                    }
                    else
                    {
                        APReceiver.Instance.AddNotification($"Card Collected: {cardName} ({totalCount}/{TotalUniqueCards})", Color.cyan);
                    }
                }
            }
            catch
            {
            }

            return true;
        }

        /// <summary>
        /// Prefix hook on <c>QuadMistDatabase.MiniGame_SetCard(TetraMasterCardId)</c>.
        /// Runs before MaxCardCount checks so obtaining a new card species still credits even at the 100-card cap.
        /// </summary>
        public static void OnQuadMistSetCard(TetraMasterCardId cardId)
        {
            try
            {
                RecordCardObtained((int)cardId);
            }
            catch
            {
            }
        }

        /// <summary>
        /// Prefix hook on <c>QuadMistDatabase.Add(QuadMistCard)</c> (Tetra Master match wins).
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void OnQuadMistAddCard(QuadMistCard card)
        {
            try
            {
                if (card != null)
                {
                    RecordCardObtained((int)card.id);
                }
            }
            catch
            {
            }
        }

        /// <summary>
        /// Scans the player's current <c>QuadMistDatabase</c> card list on load and backfills any
        /// unique cards not yet recorded in the sidecar.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void SyncFromQuadMistInventory()
        {
            if (!CardSanityEnabled)
                return;

            try
            {
                SyncFromQuadMistInventoryInternal();
            }
            catch
            {
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SyncFromQuadMistInventoryInternal()
        {
            List<QuadMistCard> cards = QuadMistDatabase.GetCardList();
            if (cards == null)
                return;

            for (int i = 0; i < cards.Count; i++)
            {
                QuadMistCard card = cards[i];
                if (card != null)
                {
                    RecordCardObtained((int)card.id);
                }
            }
        }

        /// <summary>
        /// Pure helper returning true when <c>boosted_card_drops</c> should boost an enemy's drop rate to 100%.
        /// </summary>
        public static bool ShouldBoostBattleCardDrop(bool cardSanityEnabled, bool boostedDropsEnabled, int enemyBonusCardId)
        {
            return cardSanityEnabled
                && boostedDropsEnabled
                && enemyBonusCardId >= 0
                && enemyBonusCardId < TotalUniqueCards;
        }

        /// <summary>
        /// Pure helper returning true when an already-queued battle bonus card should be cleared so an
        /// enemy carrying an uncollected card can claim the single <c>btl_bonus.card</c> drop slot.
        /// </summary>
        public static bool ShouldReplaceBattleBonusCard(
            bool cardSanityEnabled,
            bool boostedDropsEnabled,
            int existingBonusCardId,
            int enemyBonusCardId,
            Func<int, bool> isCollected)
        {
            if (!ShouldBoostBattleCardDrop(cardSanityEnabled, boostedDropsEnabled, enemyBonusCardId))
                return false;

            if (existingBonusCardId < 0 || existingBonusCardId >= TotalUniqueCards || isCollected == null)
                return false;

            return isCollected(existingBonusCardId) && !isCollected(enemyBonusCardId);
        }

        /// <summary>
        /// Prefix hook on <c>FF9.btl_sys.SetBonus(ENEMY)</c>.
        /// Sets <c>enemy.bonus_card_rate = 256</c> (100% drop rate vs <c>Comn.random8()</c>) and prioritizes
        /// uncollected cards in multi-enemy encounters when <c>card_sanity</c> and <c>boosted_card_drops</c> are active.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void OnBeforeBattleSetBonus(ENEMY enemy)
        {
            if (!CardSanityEnabled || !BoostedCardDropsEnabled || enemy == null)
                return;

            try
            {
                OnBeforeBattleSetBonusInternal(enemy);
            }
            catch
            {
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void OnBeforeBattleSetBonusInternal(ENEMY enemy)
        {
            int enemyCardId = (int)enemy.bonus_card;
            if (!ShouldBoostBattleCardDrop(CardSanityEnabled, BoostedCardDropsEnabled, enemyCardId))
                return;

            enemy.bonus_card_rate = 256;

            if (battle.btl_bonus != null &&
                ShouldReplaceBattleBonusCard(CardSanityEnabled, BoostedCardDropsEnabled, (int)battle.btl_bonus.card, enemyCardId, HasCollectedCard))
            {
                battle.btl_bonus.card = TetraMasterCardId.NONE;
            }
        }

        /// <summary>
        /// Pure helper injecting Namingway (97) into Memoria Rare Phantom (cardLevel 58, slot 13)
        /// and Dark Phantom (cardLevel 59, slots 10–11) within <c>MINIGAME_CARD_LEVEL_ADDRESS</c>
        /// when <see cref="CardSanityEnabled"/> is active.
        /// </summary>
        public static bool PatchEnemyDeckTableForCardSanity(byte[] enemyData)
        {
            if (!CardSanityEnabled || enemyData == null || enemyData.Length < 60 * 16)
                return false;

            // Rare Phantom (Deck 121 -> cardLevel 58): replace 1 duplicate Hades (55) at slot 13
            enemyData[58 * 16 + 13] = NamingwayCardId;
            // Dark Phantom (Deck 122 -> cardLevel 59): replace 2 of 12 duplicate Dark Matters (74) at slots 10..11
            enemyData[59 * 16 + 10] = NamingwayCardId;
            enemyData[59 * 16 + 11] = NamingwayCardId;
            return true;
        }

        /// <summary>
        /// Postfix hook on <c>EnemyData.Load()</c> to patch Memoria Phantom decks with Namingway (97)
        /// when Card Sanity is active.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void OnAfterEnemyDataLoad(EnemyData enemyDataInstance)
        {
            if (!CardSanityEnabled || enemyDataInstance == null)
                return;

            try
            {
                FieldInfo field = typeof(EnemyData).GetField("enemyData", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field == null)
                    return;

                byte[] table = field.GetValue(enemyDataInstance) as byte[];
                if (PatchEnemyDeckTableForCardSanity(table))
                {
                    APBootstrap.Log("[APCardManager] Patched Memoria Rare/Dark Phantom decks with Namingway (97) for Card Sanity.");
                }
            }
            catch
            {
            }
        }
    }
}
