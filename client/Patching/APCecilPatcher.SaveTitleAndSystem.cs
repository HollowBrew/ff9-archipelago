using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Memoria.Archipelago
{
    public static partial class APCecilPatcher
    {
        private static bool IsTitleNewGameCallbackCandidate(MethodDefinition method)
        {
            if (method == null || !method.HasBody)
                return false;

            var instructions = method.Body.Instructions;
            int reinitIdx = -1;
            for (int i = 0; i < instructions.Count; i++)
            {
                var ins = instructions[i];
                if (ins.OpCode == OpCodes.Call && ins.Operand is MethodReference mr)
                {
                    if (mr.DeclaringType.FullName == "Memoria.Archipelago.APSpawnManager" &&
                        mr.Name == "OnNewGameClicked")
                    {
                        return true;
                    }

                    if (reinitIdx < 0 && mr.Name == "ReInitStateSystem")
                    {
                        reinitIdx = i;
                    }
                    else if (reinitIdx >= 0 && mr.Name == "Replace")
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static MethodDefinition ResolveTitleMethod(TypeDefinition titleType, MethodReference mr)
        {
            if (mr == null)
                return null;

            var direct = titleType.Methods.FirstOrDefault(m =>
                m.Name == mr.Name && m.Parameters.Count == mr.Parameters.Count);
            if (direct != null)
                return direct;

            var nested = titleType.NestedTypes
                .SelectMany(nt => nt.Methods)
                .FirstOrDefault(m => m.Name == mr.Name && m.Parameters.Count == mr.Parameters.Count);
            if (nested != null)
                return nested;

            try
            {
                return mr.Resolve();
            }
            catch
            {
                return null;
            }
        }

        private static MethodDefinition FindTitleNewGameCallbackMethod(TypeDefinition titleType)
        {
            // 1. Primary: resolve the delegate target via ldftn inside TitleUI.OnNewGameButtonClick
            var onNewGame = titleType.Methods.FirstOrDefault(m => m.Name == "OnNewGameButtonClick" && m.HasBody);
            if (onNewGame != null)
            {
                foreach (var ins in onNewGame.Body.Instructions)
                {
                    if (ins.OpCode == OpCodes.Ldftn && ins.Operand is MethodReference mr)
                    {
                        var candidate = ResolveTitleMethod(titleType, mr);
                        if (IsTitleNewGameCallbackCandidate(candidate))
                            return candidate;
                    }
                }
            }

            var allMethods = titleType.Methods
                .Concat(titleType.NestedTypes.SelectMany(nt => nt.Methods))
                .ToList();

            // 2. Fallback 1: compiler-generated lambda prefix match
            var prefixMatch = allMethods.FirstOrDefault(m =>
                m.Name.StartsWith("<OnNewGameButtonClick>b__", StringComparison.Ordinal) &&
                IsTitleNewGameCallbackCandidate(m));
            if (prefixMatch != null)
                return prefixMatch;

            // 3. Fallback 2: substring match on OnNewGameButtonClick (excluding the outer handler)
            return allMethods.FirstOrDefault(m =>
                m.Name != "OnNewGameButtonClick" &&
                m.Name.IndexOf("OnNewGameButtonClick", StringComparison.Ordinal) >= 0 &&
                IsTitleNewGameCallbackCandidate(m));
        }

        private static bool PatchTitleUINewGame(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var titleType = assembly.MainModule.GetType("TitleUI");
            if (titleType == null) return false;

            var method = FindTitleNewGameCallbackMethod(titleType);
            if (method == null) return false;

            bool alreadyPatched = method.Body.Instructions.Any(ins =>
                ins.OpCode == OpCodes.Call &&
                ins.Operand is MethodReference mr &&
                mr.DeclaringType.FullName == "Memoria.Archipelago.APSpawnManager" &&
                mr.Name == "OnNewGameClicked");

            if (alreadyPatched) return false;

            var spawnType = new TypeReference("Memoria.Archipelago", "APSpawnManager", assembly.MainModule, apAsmRef);
            var newGameMethodRef = new MethodReference("OnNewGameClicked", assembly.MainModule.TypeSystem.Void, spawnType)
            {
                HasThis = false,
                ExplicitThis = false,
                CallingConvention = MethodCallingConvention.Default
            };

            var il = method.Body.GetILProcessor();
            int reinitIdx = -1;
            for (int i = 0; i < method.Body.Instructions.Count; i++)
            {
                var ins = method.Body.Instructions[i];
                if (ins.OpCode == OpCodes.Call && ins.Operand is MethodReference mr && mr.Name == "ReInitStateSystem")
                {
                    reinitIdx = i;
                    break;
                }
            }

            if (reinitIdx >= 0)
            {
                int replaceIdx = -1;
                for (int i = reinitIdx + 1; i < method.Body.Instructions.Count; i++)
                {
                    var ins = method.Body.Instructions[i];
                    if (ins.OpCode == OpCodes.Call && ins.Operand is MethodReference mr && mr.Name == "Replace")
                    {
                        replaceIdx = i;
                        break;
                    }
                }

                if (replaceIdx >= 0)
                {
                    int countToRemove = replaceIdx - reinitIdx + 1;
                    var targetIns = method.Body.Instructions[reinitIdx];
                    var callIns = il.Create(OpCodes.Call, newGameMethodRef);
                    il.InsertBefore(targetIns, callIns);

                    for (int r = 0; r < countToRemove; r++)
                    {
                        il.Remove(method.Body.Instructions[reinitIdx + 1]);
                    }
                    return true;
                }
            }

            return false;
        }

        private static bool PatchActorSafety(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            bool anyPatched = false;

            // 1. AnimationFactory.AddAnimWithAnimatioName: guard against null GameObject
            var animFactory = assembly.MainModule.Types.FirstOrDefault(t => t.Name == "AnimationFactory");
            if (animFactory != null)
            {
                var method = animFactory.Methods.FirstOrDefault(m => m.Name == "AddAnimWithAnimatioName");
                if (method != null && method.Body != null)
                {
                    bool already = method.Body.Instructions.Count > 0 &&
                                   method.Body.Instructions[0].OpCode == OpCodes.Ldarg_0 &&
                                   method.Body.Instructions.Count > 1 &&
                                   method.Body.Instructions[1].OpCode == OpCodes.Ldnull;
                    if (!already)
                    {
                        var il = method.Body.GetILProcessor();
                        var first = method.Body.Instructions[0];
                        MethodReference eqMethod = null;
                        foreach (var ins in method.Body.Instructions)
                        {
                            if (ins.OpCode == OpCodes.Call && ins.Operand is MethodReference mr && mr.Name == "op_Equality")
                            {
                                eqMethod = mr;
                                break;
                            }
                        }

                        if (eqMethod != null)
                        {
                            il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
                            il.InsertBefore(first, il.Create(OpCodes.Ldnull));
                            il.InsertBefore(first, il.Create(OpCodes.Call, eqMethod));
                            il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
                            il.InsertBefore(first, il.Create(OpCodes.Ret));
                            anyPatched = true;
                        }
                    }
                }

                // 1b. AnimationFactory.AddAnimToGameObject: guard Animation.AddClip against null clips
                var addAnimToGo = animFactory.Methods.FirstOrDefault(m => m.Name == "AddAnimToGameObject");
                if (addAnimToGo != null && addAnimToGo.Body != null)
                {
                    var bootstrapType = new TypeReference("Memoria.Archipelago", "APBootstrap", assembly.MainModule, apAsmRef);
                    MethodReference safeAddClipRef = null;

                    foreach (var ins in addAnimToGo.Body.Instructions)
                    {
                        if (ins.OpCode == OpCodes.Callvirt &&
                            ins.Operand is MethodReference mr &&
                            mr.DeclaringType != null &&
                            mr.DeclaringType.Name == "Animation" &&
                            mr.Name == "AddClip" &&
                            mr.Parameters.Count == 2)
                        {
                            if (safeAddClipRef == null)
                            {
                                safeAddClipRef = new MethodReference("SafeAddAnimationClip", assembly.MainModule.TypeSystem.Void, bootstrapType)
                                {
                                    HasThis = false,
                                    ExplicitThis = false,
                                    CallingConvention = MethodCallingConvention.Default
                                };
                                safeAddClipRef.Parameters.Add(new ParameterDefinition(mr.DeclaringType));
                                safeAddClipRef.Parameters.Add(new ParameterDefinition(mr.Parameters[0].ParameterType));
                                safeAddClipRef.Parameters.Add(new ParameterDefinition(assembly.MainModule.TypeSystem.String));
                            }
                            ins.OpCode = OpCodes.Call;
                            ins.Operand = safeAddClipRef;
                            anyPatched = true;
                        }
                    }
                }
            }

            // 2. EventEngineUtils.GetCharAnimFrame: guard against null GameObject
            var eeUtils = assembly.MainModule.Types.FirstOrDefault(t => t.Name == "EventEngineUtils");
            if (eeUtils != null)
            {
                var method = eeUtils.Methods.FirstOrDefault(m => m.Name == "GetCharAnimFrame");
                if (method != null && method.Body != null)
                {
                    bool already = method.Body.Instructions.Count > 0 &&
                                   method.Body.Instructions[0].OpCode == OpCodes.Ldarg_0 &&
                                   method.Body.Instructions.Count > 1 &&
                                   method.Body.Instructions[1].OpCode == OpCodes.Ldnull;
                    if (!already)
                    {
                        var il = method.Body.GetILProcessor();
                        var first = method.Body.Instructions[0];
                        MethodReference eqMethod = null;
                        foreach (var ins in method.Body.Instructions)
                        {
                            if (ins.OpCode == OpCodes.Call && ins.Operand is MethodReference mr && mr.Name == "op_Equality")
                            {
                                eqMethod = mr;
                                break;
                            }
                        }

                        if (eqMethod != null)
                        {
                            il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
                            il.InsertBefore(first, il.Create(OpCodes.Ldnull));
                            il.InsertBefore(first, il.Create(OpCodes.Call, eqMethod));
                            il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
                            il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_M1));
                            il.InsertBefore(first, il.Create(OpCodes.Ret));
                            anyPatched = true;
                        }
                    }
                }
            }

            // 3. FF9StateGlobal.FF9GetCharPtr: detour to APBootstrap.SafeGetCharPtr
            var fldGlobal = assembly.MainModule.Types.FirstOrDefault(t => t.Name == "FF9StateGlobal");
            if (fldGlobal != null)
            {
                var method = fldGlobal.Methods.FirstOrDefault(m => m.Name == "FF9GetCharPtr");
                if (method != null && method.Body != null)
                {
                    bool already = method.Body.Instructions.Any(i =>
                        i.OpCode == OpCodes.Call &&
                        i.Operand is MethodReference mr &&
                        mr.Name == "SafeGetCharPtr");
                    if (!already)
                    {
                        var bootstrapType = new TypeReference("Memoria.Archipelago", "APBootstrap", assembly.MainModule, apAsmRef);
                        var charType = assembly.MainModule.Types.FirstOrDefault(t => t.Name == "FF9Char");
                        var detourMethodRef = new MethodReference("SafeGetCharPtr", charType, bootstrapType)
                        {
                            HasThis = false,
                            ExplicitThis = false,
                            CallingConvention = MethodCallingConvention.Default
                        };
                        detourMethodRef.Parameters.Add(new ParameterDefinition(fldGlobal));
                        detourMethodRef.Parameters.Add(new ParameterDefinition(assembly.MainModule.TypeSystem.Int32));

                        var il = method.Body.GetILProcessor();
                        var first = method.Body.Instructions[0];
                        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
                        il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
                        il.InsertBefore(first, il.Create(OpCodes.Call, detourMethodRef));
                        il.InsertBefore(first, il.Create(OpCodes.Ret));
                        anyPatched = true;
                    }
                }
            }

            // 4. ff9shadow.FF9ShadowOffField & OnField: detour to APBootstrap
            var shadowType = assembly.MainModule.Types.FirstOrDefault(t => t.Name == "ff9shadow");
            if (shadowType != null)
            {
                var offMethod = shadowType.Methods.FirstOrDefault(m => m.Name == "FF9ShadowOffField");
                if (offMethod != null && offMethod.Body != null)
                {
                    bool already = offMethod.Body.Instructions.Any(i =>
                        i.OpCode == OpCodes.Call && i.Operand is MethodReference mr && mr.Name == "SafeShadowOffField");
                    if (!already)
                    {
                        var bootstrapType = new TypeReference("Memoria.Archipelago", "APBootstrap", assembly.MainModule, apAsmRef);
                        var detourMethodRef = new MethodReference("SafeShadowOffField", assembly.MainModule.TypeSystem.Void, bootstrapType)
                        {
                            HasThis = false,
                            ExplicitThis = false,
                            CallingConvention = MethodCallingConvention.Default
                        };
                        detourMethodRef.Parameters.Add(new ParameterDefinition(assembly.MainModule.TypeSystem.Int32));

                        var il = offMethod.Body.GetILProcessor();
                        var first = offMethod.Body.Instructions[0];
                        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
                        il.InsertBefore(first, il.Create(OpCodes.Call, detourMethodRef));
                        il.InsertBefore(first, il.Create(OpCodes.Ret));
                        anyPatched = true;
                    }
                }

                var onMethod = shadowType.Methods.FirstOrDefault(m => m.Name == "FF9ShadowOnField");
                if (onMethod != null && onMethod.Body != null)
                {
                    bool already = onMethod.Body.Instructions.Any(i =>
                        i.OpCode == OpCodes.Call && i.Operand is MethodReference mr && mr.Name == "SafeShadowOnField");
                    if (!already)
                    {
                        var bootstrapType = new TypeReference("Memoria.Archipelago", "APBootstrap", assembly.MainModule, apAsmRef);
                        var detourMethodRef = new MethodReference("SafeShadowOnField", assembly.MainModule.TypeSystem.Void, bootstrapType)
                        {
                            HasThis = false,
                            ExplicitThis = false,
                            CallingConvention = MethodCallingConvention.Default
                        };
                        detourMethodRef.Parameters.Add(new ParameterDefinition(assembly.MainModule.TypeSystem.Int32));

                        var il = onMethod.Body.GetILProcessor();
                        var first = onMethod.Body.Instructions[0];
                        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
                        il.InsertBefore(first, il.Create(OpCodes.Call, detourMethodRef));
                        il.InsertBefore(first, il.Create(OpCodes.Ret));
                        anyPatched = true;
                    }
                }
            }

            return anyPatched;
        }

        private static bool PatchSaveLoadSerializer(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var serializerType = assembly.MainModule.GetType("WinIosAndrSharedDataSerializer");
            if (serializerType == null) return false;

            bool patched = false;
            var saveManagerType = new TypeReference("Memoria.Archipelago", "APSaveManager", assembly.MainModule, apAsmRef);
            var ts = assembly.MainModule.TypeSystem;

            // 1. OnDataSaveFinish(int slotID, int saveID, bool isSuccess) -> APSaveManager.OnSaveCompleted(slotID, saveID, isSuccess)
            var onSaveFinish = serializerType.Methods.FirstOrDefault(m => m.Name == "OnDataSaveFinish" && m.Parameters.Count == 3);
            if (TryInjectHook(onSaveFinish, saveManagerType, "OnSaveCompleted", new[] { ts.Int32, ts.Int32, ts.Boolean }, atEnd: false, OpCodes.Ldarg_1, OpCodes.Ldarg_2, OpCodes.Ldarg_3))
                patched = true;

            // 2. OnDataAutosaveFinish(bool isSuccess) -> APSaveManager.OnAutosaveCompleted(isSuccess)
            var onAutosaveFinish = serializerType.Methods.FirstOrDefault(m => m.Name == "OnDataAutosaveFinish" && m.Parameters.Count == 1);
            if (TryInjectHook(onAutosaveFinish, saveManagerType, "OnAutosaveCompleted", new[] { ts.Boolean }, atEnd: false, OpCodes.Ldarg_1))
                patched = true;

            // 3. OnDataLoadFinish(int slotID, int saveID, JSONClass rootNode) -> APSaveManager.OnLoadCompleted(slotID, saveID) before final ret
            var onLoadFinish = serializerType.Methods.FirstOrDefault(m => m.Name == "OnDataLoadFinish" && m.Parameters.Count == 3);
            if (TryInjectHook(onLoadFinish, saveManagerType, "OnLoadCompleted", new[] { ts.Int32, ts.Int32 }, atEnd: true, OpCodes.Ldarg_1, OpCodes.Ldarg_2))
                patched = true;

            // 4. OnDataAutoloadFinish(JSONClass rootNode) -> APSaveManager.OnAutoloadCompleted() before final ret
            var onAutoloadFinish = serializerType.Methods.FirstOrDefault(m => m.Name == "OnDataAutoloadFinish" && m.Parameters.Count == 1);
            if (TryInjectHook(onAutoloadFinish, saveManagerType, "OnAutoloadCompleted", new TypeReference[0], atEnd: true))
                patched = true;

            return patched;
        }

        private static bool PatchTitleUILoadGuard(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var titleType = assembly.MainModule.GetType("TitleUI");
            if (titleType == null) return false;

            bool patched = false;
            var saveMgrType = new TypeReference("Memoria.Archipelago", "APSaveManager", assembly.MainModule, apAsmRef);
            var ts = assembly.MainModule.TypeSystem;

            if (TryInjectTitleGuardPrefix(titleType.Methods.FirstOrDefault(m => m.Name == "OnNewGameButtonClick"), saveMgrType, "CheckTitleNewGameAllowed", playSfx: true))
                patched = true;
            if (TryInjectTitleGuardPrefix(titleType.Methods.FirstOrDefault(m => m.Name == "OnContinueButtonClick"), saveMgrType, "CheckTitleLoadAllowed", playSfx: true))
                patched = true;
            if (TryInjectTitleGuardPrefix(titleType.Methods.FirstOrDefault(m => m.Name == "OnLoadGameButtonClick"), saveMgrType, "CheckTitleLoadAllowed", playSfx: true))
                patched = true;
            if (TryInjectTitleGuardPrefix(titleType.Methods.FirstOrDefault(m => m.Name == "LoadAutosave"), saveMgrType, "CheckTitleLoadAllowed", playSfx: false))
                patched = true;

            var updateMethod = titleType.Methods.FirstOrDefault(m => m.Name == "Update" && m.Parameters.Count == 0);
            if (TryInjectHook(updateMethod, saveMgrType, "OnTitleUIUpdate", new[] { ts.Object }, atEnd: false, OpCodes.Ldarg_0))
                patched = true;

            return patched;
        }

    }
}
