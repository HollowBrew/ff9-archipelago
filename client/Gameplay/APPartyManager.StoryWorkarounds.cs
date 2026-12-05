using System;
using System.Collections.Generic;
using Assets.Scripts.Common;
using Memoria.Data;

namespace Memoria.Archipelago
{
    public static partial class APPartyManager
    {
        /// <summary>
        /// Returns true during Pandemonium's scripted "You're Not Alone!" sequence (Maps 2706..2708
        /// prior to ScenarioCounter 10960, or battles 155 Amdusias / 160 Abadon / 163 Shell Dragon),
        /// where field scripts intentionally swap party members in and out around Zidane.
        /// </summary>
        public static bool IsYouAreNotAloneActive(int fldMapNo, int scenarioCounter, int btlMapNo)
        {
            if (btlMapNo == 155 || btlMapNo == 160 || btlMapNo == 163)
                return true;

            return (fldMapNo == 2706 || fldMapNo == 2707 || fldMapNo == 2708) && scenarioCounter < 10960;
        }

        internal static bool IsYouAreNotAloneActive(FF9StateGlobal ff9)
        {
            return IsYouAreNotAloneActive(
                GetCurrentFieldMapNo(ff9),
                GetCurrentScenarioCounter(),
                GetCurrentBattleMapNo(ff9));
        }

        private static bool _abadonReachedActivePhase = false;
        private static int _abadonStalledPhase1Ticks = 0;
        private static int _lastAbadonBattleCnt = -1;

        /// <summary>
        /// Returns true when Amarant is in Battle 155 (Amdusias) without Freya or without Zidane during
        /// active battle phase (4), where Main_Init removes Amarant via PRESENCE_OFF (DelCharacter) and
        /// Amdusias_Loop never restores him because its scripted arrival requires Zidane, Freya, and Amarant.
        /// </summary>
        public static bool ShouldRestoreOrphanedAmdusiasAmarant(
            int btlMapNo,
            byte btlPhase,
            bool hasFreya,
            bool hasAmarant,
            bool hasZidane = true)
        {
            return btlMapNo == 155 && btlPhase == 4 && hasAmarant && (!hasFreya || !hasZidane);
        }

        /// <summary>
        /// Returns true when Garnet is in Battle 163 (Shell Dragon) without Zidane during active battle
        /// phase (4), where Main_Init removes Garnet via PRESENCE_OFF (DelCharacter) and both arrival
        /// triggers (low HP and Turn 10 ATB) require Zidane to be present in SV_PlayerTeam.
        /// </summary>
        public static bool ShouldRestoreOrphanedShellDragonGarnet(int btlMapNo, byte btlPhase, bool hasZidane, bool hasGarnet)
        {
            return btlMapNo == 163 && btlPhase == 4 && !hasZidane && hasGarnet;
        }

        /// <summary>
        /// Returns true in Battle 160 (Abadon) when Zidane has entered without Steiner and the battle
        /// remains stuck in <c>btl_phase == 1</c> (ATB disabled) because Abadon's Main_Loop places
        /// <c>RunBattleCode(35, 0)</c> (Enable ATB) inside the <c>if (#(SV_PlayerTeam &amp; Steiner))</c> guard.
        /// </summary>
        public static bool ShouldRecoverAbadonStalledAtb(
            int btlMapNo,
            byte btlPhase,
            bool hasZidane,
            bool hasSteiner,
            bool reachedActivePhase,
            bool zidaneInBattleList,
            int stalledPhase1Ticks)
        {
            return btlMapNo == 160
                && btlPhase == 1
                && hasZidane
                && !hasSteiner
                && reachedActivePhase
                && zidaneInBattleList
                && stalledPhase1Ticks >= 2;
        }

        private static bool IsCharacterInBattleList(FF9StateBattleSystem battle, FF9StateGlobal ff9, CharacterId targetChar)
        {
            if (battle?.btl_list == null || ff9?.party?.member == null)
                return false;

            for (BTL_DATA node = battle.btl_list; node != null; node = node.next)
            {
                if (node.bi == null || node.bi.player == 0)
                    continue;

                int slotNo = node.bi.slot_no;
                if (slotNo >= 0 && slotNo < ff9.party.member.Length
                    && ff9.party.member[slotNo]?.info?.slot_no == targetChar)
                {
                    return true;
                }
            }

            return false;
        }

