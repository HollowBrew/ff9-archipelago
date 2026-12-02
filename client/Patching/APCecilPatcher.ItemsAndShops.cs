using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Memoria.Archipelago
{
    public static partial class APCecilPatcher
    {
        private static bool PatchShopUIInitializeData(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var shopUiType = assembly.MainModule.GetType("ShopUI");
            if (shopUiType == null) return false;

            bool patched = false;
            var apType = new TypeReference("Memoria.Archipelago", "APShopScalingManager", assembly.MainModule, apAsmRef);

            // 1. InitializeData() prefix -> APShopScalingManager.OnBeforeShopInitializeData(this)
            var initMethod = shopUiType.Methods.FirstOrDefault(m => m.Name == "InitializeData" && m.Parameters.Count == 0);
            if (TryInjectHook(initMethod, apType, "OnBeforeShopInitializeData", new TypeReference[] { shopUiType }, atEnd: false, OpCodes.Ldarg_0))
                patched = true;

            // 2. DisplayItem() & DisplayWeapon() postfixes (before all returns) -> OnAfterShopDisplayList(this)
            var displayItemMethod = shopUiType.Methods.FirstOrDefault(m => m.Name == "DisplayItem" && m.Parameters.Count == 0);
            if (TryInjectHookBeforeAllReturns(displayItemMethod, apType, "OnAfterShopDisplayList", new TypeReference[] { shopUiType }, OpCodes.Ldarg_0))
                patched = true;

            var displayWeaponMethod = shopUiType.Methods.FirstOrDefault(m => m.Name == "DisplayWeapon" && m.Parameters.Count == 0);
            if (TryInjectHookBeforeAllReturns(displayWeaponMethod, apType, "OnAfterShopDisplayList", new TypeReference[] { shopUiType }, OpCodes.Ldarg_0))
                patched = true;

            // 3. DisplayItemDetail & DisplayWeaponDetail postfixes -> OnAfterShopDisplayItemDetail(this, item, data, index)
            var displayItemDetail = shopUiType.Methods.FirstOrDefault(m => m.Name == "DisplayItemDetail" && m.Parameters.Count == 4);
            if (displayItemDetail != null)
            {
                var detailParamTypes = new TypeReference[]
                {
                    shopUiType,
                    displayItemDetail.Parameters[0].ParameterType,
                    displayItemDetail.Parameters[1].ParameterType,
                    displayItemDetail.Parameters[2].ParameterType
                };
                if (TryInjectHookBeforeAllReturns(displayItemDetail, apType, "OnAfterShopDisplayItemDetail", detailParamTypes, OpCodes.Ldarg_0, OpCodes.Ldarg_1, OpCodes.Ldarg_2, OpCodes.Ldarg_3))
                    patched = true;
            }

            var displayWeaponDetail = shopUiType.Methods.FirstOrDefault(m => m.Name == "DisplayWeaponDetail" && m.Parameters.Count == 4);
            if (displayWeaponDetail != null)
            {
                var detailParamTypes = new TypeReference[]
                {
                    shopUiType,
                    displayWeaponDetail.Parameters[0].ParameterType,
                    displayWeaponDetail.Parameters[1].ParameterType,
                    displayWeaponDetail.Parameters[2].ParameterType
                };
                if (TryInjectHookBeforeAllReturns(displayWeaponDetail, apType, "OnAfterShopDisplayItemDetail", detailParamTypes, OpCodes.Ldarg_0, OpCodes.Ldarg_1, OpCodes.Ldarg_2, OpCodes.Ldarg_3))
                    patched = true;
            }

            // 4. StartCountItem() postfix -> OnAfterShopStartCountItem(this)
            var startCountMethod = shopUiType.Methods.FirstOrDefault(m => m.Name == "StartCountItem" && m.Parameters.Count == 0);
            if (TryInjectHookBeforeAllReturns(startCountMethod, apType, "OnAfterShopStartCountItem", new TypeReference[] { shopUiType }, OpCodes.Ldarg_0))
                patched = true;

            // 5. DisplayConfirmDialog(ShopType) postfix -> OnAfterShopDisplayConfirmDialog(this)
            var displayConfirmMethod = shopUiType.Methods.FirstOrDefault(m => m.Name == "DisplayConfirmDialog" && m.Parameters.Count == 1);
            if (TryInjectHookBeforeAllReturns(displayConfirmMethod, apType, "OnAfterShopDisplayConfirmDialog", new TypeReference[] { shopUiType }, OpCodes.Ldarg_0))
                patched = true;

            // 6. OnKeyConfirm(GameObject) prefix -> if (OnBeforeShopKeyConfirm(this, go)) return true;
            var onKeyConfirm = shopUiType.Methods.FirstOrDefault(m => m.Name == "OnKeyConfirm" && m.Parameters.Count == 1);
            if (onKeyConfirm != null && onKeyConfirm.Body != null && onKeyConfirm.Body.Instructions.Count > 0)
            {
                bool alreadyPatched = onKeyConfirm.Body.Instructions.Any(ins =>
                    ins.OpCode == OpCodes.Call &&
                    ins.Operand is MethodReference mr &&
                    mr.DeclaringType.FullName == apType.FullName &&
                    mr.Name == "OnBeforeShopKeyConfirm");

                if (!alreadyPatched)
                {
                    var ts = assembly.MainModule.TypeSystem;
                    var hookRef = new MethodReference("OnBeforeShopKeyConfirm", ts.Boolean, apType)
                    {
                        HasThis = false,
                        ExplicitThis = false,
                        CallingConvention = MethodCallingConvention.Default
                    };
                    hookRef.Parameters.Add(new ParameterDefinition(shopUiType));
                    hookRef.Parameters.Add(new ParameterDefinition(onKeyConfirm.Parameters[0].ParameterType));

                    var il = onKeyConfirm.Body.GetILProcessor();
                    var first = onKeyConfirm.Body.Instructions[0];
                    il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
                    il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
                    il.InsertBefore(first, il.Create(OpCodes.Call, hookRef));
                    il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
                    il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_1));
                    il.InsertBefore(first, il.Create(OpCodes.Ret));
                    patched = true;
                }
            }

            // 7. DisplayCharacterInfo() prefix -> if (OnBeforeShopDisplayCharacterInfo(this)) return;
            var displayCharInfo = shopUiType.Methods.FirstOrDefault(m => m.Name == "DisplayCharacterInfo" && m.Parameters.Count == 0);
            if (displayCharInfo != null && displayCharInfo.Body != null && displayCharInfo.Body.Instructions.Count > 0)
            {
                bool alreadyPatched = displayCharInfo.Body.Instructions.Any(ins =>
                    ins.OpCode == OpCodes.Call &&
                    ins.Operand is MethodReference mr &&
                    mr.DeclaringType.FullName == apType.FullName &&
                    mr.Name == "OnBeforeShopDisplayCharacterInfo");

                if (!alreadyPatched)
                {
                    var ts = assembly.MainModule.TypeSystem;
                    var hookRef = new MethodReference("OnBeforeShopDisplayCharacterInfo", ts.Boolean, apType)
                    {
                        HasThis = false,
                        ExplicitThis = false,
                        CallingConvention = MethodCallingConvention.Default
                    };
                    hookRef.Parameters.Add(new ParameterDefinition(shopUiType));

                    var il = displayCharInfo.Body.GetILProcessor();
                    var first = displayCharInfo.Body.Instructions[0];
                    il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
                    il.InsertBefore(first, il.Create(OpCodes.Call, hookRef));
                    il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
                    il.InsertBefore(first, il.Create(OpCodes.Ret));
                    patched = true;
                }
            }

            return patched;
        }

        private static bool PatchFF9ItemAddGeneric(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var type = assembly.MainModule.GetType("ff9item");
            if (type == null) return false;

            var method = type.Methods.FirstOrDefault(m => m.Name == "FF9Item_Add_Generic");
            if (method == null) return false;

            bool alreadyPatched = method.Body.Instructions.Any(ins =>
                ins.OpCode == OpCodes.Call &&
                ins.Operand is MethodReference mr &&
                mr.DeclaringType.FullName == "Memoria.Archipelago.APLocationInterceptor" &&
                mr.Name == "Detour_FF9Item_Add_Generic");

            if (alreadyPatched) return false;

            var interceptorType = new TypeReference("Memoria.Archipelago", "APLocationInterceptor", assembly.MainModule, apAsmRef);
            var detourMethodRef = new MethodReference("Detour_FF9Item_Add_Generic", assembly.MainModule.TypeSystem.Int32, interceptorType)
            {
                HasThis = false,
                ExplicitThis = false,
                CallingConvention = MethodCallingConvention.Default
            };
            detourMethodRef.Parameters.Add(new ParameterDefinition(assembly.MainModule.TypeSystem.Int32));
            detourMethodRef.Parameters.Add(new ParameterDefinition(assembly.MainModule.TypeSystem.Int32));

            var il = method.Body.GetILProcessor();
            var firstInstruction = method.Body.Instructions[0];

            il.InsertBefore(firstInstruction, il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(firstInstruction, il.Create(OpCodes.Ldarg_1));
            il.InsertBefore(firstInstruction, il.Create(OpCodes.Call, detourMethodRef));
            il.InsertBefore(firstInstruction, il.Create(OpCodes.Ret));
            return true;
        }

        private static bool PatchEventEngineAddGil(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var eeType = assembly.MainModule.GetType("EventEngine");
            if (eeType == null) return false;

            var method = eeType.Methods.FirstOrDefault(m => m.Name == "DoEventCode" && m.HasBody);
            if (method == null) return false;

            bool alreadyPatched = method.Body.Instructions.Any(ins =>
                ins.OpCode == OpCodes.Call &&
                ins.Operand is MethodReference mr &&
                mr.DeclaringType.FullName == "Memoria.Archipelago.APLocationInterceptor" &&
                mr.Name == "Detour_AddGil");

            if (alreadyPatched) return false;

            // Find the unique ADD_GIL pattern: call EventEngine::getv3u() immediately followed by add
            var targetCall = method.Body.Instructions.FirstOrDefault(ins =>
                ins.OpCode == OpCodes.Call &&
                ins.Operand is MethodReference mr &&
                mr.Name == "getv3u" &&
                ins.Next != null &&
                ins.Next.OpCode == OpCodes.Add);

            if (targetCall == null) return false;

            var interceptorType = new TypeReference("Memoria.Archipelago", "APLocationInterceptor", assembly.MainModule, apAsmRef);
            var detourMethodRef = new MethodReference("Detour_AddGil", assembly.MainModule.TypeSystem.UInt32, interceptorType)
            {
                HasThis = false,
                ExplicitThis = false,
                CallingConvention = MethodCallingConvention.Default
            };
            detourMethodRef.Parameters.Add(new ParameterDefinition(assembly.MainModule.TypeSystem.UInt32));

            var il = method.Body.GetILProcessor();
            il.InsertAfter(targetCall, il.Create(OpCodes.Call, detourMethodRef));
            return true;
        }

        private static bool PatchImportantItemText(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var textType = assembly.MainModule.Types.FirstOrDefault(t => t.Name == "FF9TextTool");
            if (textType == null) return false;

            var entranceType = new TypeReference("Memoria.Archipelago", "APEntranceManager", assembly.MainModule, apAsmRef);
            bool anyPatched = false;

            // 1. FF9TextTool.ImportantItemName(int id)
            var nameMethod = textType.Methods.FirstOrDefault(m => m.Name == "ImportantItemName");
            if (nameMethod != null && nameMethod.Body != null)
            {
                bool already = nameMethod.Body.Instructions.Any(i =>
                    i.OpCode == OpCodes.Call && i.Operand is MethodReference mr && mr.Name == "GetCustomImportantItemName");
                if (!already)
                {
                    var customNameRef = new MethodReference("GetCustomImportantItemName", assembly.MainModule.TypeSystem.String, entranceType)
                    {
                        HasThis = false,
                        ExplicitThis = false,
                        CallingConvention = MethodCallingConvention.Default
                    };
                    customNameRef.Parameters.Add(new ParameterDefinition(assembly.MainModule.TypeSystem.Int32));

                    var il = nameMethod.Body.GetILProcessor();
                    var first = nameMethod.Body.Instructions[0];

                    var locVar = new VariableDefinition(assembly.MainModule.TypeSystem.String);
                    nameMethod.Body.Variables.Add(locVar);

                    il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
                    il.InsertBefore(first, il.Create(OpCodes.Call, customNameRef));
                    il.InsertBefore(first, il.Create(OpCodes.Stloc, locVar));
                    il.InsertBefore(first, il.Create(OpCodes.Ldloc, locVar));
                    il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
                    il.InsertBefore(first, il.Create(OpCodes.Ldloc, locVar));
                    il.InsertBefore(first, il.Create(OpCodes.Ret));
                    anyPatched = true;
                }
            }

            // 2. FF9TextTool.ImportantItemHelpDescription(int id)
            var helpMethod = textType.Methods.FirstOrDefault(m => m.Name == "ImportantItemHelpDescription");
            if (helpMethod != null && helpMethod.Body != null)
            {
                bool already = helpMethod.Body.Instructions.Any(i =>
                    i.OpCode == OpCodes.Call && i.Operand is MethodReference mr && mr.Name == "GetCustomImportantItemHelp");
                if (!already)
                {
                    var customHelpRef = new MethodReference("GetCustomImportantItemHelp", assembly.MainModule.TypeSystem.String, entranceType)
                    {
                        HasThis = false,
                        ExplicitThis = false,
                        CallingConvention = MethodCallingConvention.Default
                    };
                    customHelpRef.Parameters.Add(new ParameterDefinition(assembly.MainModule.TypeSystem.Int32));

                    var il = helpMethod.Body.GetILProcessor();
                    var first = helpMethod.Body.Instructions[0];

                    var locVar = new VariableDefinition(assembly.MainModule.TypeSystem.String);
                    helpMethod.Body.Variables.Add(locVar);

                    il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
                    il.InsertBefore(first, il.Create(OpCodes.Call, customHelpRef));
                    il.InsertBefore(first, il.Create(OpCodes.Stloc, locVar));
                    il.InsertBefore(first, il.Create(OpCodes.Ldloc, locVar));
                    il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
                    il.InsertBefore(first, il.Create(OpCodes.Ldloc, locVar));
                    il.InsertBefore(first, il.Create(OpCodes.Ret));
                    anyPatched = true;
                }
            }

            return anyPatched;
        }

        private static bool PatchDialogPhrase(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            // Dialog.set_Phrase(string value) is the earliest point: it runs before
            // DialogBoxSymbols.ParseTextSplitTags / TextParser handle tags and line breaks.
            var dialogType = assembly.MainModule.GetType("Dialog");
            if (dialogType == null) return false;

            var method = dialogType.Methods.FirstOrDefault(m => m.Name == "set_Phrase" && m.Parameters.Count == 1);
            if (method == null || method.Body == null || method.Body.Instructions.Count == 0) return false;

            bool already = method.Body.Instructions.Any(i =>
                i.OpCode == OpCodes.Call && i.Operand is MethodReference mr &&
                mr.DeclaringType.FullName == "Memoria.Archipelago.APDialogHook" &&
                mr.Name == "RewriteDialogPhraseIfPending");
            if (already) return false;

            var hookType = new TypeReference("Memoria.Archipelago", "APDialogHook", assembly.MainModule, apAsmRef);
            var rewriteRef = new MethodReference("RewriteDialogPhraseIfPending", assembly.MainModule.TypeSystem.String, hookType)
            {
                HasThis = false,
                ExplicitThis = false,
                CallingConvention = MethodCallingConvention.Default
            };
            rewriteRef.Parameters.Add(new ParameterDefinition(assembly.MainModule.TypeSystem.String));

            var il = method.Body.GetILProcessor();
            var first = method.Body.Instructions[0];
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
            il.InsertBefore(first, il.Create(OpCodes.Call, rewriteRef));
            il.InsertBefore(first, il.Create(OpCodes.Starg_S, method.Parameters[0]));
            return true;
        }

        private static bool PatchMoogleWarpMenus(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            bool patched = false;
            var ts = assembly.MainModule.TypeSystem;
            var moogleType = new TypeReference("Memoria.Archipelago", "APMoogleWarpManager", assembly.MainModule, apAsmRef);

            // 1. Dialog.set_Phrase(string value): run APMoogleWarpManager.OnDialogSetPhrase(this, value)
            // right after APDialogHook.RewriteDialogPhraseIfPending (or at method entry if absent).
            var dialogType = assembly.MainModule.GetType("Dialog");
            if (dialogType != null)
            {
                var setPhrase = dialogType.Methods.FirstOrDefault(m => m.Name == "set_Phrase" && m.Parameters.Count == 1);
                if (setPhrase != null && setPhrase.Body != null && setPhrase.Body.Instructions.Count > 0)
                {
                    bool already = setPhrase.Body.Instructions.Any(i =>
                        i.OpCode == OpCodes.Call && i.Operand is MethodReference mr &&
                        mr.DeclaringType.FullName == "Memoria.Archipelago.APMoogleWarpManager" &&
                        mr.Name == "OnDialogSetPhrase");

                    if (!already)
                    {
                        var onPhraseRef = new MethodReference("OnDialogSetPhrase", ts.String, moogleType)
                        {
                            HasThis = false,
                            ExplicitThis = false,
                            CallingConvention = MethodCallingConvention.Default
                        };
                        onPhraseRef.Parameters.Add(new ParameterDefinition(dialogType));
                        onPhraseRef.Parameters.Add(new ParameterDefinition(ts.String));

                        var il = setPhrase.Body.GetILProcessor();
                        Instruction anchor = setPhrase.Body.Instructions[0];
                        for (int i = 0; i < setPhrase.Body.Instructions.Count; i++)
                        {
                            var ins = setPhrase.Body.Instructions[i];
                            if (ins.OpCode == OpCodes.Call &&
                                ins.Operand is MethodReference mr &&
                                mr.Name == "RewriteDialogPhraseIfPending" &&
                                i + 2 < setPhrase.Body.Instructions.Count &&
                                (setPhrase.Body.Instructions[i + 1].OpCode == OpCodes.Starg_S ||
                                 setPhrase.Body.Instructions[i + 1].OpCode == OpCodes.Starg))
                            {
                                anchor = setPhrase.Body.Instructions[i + 2];
                                break;
                            }
                        }

                        il.InsertBefore(anchor, il.Create(OpCodes.Ldarg_0));
                        il.InsertBefore(anchor, il.Create(OpCodes.Ldarg_1));
                        il.InsertBefore(anchor, il.Create(OpCodes.Call, onPhraseRef));
                        il.InsertBefore(anchor, il.Create(OpCodes.Starg_S, setPhrase.Parameters[0]));
                        patched = true;
                    }
                }
            }

            // 2. ETb.GetChoose(): postfix before every ret -> APMoogleWarpManager.OnAfterGetChoose(int32)
            var etbType = assembly.MainModule.GetType("ETb");
            if (etbType != null)
            {
                var getChoose = etbType.Methods.FirstOrDefault(m => m.Name == "GetChoose" && m.Parameters.Count == 0 && m.HasBody);
                if (getChoose != null && getChoose.Body.Instructions.Count > 0)
                {
                    bool already = getChoose.Body.Instructions.Any(i =>
                        i.OpCode == OpCodes.Call && i.Operand is MethodReference mr &&
                        mr.DeclaringType.FullName == "Memoria.Archipelago.APMoogleWarpManager" &&
                        mr.Name == "OnAfterGetChoose");

                    if (!already)
                    {
                        var returns = getChoose.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList();
                        if (returns.Count > 0)
                        {
                            var onGetChooseRef = new MethodReference("OnAfterGetChoose", ts.Int32, moogleType)
                            {
                                HasThis = false,
                                ExplicitThis = false,
                                CallingConvention = MethodCallingConvention.Default
                            };
                            onGetChooseRef.Parameters.Add(new ParameterDefinition(ts.Int32));

                            var il = getChoose.Body.GetILProcessor();
                            foreach (var retIns in returns)
                            {
                                var callIns = il.Create(OpCodes.Call, onGetChooseRef);
                                il.InsertBefore(retIns, callIns);

                                foreach (var ins in getChoose.Body.Instructions)
                                {
                                    if (ReferenceEquals(ins.Operand, retIns))
                                    {
                                        ins.Operand = callIns;
                                    }
                                    else if (ins.Operand is Instruction[] targets)
                                    {
                                        for (int t = 0; t < targets.Length; t++)
                                        {
                                            if (ReferenceEquals(targets[t], retIns))
                                                targets[t] = callIns;
                                        }
                                    }
                                }

                                foreach (var eh in getChoose.Body.ExceptionHandlers)
                                {
                                    if (ReferenceEquals(eh.TryEnd, retIns))
                                        eh.TryEnd = callIns;
                                    if (ReferenceEquals(eh.HandlerEnd, retIns))
                                        eh.HandlerEnd = callIns;
                                }
                            }
                            patched = true;
                        }
                    }
                }
            }

            return patched;
        }

    }
}
