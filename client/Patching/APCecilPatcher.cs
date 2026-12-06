using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Shared Mono.Cecil IL patcher used by both the in-process Doorstop <see cref="APAutoPatcher"/>
    /// and the standalone CLI <c>Patcher.exe</c> tool so all 21 game hooks stay in 100% parity.
    /// </summary>
    public static partial class APCecilPatcher
    {
        /// <summary>
        /// Applies all Archipelago detour hooks to <paramref name="assembly"/> (idempotent).
        /// Returns true if any method was modified.
        /// </summary>
        public static bool ApplyAllPatches(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            bool modified = false;

            if (PatchFF9ItemAddGeneric(assembly, apAsmRef)) modified = true;
            if (PatchTitleUINewGame(assembly, apAsmRef)) modified = true;
            if (PatchTitleUILoadGuard(assembly, apAsmRef)) modified = true;
            if (PatchEventEngineChangeMap(assembly, apAsmRef)) modified = true;
            if (PatchWorldFrameMainRoutine(assembly, apAsmRef)) modified = true;
            if (PatchActorSafety(assembly, apAsmRef)) modified = true;
            if (PatchEngineCallTracing(assembly, apAsmRef)) modified = true;
            if (PatchChocoboCheck(assembly, apAsmRef)) modified = true;
            if (PatchImportantItemText(assembly, apAsmRef)) modified = true;
            if (PatchServiceEventsResult(assembly, apAsmRef)) modified = true;
            if (PatchWMWorldInitialize(assembly, apAsmRef)) modified = true;
            if (PatchFF9PlayParty(assembly, apAsmRef)) modified = true;
            if (PatchSaveLoadSerializer(assembly, apAsmRef)) modified = true;
            if (PatchBattleInitGuard(assembly, apAsmRef)) modified = true;
            if (PatchDialogPhrase(assembly, apAsmRef)) modified = true;
            if (PatchMoogleWarpMenus(assembly, apAsmRef)) modified = true;
            if (PatchEventEngineAddGil(assembly, apAsmRef)) modified = true;
            if (PatchShopUIInitializeData(assembly, apAsmRef)) modified = true;
            if (PatchBattleEndBossChecks(assembly, apAsmRef)) modified = true;
            if (PatchBattleTargetHelp(assembly, apAsmRef)) modified = true;
            if (PatchPartySettingUI(assembly, apAsmRef)) modified = true;
            if (PatchBattleExpectedCharacters(assembly, apAsmRef)) modified = true;
            if (PatchCardSanityHooks(assembly, apAsmRef)) modified = true;
            if (PatchFrogCatchingMultiplier(assembly, apAsmRef)) modified = true;
            if (PatchChocoboHotColdPoints(assembly, apAsmRef)) modified = true;

            return modified;
        }

        private static bool TryInjectTitleGuardPrefix(MethodDefinition method, TypeReference saveMgrType, string guardMethodName, bool playSfx)
        {
            if (method == null || method.Body == null || method.Body.Instructions.Count == 0)
                return false;

            bool alreadyPatched = method.Body.Instructions.Any(ins =>
                ins.OpCode == OpCodes.Call &&
                ins.Operand is MethodReference mr &&
                mr.DeclaringType.FullName == saveMgrType.FullName &&
                mr.Name == guardMethodName);
            if (alreadyPatched)
                return false;

            var ts = method.Module.TypeSystem;
            var checkRef = new MethodReference(guardMethodName, ts.Boolean, saveMgrType)
            {
                HasThis = false,
                ExplicitThis = false,
                CallingConvention = MethodCallingConvention.Default
            };
            checkRef.Parameters.Add(new ParameterDefinition(ts.Boolean));

            var il = method.Body.GetILProcessor();
            var first = method.Body.Instructions[0];
            il.InsertBefore(first, il.Create(playSfx ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0));
            il.InsertBefore(first, il.Create(OpCodes.Call, checkRef));
            il.InsertBefore(first, il.Create(OpCodes.Brtrue_S, first));
            il.InsertBefore(first, il.Create(OpCodes.Ret));
            return true;
        }

        private static bool TryInjectHook(
            MethodDefinition method,
            TypeReference targetType,
            string targetMethodName,
            TypeReference[] paramTypes,
            bool atEnd,
            params OpCode[] argLoadOpCodes)
        {
            if (method == null || method.Body == null || method.Body.Instructions.Count == 0)
                return false;

            bool alreadyPatched = method.Body.Instructions.Any(ins =>
                ins.OpCode == OpCodes.Call &&
                ins.Operand is MethodReference mr &&
                mr.DeclaringType.FullName == targetType.FullName &&
                mr.Name == targetMethodName);
            if (alreadyPatched)
                return false;

            var hookRef = new MethodReference(targetMethodName, method.Module.TypeSystem.Void, targetType)
            {
                HasThis = false,
                ExplicitThis = false,
                CallingConvention = MethodCallingConvention.Default
            };
            foreach (var pt in paramTypes)
            {
                hookRef.Parameters.Add(new ParameterDefinition(pt));
            }

            var il = method.Body.GetILProcessor();
            var anchor = atEnd
                ? method.Body.Instructions.Last(i => i.OpCode == OpCodes.Ret)
                : method.Body.Instructions[0];

            foreach (var op in argLoadOpCodes)
            {
                il.InsertBefore(anchor, il.Create(op));
            }
            il.InsertBefore(anchor, il.Create(OpCodes.Call, hookRef));
            return true;
        }

        private static bool TryInjectHookBeforeAllReturns(
            MethodDefinition method,
            TypeReference targetType,
            string targetMethodName,
            TypeReference[] paramTypes,
            params OpCode[] argLoadOpCodes)
        {
            if (method == null || method.Body == null || method.Body.Instructions.Count == 0)
                return false;

            bool alreadyPatched = method.Body.Instructions.Any(ins =>
                ins.OpCode == OpCodes.Call &&
                ins.Operand is MethodReference mr &&
                mr.DeclaringType.FullName == targetType.FullName &&
                mr.Name == targetMethodName);
            if (alreadyPatched)
                return false;

            var returns = method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList();
            if (returns.Count == 0)
                return false;

            var hookRef = new MethodReference(targetMethodName, method.Module.TypeSystem.Void, targetType)
            {
                HasThis = false,
                ExplicitThis = false,
                CallingConvention = MethodCallingConvention.Default
            };
            foreach (var pt in paramTypes)
            {
                hookRef.Parameters.Add(new ParameterDefinition(pt));
            }

            var il = method.Body.GetILProcessor();
            foreach (var retIns in returns)
            {
                Instruction firstInserted = null;
                foreach (var op in argLoadOpCodes)
                {
                    var ins = il.Create(op);
                    if (firstInserted == null) firstInserted = ins;
                    il.InsertBefore(retIns, ins);
                }
                var callIns = il.Create(OpCodes.Call, hookRef);
                if (firstInserted == null) firstInserted = callIns;
                il.InsertBefore(retIns, callIns);

                // Redirect any branch or exception handler targeting retIns to the injected hook
                foreach (var ins in method.Body.Instructions)
                {
                    if (ReferenceEquals(ins.Operand, retIns))
                    {
                        ins.Operand = firstInserted;
                    }
                    else if (ins.Operand is Instruction[] targets)
                    {
                        for (int t = 0; t < targets.Length; t++)
                        {
                            if (ReferenceEquals(targets[t], retIns))
                                targets[t] = firstInserted;
                        }
                    }
                }

                foreach (var eh in method.Body.ExceptionHandlers)
                {
                    if (ReferenceEquals(eh.TryEnd, retIns))
                        eh.TryEnd = firstInserted;
                    if (ReferenceEquals(eh.HandlerEnd, retIns))
                        eh.HandlerEnd = firstInserted;
                }
            }

            return true;
        }

        public static void SafeDeployFile(string src, string dest)
        {
            if (string.Equals(Path.GetFullPath(src), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase))
                return;

            try
            {
                File.Copy(src, dest, true);
            }
            catch
            {
                string tempOld = dest + "." + Guid.NewGuid().ToString("N") + ".old";
                try
                {
                    File.Move(dest, tempOld);
                    File.Copy(src, dest, true);
                    try { File.Delete(tempOld); } catch { }
                }
                catch
                {
                    File.Copy(src, dest, true);
                }
            }
        }
    }
}