        private static void RestoreBattleUnitPresence(FF9StateBattleSystem battle, FF9StateGlobal ff9, CharacterId targetChar)
        {
            if (battle?.btl_data == null || battle.btl_list == null || ff9?.party?.member == null)
                return;

            for (int i = 0; i < battle.btl_data.Length; i++)
            {
                BTL_DATA btl = battle.btl_data[i];
                if (btl == null || btl.bi == null || btl.bi.player == 0)
                    continue;

                int slotNo = btl.bi.slot_no;
                if (slotNo < 0 || slotNo >= ff9.party.member.Length)
                    continue;

                if (ff9.party.member[slotNo]?.info?.slot_no != targetChar)
                    continue;

                // Never call AddCharacter if this BTL_DATA is already linked into btl_list.
                bool inBattleList = false;
                for (BTL_DATA node = battle.btl_list; node != null; node = node.next)
                {
                    if (node == btl)
                    {
                        inBattleList = true;
                        break;
                    }
                }

                if (!inBattleList)
                {
                    for (int m = 0; m < btl.meshCount; m++)
                        btl.SetIsEnabledMeshRenderer(m, true);
                    btl.getShadow()?.SetActive(true);
                    btl.SetIsEnabledWeaponRenderer(true);
                    btl.SetIsEnabledBattleModelRenderer(true);
                    FF9.btl_sys.AddCharacter(btl);
                }
            }
        }

