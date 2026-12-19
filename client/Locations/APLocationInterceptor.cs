using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Color = UnityEngine.Color;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Intercepts in-game item reward calls (chests, NPCs, field pickups).
    /// Resolves the current map and entity context to an Archipelago location ID,
    /// transmits the check to the multiworld server, and suppresses vanilla inventory drops.
    /// </summary>
    public static class APLocationInterceptor
    {
        private static bool _isHooked = false;
        private static readonly HashSet<long> _checkedLocations = new HashSet<long>();
        private static readonly object _lock = new object();

        // Field randomization category toggles (default true so offline unit tests retain full interception until slot_data sync).
        public static bool RandomizeItemsEnabled { get; set; } = true;
        public static bool RandomizeChestsEnabled { get; set; } = true;
        public static bool RandomizeHiddenChestsEnabled { get; set; } = true;
        public static bool RandomizeCardsEnabled { get; set; } = true;
        public static bool RandomizeGilRewardsEnabled { get; set; } = true;

        // Side-quest & Treno Weapon Shop Beast drop toggles (default true until slot_data sync).
        public static bool ChocoboSideQuestEnabled { get; set; } = true;
        public static bool StellazzioSideQuestEnabled { get; set; } = true;
        public static bool CoffeeSideQuestEnabled { get; set; } = true;
        public static bool MognetSideQuestEnabled { get; set; } = true;
        public static bool JumpRopeSideQuestEnabled { get; set; } = true;
        public static bool HippaulRacingSideQuestEnabled { get; set; } = true;
        public static bool FrogCatchingSideQuestEnabled { get; set; } = true;
        public static bool StiltzkinSideQuestEnabled { get; set; } = true;
        public static bool ExcaliburSideQuestEnabled { get; set; } = true;
        public static bool RankSSideQuestEnabled { get; set; } = true;
        public static bool ExcaliburIISideQuestEnabled { get; set; } = true;
        public static bool CardTournamentSideQuestEnabled { get; set; } = true;
        public static bool SuperbossChecksEnabled { get; set; } = true;

        // Canonical 91 side-quest & Treno Weapon Shop Beast drop location IDs mapped to their governing slot_data toggle.
        // Kept in 1:1 parity with world/__init__.py _is_location_disabled_by_options().
        private static readonly Dictionary<long, string> SideQuestLocationOptionMap = new Dictionary<long, string>
        {
            { 20903000L, "card_tournament_side_quest" }, // Treno/Card Stadium (Map 1903) - Main [0] (Rebirth Ring)
            { 21950009L, "chocobo_side_quest" }, // Chocobo's Forest (Map 2950) - Moogle Male [9] (Gysahl Greens)
            { 21955014L, "chocobo_side_quest" }, // Chocobo's Paradise (Map 2955) - Chocobo Gold [14] (Dead Pepper)
            { 121950009L, "chocobo_side_quest" }, // Chocobo's Forest (Map 2950) - Moogle Male [9] (Robe of Lords)
            { 221950009L, "chocobo_side_quest" }, // Chocobo's Forest (Map 2950) - Moogle Male [9] (Protect Ring)
            { 321950009L, "chocobo_side_quest" }, // Chocobo's Forest (Map 2950) - Moogle Male [9] (Wing Edge)
            { 421950009L, "chocobo_side_quest" }, // Chocobo's Forest (Map 2950) - Moogle Male [9] (Item_599)
            { 521950009L, "chocobo_side_quest" }, // Chocobo's Forest (Map 2950) - Moogle Male [9] (Ether)
            { 621950009L, "chocobo_side_quest" }, // Chocobo's Forest (Map 2950) - Moogle Male [9] (Ore)
            { 721950009L, "chocobo_side_quest" }, // Chocobo's Forest (Map 2950) - Moogle Male [9] (Phoenix Pinion)
            { 821952009L, "chocobo_side_quest" }, // Chocobo's Air Garden (Map 2952) - Moogle Male [9] (Item_566)
            { 921952009L, "chocobo_side_quest" }, // Chocobo's Air Garden (Map 2952) - Moogle Male [9] (Strategy Guide)
            { 1421955009L, "chocobo_side_quest" }, // Chocobo's Paradise (Map 2955) - Fat Chocobo [9] (Item_601)
            { 19457004L, "coffee_side_quest" }, // Mountain/Shack (Map 457) - Morrid [4] (Mini-Prima Vista)
            { 21919003L, "excalibur_ii_side_quest" }, // Memoria/Gate to Space (Map 2919) - Code3 [3] (Excalibur II)
            { 21803023L, "excalibur_side_quest" }, // Daguerreo/2nd Floor (Map 2803) - GrandpaC [23] (Excalibur)
            { 19656000L, "frog_catching_side_quest" }, // Marsh/Pond (Map 656) - Main [0] (Gastro Fork)
            { 119656000L, "frog_catching_side_quest" }, // Marsh/Pond (Map 656) - Main [0] (Ore)
            { 219656000L, "frog_catching_side_quest" }, // Marsh/Pond (Map 656) - Main [0] (Ether)
            { 319656000L, "frog_catching_side_quest" }, // Marsh/Pond (Map 656) - Main [0] (Silk Robe)
            { 419656000L, "frog_catching_side_quest" }, // Marsh/Pond (Map 656) - Main [0] (Elixir)
            { 519656000L, "frog_catching_side_quest" }, // Marsh/Pond (Map 656) - Main [0] (Silver Fork)
            { 619656000L, "frog_catching_side_quest" }, // Marsh/Pond (Map 656) - Main [0] (Bistro Fork)
            { 719656000L, "frog_catching_side_quest" }, // Marsh/Pond (Map 656) - Main [0] (Battle Boots)
            { 20850007L, "hippaul_racing_side_quest" }, // Alexandria/Main Street (Map 1850) - Hippolady [7] (Item_524)
            { 120850007L, "hippaul_racing_side_quest" }, // Alexandria/Main Street (Map 1850) - Hippolady [7] (Item_532)
            { 220850007L, "hippaul_racing_side_quest" }, // Alexandria/Main Street (Map 1850) - Hippolady [7] (Item_546)
            { 320850007L, "hippaul_racing_side_quest" }, // Alexandria/Main Street (Map 1850) - Hippolady [7] (Item_551)
            { 420850007L, "hippaul_racing_side_quest" }, // Alexandria/Main Street (Map 1850) - Hippolady [7] (Item_587)
            { 520850007L, "hippaul_racing_side_quest" }, // Alexandria/Main Street (Map 1850) - Hippolady [7] (Item_565)
            { 620850007L, "hippaul_racing_side_quest" }, // Alexandria/Main Street (Map 1850) - Hippolady [7] (Item_590)
            { 720850007L, "hippaul_racing_side_quest" }, // Alexandria/Main Street (Map 1850) - Hippolady [7] (Athlete Queen)
            { 19103008L, "jump_rope_side_quest" }, // Alexandria/Square (Map 103) - Alexandrian GirlB [8] (10 Gil)
            { 119103008L, "jump_rope_side_quest" }, // Alexandria/Square (Map 103) - Alexandrian GirlB [8] (Item_535)
            { 219103008L, "jump_rope_side_quest" }, // Alexandria/Square (Map 103) - Alexandrian GirlB [8] (Item_590)
            { 319103008L, "jump_rope_side_quest" }, // Alexandria/Square (Map 103) - Alexandrian GirlB [8] (Item_605)
            { 419103008L, "jump_rope_side_quest" }, // Alexandria/Square (Map 103) - Alexandrian GirlB [8] (Item_588)
            { 519103008L, "jump_rope_side_quest" }, // Alexandria/Square (Map 103) - Alexandrian GirlB [8] (King of Jump Rope)
            { 19662006L, "mognet_side_quest" }, // Marsh/Thicket (Map 662) - Moogle Male [6] (Kupo Nut)
            { 19706008L, "mognet_side_quest" }, // Gizamaluke/Cavern (Map 706) - Moogle Male [8] (Holy Bell)
            { 19764004L, "mognet_side_quest" }, // Burmecia/Vault (Map 764) - Moogle Male [4] (Kupo Nut)
            { 21456007L, "mognet_side_quest" }, // Alexandria/Steeple (Map 2456) - Moogle Male [7] (Kupo Nut)
            { 21457003L, "mognet_side_quest" }, // Alexandria/Mini-Theate (Map 2457) - Ruby [3] (Superslick)
            { 21504015L, "mognet_side_quest" }, // I. Castle/Small Room (Map 2504) - Moogle Male [15] (Kupo Nut)
            { 21801019L, "mognet_side_quest" }, // Daguerreo/Right Hall (Map 2801) - Moogle Male [19] (Kupo Nut)
            { 22057004L, "mognet_side_quest" }, // Mage Village/Water Mil (Map 3057) - Moogle Male [4] (Kupo Nut)
            { 22100002L, "mognet_side_quest" }, // Mognet Central (Map 3100) - Artemicion [2] (Protect Ring)
            { 119706008L, "mognet_side_quest" }, // Gizamaluke/Cavern (Map 706) - Moogle Male [8] (Elixir)
            { 219706008L, "mognet_side_quest" }, // Gizamaluke/Cavern (Map 706) - Moogle Male [8] (Extension)
            { 319706008L, "mognet_side_quest" }, // Gizamaluke/Cavern (Map 706) - Moogle Male [8] (Aloha T-shirt)
            { 419706008L, "mognet_side_quest" }, // Gizamaluke/Cavern (Map 706) - Moogle Male [8] (Phoenix Pinion)
            { 519706008L, "mognet_side_quest" }, // Gizamaluke/Cavern (Map 706) - Moogle Male [8] (Tent)
            { 619706008L, "mognet_side_quest" }, // Gizamaluke/Cavern (Map 706) - Moogle Male [8] (Ether)
            { 21800000L, "rank_s_side_quest" }, // Daguerreo/Entrance (Map 2800) - Main [0] (Rank S Medal)
            { 19911003L, "stellazzio_side_quest" }, // Treno/Queen's House (Map 911) - Queen Stella [3] (Phoenix Pinion)
            { 119911003L, "stellazzio_side_quest" }, // Treno/Queen's House (Map 911) - Queen Stella [3] (Blood Sword)
            { 120950007L, "stellazzio_side_quest" }, // Quan's/Cave (Map 1950) - Region7 [7] (Ophiuchus)
            { 219911003L, "stellazzio_side_quest" }, // Treno/Queen's House (Map 911) - Queen Stella [3] (Elixir)
            { 319911003L, "stellazzio_side_quest" }, // Treno/Queen's House (Map 911) - Queen Stella [3] (Black Belt)
            { 419911003L, "stellazzio_side_quest" }, // Treno/Queen's House (Map 911) - Queen Stella [3] (Rosetta Ring)
            { 519911003L, "stellazzio_side_quest" }, // Treno/Queen's House (Map 911) - Queen Stella [3] (Robe of Lords)
            { 619911003L, "stellazzio_side_quest" }, // Treno/Queen's House (Map 911) - Queen Stella [3] (Hammer)
            { 19764009L, "stiltzkin_side_quest" }, // Burmecia/Vault (Map 764) - Stiltzkin [9] (Soft)
            { 20106016L, "stiltzkin_side_quest" }, // Cleyra/Inn (Map 1106) - Stiltzkin [16] (Hi-Potion)
            { 20418013L, "stiltzkin_side_quest" }, // Fossil Roo/Cavern (Map 1418) - Stiltzkin [13] (Phoenix Pinion)
            { 20553012L, "stiltzkin_side_quest" }, // Mountain Path/Roots (Map 1553) - Stiltzkin [12] (Magic Tag)
            { 20865010L, "stiltzkin_side_quest" }, // Alexandria/Steeple (Map 1865) - Stiltzkin [10] (Phoenix Pinion)
            { 21259013L, "stiltzkin_side_quest" }, // Oeilvert/Star Display (Map 2259) - Stiltzkin [13] (Hi-Potion)
            { 21456012L, "stiltzkin_side_quest" }, // Alexandria/Steeple (Map 2456) - Stiltzkin [12] (Ribbon)
            { 21655013L, "stiltzkin_side_quest" }, // Bran Bal/Storage (Map 2655) - Stiltzkin [13] (Diamond)
            { 119764009L, "stiltzkin_side_quest" }, // Burmecia/Vault (Map 764) - Stiltzkin [9] (Hi-Potion)
            { 120106016L, "stiltzkin_side_quest" }, // Cleyra/Inn (Map 1106) - Stiltzkin [16] (Ether)
            { 120418013L, "stiltzkin_side_quest" }, // Fossil Roo/Cavern (Map 1418) - Stiltzkin [13] (Remedy)
            { 120553012L, "stiltzkin_side_quest" }, // Mountain Path/Roots (Map 1553) - Stiltzkin [12] (Tent)
            { 120865010L, "stiltzkin_side_quest" }, // Alexandria/Steeple (Map 1865) - Stiltzkin [10] (Hi-Potion)
            { 121259013L, "stiltzkin_side_quest" }, // Oeilvert/Star Display (Map 2259) - Stiltzkin [13] (Emerald)
            { 121456012L, "stiltzkin_side_quest" }, // Alexandria/Steeple (Map 2456) - Stiltzkin [12] (Moonstone)
            { 121655013L, "stiltzkin_side_quest" }, // Bran Bal/Storage (Map 2655) - Stiltzkin [13] (Ether)
            { 219764009L, "stiltzkin_side_quest" }, // Burmecia/Vault (Map 764) - Stiltzkin [9] (Ether)
            { 220106016L, "stiltzkin_side_quest" }, // Cleyra/Inn (Map 1106) - Stiltzkin [16] (Phoenix Pinion)
            { 220418013L, "stiltzkin_side_quest" }, // Fossil Roo/Cavern (Map 1418) - Stiltzkin [13] (Ether)
            { 220553012L, "stiltzkin_side_quest" }, // Mountain Path/Roots (Map 1553) - Stiltzkin [12] (Ether)
            { 220865010L, "stiltzkin_side_quest" }, // Alexandria/Steeple (Map 1865) - Stiltzkin [10] (Elixir)
            { 221259013L, "stiltzkin_side_quest" }, // Oeilvert/Star Display (Map 2259) - Stiltzkin [13] (Elixir)
            { 221456012L, "stiltzkin_side_quest" }, // Alexandria/Steeple (Map 2456) - Stiltzkin [12] (Ruby)
            { 221655013L, "stiltzkin_side_quest" }, // Bran Bal/Storage (Map 2655) - Stiltzkin [13] (Elixir)
            { 321456012L, "stiltzkin_side_quest" }, // Alexandria/Steeple (Map 2456) - Stiltzkin [12] (Elixir)
            { 19910000L, "superboss_checks" }, // Treno/Knight's House (Map 910) - Main [0] (Item_557)
            { 20910000L, "superboss_checks" }, // Treno/Knight's House (Map 1910) - Main [0] (15000 Gil)
            { 20916000L, "superboss_checks" }, // Treno/Knight's House (Map 1916) - Main [0] (Running Shoes)
            { 20917000L, "superboss_checks" }, // Treno/Knight's House (Map 1917) - Main [0] (Circlet)
        };

        /// <summary>
        /// Resets field randomization category and side-quest toggles back to defaults (enabled).
        /// </summary>
        public static void ResetRandomizationOptions()
        {
            lock (_lock)
            {
                RandomizeItemsEnabled = true;
                RandomizeChestsEnabled = true;
                RandomizeHiddenChestsEnabled = true;
                RandomizeCardsEnabled = true;
                RandomizeGilRewardsEnabled = true;
                ChocoboSideQuestEnabled = true;
                StellazzioSideQuestEnabled = true;
                CoffeeSideQuestEnabled = true;
                MognetSideQuestEnabled = true;
                JumpRopeSideQuestEnabled = true;
                HippaulRacingSideQuestEnabled = true;
                FrogCatchingSideQuestEnabled = true;
                StiltzkinSideQuestEnabled = true;
                ExcaliburSideQuestEnabled = true;
                RankSSideQuestEnabled = true;
                ExcaliburIISideQuestEnabled = true;
                CardTournamentSideQuestEnabled = true;
                SuperbossChecksEnabled = true;
            }
        }

        /// <summary>
        /// Parses the 5 <c>randomize_*</c> location category toggles from connected Archipelago slot_data.
        /// Disabled categories pass through to vanilla rewards instead of being intercepted as AP checks.
        /// </summary>
        public static void SyncFromSlotData(Dictionary<string, object> slotData)
        {
            if (slotData == null)
                return;

            lock (_lock)
            {
                int val;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "randomize_items", out val))
                    RandomizeItemsEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "randomize_chests", out val))
                    RandomizeChestsEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "randomize_hidden_chests", out val))
                    RandomizeHiddenChestsEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "randomize_card_pickups", out val))
                    RandomizeCardsEnabled = val != 0;
                else if (SlotDataParser.TryGetBoolOrInt(slotData, "randomize_cards", out val))
                    RandomizeCardsEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "card_sanity", out val) && val != 0)
                    RandomizeCardsEnabled = false;
                else if (APCardManager.CardSanityEnabled)
                    RandomizeCardsEnabled = false;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "randomize_gil_rewards", out val))
                    RandomizeGilRewardsEnabled = val != 0;

                if (SlotDataParser.TryGetBoolOrInt(slotData, "chocobo_side_quest", out val))
                    ChocoboSideQuestEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "stellazzio_side_quest", out val))
                    StellazzioSideQuestEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "coffee_side_quest", out val))
                    CoffeeSideQuestEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "mognet_side_quest", out val))
                    MognetSideQuestEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "jump_rope_side_quest", out val))
                    JumpRopeSideQuestEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "hippaul_racing_side_quest", out val))
                    HippaulRacingSideQuestEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "frog_catching_side_quest", out val))
                    FrogCatchingSideQuestEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "stiltzkin_side_quest", out val))
                    StiltzkinSideQuestEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "excalibur_side_quest", out val))
                    ExcaliburSideQuestEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "rank_s_side_quest", out val))
                    RankSSideQuestEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "excalibur_ii_side_quest", out val))
                    ExcaliburIISideQuestEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "card_tournament_side_quest", out val))
                    CardTournamentSideQuestEnabled = val != 0;
                if (SlotDataParser.TryGetBoolOrInt(slotData, "superboss_checks", out val))
                    SuperbossChecksEnabled = val != 0;

                APBootstrap.Log(
                    $"[APLocationInterceptor] Synced slot_data toggles: " +
                    $"Items={RandomizeItemsEnabled}, Chests={RandomizeChestsEnabled}, Hidden={RandomizeHiddenChestsEnabled}, " +
                    $"Cards={RandomizeCardsEnabled}, Gil={RandomizeGilRewardsEnabled}, Superboss={SuperbossChecksEnabled}.");
            }
        }

        /// <summary>
        /// Returns true when the given <c>item_type</c> category is currently randomized.
        /// </summary>
        public static bool IsItemTypeEnabled(string itemType)
        {
            lock (_lock)
            {
                switch (itemType)
                {
                    case "important_key_items": return true;
                    case "items": return RandomizeItemsEnabled;
                    case "chests": return RandomizeChestsEnabled;
                    case "hidden_chests": return RandomizeHiddenChestsEnabled;
                    case "cards": return RandomizeCardsEnabled;
                    case "gil_rewards": return RandomizeGilRewardsEnabled;
                    default: return true;
                }
            }
        }

        /// <summary>
        /// Returns true when the given field location ID is enabled by its governing side-quest
        /// or superboss toggle (or if it is not governed by any side-quest toggle).
        /// </summary>
        public static bool IsLocationEnabledBySideQuestOptions(long locationId)
        {
            return IsLocationEnabledBySideQuestOptions(locationId, out _);
        }

        private static bool IsLocationEnabledBySideQuestOptions(long locationId, out string disabledOptionKey)
        {
            disabledOptionKey = null;
            string optionKey;
            if (!SideQuestLocationOptionMap.TryGetValue(locationId, out optionKey))
                return true;

            bool enabled;
            lock (_lock)
            {
                switch (optionKey)
                {
                    case "chocobo_side_quest": enabled = ChocoboSideQuestEnabled; break;
                    case "stellazzio_side_quest": enabled = StellazzioSideQuestEnabled; break;
                    case "coffee_side_quest": enabled = CoffeeSideQuestEnabled; break;
                    case "mognet_side_quest": enabled = MognetSideQuestEnabled; break;
                    case "jump_rope_side_quest": enabled = JumpRopeSideQuestEnabled; break;
                    case "hippaul_racing_side_quest": enabled = HippaulRacingSideQuestEnabled; break;
                    case "frog_catching_side_quest": enabled = FrogCatchingSideQuestEnabled; break;
                    case "stiltzkin_side_quest": enabled = StiltzkinSideQuestEnabled; break;
                    case "excalibur_side_quest": enabled = ExcaliburSideQuestEnabled; break;
                    case "rank_s_side_quest": enabled = RankSSideQuestEnabled; break;
                    case "excalibur_ii_side_quest": enabled = ExcaliburIISideQuestEnabled; break;
                    case "card_tournament_side_quest": enabled = CardTournamentSideQuestEnabled; break;
                    case "superboss_checks": enabled = SuperbossChecksEnabled; break;
                    default: enabled = true; break;
                }
            }

            if (!enabled)
            {
                disabledOptionKey = optionKey;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Returns true when the given field location ID belongs to an active randomized category.
        /// </summary>
        public static bool IsLocationCategoryEnabled(long locationId)
        {
            return IsItemTypeEnabled(APLocationMapper.GetLocationItemType(locationId));
        }

        /// <summary>
        /// Returns true when the given field location ID is active under both its item_type category
        /// and any governing side-quest / superboss toggle.
        /// </summary>
        public static bool IsLocationEnabled(long locationId)
        {
            return IsLocationCategoryEnabled(locationId) && IsLocationEnabledBySideQuestOptions(locationId);
        }

        /// <summary>
        /// Flag set to true during APReceiver inbound item injection to allow genuine items
        /// to pass through to the player's inventory without being intercepted as checks.
        /// </summary>
        [ThreadStatic]
        public static bool IsInboundDelivery;

        public static bool IsHooked => _isHooked;
        public static int CheckedCount
        {
            get
            {
                lock (_lock)
                {
                    return _checkedLocations.Count;
                }
            }
        }

        public static event Action<long, string> OnLocationChecked;

        /// <summary>
        /// Initializes the outbound location check interceptor.
        /// </summary>
        public static void Initialize()
        {
            if (!_isHooked)
            {
                _isHooked = true;
                APClientManager.Instance.OnConnected += success =>
                {
                    FlushCheckedLocations();
                };
            }
            APBootstrap.Log("[APLocationInterceptor] Interceptor active on ff9item.FF9Item_Add_Generic.");
        }

        /// <summary>
        /// Re-sends all locations checked in the current session to the Archipelago server upon connection.
        /// </summary>
        public static void FlushCheckedLocations()
        {
            long[] pending;
            lock (_lock)
            {
                if (_checkedLocations.Count == 0)
                    return;
                pending = new long[_checkedLocations.Count];
                _checkedLocations.CopyTo(pending);
            }

            APBootstrap.Log($"[APLocationInterceptor] Flushing {pending.Length} checked location(s) to connected Archipelago server...");
            APClientManager.Instance.SendLocations(pending);
        }

        /// <summary>
        /// Restores original state if needed.
        /// </summary>
        public static void Unhook()
        {
            _isHooked = false;
        }

        /// <summary>
        /// Detour entry point replacing ff9item.FF9Item_Add_Generic.
        /// </summary>
        public static int Detour_FF9Item_Add_Generic(int id, int count)
        {
            APBootstrap.Log($"[APLocationInterceptor] Detour_FF9Item_Add_Generic called: id={id}, count={count}, isInbound={IsInboundDelivery}");

            // 0. Battle audit: never alter save state or emit location checks
            if (APEngineTracer.IsBattleAuditRunning)
            {
                return 1;
            }

            // 1. Inbound item delivery from Archipelago: pass through to game state
            if (IsInboundDelivery)
            {
                return InvokeOriginalAdd(id, count);
            }

            // 2. Battle drops/steals: allow normal execution unless battle randomizer is opted in
            if (IsInBattle())
            {
                APBootstrap.Log($"[APLocationInterceptor] Item {id} passed through because IsInBattle() is true.");
                return InvokeOriginalAdd(id, count);
            }

            // 3. Prologue / starting items or scene initialization: allow normal execution
            if (IsPrologueOrStartingItem(id))
            {
                APBootstrap.Log($"[APLocationInterceptor] Item {id} passed through as prologue/starting inventory item.");
                return InvokeOriginalAdd(id, count);
            }

            // 4. Field exploration / event script (chest opened, NPC gift, story check)
            return HandleFieldItemIntercept(id, count);
        }

        /// <summary>
        /// Detour entry point for EventEngine.DoEventCode ADD_GIL opcode.
        /// Intercepts field gil rewards (including hidden Treasure_Gil pickups) and suppresses vanilla gil when mapped.
        /// </summary>
        public static uint Detour_AddGil(uint amount)
        {
            int lookupId = (amount > 0 && amount <= 1000000) ? (1000 + (int)amount) : 0;
            if (APEngineTracer.IsBattleAuditRunning || IsInboundDelivery || IsInBattle() || IsPrologueOrStartingItem(lookupId))
            {
                return amount;
            }

            return HandleFieldGilIntercept(amount);
        }

        /// <summary>
        /// Evaluates current map + gil amount against mapped Archipelago gil checks (itemId = 1000 + amount).
        /// Returns 0 when intercepted as an AP check, or the original amount when unmapped.
        /// </summary>
        public static uint HandleFieldGilIntercept(uint amount, int? mapIdOverride = null)
        {
            if (APEngineTracer.IsBattleAuditRunning || amount == 0 || amount > 1000000)
                return amount;

            int currentMapId = ResolveCurrentMapId(mapIdOverride);
            int lookupItemId = 1000 + (int)amount;

            if (TryRecordAndDispatchLocation(currentMapId, lookupItemId, $"AddGil({amount})", out _, out bool skippedDisabledCategory))
            {
                return 0u;
            }

            if (!skippedDisabledCategory)
                APBootstrap.Log($"[APLocationInterceptor] [Map {currentMapId}] AddGil({amount}) (lookupId={lookupItemId}) has no mapped Archipelago location. Passing through to vanilla.");
            return amount;
        }

        /// <summary>
        /// Evaluates current game context, transmits the location check to AP server, and suppresses the vanilla drop.
        /// </summary>
        public static bool IsReservedArchipelagoKeyItemId(int itemId)
        {
            return (itemId >= 256 && itemId <= 266) || (itemId >= 270 && itemId <= 288);
        }

        public static int HandleFieldItemIntercept(int itemId, int count, int? mapIdOverride = null)
        {
            if (APEngineTracer.IsBattleAuditRunning) return 1;

            int currentMapId = ResolveCurrentMapId(mapIdOverride);

            if (currentMapId == 0 && APChocoboManager.TryHandleWorldChocographRewardIntercept(itemId))
            {
                return 1;
            }

            if (TryRecordAndDispatchLocation(currentMapId, itemId, $"item {itemId}", out _, out bool skippedDisabledCategory))
            {
                // Suppress the vanilla item addition by not calling the original method.
                // Return 1 to indicate successful execution so the event script continues and chest stays open.
                return 1;
            }

            if (IsReservedArchipelagoKeyItemId(itemId))
            {
                if (currentMapId == 2510 && itemId >= 278 && itemId <= 281)
                {
                    APEntranceManager.OnIpsenMirrorPickedUp(itemId);
                }
                APBootstrap.Log($"[APLocationInterceptor] [Map {currentMapId}] Suppressing unmapped vanilla key item {itemId} (count={count}) because this slot is reserved for an Archipelago Key Item.");
                return 1;
            }

            if (!skippedDisabledCategory)
                APBootstrap.Log($"[APLocationInterceptor] [Map {currentMapId}] No Archipelago location mapped for item {itemId}. Passing through to vanilla.");
            return InvokeOriginalAdd(itemId, count);
        }

        /// <summary>
        /// Maps game mode and field map number to the active Archipelago map ID.
        /// On the World Map (<paramref name="gameMode"/> == 3), FF9 leaves the last visited
        /// field map ID in <c>fldMapNo</c>, so it must be normalized to 0.
        /// </summary>
        public static int ResolveMapIdForMode(int gameMode, int fldMapNo)
        {
            return gameMode == 3 ? 0 : fldMapNo;
        }

        private static int ResolveCurrentMapId(int? mapIdOverride)
        {
            if (mapIdOverride.HasValue)
                return mapIdOverride.Value;

            try
            {
                int mode = FF9StateSystem.Instance != null ? (int)FF9StateSystem.Instance.mode : 0;
                int fldMapNo = (FF9StateSystem.Common != null && FF9StateSystem.Common.FF9 != null)
                    ? FF9StateSystem.Common.FF9.fldMapNo
                    : 0;
                return ResolveMapIdForMode(mode, fldMapNo);
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APLocationInterceptor] [Map 0] Exception getting context: {ex.Message}");
                return 0;
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static int GetCurrentEntitySidSafe()
        {
            try
            {
                EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                return (ee != null && ee.gCur != null) ? ee.gCur.sid : 0;
            }
            catch
            {
                return 0;
            }
        }

        private static bool TryRecordAndDispatchLocation(int currentMapId, int lookupItemId, string sourceLabel, out long locationId, out bool skippedDisabledCategory)
        {
            skippedDisabledCategory = false;
            int entitySid = GetCurrentEntitySidSafe();
            string locationName;
            bool isNewCheck;

            lock (_lock)
            {
                if (!APLocationMapper.TryGetLocationIdForPickup(currentMapId, entitySid, lookupItemId, _checkedLocations, out locationId))
                    return false;

                locationName = APLocationMapper.GetLocationName(locationId);
                string itemType = APLocationMapper.GetLocationItemType(locationId);
                if (!IsItemTypeEnabled(itemType))
                {
                    APBootstrap.Log($"[APLocationInterceptor] [Map {currentMapId}] Skipping {sourceLabel} -> Location {locationId} ('{locationName}') because category '{itemType}' is disabled (vanilla passthrough).");
                    locationId = 0;
                    skippedDisabledCategory = true;
                    return false;
                }

                string disabledSideQuestOption;
                if (!IsLocationEnabledBySideQuestOptions(locationId, out disabledSideQuestOption))
                {
                    APBootstrap.Log($"[APLocationInterceptor] [Map {currentMapId}] Skipping {sourceLabel} -> Location {locationId} ('{locationName}') because '{disabledSideQuestOption}' is disabled (vanilla passthrough).");
                    locationId = 0;
                    skippedDisabledCategory = true;
                    return false;
                }

                isNewCheck = _checkedLocations.Add(locationId);
            }

            if (isNewCheck)
            {
                APBootstrap.Log($"[APLocationInterceptor] [Map {currentMapId}] Intercepted {sourceLabel} -> Location {locationId} ('{locationName}')");
                if (currentMapId == APReceiver.GizamalukeCavernMapId &&
                    lookupItemId != 270 &&
                    locationId != 19706008L &&
                    !string.IsNullOrEmpty(locationName) &&
                    locationName.StartsWith("Gizamaluke/Cavern (Map 706) - Moogle Male [8]", StringComparison.Ordinal))
                {
                    APReceiver.OnGizamalukeKupoNutRedeemed();
                }
                string dialogMsg = APClientManager.FormatPickupDialogMessage(locationId, locationName);
                APDialogHook.SetPendingItemDialog(dialogMsg);
                APClientManager.Instance.SendLocation(locationId);
                OnLocationChecked?.Invoke(locationId, locationName);
            }
            else
            {
                APBootstrap.Log($"[APLocationInterceptor] [Map {currentMapId}] Location {locationId} ('{locationName}') already checked previously. Suppressing duplicate.");
                if (lookupItemId == 268)
                {
                    APDialogHook.SetPendingItemDialog("Already checked!");
                }
            }

            if (locationId == APReceiver.UnusualPotionLocationId
                || locationId == APReceiver.BeautifulPotionLocationId
                || locationId == APReceiver.StrangePotionLocationId)
            {
                APReceiver.SyncLindblumPotionInventoryForCurrentMap();
            }

            if (locationId == APReceiver.AthleteQueenLocationId)
            {
                APReceiver.SyncAthleteQueenInventoryForCurrentMap();
            }

            if (locationId == APStellazzioManager.RobeOfLordsLocationId)
            {
                APStellazzioManager.OnRobeOfLordsChecked();
            }
            else if (locationId == APStellazzioManager.QuansCaveOphiuchusLocationId)
            {
                APStellazzioManager.OnQuansCaveOphiuchusChecked();
            }
            else if (locationId == APStellazzioManager.HammerLocationId)
            {
                APStellazzioManager.OnHammerChecked();
            }

            return true;
        }

        public static int InvokeOriginalAdd(int id, int count)
        {
            try
            {
                if (ff9item.IsItemRegular(id))
                {
                    var regularId = ff9item.GetRegularIdFromItemId(id);
                    int res = ff9item.FF9Item_Add(regularId, count);
                    APBootstrap.Log($"[APLocationInterceptor] FF9Item_Add regular item {id} (enum={regularId}, count={count}) result: {res}");
                    return res;
                }
                if (ff9item.IsItemImportant(id))
                {
                    if (count > 0)
                    {
                        int impId = ff9item.GetImportantIdFromItemId(id);
                        ff9item.FF9Item_AddImportant(impId);
                        APBootstrap.Log($"[APLocationInterceptor] FF9Item_AddImportant key item {id} (internalId={impId})");
                        return 1;
                    }
                    return 0;
                }
                if (ff9item.IsItemCard(id))
                {
                    int added = 0;
                    for (int i = 0; i < count; i++)
                    {
                        added += QuadMistDatabase.MiniGame_SetCard(ff9item.GetCardIdFromItemId(id));
                    }
                    APBootstrap.Log($"[APLocationInterceptor] MiniGame_SetCard card {id} (count={count}) added: {added}");
                    return added;
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APLocationInterceptor] Error in InvokeOriginalAdd: {ex.Message}");
            }
            return 0;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool IsInBattle()
        {
            try
            {
                EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                if (ee != null)
                {
                    return ee.gMode == EventEngine.modeBattle || ee.gMode == EventEngine.modeBattleResult;
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool IsPrologueOrStartingItem(int id)
        {
            try
            {
                EventEngine ee = PersistenSingleton<EventEngine>.Instance;
                if (ee != null && !ee.autoStartEntriesDone)
                {
                    if (id > 0)
                    {
                        GetContext(out int mapId, out int entitySid);
                        long mappedId;
                        if (mapId > 0)
                        {
                            long resolvedId = APLocationMapper.GetLocationId(mapId, entitySid, id);
                            if (resolvedId > 0 && IsLocationCategoryEnabled(resolvedId))
                                return false;
                            if (APLocationMapper.TryGetLocationId(mapId, id, out mappedId) && IsLocationCategoryEnabled(mappedId))
                                return false;
                        }
                    }
                    return true;
                }
            }
            catch
            {
            }

            return false;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void GetContext(out int mapId, out int entitySid)
        {
            mapId = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;

            EventEngine ee = PersistenSingleton<EventEngine>.Instance;
            if (ee != null && ee.gCur != null)
            {
                entitySid = ee.gCur.sid;
            }
            else
            {
                entitySid = 0;
            }
        }


        /// <summary>
        /// Checks exploration-based locations when the player enters a field screen.
        /// Currently a no-op as all 534 field chests and event pickups are intercepted directly via FF9Item_Add_Generic.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static void CheckFieldEntryLocations()
        {
            // All field checks are mapped 1:1 in APLocationMapper via extracted_locations.json.
        }

        public static bool IsLocationChecked(long locationId)
        {
            lock (_lock)
            {
                return _checkedLocations.Contains(locationId);
            }
        }

        public static void TriggerExplicitCheck(long locationId, int mapId = 0, bool playSfx = true)
        {
            if (APEngineTracer.IsBattleAuditRunning) return;

            string locationName;
            bool isNewCheck;

            lock (_lock)
            {
                locationName = APLocationMapper.GetLocationName(locationId);
                isNewCheck = _checkedLocations.Add(locationId);
            }

            if (isNewCheck)
            {
                APBootstrap.Log($"[APLocationInterceptor] Discovered Exploration Check: ID={locationId}, Name='{locationName}', Map={mapId}");
                APClientManager.Instance.SendLocation(locationId);
                if (playSfx)
                {
                    try
                    {
                        SoundLib.PlaySoundEffect(102, 1f, 0f, 1f);
                    }
                    catch
                    {
                    }
                }
                OnLocationChecked?.Invoke(locationId, locationName);
            }
        }

        /// <summary>
        /// Returns a snapshot of all checked location IDs.
        /// </summary>
        public static HashSet<long> GetCheckedLocations()
        {
            lock (_lock)
            {
                return new HashSet<long>(_checkedLocations);
            }
        }

        /// <summary>
        /// Restores checked location IDs from a loaded save file.
        /// </summary>
        public static void RestoreCheckedLocations(IEnumerable<long> locations)
        {
            lock (_lock)
            {
                _checkedLocations.Clear();
                APLocationMapper.ResetRawCheckCache();
                if (locations != null)
                {
                    foreach (long id in locations)
                    {
                        _checkedLocations.Add(id);
                    }
                }
            }
        }

        /// <summary>
        /// Clears checked location history (used for test suites or new/sidecarless save files).
        /// Slot-data randomization category toggles are intentionally preserved; call
        /// <see cref="ResetRandomizationOptions"/> explicitly to reset toggles back to defaults.
        /// </summary>
        public static void ResetHistory()
        {
            lock (_lock)
            {
                _checkedLocations.Clear();
                APLocationMapper.ResetRawCheckCache();
            }
        }
    }
}
