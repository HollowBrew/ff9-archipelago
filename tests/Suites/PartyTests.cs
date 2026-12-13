using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Memoria.Archipelago;
using Memoria.Data;

namespace Memoria.Archipelago.Tests.Suites
{
    [TestSuite(6, "Party Protection")]
    public static class PartyTests
    {
        // Test 25: APPartyManager story party protection & Cecil detour signature parity
        [TestCase(1, "[TEST 25] APPartyManager story party protection & detour signatures")]
        public static void Test25_StoryPartyProtectionAndDetourSignatures()
        {

            if (APPartyManager.SavedParty == null || APPartyManager.SavedParty.Length != 4 || APPartyManager.SavedParty[0] != Memoria.Data.CharacterId.Zidane)
                throw new Exception("APPartyManager.SavedParty should default to Zidane in slot 0.");

            // Null-safety outside Unity runtime
            APPartyManager.RecordPlayerParty();
            APPartyManager.EnforceCleanPartyState();
            APPartyManager.Detour_FF9Play_SetParty(-1, Memoria.Data.CharacterId.Vivi);
            APPartyManager.Detour_FF9Play_SetParty(0, Memoria.Data.CharacterId.Vivi);
            APPartyManager.Detour_FF9Play_Add(null);

            APReceiver.Instance.ResetRecruitment();
            var unrecruitedPlayer = new PLAYER { info = new PLAYER_INFO(Memoria.Data.CharacterId.Steiner, Memoria.Data.CharacterSerialNumber.STEINER_OUTDOOR, 0, 0, 0, Memoria.Data.CharacterPresetId.Steiner) };
            unrecruitedPlayer.info.party = 0;
            APPartyManager.Detour_FF9Play_Add(unrecruitedPlayer);
            if (unrecruitedPlayer.info.party != 0)
                throw new Exception("Unrecruited Steiner should have been suppressed by Detour_FF9Play_Add.");

            var zidanePlayer = new PLAYER { info = new PLAYER_INFO(Memoria.Data.CharacterId.Zidane, Memoria.Data.CharacterSerialNumber.ZIDANE_DAGGER, 0, 0, 0, Memoria.Data.CharacterPresetId.Zidane) };
            zidanePlayer.info.party = 0;
            APPartyManager.Detour_FF9Play_Add(zidanePlayer);
            if (zidanePlayer.info.party != 1)
                throw new Exception("Recruited Zidane should have info.party set to 1 by Detour_FF9Play_Add.");

            // Verify detour method signatures match ff9play methods in Assembly-CSharp.dll
            var setPartyOrig = typeof(ff9play).GetMethod("FF9Play_SetParty", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            var setPartyDetour = typeof(APPartyManager).GetMethod("Detour_FF9Play_SetParty", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (setPartyOrig == null || setPartyDetour == null)
                throw new Exception("Missing FF9Play_SetParty or Detour_FF9Play_SetParty.");
            if (setPartyOrig.ReturnType != setPartyDetour.ReturnType || setPartyOrig.GetParameters().Length != setPartyDetour.GetParameters().Length)
                throw new Exception("Detour_FF9Play_SetParty signature mismatch against ff9play.FF9Play_SetParty.");
            for (int i = 0; i < setPartyOrig.GetParameters().Length; i++)
            {
                if (setPartyOrig.GetParameters()[i].ParameterType != setPartyDetour.GetParameters()[i].ParameterType)
                    throw new Exception($"Detour_FF9Play_SetParty param {i} mismatch.");
            }

            var addOrig = typeof(ff9play).GetMethod("FF9Play_Add", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            var addDetour = typeof(APPartyManager).GetMethod("Detour_FF9Play_Add", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (addOrig == null || addDetour == null)
                throw new Exception("Missing FF9Play_Add or Detour_FF9Play_Add.");
            if (addOrig.ReturnType != addDetour.ReturnType || addOrig.GetParameters().Length != addDetour.GetParameters().Length)
                throw new Exception("Detour_FF9Play_Add signature mismatch against ff9play.FF9Play_Add.");
            for (int i = 0; i < addOrig.GetParameters().Length; i++)
            {
                if (addOrig.GetParameters()[i].ParameterType != addDetour.GetParameters()[i].ParameterType)
                    throw new Exception($"Detour_FF9Play_Add param {i} mismatch.");
            }

            // Verify APAutoPatcher.IsAlreadyPatched rejects an unpatched/partially-patched DLL
            string tempStubDll = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ap_stub_test.dll");
            try
            {
                System.IO.File.WriteAllText(tempStubDll, "Detour_FF9Item_Add_Generic APLocationInterceptor");
                if (APAutoPatcher.IsAlreadyPatched(tempStubDll))
                    throw new Exception("IsAlreadyPatched must return false when Detour_FF9Play_SetParty/Add are missing.");
                System.IO.File.WriteAllText(tempStubDll, "Detour_FF9Item_Add_Generic Detour_SetNextMap OnWorldMapInitialize Detour_FF9Play_SetParty Detour_FF9Play_Add");
                if (APAutoPatcher.IsAlreadyPatched(tempStubDll))
                    throw new Exception("IsAlreadyPatched must return false when save/load hooks are missing.");
                System.IO.File.WriteAllText(tempStubDll, "Detour_FF9Item_Add_Generic Detour_SetNextMap OnWorldMapInitialize Detour_FF9Play_SetParty Detour_FF9Play_Add OnSaveCompleted OnLoadCompleted OnAutosaveCompleted OnAutoloadCompleted");
                if (APAutoPatcher.IsAlreadyPatched(tempStubDll))
                    throw new Exception("IsAlreadyPatched must return false when EnsureBattlePartyReady is missing.");
                System.IO.File.WriteAllText(tempStubDll, "Detour_FF9Item_Add_Generic Detour_FF9ChangeMap OnWorldMapInitialize Detour_FF9Play_SetParty Detour_FF9Play_Add Detour_FF9Play_Delete OnSaveCompleted OnLoadCompleted OnAutosaveCompleted OnAutoloadCompleted EnsureBattlePartyReady RewriteDialogPhraseIfPending Detour_AddGil SafeAddAnimationClip");
                if (APAutoPatcher.IsAlreadyPatched(tempStubDll))
                    throw new Exception("IsAlreadyPatched must return false for legacy Detour_FF9ChangeMap without Detour_SetNextMap.");
                string allHooksSig = "Detour_FF9Item_Add_Generic Detour_SetNextMap FilterFrameResult CheckUserControl Detour_w_frameChocoboCheck FilterServiceEventsResult OnWorldMapInitialize Detour_FF9Play_SetParty Detour_FF9Play_Add Detour_FF9Play_Delete FilterFF9PlayChangeEquipSet OnPostSetupPartyUID OnBeforeGetObjByUID ShouldBypassEmptyPartySlotRequest EnsureBattlePartyReady OnBeforePartySettingShow ShouldSuppressBattleCharacterSpoof OnAfterSetTargetHelp OnAfterUpdateTargetStates OnBattleEnd OnNewGameClicked SafeAddAnimationClip SafeGetCharPtr SafeShadowOffField SafeShadowOnField OnSaveCompleted OnAutosaveCompleted OnLoadCompleted OnAutoloadCompleted CheckTitleNewGameAllowed CheckTitleLoadAllowed OnTitleUIUpdate OnBeforeShopInitializeData OnAfterShopDisplayList OnAfterShopDisplayItemDetail OnAfterShopStartCountItem OnAfterShopDisplayConfirmDialog OnBeforeShopKeyConfirm OnBeforeShopDisplayCharacterInfo Detour_AddGil GetCustomImportantItemName GetCustomImportantItemHelp RewriteDialogPhraseIfPending OnDialogSetPhrase OnAfterGetChoose OnQuadMistSetCard OnQuadMistAddCard OnBeforeBattleSetBonus OnAfterEnemyDataLoad GetEffectiveFrogIncrement AdjustEventVariableWrite";
                System.IO.File.WriteAllText(tempStubDll, allHooksSig);
                if (!APAutoPatcher.IsAlreadyPatched(tempStubDll))
                    throw new Exception("IsAlreadyPatched must return true when all required detours are present.");
            }
            finally
            {
                try { System.IO.File.Delete(tempStubDll); } catch { }
            }

        }

        // Test 27: Duplicate Character Clone Prevention in Active Party Slots
        [TestCase(2, "[TEST 27] Duplicate character clone prevention in active party slots")]
        public static void Test27_DuplicateCharacterClonePrevention()
        {
            var receiver = APReceiver.Instance;
            var prevOverride = APPartyManager.TestStateOverride;

            try
            {
                var mockFF9 = new FF9StateGlobal();
                var zidane = new PLAYER { info = new PLAYER_INFO(CharacterId.Zidane, CharacterSerialNumber.ZIDANE_DAGGER, 0, 0, 0, CharacterPresetId.Zidane) };
                var cinna = new PLAYER { info = new PLAYER_INFO(CharacterId.Cinna, CharacterSerialNumber.CINNA, 0, 0, 0, CharacterPresetId.Cinna1) };
                var vivi = new PLAYER { info = new PLAYER_INFO(CharacterId.Vivi, CharacterSerialNumber.VIVI, 0, 0, 0, CharacterPresetId.Vivi) };

                mockFF9.player[CharacterId.Zidane] = zidane;
                mockFF9.player[CharacterId.Cinna] = cinna;
                mockFF9.player[CharacterId.Vivi] = vivi;
                mockFF9.party.member[0] = zidane;
                zidane.info.party = 1;

                APPartyManager.TestStateOverride = mockFF9;
                APSaveManager.OnNewGame();

                // 1. Recruiting Cinna 3 times must only place Cinna into ONE slot (slot 1), never 3 Cinnas
                receiver.RecruitCharacter(CharacterId.Cinna, "Cinna", "Player1");
                receiver.RecruitCharacter(CharacterId.Cinna, "Cinna", "Player1");
                receiver.RecruitCharacter(CharacterId.Cinna, "Cinna", "Player1");

                int cinnaCount = 0;
                for (int s = 0; s < 4; s++)
                {
                    if (mockFF9.party.member[s]?.info?.slot_no == CharacterId.Cinna)
                        cinnaCount++;
                }
                if (cinnaCount != 1)
                    throw new Exception($"Expected exactly 1 Cinna in active party after 3 recruit calls, found {cinnaCount}.");
                if (mockFF9.party.member[1] != cinna || mockFF9.party.member[2] != null || mockFF9.party.member[3] != null)
                    throw new Exception("Cinna should occupy slot 1 only, leaving slots 2 and 3 empty.");

                // 2. Detour_FF9Play_SetParty placing Cinna in slot 2 must clear slot 1 so Cinna never exists in 2 slots
                APPartyManager.Detour_FF9Play_SetParty(2, CharacterId.Cinna);
                if (mockFF9.party.member[1] != null || mockFF9.party.member[2] != cinna)
                    throw new Exception("Detour_FF9Play_SetParty did not clear prior Cinna slot when moving to slot 2.");

                // 3. EnforceCleanPartyState must purge cloned party members (e.g. [Zidane, Cinna, Cinna, Cinna])
                mockFF9.party.member[1] = cinna;
                mockFF9.party.member[2] = cinna;
                mockFF9.party.member[3] = cinna;
                APPartyManager.EnforceCleanPartyState();

                cinnaCount = 0;
                for (int s = 0; s < 4; s++)
                {
                    if (mockFF9.party.member[s]?.info?.slot_no == CharacterId.Cinna)
                        cinnaCount++;
                }
                if (cinnaCount != 1)
                    throw new Exception($"EnforceCleanPartyState left {cinnaCount} Cinnas in party; expected 1.");
                if (mockFF9.party.member[1] != cinna || mockFF9.party.member[2] != null || mockFF9.party.member[3] != null)
                    throw new Exception("EnforceCleanPartyState did not nullify duplicate slots 2 and 3.");
                if (cinna.info.party != 1)
                    throw new Exception("EnforceCleanPartyState must keep info.party == 1 for the surviving Cinna.");

                // 4. Recruiting Vivi after Cinna fills slot 2 cleanly
                receiver.RecruitCharacter(CharacterId.Vivi, "Vivi", "Player1");
                if (mockFF9.party.member[2] != vivi || mockFF9.party.member[3] != null)
                    throw new Exception("Expected Vivi to fill empty slot 2 cleanly.");
            }
            finally
            {
                APPartyManager.TestStateOverride = prevOverride;
                APSaveManager.OnNewGame();
            }

        }

        // Test 28: Pre-Battle Empty Party Prevention & Immediate Fallback Leader Restoration
        [TestCase(3, "[TEST 28] Pre-battle empty party prevention in Detour_FF9Play_SetParty & EnsureBattlePartyReady")]
        public static void Test28_PreBattleEmptyPartyAndFallbackLeader()
        {
            var receiver = APReceiver.Instance;
            var prevOverride = APPartyManager.TestStateOverride;
            bool prevSuspended = APPartyManager.IsPartyRestorationSuspended;

            try
            {
                if (APPartyManager.HasAnyActivePartyMember(null))
                    throw new Exception("HasAnyActivePartyMember(null) must return false.");
                if (APPartyManager.HasAnyActivePartyMember(new PLAYER[4]))
                    throw new Exception("HasAnyActivePartyMember(empty) must return false.");

                var mockFF9 = new FF9StateGlobal();
                var zidane = new PLAYER { info = new PLAYER_INFO(CharacterId.Zidane, CharacterSerialNumber.ZIDANE_DAGGER, 0, 0, 0, CharacterPresetId.Zidane) };
                var vivi = new PLAYER { info = new PLAYER_INFO(CharacterId.Vivi, CharacterSerialNumber.VIVI, 0, 0, 0, CharacterPresetId.Vivi) };
                var steiner = new PLAYER { info = new PLAYER_INFO(CharacterId.Steiner, CharacterSerialNumber.STEINER_OUTDOOR, 0, 0, 0, CharacterPresetId.Steiner) };
                var cinna = new PLAYER { info = new PLAYER_INFO(CharacterId.Cinna, CharacterSerialNumber.CINNA, 0, 0, 0, CharacterPresetId.Cinna1) };

                mockFF9.player[CharacterId.Zidane] = zidane;
                mockFF9.player[CharacterId.Vivi] = vivi;
                mockFF9.player[CharacterId.Steiner] = steiner;
                mockFF9.player[CharacterId.Cinna] = cinna;

                APPartyManager.TestStateOverride = mockFF9;
                APPartyManager.IsPartyRestorationSuspended = false;
                APSaveManager.OnNewGame();
                receiver.RecruitCharacter(CharacterId.Vivi, "Vivi", "Player1");

                // Snapshot SavedParty = [Vivi, Zidane, NONE, NONE]
                mockFF9.party.member[0] = vivi;
                mockFF9.party.member[1] = zidane;
                mockFF9.party.member[2] = null;
                mockFF9.party.member[3] = null;
                vivi.info.party = 1;
                zidane.info.party = 1;
                APPartyManager.RecordPlayerParty();

                if (!APPartyManager.HasAnyActivePartyMember(mockFF9.party.member))
                    throw new Exception("HasAnyActivePartyMember should return true when party is populated.");

                // 1. Cutscene clears all 4 slots to NONE: must never leave party.member[0..3] empty
                vivi.info.party = 0;
                for (int s = 0; s < 4; s++)
                {
                    APPartyManager.Detour_FF9Play_SetParty(s, CharacterId.NONE);
                    if (!APPartyManager.HasAnyActivePartyMember(mockFF9.party.member))
                        throw new Exception($"Party became completely empty after clearing slot {s} to NONE.");
                }
                if (mockFF9.party.member[0] != vivi || vivi.info.party != 1)
                    throw new Exception("Expected recruited SavedParty[0] (Vivi) to be restored immediately to slot 0 with info.party == 1.");

                // 2. Cutscene clears party then tries to force unrecruited characters (Steiner, Cinna, Vivi)
                // Also test starting from completely empty party + unrecruited SetParty call
                Array.Clear(mockFF9.party.member, 0, 4);
                zidane.info.party = 0;
                APSaveManager.OnNewGame(); // Reset recruitment (only Zidane recruited, Vivi no longer recruited)
                APPartyManager.Detour_FF9Play_SetParty(0, CharacterId.Steiner);
                APPartyManager.Detour_FF9Play_SetParty(1, CharacterId.Cinna);
                APPartyManager.Detour_FF9Play_SetParty(2, CharacterId.Vivi);
                APPartyManager.Detour_FF9Play_SetParty(3, CharacterId.NONE);

                if (!APPartyManager.HasAnyActivePartyMember(mockFF9.party.member))
                    throw new Exception("Party became completely empty after suppressing unrecruited characters.");
                if (mockFF9.party.member[0] != zidane || zidane.info.party != 1)
                    throw new Exception("Expected fallback leader Zidane to be placed in slot 0 with info.party == 1 when SavedParty[0] is unrecruited.");
                for (int s = 1; s < 4; s++)
                {
                    if (mockFF9.party.member[s] != null)
                        throw new Exception($"Expected slot {s} to remain null when unrecruited character was suppressed.");
                }

                // 3. EnsureBattlePartyReady guarantees valid recruited PLAYER in slot 0 even if unrecruited char snuck in
                mockFF9.party.member[0] = steiner;
                steiner.info.party = 1;
                mockFF9.party.member[1] = null;
                APPartyManager.EnsureBattlePartyReady();
                if (mockFF9.party.member[0] != zidane || zidane.info.party != 1)
                    throw new Exception("EnsureBattlePartyReady failed to replace unrecruited slot 0 with recruited leader Zidane.");

                // 4. EnsureBattlePartyReady guarantees slot 0 even when IsPartyRestorationSuspended is true
                Array.Clear(mockFF9.party.member, 0, 4);
                zidane.info.party = 0;
                APPartyManager.IsPartyRestorationSuspended = true;
                APPartyManager.EnsureBattlePartyReady();
                if (mockFF9.party.member[0] != zidane || zidane.info.party != 1)
                    throw new Exception("EnsureBattlePartyReady must guarantee slot 0 even if party restoration was suspended.");
            }
            finally
            {
                APPartyManager.IsPartyRestorationSuspended = prevSuspended;
                APPartyManager.TestStateOverride = prevOverride;
                APSaveManager.OnNewGame();
            }

        }

        // Test 33: Absolute Party Lock (cutscene RecordPlayerParty guard + 4-slot force-restore)
        [TestCase(4, "[TEST 33] Absolute Party Lock protects SavedParty & restores all 4 slots")]
        public static void Test33_AbsolutePartyLockRestoresFourSlots()
        {
            var receiver = APReceiver.Instance;
            var prevOverride = APPartyManager.TestStateOverride;
            var prevUserControl = APPartyManager.TestUserControlOverride;
            bool prevSuspended = APPartyManager.IsPartyRestorationSuspended;

            try
            {
                var mockFF9 = new FF9StateGlobal();
                var zidane = new PLAYER { info = new PLAYER_INFO(CharacterId.Zidane, CharacterSerialNumber.ZIDANE_DAGGER, 0, 0, 0, CharacterPresetId.Zidane) };
                var vivi = new PLAYER { info = new PLAYER_INFO(CharacterId.Vivi, CharacterSerialNumber.VIVI, 0, 0, 0, CharacterPresetId.Vivi) };
                var cinna = new PLAYER { info = new PLAYER_INFO(CharacterId.Cinna, CharacterSerialNumber.CINNA, 0, 0, 0, CharacterPresetId.Cinna1) };
                var steiner = new PLAYER { info = new PLAYER_INFO(CharacterId.Steiner, CharacterSerialNumber.STEINER_OUTDOOR, 0, 0, 0, CharacterPresetId.Steiner) };

                mockFF9.player[CharacterId.Zidane] = zidane;
                mockFF9.player[CharacterId.Vivi] = vivi;
                mockFF9.player[CharacterId.Cinna] = cinna;
                mockFF9.player[CharacterId.Steiner] = steiner;

                APPartyManager.TestStateOverride = mockFF9;
                APPartyManager.IsPartyRestorationSuspended = false;
                APSaveManager.OnNewGame();
                receiver.RecruitCharacter(CharacterId.Vivi, "Vivi", "Player1");
                receiver.RecruitCharacter(CharacterId.Cinna, "Cinna", "Player1");

                // Snapshot [Zidane, Vivi, Cinna, NONE] with user control active
                APPartyManager.TestUserControlOverride = true;
                mockFF9.party.member[0] = zidane;
                mockFF9.party.member[1] = vivi;
                mockFF9.party.member[2] = cinna;
                mockFF9.party.member[3] = null;
                APPartyManager.RecordPlayerParty();

                if (APPartyManager.SavedParty[0] != CharacterId.Zidane ||
                    APPartyManager.SavedParty[1] != CharacterId.Vivi ||
                    APPartyManager.SavedParty[2] != CharacterId.Cinna)
                    throw new Exception("SavedParty did not record [Zidane, Vivi, Cinna, NONE] when user had control.");

                // 1. Cutscene wipes party while GetUserControl() == false: RecordPlayerParty must ignore it
                APPartyManager.TestUserControlOverride = false;
                mockFF9.party.member[0] = steiner; // unrecruited story char
                mockFF9.party.member[1] = null;
                mockFF9.party.member[2] = null;
                mockFF9.party.member[3] = null;
                APPartyManager.RecordPlayerParty();

                if (APPartyManager.SavedParty[0] != CharacterId.Zidane ||
                    APPartyManager.SavedParty[1] != CharacterId.Vivi ||
                    APPartyManager.SavedParty[2] != CharacterId.Cinna)
                    throw new Exception("RecordPlayerParty overwrote SavedParty during cutscene (GetUserControl == false).");

                // 2. Field control returns -> EnforceCleanPartyState must restore all 4 slots from SavedParty
                APPartyManager.TestUserControlOverride = true;
                APPartyManager.EnforceCleanPartyState();

                if (mockFF9.party.member[0] != zidane ||
                    mockFF9.party.member[1] != vivi ||
                    mockFF9.party.member[2] != cinna ||
                    mockFF9.party.member[3] != null)
                    throw new Exception("EnforceCleanPartyState failed to restore full [Zidane, Vivi, Cinna, NONE] party.");
            }
            finally
            {
                APPartyManager.IsPartyRestorationSuspended = prevSuspended;
                APPartyManager.TestUserControlOverride = prevUserControl;
                APPartyManager.TestStateOverride = prevOverride;
                APSaveManager.OnNewGame();
            }

        }

        // Test 34: Reserve roster (>4 members) & Detour_FF9Play_Delete protection (Evil Forest / Map 206)
        [TestCase(5, "[TEST 34] Reserve roster (>4 members) & FF9Play_Delete protection")]
        public static void Test34_ReserveRosterAndDeleteProtection()
        {
            var receiver = APReceiver.Instance;
            var prevOverride = APPartyManager.TestStateOverride;
            var prevUserControl = APPartyManager.TestUserControlOverride;
            bool prevSuspended = APPartyManager.IsPartyRestorationSuspended;

            try
            {
                var mockFF9 = new FF9StateGlobal();
                var zidane = new PLAYER { info = new PLAYER_INFO(CharacterId.Zidane, CharacterSerialNumber.ZIDANE_DAGGER, 0, 0, 0, CharacterPresetId.Zidane) };
                var vivi = new PLAYER { info = new PLAYER_INFO(CharacterId.Vivi, CharacterSerialNumber.VIVI, 0, 0, 0, CharacterPresetId.Vivi) };
                var steiner = new PLAYER { info = new PLAYER_INFO(CharacterId.Steiner, CharacterSerialNumber.STEINER_OUTDOOR, 0, 0, 0, CharacterPresetId.Steiner) };
                var freya = new PLAYER { info = new PLAYER_INFO(CharacterId.Freya, CharacterSerialNumber.FREIJA, 0, 0, 0, CharacterPresetId.Freya) };
                var cinna = new PLAYER { info = new PLAYER_INFO(CharacterId.Cinna, CharacterSerialNumber.CINNA, 0, 0, 0, CharacterPresetId.Cinna1) };
                var marcus = new PLAYER { info = new PLAYER_INFO(CharacterId.Marcus, CharacterSerialNumber.MARCUS, 0, 0, 0, CharacterPresetId.Marcus1) };

                mockFF9.player[CharacterId.Zidane] = zidane;
                mockFF9.player[CharacterId.Vivi] = vivi;
                mockFF9.player[CharacterId.Steiner] = steiner;
                mockFF9.player[CharacterId.Freya] = freya;
                mockFF9.player[CharacterId.Cinna] = cinna;
                mockFF9.player[CharacterId.Marcus] = marcus;

                APPartyManager.TestStateOverride = mockFF9;
                APPartyManager.TestUserControlOverride = true;
                APPartyManager.IsPartyRestorationSuspended = false;
                APSaveManager.OnNewGame();

                // Recruit 5 characters: Zidane, Vivi, Steiner, Freya in active slots 0..3; Cinna in reserves (#5)
                // Marcus remains unrecruited.
                mockFF9.party.member[0] = zidane;
                zidane.info.party = 1;
                receiver.RecruitCharacter(CharacterId.Vivi, "Vivi", "Player1");
                receiver.RecruitCharacter(CharacterId.Steiner, "Steiner", "Player1");
                receiver.RecruitCharacter(CharacterId.Freya, "Freya", "Player1");
                receiver.RecruitCharacter(CharacterId.Cinna, "Cinna", "Player1");

                if (cinna.info.party != 1)
                    throw new Exception("Cinna should have info.party == 1 in reserves.");

                // 1. Detour_FF9Play_Delete must NOT remove recruited Cinna
                APPartyManager.Detour_FF9Play_Delete(cinna);
                if (cinna.info.party != 1)
                    throw new Exception("Detour_FF9Play_Delete removed recruited Cinna from reserves.");

                // 2. Story script directly wipes Cinna's info.party = 0 and flags unrecruited Marcus info.party = 1
                cinna.info.party = 0;
                marcus.info.party = 1;
                APPartyManager.EnforceCleanPartyState();

                if (cinna.info.party != 1)
                    throw new Exception("EnforceCleanPartyState failed to restore recruited reserve Cinna (info.party = 1).");
                if (marcus.info.party != 0)
                    throw new Exception("EnforceCleanPartyState failed to strip unrecruited Marcus (info.party = 0).");
            }
            finally
            {
                APPartyManager.IsPartyRestorationSuspended = prevSuspended;
                APPartyManager.TestUserControlOverride = prevUserControl;
                APPartyManager.TestStateOverride = prevOverride;
                APSaveManager.OnNewGame();
            }

        }

        // Test 35: Cutscene/battle script party lock (Plant Brain: prevent removing Zidane or forcing Blank)
        [TestCase(6, "[TEST 35] Cutscene/battle script party lock (Plant Brain Zidane/Blank)")]
        public static void Test35_CutsceneBattleScriptPartyLock()
        {
            var receiver = APReceiver.Instance;
            var prevOverride = APPartyManager.TestStateOverride;
            var prevUserControl = APPartyManager.TestUserControlOverride;
            bool prevSuspended = APPartyManager.IsPartyRestorationSuspended;

            try
            {
                var mockFF9 = new FF9StateGlobal();
                var zidane = new PLAYER { info = new PLAYER_INFO(CharacterId.Zidane, CharacterSerialNumber.ZIDANE_DAGGER, 0, 0, 0, CharacterPresetId.Zidane) };
                var vivi = new PLAYER { info = new PLAYER_INFO(CharacterId.Vivi, CharacterSerialNumber.VIVI, 0, 0, 0, CharacterPresetId.Vivi) };
                var steiner = new PLAYER { info = new PLAYER_INFO(CharacterId.Steiner, CharacterSerialNumber.STEINER_OUTDOOR, 0, 0, 0, CharacterPresetId.Steiner) };
                var blank = new PLAYER { info = new PLAYER_INFO(CharacterId.Blank, CharacterSerialNumber.BLANK, 0, 0, 0, CharacterPresetId.Blank1) };

                mockFF9.player[CharacterId.Zidane] = zidane;
                mockFF9.player[CharacterId.Vivi] = vivi;
                mockFF9.player[CharacterId.Steiner] = steiner;
                mockFF9.player[CharacterId.Blank] = blank;

                APPartyManager.TestStateOverride = mockFF9;
                APPartyManager.TestUserControlOverride = true;
                APPartyManager.IsPartyRestorationSuspended = false;
                APSaveManager.OnNewGame();

                mockFF9.party.member[0] = zidane;
                zidane.info.party = 1;
                receiver.RecruitCharacter(CharacterId.Vivi, "Vivi", "Player1");
                receiver.RecruitCharacter(CharacterId.Steiner, "Steiner", "Player1");
                APPartyManager.RecordPlayerParty(true);

                // Simulate battle/cutscene script (btlMapNo != 0, even with TestUserControlOverride = null)
                APPartyManager.TestUserControlOverride = null;
                mockFF9.btlMapNo = 300;

                // Script tries to remove Zidane from slot 0
                APPartyManager.Detour_FF9Play_SetParty(0, CharacterId.NONE);
                if (mockFF9.party.member[0] != zidane)
                    throw new Exception("Script was able to remove Zidane from slot 0 without user control.");

                // Script tries to add unrecruited Blank into slot 3
                APPartyManager.Detour_FF9Play_SetParty(3, CharacterId.Blank);
                if (mockFF9.party.member[3] != null)
                    throw new Exception("Unrecruited Blank was allowed into slot 3.");

                // Script tries to overwrite slot 0 with recruited Vivi
                APPartyManager.Detour_FF9Play_SetParty(0, CharacterId.Vivi);
                if (mockFF9.party.member[0] != zidane || mockFF9.party.member[1] != vivi)
                    throw new Exception("Script overwrote slot 0 without user control.");
            }
            finally
            {
                APPartyManager.IsPartyRestorationSuspended = prevSuspended;
                APPartyManager.TestUserControlOverride = prevUserControl;
                APPartyManager.TestStateOverride = prevOverride;
                APSaveManager.OnNewGame();
            }

        }

        // Test 62: BUG-043 Stage-Play "SFX" Preset Restoration
        [TestCase(7, "[TEST 62] BUG-043 stage-play 'SFX' preset restoration")]
        public static void Test62_Bug043StagePlaySfxPresetRestoration()
        {

            if (!APPartyManager.IsStagePlayFieldMap(60)
                || !APPartyManager.IsStagePlayFieldMap(62)
                || !APPartyManager.IsStagePlayFieldMap(67)
                || APPartyManager.IsStagePlayFieldMap(0)
                || APPartyManager.IsStagePlayFieldMap(100)
                || APPartyManager.IsStagePlayFieldMap(201))
            {
                throw new Exception("IsStagePlayFieldMap returned unexpected result.");
            }

            var prevOverride = APPartyManager.TestStateOverride;
            try
            {
                var mockFF9 = new FF9StateGlobal();
                var zidane = new PLAYER { info = new PLAYER_INFO(CharacterId.Zidane, CharacterSerialNumber.ZIDANE_DAGGER, 0, 0, 0, CharacterPresetId.StageZidane) };
                var cinna = new PLAYER { info = new PLAYER_INFO(CharacterId.Cinna, CharacterSerialNumber.CINNA, 0, 0, 0, CharacterPresetId.StageCinna) };
                var marcus = new PLAYER { info = new PLAYER_INFO(CharacterId.Marcus, CharacterSerialNumber.MARCUS, 0, 0, 0, CharacterPresetId.StageMarcus) };
                var blank = new PLAYER { info = new PLAYER_INFO(CharacterId.Blank, CharacterSerialNumber.BLANK, 0, 0, 0, CharacterPresetId.StageBlank) };

                mockFF9.player[CharacterId.Zidane] = zidane;
                mockFF9.player[CharacterId.Cinna] = cinna;
                mockFF9.player[CharacterId.Marcus] = marcus;
                mockFF9.player[CharacterId.Blank] = blank;
                mockFF9.party.member[0] = zidane;
                zidane.info.party = 1;

                APPartyManager.TestStateOverride = mockFF9;

                // 1. Inside stage-play map (62), force=false must leave all stage presets intact
                if (APPartyManager.RestoreStagePlayCharacterPresets(force: false, fldMapNoOverride: 62) != 0
                    || zidane.info.menu_type != CharacterPresetId.StageZidane
                    || cinna.info.menu_type != CharacterPresetId.StageCinna
                    || marcus.info.menu_type != CharacterPresetId.StageMarcus
                    || blank.info.menu_type != CharacterPresetId.StageBlank)
                {
                    throw new Exception("Stage-play presets must remain active on Map 62 when force=false.");
                }

                // 2. Outside stage-play maps (World Map 0), all 4 presets restore to normal
                int restoredWorld = APPartyManager.RestoreStagePlayCharacterPresets(force: false, fldMapNoOverride: 0);
                if (restoredWorld != 4
                    || zidane.info.menu_type != CharacterPresetId.Zidane
                    || cinna.info.menu_type != CharacterPresetId.Cinna1
                    || marcus.info.menu_type != CharacterPresetId.Marcus1
                    || blank.info.menu_type != CharacterPresetId.Blank1)
                {
                    throw new Exception($"Expected 4 restored stage presets on World Map, got {restoredWorld}.");
                }

                // 3. force=true overrides even on stage-play map (60)
                zidane.info.menu_type = CharacterPresetId.StageZidane;
                if (APPartyManager.RestoreStagePlayCharacterPresets(force: true, fldMapNoOverride: 60) != 1
                    || zidane.info.menu_type != CharacterPresetId.Zidane)
                {
                    throw new Exception("force=true failed to restore StageZidane on Map 60.");
                }

                // 4. EnsureBattlePartyReady self-heals StageZidane on non-stage maps (default fldMapNo=0)
                zidane.info.menu_type = CharacterPresetId.StageZidane;
                APPartyManager.EnsureBattlePartyReady();
                if (zidane.info.menu_type != CharacterPresetId.Zidane)
                {
                    throw new Exception("EnsureBattlePartyReady failed to restore StageZidane on non-stage map.");
                }
            }
            finally
            {
                APPartyManager.TestStateOverride = prevOverride;
            }

        }

        // Test 63: World Map Battle Mode Detection & Free Holy Bell Kupo Nut Guard
        [TestCase(8, "[TEST 63] IsActiveBattleMode & Gizamaluke Holy Bell Kupo Nut guard")]
        public static void Test63_IsActiveBattleModeAndHolyBellKupoNutGuard()
        {

            if (!APBootstrap.IsActiveBattleMode(EventEngine.modeBattle, EventEngine.modeField)
                || !APBootstrap.IsActiveBattleMode(EventEngine.modeField, EventEngine.modeBattle)
                || !APBootstrap.IsActiveBattleMode(EventEngine.modeWorld, EventEngine.modeBattleResult))
            {
                throw new Exception("IsActiveBattleMode must return true during battle or battle result.");
            }
            if (APBootstrap.IsActiveBattleMode(EventEngine.modeField, EventEngine.modeField)
                || APBootstrap.IsActiveBattleMode(EventEngine.modeWorld, EventEngine.modeWorld))
            {
                throw new Exception("IsActiveBattleMode must return false when on Field or World Map.");
            }

            APEnemyScalingManager.RecordNonBattleContext(EventEngine.modeField, 701, 9003);
            if (APEnemyScalingManager.LastNonBattleMode != EventEngine.modeField)
                throw new Exception("Expected LastNonBattleMode == modeField.");
            APEnemyScalingManager.RecordNonBattleContext(EventEngine.modeWorld, 701, 9003);
            if (APEnemyScalingManager.LastNonBattleMode != EventEngine.modeWorld)
                throw new Exception("Expected LastNonBattleMode to update to modeWorld even with stale fldMapNo=701.");

            APSaveManager.OnNewGame();
            APLocationInterceptor.ResetHistory();
            APDialogHook.Clear();
            APReceiver.Instance.ClearQueue();
            APReceiver.Instance.ClearHistory();

            // Free Holy Bell (270 -> 19706008) must NOT increment RedeemedKupoNuts
            APLocationInterceptor.HandleFieldItemIntercept(270, 1, 706);
            if (APSaveManager.CurrentState.RedeemedKupoNuts != 0)
                throw new Exception($"Free Holy Bell must not consume Kupo Nut credit; got RedeemedKupoNuts={APSaveManager.CurrentState.RedeemedKupoNuts}.");

            // Repeat Kupo Nut turn-in reward (239 Elixir -> 100706008) MUST increment RedeemedKupoNuts
            APLocationInterceptor.HandleFieldItemIntercept(239, 1, 706);
            if (APSaveManager.CurrentState.RedeemedKupoNuts != 1)
                throw new Exception($"Repeat turn-in must increment RedeemedKupoNuts to 1; got {APSaveManager.CurrentState.RedeemedKupoNuts}.");

            APSaveManager.OnNewGame();
            APLocationInterceptor.ResetHistory();
            APDialogHook.Clear();

        }

        // Test 77: BUG-065 Party menu swap updates SavedParty and persists through EnforceCleanPartyState
        [TestCase(9, "[TEST 77] BUG-065 Party menu swap updates SavedParty & survives EnforceCleanPartyState")]
        public static void Test77_PartyMenuSwapPersistsSavedParty()
        {
            var prevState = APPartyManager.TestStateOverride;
            bool? prevInPartyMenu = APPartyManager.TestInPartyMenuOverride;
            bool? prevUserControl = APPartyManager.TestUserControlOverride;

            try
            {
                APSaveManager.OnNewGame();
                APReceiver.Instance.ClearQueue();
                APReceiver.Instance.ClearHistory();

                var mockFF9 = new FF9StateGlobal();
                var zidane = new PLAYER { info = new PLAYER_INFO(CharacterId.Zidane, CharacterSerialNumber.ZIDANE_DAGGER, 0, 0, 0, CharacterPresetId.Zidane) };
                var vivi = new PLAYER { info = new PLAYER_INFO(CharacterId.Vivi, CharacterSerialNumber.VIVI, 0, 0, 0, CharacterPresetId.Vivi) };
                var steiner = new PLAYER { info = new PLAYER_INFO(CharacterId.Steiner, CharacterSerialNumber.STEINER_OUTDOOR, 0, 0, 0, CharacterPresetId.Steiner) };
                var freya = new PLAYER { info = new PLAYER_INFO(CharacterId.Freya, CharacterSerialNumber.FREIJA, 0, 0, 0, CharacterPresetId.Freya) };
                foreach (var p in new[] { zidane, vivi, steiner, freya })
                {
                    mockFF9.player[p.info.slot_no] = p;
                    p.info.party = 1;
                }
                mockFF9.party.member[0] = zidane;
                mockFF9.party.member[1] = vivi;
                mockFF9.party.member[2] = steiner;

                APPartyManager.TestStateOverride = mockFF9;
                APReceiver.Instance.RecruitCharacter(CharacterId.Vivi, "Vivi", "Player1");
                APReceiver.Instance.RecruitCharacter(CharacterId.Steiner, "Steiner", "Player1");
                APReceiver.Instance.RecruitCharacter(CharacterId.Freya, "Freya", "Player1");
                APPartyManager.TestUserControlOverride = true;
                APPartyManager.RecordPlayerParty(force: true);

                // Simulate PartySettingUI.OnKeyCancel committing [Vivi, Freya, Zidane, NONE] while in PartySetting state
                APPartyManager.TestUserControlOverride = false;
                APPartyManager.TestInPartyMenuOverride = true;
                APPartyManager.Detour_FF9Play_SetParty(0, CharacterId.Vivi);
                APPartyManager.Detour_FF9Play_SetParty(1, CharacterId.Freya);
                APPartyManager.Detour_FF9Play_SetParty(2, CharacterId.Zidane);
                APPartyManager.Detour_FF9Play_SetParty(3, CharacterId.NONE);

                if (APPartyManager.SavedParty[0] != CharacterId.Vivi
                    || APPartyManager.SavedParty[1] != CharacterId.Freya
                    || APPartyManager.SavedParty[2] != CharacterId.Zidane
                    || APPartyManager.SavedParty[3] != CharacterId.NONE)
                {
                    throw new Exception($"SavedParty was not updated during PartySetting swap: [{string.Join(", ", APPartyManager.SavedParty)}].");
                }

                // EnforceCleanPartyState while in menu must be a no-op
                APPartyManager.EnforceCleanPartyState();

                // Exiting PartySetting back to FieldHUD (userControl=true) + EnforceCleanPartyState must keep swapped party
                APPartyManager.TestInPartyMenuOverride = false;
                APPartyManager.TestUserControlOverride = true;
                APPartyManager.RecordPlayerParty(force: true);
                APPartyManager.EnforceCleanPartyState();

                if (mockFF9.party.member[0]?.info?.slot_no != CharacterId.Vivi
                    || mockFF9.party.member[1]?.info?.slot_no != CharacterId.Freya
                    || mockFF9.party.member[2]?.info?.slot_no != CharacterId.Zidane
                    || mockFF9.party.member[3] != null)
                {
                    throw new Exception("Swapped party reverted after exiting PartySetting!");
                }
            }
            finally
            {
                APPartyManager.TestInPartyMenuOverride = prevInPartyMenu;
                APPartyManager.TestUserControlOverride = prevUserControl;
                APPartyManager.TestStateOverride = prevState;
                APReceiver.Instance.ResetRecruitment();
                APSaveManager.OnNewGame();
            }
        }

        // Test 78: Empty party-slot request bypass & EventEngine IL hooks
        [TestCase(10, "[TEST 78] Empty party-slot request bypass & EventEngine IL hooks")]
        public static void Test78_EmptyPartySlotRequestBypass()
        {
            APPartyManager.ResetEmptyPartySlotLookup();

            // 1. IsEmptyPartySlotUid boundaries
            int[] twoMemberParty = new[] { 2, 9, -1, -1 };
            if (APPartyManager.IsEmptyPartySlotUid(251, twoMemberParty)
                || APPartyManager.IsEmptyPartySlotUid(252, twoMemberParty))
                throw new Exception("Populated party slots 251..252 must not be flagged as empty.");
            if (!APPartyManager.IsEmptyPartySlotUid(253, twoMemberParty)
                || !APPartyManager.IsEmptyPartySlotUid(254, twoMemberParty))
                throw new Exception("Empty party slots 253..254 (< 0) must be flagged as empty.");
            if (APPartyManager.IsEmptyPartySlotUid(0, twoMemberParty)
                || APPartyManager.IsEmptyPartySlotUid(12, twoMemberParty)
                || APPartyManager.IsEmptyPartySlotUid(250, twoMemberParty)
                || APPartyManager.IsEmptyPartySlotUid(255, twoMemberParty)
                || APPartyManager.IsEmptyPartySlotUid(254, null)
                || APPartyManager.IsEmptyPartySlotUid(254, new[] { 2, 9 }))
                throw new Exception("Non-party UIDs and null/short arrays must return false.");

            // 2. RecordPartySlotLookup + ConsumeEmptyPartySlotBypass exact match & single-use consumption
            object execA = new object();
            object execB = new object();
            int bypassedUid;

            APPartyManager.RecordPartySlotLookup(execA, 420, 254, twoMemberParty);
            if (!APPartyManager.ConsumeEmptyPartySlotBypass(execA, 420, null, out bypassedUid) || bypassedUid != 254)
                throw new Exception("Expected matching (execObj, lastIP, null) to bypass empty party slot 254.");
            if (APPartyManager.ConsumeEmptyPartySlotBypass(execA, 420, null, out bypassedUid))
                throw new Exception("Bypass state must be cleared immediately after consumption.");

            // 3. Different IP (e.g. TurnTowardObject(252) followed by later REPLYQW with null sender) must NOT bypass
            APPartyManager.RecordPartySlotLookup(execA, 420, 254, twoMemberParty);
            if (APPartyManager.ConsumeEmptyPartySlotBypass(execA, 424, null, out bypassedUid))
                throw new Exception("Mismatched lastIP must not bypass.");

            // 4. Different execObj must NOT bypass
            APPartyManager.RecordPartySlotLookup(execA, 420, 254, twoMemberParty);
            if (APPartyManager.ConsumeEmptyPartySlotBypass(execB, 420, null, out bypassedUid))
                throw new Exception("Mismatched execObj must not bypass.");

            // 5. Non-null targetObj must NOT bypass and must clear pending state
            APPartyManager.RecordPartySlotLookup(execA, 420, 254, twoMemberParty);
            if (APPartyManager.ConsumeEmptyPartySlotBypass(execA, 420, new object(), out bypassedUid))
                throw new Exception("Non-null targetObj must not bypass.");
            if (APPartyManager.ConsumeEmptyPartySlotBypass(execA, 420, null, out bypassedUid))
                throw new Exception("Non-null targetObj check must clear pending state.");

            // 6. Non-party UID or populated party slot clears pending state and preserves vanilla stay()
            APPartyManager.RecordPartySlotLookup(execA, 420, 254, twoMemberParty);
            APPartyManager.RecordPartySlotLookup(execA, 420, 12, twoMemberParty);
            if (APPartyManager.ConsumeEmptyPartySlotBypass(execA, 420, null, out bypassedUid))
                throw new Exception("Non-party UID lookup must clear pending bypass state.");

            APPartyManager.RecordPartySlotLookup(execA, 420, 252, twoMemberParty);
            if (APPartyManager.ConsumeEmptyPartySlotBypass(execA, 420, null, out bypassedUid))
                throw new Exception("Populated party slot lookup must not bypass.");

            // 7. APAutoPatcher.IsAlreadyPatched must require both new EventEngine hook symbols
            string stub = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ap_stub_party_slot_bypass.dll");
            try
            {
                string fullSig = "Detour_FF9Item_Add_Generic Detour_SetNextMap FilterFrameResult CheckUserControl Detour_w_frameChocoboCheck FilterServiceEventsResult OnWorldMapInitialize Detour_FF9Play_SetParty Detour_FF9Play_Add Detour_FF9Play_Delete OnPostSetupPartyUID OnBeforeGetObjByUID ShouldBypassEmptyPartySlotRequest EnsureBattlePartyReady OnBeforePartySettingShow ShouldSuppressBattleCharacterSpoof OnAfterSetTargetHelp OnAfterUpdateTargetStates OnBattleEnd OnNewGameClicked SafeAddAnimationClip SafeGetCharPtr SafeShadowOffField SafeShadowOnField OnSaveCompleted OnAutosaveCompleted OnLoadCompleted OnAutoloadCompleted CheckTitleNewGameAllowed CheckTitleLoadAllowed OnTitleUIUpdate OnBeforeShopInitializeData OnAfterShopDisplayList OnAfterShopDisplayItemDetail OnAfterShopStartCountItem OnAfterShopDisplayConfirmDialog OnBeforeShopKeyConfirm OnBeforeShopDisplayCharacterInfo Detour_AddGil GetCustomImportantItemName GetCustomImportantItemHelp RewriteDialogPhraseIfPending OnDialogSetPhrase OnAfterGetChoose";
                foreach (string required in new[] { "OnBeforeGetObjByUID", "ShouldBypassEmptyPartySlotRequest" })
                {
                    System.IO.File.WriteAllText(stub, fullSig.Replace(required, ""));
                    if (APAutoPatcher.IsAlreadyPatched(stub))
                        throw new Exception($"IsAlreadyPatched must return false without {required}.");
                }
            }
            finally
            {
                try { System.IO.File.Delete(stub); } catch { }
            }

            // 8. Verify APCecilPatcher injects both EventEngine hooks idempotently into Assembly-CSharp.dll
            string gameAsmPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assembly-CSharp.dll");
            if (System.IO.File.Exists(gameAsmPath))
            {
                var resolver = new Mono.Cecil.DefaultAssemblyResolver();
                resolver.AddSearchDirectory(AppDomain.CurrentDomain.BaseDirectory);
                var readerParams = new Mono.Cecil.ReaderParameters { ReadWrite = false, InMemory = true, AssemblyResolver = resolver };
                using (var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(gameAsmPath, readerParams))
                {
                    var apRef = new Mono.Cecil.AssemblyNameReference("Memoria.Archipelago", new Version(1, 0, 0, 0));
                    APCecilPatcher.ApplyAllPatches(asm, apRef);
                    if (APCecilPatcher.ApplyAllPatches(asm, apRef))
                        throw new Exception("APCecilPatcher.ApplyAllPatches must be idempotent on EventEngine hooks.");

                    var eeType = asm.MainModule.GetType("EventEngine");
                    if (eeType == null)
                        throw new Exception("Missing EventEngine type in Assembly-CSharp.dll.");

                    var getObjByUid = System.Linq.Enumerable.FirstOrDefault(eeType.Methods, m => m.Name == "GetObjByUID" && m.Parameters.Count == 2);
                    bool hasGetObjHook = getObjByUid != null && System.Linq.Enumerable.Any(getObjByUid.Body.Instructions, ins =>
                        ins.Operand is Mono.Cecil.MethodReference mr && mr.Name == "OnBeforeGetObjByUID");
                    if (!hasGetObjHook)
                        throw new Exception("Expected OnBeforeGetObjByUID hook inside EventEngine.GetObjByUID.");

                    var reqAcceptable = System.Linq.Enumerable.FirstOrDefault(eeType.Methods, m => m.Name == "requestAcceptable" && m.Parameters.Count == 2);
                    bool hasReqHook = reqAcceptable != null && System.Linq.Enumerable.Any(reqAcceptable.Body.Instructions, ins =>
                        ins.Operand is Mono.Cecil.MethodReference mr && mr.Name == "ShouldBypassEmptyPartySlotRequest");
                    if (!hasReqHook)
                        throw new Exception("Expected ShouldBypassEmptyPartySlotRequest hook inside EventEngine.requestAcceptable.");
                }
            }

            APPartyManager.ResetEmptyPartySlotLookup();
        }

        // Test 79: Garnet story debuff flag cleanup (gEventGlobal[17] & gEventGlobal[18])
        [TestCase(11, "[TEST 79] Garnet story debuff flag cleanup (4x summon MP & Disc 3 depress)")]
        public static void Test79_GarnetStoryDebuffFlagCleanup()
        {
            var prevState = APPartyManager.TestStateOverride;
            var prevEventGlobal = APPartyManager.TestEventGlobalOverride;
            bool prevSuspended = APPartyManager.IsPartyRestorationSuspended;

            try
            {
                // 1. Null and short-array boundary safety
                if (APPartyManager.ClearGarnetStoryDebuffFlags(null) != 0)
                    throw new Exception("ClearGarnetStoryDebuffFlags(null) must return 0.");

                byte[] tooShort = new byte[17];
                if (APPartyManager.ClearGarnetStoryDebuffFlags(tooShort) != 0)
                    throw new Exception("Short array (< 18 bytes) must return 0 without throwing.");

                byte[] onlyDepress = new byte[18];
                onlyDepress[APPartyManager.GarnetDepressFlagIndex] = 1;
                if (APPartyManager.ClearGarnetStoryDebuffFlags(onlyDepress) != 1
                    || onlyDepress[APPartyManager.GarnetDepressFlagIndex] != 0)
                {
                    throw new Exception("18-byte array must clear gEventGlobal[17] and return 1 without throwing.");
                }

                // 2. Clears both flags [17] and [18] while leaving neighboring flags intact, and is idempotent
                byte[] globals = new byte[32];
                globals[16] = 0xAA;
                globals[APPartyManager.GarnetDepressFlagIndex] = 1;
                globals[APPartyManager.GarnetSummonFlagIndex] = 1;
                globals[19] = 0x55;

                if (APPartyManager.ClearGarnetStoryDebuffFlags(globals) != 2
                    || globals[APPartyManager.GarnetDepressFlagIndex] != 0
                    || globals[APPartyManager.GarnetSummonFlagIndex] != 0
                    || globals[16] != 0xAA
                    || globals[19] != 0x55)
                {
                    throw new Exception("Expected both Garnet debuff flags to clear while preserving adjacent bytes.");
                }

                if (APPartyManager.ClearGarnetStoryDebuffFlags(globals) != 0)
                    throw new Exception("Repeated ClearGarnetStoryDebuffFlags call must be a no-op (return 0).");

                // 3. Single-flag clearing
                globals[APPartyManager.GarnetSummonFlagIndex] = 1;
                if (APPartyManager.ClearGarnetStoryDebuffFlags(globals) != 1
                    || globals[APPartyManager.GarnetSummonFlagIndex] != 0)
                {
                    throw new Exception("Expected single gEventGlobal[18] flag clear to return 1.");
                }

                globals[APPartyManager.GarnetDepressFlagIndex] = 1;
                if (APPartyManager.ClearGarnetStoryDebuffFlags(globals) != 1
                    || globals[APPartyManager.GarnetDepressFlagIndex] != 0)
                {
                    throw new Exception("Expected single gEventGlobal[17] flag clear to return 1.");
                }

                // 4. Integration with EnforceCleanPartyState()
                var mockFF9 = new FF9StateGlobal();
                var zidane = new PLAYER { info = new PLAYER_INFO(CharacterId.Zidane, CharacterSerialNumber.ZIDANE_DAGGER, 0, 0, 0, CharacterPresetId.Zidane) };
                zidane.info.party = 1;
                mockFF9.player[CharacterId.Zidane] = zidane;
                mockFF9.party.member[0] = zidane;

                APPartyManager.TestStateOverride = mockFF9;
                APPartyManager.TestEventGlobalOverride = globals;
                APPartyManager.IsPartyRestorationSuspended = false;

                globals[APPartyManager.GarnetDepressFlagIndex] = 1;
                globals[APPartyManager.GarnetSummonFlagIndex] = 1;
                APPartyManager.EnforceCleanPartyState();
                if (globals[APPartyManager.GarnetDepressFlagIndex] != 0
                    || globals[APPartyManager.GarnetSummonFlagIndex] != 0)
                {
                    throw new Exception("EnforceCleanPartyState must clear Garnet debuff flags.");
                }

                // 5. Integration with EnsureBattlePartyReady() even when party restoration is suspended
                APPartyManager.IsPartyRestorationSuspended = true;
                globals[APPartyManager.GarnetDepressFlagIndex] = 1;
                globals[APPartyManager.GarnetSummonFlagIndex] = 1;
                APPartyManager.EnsureBattlePartyReady();
                if (globals[APPartyManager.GarnetDepressFlagIndex] != 0
                    || globals[APPartyManager.GarnetSummonFlagIndex] != 0)
                {
                    throw new Exception("EnsureBattlePartyReady must clear Garnet debuff flags even when party restoration is suspended.");
                }
            }
            finally
            {
                APPartyManager.TestStateOverride = prevState;
                APPartyManager.TestEventGlobalOverride = prevEventGlobal;
                APPartyManager.IsPartyRestorationSuspended = prevSuspended;
            }
        }

        // Test 84: Story-script SetCharacterData (ff9play.FF9Play_Change) equipment reset suppression
        [TestCase(12, "[TEST 84] FF9Play_Change (SetCharacterData) equipment reset suppression")]
        public static void Test84_FF9PlayChangeEquipmentResetSuppression()
        {
            bool prevAuth = APPartyManager.AllowAuthoritativePartyChange;
            try
            {
                APPartyManager.AllowAuthoritativePartyChange = false;

                var steiner = new PLAYER { info = new PLAYER_INFO(CharacterId.Steiner, CharacterSerialNumber.STEINER_OUTDOOR, 0, 0, 0, CharacterPresetId.Steiner) };
                if (APPartyManager.FilterFF9PlayChangeEquipSet(steiner, EquipmentSetId.Steiner) != EquipmentSetId.NONE)
                    throw new Exception("FilterFF9PlayChangeEquipSet must suppress EquipmentSetId.Steiner to NONE.");
                if (APPartyManager.FilterFF9PlayChangeEquipSet(steiner, EquipmentSetId.Vivi) != EquipmentSetId.NONE)
                    throw new Exception("FilterFF9PlayChangeEquipSet must suppress EquipmentSetId.Vivi to NONE.");
                if (APPartyManager.FilterFF9PlayChangeEquipSet(steiner, EquipmentSetId.Zidane) != EquipmentSetId.NONE)
                    throw new Exception("FilterFF9PlayChangeEquipSet must suppress EquipmentSetId.Zidane to NONE.");
                if (APPartyManager.FilterFF9PlayChangeEquipSet(steiner, EquipmentSetId.Beatrix2) != EquipmentSetId.NONE)
                    throw new Exception("FilterFF9PlayChangeEquipSet must suppress EquipmentSetId.Beatrix2 to NONE.");
                if (APPartyManager.FilterFF9PlayChangeEquipSet(null, EquipmentSetId.Steiner) != EquipmentSetId.NONE)
                    throw new Exception("FilterFF9PlayChangeEquipSet must be null-safe on PLAYER and suppress non-NONE sets.");
                if (APPartyManager.FilterFF9PlayChangeEquipSet(steiner, EquipmentSetId.NONE) != EquipmentSetId.NONE)
                    throw new Exception("FilterFF9PlayChangeEquipSet must preserve EquipmentSetId.NONE.");

                // Authoritative AP calls pass through
                APPartyManager.AllowAuthoritativePartyChange = true;
                if (APPartyManager.FilterFF9PlayChangeEquipSet(steiner, EquipmentSetId.Steiner) != EquipmentSetId.Steiner)
                    throw new Exception("Authoritative party change must preserve explicit EquipmentSetId.");
                APPartyManager.AllowAuthoritativePartyChange = false;

                // Signature parity against ff9play.FF9Play_Change(PLAYER, bool, EquipmentSetId)
                var changeOrig = typeof(ff9play).GetMethod("FF9Play_Change", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                var filterMethod = typeof(APPartyManager).GetMethod("FilterFF9PlayChangeEquipSet", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (changeOrig == null || filterMethod == null)
                    throw new Exception("Missing FF9Play_Change or FilterFF9PlayChangeEquipSet.");
                var origParams = changeOrig.GetParameters();
                var filterParams = filterMethod.GetParameters();
                if (origParams.Length != 3 || filterParams.Length != 2
                    || filterParams[0].ParameterType != origParams[0].ParameterType
                    || filterParams[1].ParameterType != origParams[2].ParameterType
                    || filterMethod.ReturnType != origParams[2].ParameterType)
                {
                    throw new Exception("FilterFF9PlayChangeEquipSet signature mismatch against ff9play.FF9Play_Change.");
                }

                // IsAlreadyPatched must require FilterFF9PlayChangeEquipSet
                string stub = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ap_stub_ff9play_change.dll");
                try
                {
                    string sigWith = "Detour_FF9Item_Add_Generic Detour_SetNextMap FilterFrameResult CheckUserControl Detour_w_frameChocoboCheck FilterServiceEventsResult OnWorldMapInitialize Detour_FF9Play_SetParty Detour_FF9Play_Add Detour_FF9Play_Delete FilterFF9PlayChangeEquipSet OnPostSetupPartyUID OnBeforeGetObjByUID ShouldBypassEmptyPartySlotRequest EnsureBattlePartyReady OnBeforePartySettingShow ShouldSuppressBattleCharacterSpoof OnAfterSetTargetHelp OnAfterUpdateTargetStates OnBattleEnd OnNewGameClicked SafeAddAnimationClip SafeGetCharPtr SafeShadowOffField SafeShadowOnField OnSaveCompleted OnAutosaveCompleted OnLoadCompleted OnAutoloadCompleted CheckTitleNewGameAllowed CheckTitleLoadAllowed OnTitleUIUpdate OnBeforeShopInitializeData OnAfterShopDisplayList OnAfterShopDisplayItemDetail OnAfterShopStartCountItem OnAfterShopDisplayConfirmDialog OnBeforeShopKeyConfirm OnBeforeShopDisplayCharacterInfo Detour_AddGil GetCustomImportantItemName GetCustomImportantItemHelp RewriteDialogPhraseIfPending OnDialogSetPhrase OnAfterGetChoose OnQuadMistSetCard OnQuadMistAddCard OnBeforeBattleSetBonus OnAfterEnemyDataLoad GetEffectiveFrogIncrement AdjustEventVariableWrite";
                    System.IO.File.WriteAllText(stub, sigWith.Replace("FilterFF9PlayChangeEquipSet", ""));
                    if (APAutoPatcher.IsAlreadyPatched(stub))
                        throw new Exception("IsAlreadyPatched must return false without FilterFF9PlayChangeEquipSet.");
                }
                finally
                {
                    try { System.IO.File.Delete(stub); } catch { }
                }

                // Verify APCecilPatcher injects FilterFF9PlayChangeEquipSet into ff9play.FF9Play_Change idempotently
                string gameAsmPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assembly-CSharp.dll");
                if (System.IO.File.Exists(gameAsmPath))
                {
                    var resolver = new Mono.Cecil.DefaultAssemblyResolver();
                    resolver.AddSearchDirectory(AppDomain.CurrentDomain.BaseDirectory);
                    var readerParams = new Mono.Cecil.ReaderParameters { ReadWrite = false, InMemory = true, AssemblyResolver = resolver };
                    using (var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(gameAsmPath, readerParams))
                    {
                        var apRef = new Mono.Cecil.AssemblyNameReference("Memoria.Archipelago", new Version(1, 0, 0, 0));
                        APCecilPatcher.ApplyAllPatches(asm, apRef);
                        if (APCecilPatcher.ApplyAllPatches(asm, apRef))
                            throw new Exception("APCecilPatcher.ApplyAllPatches must be idempotent on FF9Play_Change hook.");

                        var ff9PlayType = asm.MainModule.GetType("ff9play");
                        var changeMethod = ff9PlayType != null ? System.Linq.Enumerable.FirstOrDefault(ff9PlayType.Methods, m => m.Name == "FF9Play_Change" && m.Parameters.Count == 3) : null;
                        bool hasHook = changeMethod != null && System.Linq.Enumerable.Any(changeMethod.Body.Instructions, ins =>
                            ins.Operand is Mono.Cecil.MethodReference mr && mr.Name == "FilterFF9PlayChangeEquipSet");
                        if (!hasHook)
                            throw new Exception("Expected FilterFF9PlayChangeEquipSet hook inside ff9play.FF9Play_Change.");
                    }
                }
            }
            finally
            {
                APPartyManager.AllowAuthoritativePartyChange = prevAuth;
            }
        }

    }
}