        /// <summary>
        /// Prevents enemy battle scripts in Pandemonium's gauntlet (155 Amdusias, 160 Abadon, 163 Shell Dragon)
        /// from hiding active player units indefinitely or leaving ATB disabled after Zidane's Turn-3 entrance
        /// when story companions are absent or paired unusually.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void EnsureYouAreNotAloneBattleUnitsVisible(FF9StateGlobal ff9)
        {
            if (TestStateOverride != null || ff9?.party?.member == null)
                return;

            int btlMapNo = GetCurrentBattleMapNo(ff9);
            if (btlMapNo != 160)
            {
                _abadonReachedActivePhase = false;
                _abadonStalledPhase1Ticks = 0;
                _lastAbadonBattleCnt = -1;
            }

            if (btlMapNo != 155 && btlMapNo != 160 && btlMapNo != 163)
                return;

            bool hasZidane = false;
            bool hasGarnet = false;
            bool hasSteiner = false;
            bool hasFreya = false;
            bool hasAmarant = false;
            for (int i = 0; i < 4 && i < ff9.party.member.Length; i++)
            {
                CharacterId? cid = ff9.party.member[i]?.info?.slot_no;
                if (cid == CharacterId.Zidane)
                    hasZidane = true;
                else if (cid == CharacterId.Garnet)
                    hasGarnet = true;
                else if (cid == CharacterId.Steiner)
                    hasSteiner = true;
                else if (cid == CharacterId.Freya)
                    hasFreya = true;
                else if (cid == CharacterId.Amarant)
                    hasAmarant = true;
            }

            try
            {
                FF9StateBattleSystem battle = FF9StateSystem.Battle?.FF9Battle;
                if (battle?.btl_data == null)
                    return;

                if (ShouldRestoreOrphanedAmdusiasAmarant(btlMapNo, battle.btl_phase, hasFreya, hasAmarant, hasZidane)
                    && battle.btl_list != null)
                {
                    RestoreBattleUnitPresence(battle, ff9, CharacterId.Amarant);
                }

                if (ShouldRestoreOrphanedShellDragonGarnet(btlMapNo, battle.btl_phase, hasZidane, hasGarnet)
                    && battle.btl_list != null)
                {
                    RestoreBattleUnitPresence(battle, ff9, CharacterId.Garnet);
                }

                if (btlMapNo == 160)
                {
                    if (battle.btl_phase == 0 || battle.btl_phase == 2 || battle.btl_phase == 7 || battle.btl_phase == 8 || battle.btl_cnt < _lastAbadonBattleCnt)
                    {
                        _abadonReachedActivePhase = false;
                        _abadonStalledPhase1Ticks = 0;
                    }
                    _lastAbadonBattleCnt = battle.btl_cnt;

                    if (battle.btl_phase == 4)
                    {
                        _abadonReachedActivePhase = true;
                        _abadonStalledPhase1Ticks = 0;
                    }
                    else if (battle.btl_phase == 1 && _abadonReachedActivePhase && hasZidane && !hasSteiner)
                    {
                        bool zidaneInBattleList = IsCharacterInBattleList(battle, ff9, CharacterId.Zidane);
                        if (zidaneInBattleList)
                        {
                            _abadonStalledPhase1Ticks++;
                            if (ShouldRecoverAbadonStalledAtb(
                                btlMapNo,
                                battle.btl_phase,
                                hasZidane,
                                hasSteiner,
                                _abadonReachedActivePhase,
                                zidaneInBattleList,
                                _abadonStalledPhase1Ticks))
                            {
                                btl_scrp.SetBattleData(35u, 0);
                                _abadonStalledPhase1Ticks = 0;
                                APBootstrap.Log("[APPartyManager] Battle 160 (Abadon): re-enabled ATB after Zidane's entrance without Steiner.");
                            }
                        }
                        else
                        {
                            _abadonStalledPhase1Ticks = 0;
                        }
                    }
                    else
                    {
                        _abadonStalledPhase1Ticks = 0;
                    }
                }

                int totalPlayers = 0;
                int visiblePlayers = 0;
                for (int i = 0; i < battle.btl_data.Length; i++)
                {
                    BTL_DATA btl = battle.btl_data[i];
                    if (btl == null || btl.bi == null || btl.bi.player == 0)
                        continue;

                    totalPlayers++;
                    if (btl.bi.disappear == 0)
                    {
                        visiblePlayers++;
                    }
                }

                if (totalPlayers == 0 || (visiblePlayers > 0 && hasZidane))
                    return;

                for (int i = 0; i < battle.btl_data.Length; i++)
                {
                    BTL_DATA btl = battle.btl_data[i];
                    if (btl == null || btl.bi == null || btl.bi.player == 0)
                        continue;

                    if (btl.bi.disappear != 0)
                    {
                        btl.bi.disappear = 0;
                        btl.bi.shadow = 1;
                        btl.mesh_banish = 0;
                    }
                }
            }
            catch { }
        }

        private static int _lastLoggedSpoofSuppressionBattle = -1;

        /// <summary>
        /// Returns true for battles where Memoria's btl_scrp.CheckForExpectedCharacters spoofing
        /// must be bypassed so real party serial numbers are reported to battle scripts.
        /// - Battle 303 (Plant Brain): otherwise spoofs slot 0 (Zidane) as Blank, hiding slot 0 in Phase 1.
        /// - Battle 155 (Amdusias): otherwise spoofs slot 0 (Zidane) as Amarant when Amarant is absent,
        ///   hiding slot 0 permanently when Zidane is in slot 0 and leaving Zidane empty in Amdusias_Loop.
        /// - Battle 160 (Abadon): otherwise can spoof Steiner in slot 2 as Quina (when Quina is absent),
        ///   erasing Steiner's variable so Abadon's Main_Loop skips RunBattleCode(35, 0) and locks ATB;
        ///   ATB recovery when Steiner is genuinely absent is handled by ShouldRecoverAbadonStalledAtb.
        /// - Battle 163 (Shell Dragon): otherwise spoofs slot 0 (Zidane) as Garnet when Garnet is absent,
        ///   hiding slot 0 via PRESENCE_OFF while leaving Zidane empty.
        /// </summary>
        public static bool ShouldSuppressBattleCharacterSpoofForBattle(int battleMapIndex)
        {
            return battleMapIndex == 303
                || battleMapIndex == 155
                || battleMapIndex == 160
                || battleMapIndex == 163;
        }

