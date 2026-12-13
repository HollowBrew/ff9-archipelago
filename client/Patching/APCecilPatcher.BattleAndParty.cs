using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Memoria.Archipelago
{
    public static partial class APCecilPatcher
    {
        private static bool PatchBattleExpectedCharacters(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var btlScrpType = assembly.MainModule.GetType("btl_scrp")
                ?? assembly.MainModule.Types.FirstOrDefault(t => t.Name == "btl_scrp");
            if (btlScrpType == null) return false;

            var checkMethod = btlScrpType.Methods.FirstOrDefault(m =>
                m.Name == "CheckForExpectedCharacters" && m.Parameters.Count == 2);
            if (checkMethod == null || !checkMethod.HasBody || checkMethod.Body.Instructions.Count == 0)
                return false;

            bool alreadyPatched = checkMethod.Body.Instructions.Any(ins =>
                ins.OpCode == OpCodes.Call &&
                ins.Operand is MethodReference mr &&
                mr.Name == "ShouldSuppressBattleCharacterSpoof");
            if (alreadyPatched)
                return false;

            var ts = assembly.MainModule.TypeSystem;
            var partyMgrType = new TypeReference("Memoria.Archipelago", "APPartyManager", assembly.MainModule, apAsmRef);
            var shouldSuppressRef = new MethodReference("ShouldSuppressBattleCharacterSpoof", ts.Boolean, partyMgrType)
            {
                HasThis = false,
                ExplicitThis = false,
                CallingConvention = MethodCallingConvention.Default
            };

            var il = checkMethod.Body.GetILProcessor();
            var first = checkMethod.Body.Instructions[0];
            il.InsertBefore(first, il.Create(OpCodes.Call, shouldSuppressRef));
            il.InsertBefore(first, il.Create(OpCodes.Brfalse, first));
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
            il.InsertBefore(first, il.Create(OpCodes.Ldc_I4, 255));
            il.InsertBefore(first, il.Create(OpCodes.Stind_I4));
            il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_0));
            il.InsertBefore(first, il.Create(OpCodes.Ret));

            if (checkMethod.Body.MaxStackSize < 2)
                checkMethod.Body.MaxStackSize = 2;

            return true;
        }

        private static bool PatchBattleTargetHelp(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var battleHudType = assembly.MainModule.GetType("BattleHUD");
            if (battleHudType == null) return false;

            bool patched = false;
            var scalingType = new TypeReference("Memoria.Archipelago", "APEnemyScalingManager", assembly.MainModule, apAsmRef);

            var setTargetHelp = battleHudType.Methods.FirstOrDefault(m => m.Name == "SetTargetHelp" && m.Parameters.Count == 0);
            if (TryInjectHookBeforeAllReturns(
                setTargetHelp,
                scalingType,
                "OnAfterSetTargetHelp",
                new TypeReference[] { battleHudType },
                OpCodes.Ldarg_0))
            {
                if (setTargetHelp.Body.MaxStackSize < 4)
                    setTargetHelp.Body.MaxStackSize = 4;
                patched = true;
            }

            var updateTargetStates = battleHudType.Methods.FirstOrDefault(m => m.Name == "UpdateTargetStates" && m.Parameters.Count == 0);
            if (TryInjectHookBeforeAllReturns(
                updateTargetStates,
                scalingType,
                "OnAfterUpdateTargetStates",
                new TypeReference[] { battleHudType },
                OpCodes.Ldarg_0))
            {
                if (updateTargetStates.Body.MaxStackSize < 4)
                    updateTargetStates.Body.MaxStackSize = 4;
                patched = true;
            }

            return patched;
        }

        private static bool PatchBattleEndBossChecks(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var btlSysType = assembly.MainModule.GetType("FF9.btl_sys")
                ?? assembly.MainModule.Types.FirstOrDefault(t => t.Name == "btl_sys");
            if (btlSysType == null) return false;

            var manageEnd = btlSysType.Methods.FirstOrDefault(m => m.Name == "ManageBattleEnd" && m.Parameters.Count == 1);
            if (manageEnd == null || manageEnd.Body == null || manageEnd.Body.Instructions.Count == 0)
                return false;

            var bossMgrType = new TypeReference("Memoria.Archipelago", "APBossManager", assembly.MainModule, apAsmRef);
            if (TryInjectHookBeforeAllReturns(
                manageEnd,
                bossMgrType,
                "OnBattleEnd",
                new TypeReference[] { manageEnd.Parameters[0].ParameterType },
                OpCodes.Ldarg_0))
            {
                if (manageEnd.Body.MaxStackSize < 4)
                    manageEnd.Body.MaxStackSize = 4;
                return true;
            }

            return false;
        }

        private static bool PatchFF9PlayParty(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var type = assembly.MainModule.GetType("ff9play");
            if (type == null) return false;

            bool patched = false;
            var managerType = new TypeReference("Memoria.Archipelago", "APPartyManager", assembly.MainModule, apAsmRef);

            // 1. Detour FF9Play_SetParty(int slot, CharacterId charId)
            var setPartyMethod = type.Methods.FirstOrDefault(m => m.Name == "FF9Play_SetParty" && m.Parameters.Count == 2);
            if (setPartyMethod != null && setPartyMethod.Body != null && setPartyMethod.Body.Instructions.Count > 0)
            {
                bool alreadyPatched = setPartyMethod.Body.Instructions.Any(ins =>
                    ins.OpCode == OpCodes.Call &&
                    ins.Operand is MethodReference mr &&
                    mr.DeclaringType.FullName == "Memoria.Archipelago.APPartyManager" &&
                    mr.Name == "Detour_FF9Play_SetParty");

                if (!alreadyPatched)
                {
                    var detourSetParty = new MethodReference("Detour_FF9Play_SetParty", assembly.MainModule.TypeSystem.Void, managerType)
                    {
                        HasThis = false,
                        ExplicitThis = false,
                        CallingConvention = MethodCallingConvention.Default
                    };
                    detourSetParty.Parameters.Add(new ParameterDefinition(assembly.MainModule.TypeSystem.Int32));
                    detourSetParty.Parameters.Add(new ParameterDefinition(setPartyMethod.Parameters[1].ParameterType));

                    var il = setPartyMethod.Body.GetILProcessor();
                    var firstIns = setPartyMethod.Body.Instructions[0];

                    il.InsertBefore(firstIns, il.Create(OpCodes.Ldarg_0));
                    il.InsertBefore(firstIns, il.Create(OpCodes.Ldarg_1));
                    il.InsertBefore(firstIns, il.Create(OpCodes.Call, detourSetParty));
                    il.InsertBefore(firstIns, il.Create(OpCodes.Ret));
                    patched = true;
                }
            }

            // 2. Detour FF9Play_Add(PLAYER player)
            var addPartyMethod = type.Methods.FirstOrDefault(m => m.Name == "FF9Play_Add" && m.Parameters.Count == 1);
            if (addPartyMethod != null && addPartyMethod.Body != null && addPartyMethod.Body.Instructions.Count > 0)
            {
                bool alreadyPatched = addPartyMethod.Body.Instructions.Any(ins =>
                    ins.OpCode == OpCodes.Call &&
                    ins.Operand is MethodReference mr &&
                    mr.DeclaringType.FullName == "Memoria.Archipelago.APPartyManager" &&
                    mr.Name == "Detour_FF9Play_Add");

                if (!alreadyPatched)
                {
                    var detourAddParty = new MethodReference("Detour_FF9Play_Add", assembly.MainModule.TypeSystem.Void, managerType)
                    {
                        HasThis = false,
                        ExplicitThis = false,
                        CallingConvention = MethodCallingConvention.Default
                    };
                    detourAddParty.Parameters.Add(new ParameterDefinition(addPartyMethod.Parameters[0].ParameterType));

                    var il = addPartyMethod.Body.GetILProcessor();
                    var firstIns = addPartyMethod.Body.Instructions[0];

                    il.InsertBefore(firstIns, il.Create(OpCodes.Ldarg_0));
                    il.InsertBefore(firstIns, il.Create(OpCodes.Call, detourAddParty));
                    il.InsertBefore(firstIns, il.Create(OpCodes.Ret));
                    patched = true;
                }
            }

            // 3. Detour FF9Play_Delete(PLAYER player)
            var deletePartyMethod = type.Methods.FirstOrDefault(m => m.Name == "FF9Play_Delete" && m.Parameters.Count == 1);
            if (deletePartyMethod != null && deletePartyMethod.Body != null && deletePartyMethod.Body.Instructions.Count > 0)
            {
                bool alreadyPatched = deletePartyMethod.Body.Instructions.Any(ins =>
                    ins.OpCode == OpCodes.Call &&
                    ins.Operand is MethodReference mr &&
                    mr.DeclaringType.FullName == "Memoria.Archipelago.APPartyManager" &&
                    mr.Name == "Detour_FF9Play_Delete");

                if (!alreadyPatched)
                {
                    var detourDeleteParty = new MethodReference("Detour_FF9Play_Delete", assembly.MainModule.TypeSystem.Void, managerType)
                    {
                        HasThis = false,
                        ExplicitThis = false,
                        CallingConvention = MethodCallingConvention.Default
                    };
                    detourDeleteParty.Parameters.Add(new ParameterDefinition(deletePartyMethod.Parameters[0].ParameterType));

                    var il = deletePartyMethod.Body.GetILProcessor();
                    var firstIns = deletePartyMethod.Body.Instructions[0];

                    il.InsertBefore(firstIns, il.Create(OpCodes.Ldarg_0));
                    il.InsertBefore(firstIns, il.Create(OpCodes.Call, detourDeleteParty));
                    il.InsertBefore(firstIns, il.Create(OpCodes.Ret));
                    patched = true;
                }
            }

            // 3b. Prefix FF9Play_Change(PLAYER play, bool update_lv, EquipmentSetId equipSetId)
            //     Replaces equipSetId via APPartyManager.FilterFF9PlayChangeEquipSet(play, equipSetId) so
            //     story-script SetCharacterData calls cannot reset equipped gear back to vanilla starter sets.
            var changeMethod = type.Methods.FirstOrDefault(m => m.Name == "FF9Play_Change" && m.Parameters.Count == 3);
            if (changeMethod != null && changeMethod.Body != null && changeMethod.Body.Instructions.Count > 0)
            {
                bool alreadyPatched = changeMethod.Body.Instructions.Any(ins =>
                    ins.OpCode == OpCodes.Call &&
                    ins.Operand is MethodReference mr &&
                    mr.DeclaringType.FullName == "Memoria.Archipelago.APPartyManager" &&
                    mr.Name == "FilterFF9PlayChangeEquipSet");

                if (!alreadyPatched)
                {
                    var equipSetType = changeMethod.Parameters[2].ParameterType;
                    var filterChange = new MethodReference("FilterFF9PlayChangeEquipSet", equipSetType, managerType)
                    {
                        HasThis = false,
                        ExplicitThis = false,
                        CallingConvention = MethodCallingConvention.Default
                    };
                    filterChange.Parameters.Add(new ParameterDefinition(changeMethod.Parameters[0].ParameterType));
                    filterChange.Parameters.Add(new ParameterDefinition(equipSetType));

                    var il = changeMethod.Body.GetILProcessor();
                    var firstIns = changeMethod.Body.Instructions[0];

                    il.InsertBefore(firstIns, il.Create(OpCodes.Ldarg_0));
                    il.InsertBefore(firstIns, il.Create(OpCodes.Ldarg_2));
                    il.InsertBefore(firstIns, il.Create(OpCodes.Call, filterChange));
                    il.InsertBefore(firstIns, il.Create(OpCodes.Starg_S, changeMethod.Parameters[2]));
                    if (changeMethod.Body.MaxStackSize < 2)
                        changeMethod.Body.MaxStackSize = 2;
                    patched = true;
                }
            }

            // 4. Postfix EventEngine.SetupPartyUID() -> APPartyManager.OnPostSetupPartyUID(this)
            // 5. Prefix EventEngine.GetObjByUID(uid, modIndex) -> APPartyManager.OnBeforeGetObjByUID(this, uid)
            // 6. Prefix EventEngine.requestAcceptable(p, lv) -> bypass stay() when p == null from empty party slot (251..254)
            var eventEngineType = assembly.MainModule.GetType("EventEngine");
            if (eventEngineType != null)
            {
                var setupPartyMethod = eventEngineType.Methods.FirstOrDefault(m => m.Name == "SetupPartyUID" && m.Parameters.Count == 0);
                if (TryInjectHook(setupPartyMethod, managerType, "OnPostSetupPartyUID", new TypeReference[] { eventEngineType }, atEnd: true, OpCodes.Ldarg_0))
                {
                    patched = true;
                }

                var getObjByUidMethod = eventEngineType.Methods.FirstOrDefault(m => m.Name == "GetObjByUID" && m.Parameters.Count == 2);
                if (TryInjectHook(
                    getObjByUidMethod,
                    managerType,
                    "OnBeforeGetObjByUID",
                    new TypeReference[] { eventEngineType, assembly.MainModule.TypeSystem.Int32 },
                    atEnd: false,
                    OpCodes.Ldarg_0,
                    OpCodes.Ldarg_1))
                {
                    if (getObjByUidMethod.Body.MaxStackSize < 2)
                        getObjByUidMethod.Body.MaxStackSize = 2;
                    patched = true;
                }

                var requestAcceptableMethod = eventEngineType.Methods.FirstOrDefault(m => m.Name == "requestAcceptable" && m.Parameters.Count == 2);
                if (requestAcceptableMethod != null && requestAcceptableMethod.Body != null && requestAcceptableMethod.Body.Instructions.Count > 0)
                {
                    bool alreadyBypassed = requestAcceptableMethod.Body.Instructions.Any(ins =>
                        ins.OpCode == OpCodes.Call &&
                        ins.Operand is MethodReference mr &&
                        mr.DeclaringType.FullName == "Memoria.Archipelago.APPartyManager" &&
                        mr.Name == "ShouldBypassEmptyPartySlotRequest");

                    if (!alreadyBypassed)
                    {
                        var ts = assembly.MainModule.TypeSystem;
                        var shouldBypassRef = new MethodReference("ShouldBypassEmptyPartySlotRequest", ts.Boolean, managerType)
                        {
                            HasThis = false,
                            ExplicitThis = false,
                            CallingConvention = MethodCallingConvention.Default
                        };
                        shouldBypassRef.Parameters.Add(new ParameterDefinition(eventEngineType));
                        shouldBypassRef.Parameters.Add(new ParameterDefinition(requestAcceptableMethod.Parameters[0].ParameterType));

                        var il = requestAcceptableMethod.Body.GetILProcessor();
                        var first = requestAcceptableMethod.Body.Instructions[0];
                        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
                        il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
                        il.InsertBefore(first, il.Create(OpCodes.Call, shouldBypassRef));
                        il.InsertBefore(first, il.Create(OpCodes.Brfalse, first));
                        il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_1));
                        il.InsertBefore(first, il.Create(OpCodes.Ret));

                        if (requestAcceptableMethod.Body.MaxStackSize < 2)
                            requestAcceptableMethod.Body.MaxStackSize = 2;
                        patched = true;
                    }
                }
            }

            return patched;
        }

        private static bool PatchBattleInitGuard(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var managerType = new TypeReference("Memoria.Archipelago", "APPartyManager", assembly.MainModule, apAsmRef);
            var emptyParams = new TypeReference[0];
            bool patched = false;

            var targets = new[]
            {
                new { TypeName = "btl_init", MethodName = "InitBattle" },
                new { TypeName = "battle", MethodName = "InitBattle" },
                new { TypeName = "HonoluluBattleMain", MethodName = "CreateBattleData" },
                new { TypeName = "btl_init", MethodName = "InitPlayerData" }
            };

            foreach (var target in targets)
            {
                var type = assembly.MainModule.GetType(target.TypeName);
                if (type == null) continue;

                var method = type.Methods.FirstOrDefault(m => m.Name == target.MethodName);
                if (TryInjectHook(method, managerType, "EnsureBattlePartyReady", emptyParams, atEnd: false))
                {
                    patched = true;
                }
            }

            return patched;
        }

        private static bool PatchPartySettingUI(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var partySettingType = assembly.MainModule.GetType("PartySettingUI");
            if (partySettingType == null) return false;

            bool patched = false;
            var managerType = new TypeReference("Memoria.Archipelago", "APPartyManager", assembly.MainModule, apAsmRef);

            // 1. Hook PartySettingUI.Show(...) right after TryHackPartyInfo (or at method entry if absent)
            var showMethod = partySettingType.Methods.FirstOrDefault(m => m.Name == "Show" && m.Parameters.Count == 1);
            if (showMethod != null && showMethod.Body != null && showMethod.Body.Instructions.Count > 0)
            {
                bool alreadyPatched = showMethod.Body.Instructions.Any(ins =>
                    ins.OpCode == OpCodes.Call &&
                    ins.Operand is MethodReference mr &&
                    mr.DeclaringType.FullName == "Memoria.Archipelago.APPartyManager" &&
                    mr.Name == "OnBeforePartySettingShow");

                if (!alreadyPatched)
                {
                    var hookRef = new MethodReference("OnBeforePartySettingShow", assembly.MainModule.TypeSystem.Void, managerType)
                    {
                        HasThis = false,
                        ExplicitThis = false,
                        CallingConvention = MethodCallingConvention.Default
                    };
                    hookRef.Parameters.Add(new ParameterDefinition(partySettingType));

                    var il = showMethod.Body.GetILProcessor();
                    var hackCall = showMethod.Body.Instructions.FirstOrDefault(ins =>
                        (ins.OpCode == OpCodes.Call || ins.OpCode == OpCodes.Callvirt) &&
                        ins.Operand is MethodReference mr &&
                        mr.Name == "TryHackPartyInfo");

                    if (hackCall != null && hackCall.Next != null)
                    {
                        var anchor = hackCall.Next;
                        il.InsertBefore(anchor, il.Create(OpCodes.Ldarg_0));
                        il.InsertBefore(anchor, il.Create(OpCodes.Call, hookRef));
                    }
                    else
                    {
                        var first = showMethod.Body.Instructions[0];
                        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
                        il.InsertBefore(first, il.Create(OpCodes.Call, hookRef));
                    }
                    patched = true;
                }
            }

            // 2. Also sanitize at entry to PartySettingUI.FF9Party_Check() so confirm validation never softlocks
            var checkMethod = partySettingType.Methods.FirstOrDefault(m => m.Name == "FF9Party_Check" && m.Parameters.Count == 0);
            if (TryInjectHook(checkMethod, managerType, "OnBeforePartySettingShow", new TypeReference[] { partySettingType }, atEnd: false, OpCodes.Ldarg_0))
            {
                patched = true;
            }

            return patched;
        }

    }
}