        /// <summary>
        /// Cecil prefix target for btl_scrp.CheckForExpectedCharacters(int position, out CharacterId character).
        /// Returns true to bypass Memoria's character spoof and report actual party serial numbers.
        /// </summary>
        public static bool ShouldSuppressBattleCharacterSpoof()
        {
            try
            {
                int battleIndex = FF9StateSystem.Battle != null ? FF9StateSystem.Battle.battleMapIndex : -1;
                if (ShouldSuppressBattleCharacterSpoofForBattle(battleIndex))
                {
                    if (_lastLoggedSpoofSuppressionBattle != battleIndex)
                    {
                        _lastLoggedSpoofSuppressionBattle = battleIndex;
                        APBootstrap.Log($"[APPartyManager] Suppressed Memoria character spoof in Battle {battleIndex} so real party serial numbers are used.");
                    }
                    return true;
                }
                _lastLoggedSpoofSuppressionBattle = -1;
            }
            catch { }
            return false;
        }

        /// <summary>
        /// Returns true when <paramref name="fldMapNo"/> is one of the Prima Vista stage-play battle maps
        /// (Maps 60, 62, 67) where Zidane/Cinna/Marcus/Blank intentionally use Stage* "SFX" presets.
        /// </summary>
        public static bool IsStagePlayFieldMap(int fldMapNo)
        {
            return fldMapNo == 60 || fldMapNo == 62 || fldMapNo == 67;
        }

        /// <summary>
        /// Maps a temporary Prima Vista stage-play <see cref="CharacterPresetId"/> back to its normal preset.
        /// </summary>
        public static bool TryGetNormalPresetForStagePreset(CharacterPresetId preset, out CharacterPresetId normalPreset)
        {
            switch (preset)
            {
                case CharacterPresetId.StageZidane:
                    normalPreset = CharacterPresetId.Zidane;
                    return true;
                case CharacterPresetId.StageCinna:
                    normalPreset = CharacterPresetId.Cinna1;
                    return true;
                case CharacterPresetId.StageMarcus:
                    normalPreset = CharacterPresetId.Marcus1;
                    return true;
                case CharacterPresetId.StageBlank:
                    normalPreset = CharacterPresetId.Blank1;
                    return true;
                default:
                    normalPreset = preset;
                    return false;
            }
        }

        /// <summary>
        /// Restores any character stuck on a Prima Vista stage-play "SFX" preset back to their normal
        /// battle command preset (unless currently on a stage-play map and <paramref name="force"/> is false).
        /// </summary>
        public static int RestoreStagePlayCharacterPresets(bool force = false, int? fldMapNoOverride = null)
        {
            FF9StateGlobal ff9 = GetFF9State();
            if (ff9 == null)
                return 0;

            int mapNo = fldMapNoOverride ?? ff9.fldMapNo;
            if (!force && IsStagePlayFieldMap(mapNo))
                return 0;

            int restored = 0;
            var visited = new HashSet<PLAYER>();

            void TryRestorePlayer(PLAYER p)
            {
                if (p?.info == null || !visited.Add(p))
                    return;

                if (TryGetNormalPresetForStagePreset(p.info.menu_type, out CharacterPresetId normalPreset))
                {
                    CharacterPresetId oldPreset = p.info.menu_type;
                    p.info.menu_type = normalPreset;
                    restored++;
                    APBootstrap.Log($"[APPartyManager] Restored {p.info.slot_no} stage-play preset {oldPreset} -> {normalPreset} (map={mapNo}, force={force}).");
                }
            }

            if (ff9.player != null)
            {
                foreach (PLAYER p in ff9.player.Values)
                    TryRestorePlayer(p);
            }

            if (ff9.party?.member != null)
            {
                foreach (PLAYER p in ff9.party.member)
                    TryRestorePlayer(p);
            }

            return restored;
        }

        /// <summary>
        /// Global event flag index for <c>battle.GARNET_DEPRESS_FLAG</c> (Disc 3 mute/depressed state:
        /// disables Garnet's Trance gauge in <c>btl_init.OrganizePlayerData</c> and causes 25% action
        /// failure in <c>btl_cmd.CheckCommandCondition</c>).
        /// </summary>
        public const int GarnetDepressFlagIndex = 17;

        /// <summary>
        /// Global event flag index for <c>battle.GARNET_SUMMON_FLAG</c> (Disc 1 4x summon MP multiplier
        /// in <c>AbilityUI.GetMp</c>, <c>BattleHUD.GetActionMpCost</c>, and <c>btl_cmd.CheckMpCondition</c>).
        /// </summary>
        public const int GarnetSummonFlagIndex = 18;

        /// <summary>
        /// Clears FF9's story-script Garnet debuff flags from <paramref name="gEventGlobal"/> so
        /// Disc 1 / Disc 3 town visits do not leave Garnet permanently saddled with 4x summon MP costs
        /// or the Disc 3 "couldn't concentrate" / disabled Trance debuff.
        /// </summary>
        public static int ClearGarnetStoryDebuffFlags(byte[] gEventGlobal)
        {
            if (gEventGlobal == null)
                return 0;

            int cleared = 0;

            if (gEventGlobal.Length > GarnetDepressFlagIndex && gEventGlobal[GarnetDepressFlagIndex] != 0)
            {
                gEventGlobal[GarnetDepressFlagIndex] = 0;
                cleared++;
                APBootstrap.Log("[APPartyManager] Cleared Garnet Disc 3 depress flag (gEventGlobal[17] -> 0).");
            }

            if (gEventGlobal.Length > GarnetSummonFlagIndex && gEventGlobal[GarnetSummonFlagIndex] != 0)
            {
                gEventGlobal[GarnetSummonFlagIndex] = 0;
                cleared++;
                APBootstrap.Log("[APPartyManager] Cleared Garnet Disc 1 4x summon MP flag (gEventGlobal[18] -> 0).");
            }

            return cleared;
        }

        /// <summary>
        /// Clears FF9's story-script Garnet debuff flags from active event state (or <see cref="TestEventGlobalOverride"/>).
        /// </summary>
        public static int ClearGarnetStoryDebuffFlags()
        {
            if (TestEventGlobalOverride != null)
                return ClearGarnetStoryDebuffFlags(TestEventGlobalOverride);

            if (TestStateOverride != null)
                return 0;

            try
            {
                byte[] gEventGlobal = FF9StateSystem.EventState?.gEventGlobal;
                return ClearGarnetStoryDebuffFlags(gEventGlobal);
            }
            catch
            {
                return 0;
            }
        }

        private static CharacterId[] _preDesertPalaceParty = null;
        private static readonly CharacterId[] DesertPalaceCandleLeaders = new[]
        {
            CharacterId.Eiko,
            CharacterId.Vivi,
            CharacterId.Steiner,
            CharacterId.Freya
        };

        /// <summary>
        /// Returns true when at least one Desert Palace candle-capable character (Eiko, Vivi, Steiner, or Freya)
        /// is recruited.
        /// </summary>
        public static bool HasDesertPalaceCandleLeader()
        {
            foreach (CharacterId candidate in DesertPalaceCandleLeaders)
            {
                if (APReceiver.Instance == null || APReceiver.Instance.IsCharacterRecruited(candidate))
                    return true;
            }
            return false;
        }

        private static bool IsDesertPalaceCandleLeader(CharacterId charId)
        {
            foreach (CharacterId valid in DesertPalaceCandleLeaders)
            {
                if (charId == valid)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Ensures a Desert Palace-capable character (Eiko, Vivi, Steiner, or Freya) is in party slot 0
        /// so candle-lighting field scripts (Function *_15 / *_14) exist on Team Character 1 (250).
        /// Checks active party slots 1..3 first so the player's slot 1 choice takes priority.
        /// </summary>
        public static void SwapLeaderForDesertPalace()
        {
            FF9StateGlobal ff9 = GetFF9State();
            if (ff9?.party?.member == null || ff9.party.member.Length < 4)
                return;

            CharacterId currentLeader = ff9.party.member[0]?.info != null
                ? ff9.party.member[0].info.slot_no
                : CharacterId.NONE;

            CharacterId chosen = IsDesertPalaceCandleLeader(currentLeader)
                ? currentLeader
                : CharacterId.NONE;

            if (chosen == CharacterId.NONE)
            {
                for (int i = 1; i < 4; i++)
                {
                    CharacterId slotId = ff9.party.member[i]?.info != null
                        ? ff9.party.member[i].info.slot_no
                        : CharacterId.NONE;
                    if (IsDesertPalaceCandleLeader(slotId)
                        && (APReceiver.Instance == null || APReceiver.Instance.IsCharacterRecruited(slotId)))
                    {
                        chosen = slotId;
                        break;
                    }
                }
            }

            if (chosen == CharacterId.NONE)
            {
                foreach (CharacterId candidate in DesertPalaceCandleLeaders)
                {
                    if (APReceiver.Instance == null || APReceiver.Instance.IsCharacterRecruited(candidate))
                    {
                        chosen = candidate;
                        break;
                    }
                }
            }
            if (chosen == CharacterId.NONE)
                return;

            if (_preDesertPalaceParty == null)
            {
                _preDesertPalaceParty = new CharacterId[4];
                for (int i = 0; i < 4; i++)
                {
                    _preDesertPalaceParty[i] = ff9.party.member[i]?.info != null
                        ? ff9.party.member[i].info.slot_no
                        : CharacterId.NONE;
                }
            }

            int oldSlotOfChosen = -1;
            for (int i = 1; i < 4; i++)
            {
                if (ff9.party.member[i]?.info != null && ff9.party.member[i].info.slot_no == chosen)
                {
                    oldSlotOfChosen = i;
                    break;
                }
            }

            SetPartyAuthoritative(0, chosen);
            if (currentLeader != CharacterId.NONE && currentLeader != chosen)
            {
                if (oldSlotOfChosen > 0)
                {
                    SetPartyAuthoritative(oldSlotOfChosen, currentLeader);
                }
                else
                {
                    for (int i = 1; i < 4; i++)
                    {
                        if (ff9.party.member[i] == null)
                        {
                            SetPartyAuthoritative(i, currentLeader);
                            break;
                        }
                    }
                }
            }

            RecordPlayerParty();
            RefreshEnginePartyUID();
            APBootstrap.Log($"[APPartyManager] Swapped {chosen} into party slot 0 for Desert Palace candles (previous leader: {currentLeader}).");
        }

        /// <summary>
        /// Restores the pre-Desert Palace party arrangement upon exiting Desert Palace.
        /// </summary>
        public static void RestoreLeaderAfterDesertPalace()
        {
            if (_preDesertPalaceParty == null)
            {
                FF9StateGlobal ff9 = GetFF9State();
                if (ff9?.party?.member != null && ff9.party.member.Length >= 4)
                {
                    bool zidaneInParty = false;
                    for (int i = 0; i < 4; i++)
                    {
                        if (ff9.party.member[i]?.info != null && ff9.party.member[i].info.slot_no == CharacterId.Zidane)
                        {
                            zidaneInParty = true;
                            break;
                        }
                    }
                    if (!zidaneInParty)
                    {
                        CharacterId slot0 = ff9.party.member[0]?.info != null ? ff9.party.member[0].info.slot_no : CharacterId.NONE;
                        SetPartyAuthoritative(0, CharacterId.Zidane);
                        if (slot0 != CharacterId.NONE && slot0 != CharacterId.Zidane)
                        {
                            for (int i = 1; i < 4; i++)
                            {
                                if (ff9.party.member[i] == null)
                                {
                                    SetPartyAuthoritative(i, slot0);
                                    break;
                                }
                            }
                        }
                        RecordPlayerParty();
                        RefreshEnginePartyUID();
                    }
                }
                return;
            }

            CharacterId[] saved = _preDesertPalaceParty;
            _preDesertPalaceParty = null;

            for (int i = 0; i < 4; i++)
            {
                SetPartyAuthoritative(i, saved[i]);
            }
            RecordPlayerParty();
            RefreshEnginePartyUID();
            APBootstrap.Log($"[APPartyManager] Restored pre-Desert Palace party leader ({saved[0]}).");
        }

        /// <summary>
        /// Sanitizes PartySettingUI.Info when shown or confirmed so unrecruited characters are removed
        /// and required/exact party sizes never exceed available recruited characters.
        /// </summary>
        public static void OnBeforePartySettingShow(PartySettingUI ui)
        {
            if (ui == null)
                return;

            if (FF9StateSystem.Common?.FF9?.fldMapNo == 2928)
            {
                APEntranceManager.MarkHillOfDespairPartyMenuOpened();
            }

            SanitizePartySettingInfo(ui.Info);
        }

        public static void SanitizePartySettingInfo(FF9PARTY_INFO info, Func<CharacterId, bool> isRecruitedFilter = null)
        {
            if (info == null)
                return;

            Func<CharacterId, bool> isAllowed = cid =>
            {
                if (cid == CharacterId.NONE)
                    return false;
                if (isRecruitedFilter != null)
                    return isRecruitedFilter(cid);
                return APReceiver.Instance == null || APReceiver.Instance.IsCharacterRecruited(cid);
            };

            HashSet<CharacterId> available = new HashSet<CharacterId>();
            if (info.menu != null)
            {
                for (int i = 0; i < info.menu.Length; i++)
                {
                    CharacterId cid = info.menu[i];
                    if (isAllowed(cid) && available.Add(cid))
                        continue;
                    info.menu[i] = CharacterId.NONE;
                }
            }

            if (info.select != null)
            {
                for (int i = 0; i < info.select.Length; i++)
                {
                    CharacterId cid = info.select[i];
                    if (isAllowed(cid) && available.Add(cid))
                        continue;
                    info.select[i] = CharacterId.NONE;
                }
            }

            if (info.fix != null)
            {
                var toRemove = new List<CharacterId>();
                foreach (CharacterId cid in info.fix)
                {
                    if (!isAllowed(cid))
                        toRemove.Add(cid);
                    else
                        available.Add(cid);
                }
                foreach (CharacterId cid in toRemove)
                {
                    info.fix.Remove(cid);
                }
            }

            if (info.menu != null && info.menu.Length > 0)
            {
                bool hasMenuMember = false;
                for (int i = 0; i < info.menu.Length; i++)
                {
                    if (info.menu[i] != CharacterId.NONE)
                    {
                        hasMenuMember = true;
                        break;
                    }
                }
                if (!hasMenuMember)
                {
                    CharacterId fallback = CharacterId.NONE;
                    if (info.select != null)
                    {
                        for (int i = 0; i < info.select.Length; i++)
                        {
                            if (info.select[i] != CharacterId.NONE)
                            {
                                fallback = info.select[i];
                                info.select[i] = CharacterId.NONE;
                                break;
                            }
                        }
                    }
                    if (fallback == CharacterId.NONE && SavedParty != null)
                    {
                        for (int i = 0; i < SavedParty.Length; i++)
                        {
                            if (isAllowed(SavedParty[i]))
                            {
                                fallback = SavedParty[i];
                                available.Add(fallback);
                                break;
                            }
                        }
                    }
                    if (fallback == CharacterId.NONE && isAllowed(CharacterId.Zidane))
                    {
                        fallback = CharacterId.Zidane;
                        available.Add(fallback);
                    }
                    if (fallback != CharacterId.NONE)
                    {
                        info.menu[0] = fallback;
                    }
                }
            }

            int maxPossible = Math.Min(4, available.Count);
            if (info.party_ct > maxPossible)
                info.party_ct = maxPossible;
            if (info.exact_party_ct >= 0 && info.exact_party_ct > maxPossible)
                info.exact_party_ct = maxPossible;
            if (info.exact_party_ct >= 0 && info.party_ct > info.exact_party_ct)
                info.party_ct = info.exact_party_ct;
        }
    }
}
