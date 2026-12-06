using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Memoria.Archipelago
{
    public static partial class APCecilPatcher
    {
        private static bool PatchEventEngineChangeMap(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var eeType = assembly.MainModule.GetType("EventEngine");
            if (eeType == null) return false;

            bool modified = false;

            // Clean up legacy Detour_FF9ChangeMap hook from EventEngine.FF9ChangeMap so that
            // EventEngine.SetBattleScene (which also calls FF9ChangeMap) is never intercepted as a map warp.
            var changeMapMethod = eeType.Methods.FirstOrDefault(m => m.Name == "FF9ChangeMap");
            if (changeMapMethod != null && changeMapMethod.Body != null && changeMapMethod.Body.Instructions.Count >= 4)
            {
                var ins = changeMapMethod.Body.Instructions;
                if (ins[0].OpCode == OpCodes.Ldarg_0 &&
                    ins[1].OpCode == OpCodes.Ldarg_1 &&
                    ins[2].OpCode == OpCodes.Call &&
                    ins[2].Operand is MethodReference legacyMr &&
                    legacyMr.DeclaringType.FullName == "Memoria.Archipelago.APEntranceManager" &&
                    legacyMr.Name == "Detour_FF9ChangeMap" &&
                    ins[3].OpCode == OpCodes.Ret)
                {
                    var ilChange = changeMapMethod.Body.GetILProcessor();
                    ilChange.Remove(ins[3]);
                    ilChange.Remove(ins[2]);
                    ilChange.Remove(ins[1]);
                    ilChange.Remove(ins[0]);
                    modified = true;
                }
            }

            var setNextMapMethod = eeType.Methods.FirstOrDefault(m => m.Name == "SetNextMap");
            if (setNextMapMethod == null) return modified;

            bool alreadyPatched = setNextMapMethod.Body.Instructions.Any(ins =>
                ins.OpCode == OpCodes.Call &&
                ins.Operand is MethodReference mr &&
                mr.DeclaringType.FullName == "Memoria.Archipelago.APEntranceManager" &&
                mr.Name == "Detour_SetNextMap");

            if (alreadyPatched) return modified;

            var managerType = new TypeReference("Memoria.Archipelago", "APEntranceManager", assembly.MainModule, apAsmRef);
            var detourMethodRef = new MethodReference("Detour_SetNextMap", assembly.MainModule.TypeSystem.Void, managerType)
            {
                HasThis = false,
                ExplicitThis = false,
                CallingConvention = MethodCallingConvention.Default
            };
            detourMethodRef.Parameters.Add(new ParameterDefinition(eeType));
            detourMethodRef.Parameters.Add(new ParameterDefinition(assembly.MainModule.TypeSystem.Int32));

            var il = setNextMapMethod.Body.GetILProcessor();
            var firstInstruction = setNextMapMethod.Body.Instructions[0];

            il.InsertBefore(firstInstruction, il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(firstInstruction, il.Create(OpCodes.Ldarg_1));
            il.InsertBefore(firstInstruction, il.Create(OpCodes.Call, detourMethodRef));
            il.InsertBefore(firstInstruction, il.Create(OpCodes.Ret));
            return true;
        }

        private static bool PatchWorldFrameMainRoutine(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var ff9Type = assembly.MainModule.GetType("ff9");
            if (ff9Type == null) return false;

            var method = ff9Type.Methods.FirstOrDefault(m => m.Name == "w_frameMainRoutine");
            if (method == null) return false;

            bool alreadyPatched = method.Body.Instructions.Any(ins =>
                ins.OpCode == OpCodes.Call &&
                ins.Operand is MethodReference mr &&
                mr.DeclaringType.FullName == "Memoria.Archipelago.APEntranceManager" &&
                mr.Name == "FilterFrameResult");

            if (alreadyPatched) return false;

            var managerType = new TypeReference("Memoria.Archipelago", "APEntranceManager", assembly.MainModule, apAsmRef);
            var filterMethodRef = new MethodReference("FilterFrameResult", assembly.MainModule.TypeSystem.Int32, managerType)
            {
                HasThis = false,
                ExplicitThis = false,
                CallingConvention = MethodCallingConvention.Default
            };
            filterMethodRef.Parameters.Add(new ParameterDefinition(assembly.MainModule.TypeSystem.Int32));

            var il = method.Body.GetILProcessor();
            var lastInstruction = method.Body.Instructions.Last(ins => ins.OpCode == OpCodes.Ret);
            var callInstruction = il.Create(OpCodes.Call, filterMethodRef);
            il.InsertBefore(lastInstruction, callInstruction);
            return true;
        }

        private static bool PatchEngineCallTracing(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            bool anyPatched = false;
            var tracerType = new TypeReference("Memoria.Archipelago", "APEngineTracer", assembly.MainModule, apAsmRef);

            var ff9Type = assembly.MainModule.GetType("ff9");
            if (ff9Type != null)
            {
                // ff9.GetUserControl() -> Detour to APEngineTracer.CheckUserControl()
                var getUserControl = ff9Type.Methods.FirstOrDefault(m => m.Name == "GetUserControl");
                if (getUserControl != null && getUserControl.Body != null)
                {
                    bool already = getUserControl.Body.Instructions.Any(ins =>
                        ins.OpCode == OpCodes.Call && ins.Operand is MethodReference mr &&
                        mr.DeclaringType.FullName == "Memoria.Archipelago.APEngineTracer" && mr.Name == "CheckUserControl");
                    if (!already)
                    {
                        var checkMethod = new MethodReference("CheckUserControl", assembly.MainModule.TypeSystem.Boolean, tracerType)
                        {
                            HasThis = false,
                            ExplicitThis = false,
                            CallingConvention = MethodCallingConvention.Default
                        };

                        var il = getUserControl.Body.GetILProcessor();
                        var first = getUserControl.Body.Instructions[0];
                        il.InsertBefore(first, il.Create(OpCodes.Call, checkMethod));
                        il.InsertBefore(first, il.Create(OpCodes.Ret));
                        anyPatched = true;
                    }
                }
            }

            return anyPatched;
        }

        private static bool PatchChocoboCheck(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var ff9Type = assembly.MainModule.GetType("ff9");
            if (ff9Type == null) return false;

            var method = ff9Type.Methods.FirstOrDefault(m => m.Name == "w_frameChocoboCheck");
            if (method == null || method.Body == null) return false;

            bool already = method.Body.Instructions.Any(ins =>
                ins.OpCode == OpCodes.Call && ins.Operand is MethodReference mr &&
                mr.DeclaringType.FullName == "Memoria.Archipelago.APChocoboManager" && mr.Name == "Detour_w_frameChocoboCheck");

            if (already) return false;

            var chocoManagerType = new TypeReference("Memoria.Archipelago", "APChocoboManager", assembly.MainModule, apAsmRef);
            var detourMethod = new MethodReference("Detour_w_frameChocoboCheck", assembly.MainModule.TypeSystem.Boolean, chocoManagerType)
            {
                HasThis = false,
                ExplicitThis = false,
                CallingConvention = MethodCallingConvention.Default
            };

            var il = method.Body.GetILProcessor();
            var first = method.Body.Instructions[0];
            il.InsertBefore(first, il.Create(OpCodes.Call, detourMethod));
            il.InsertBefore(first, il.Create(OpCodes.Ret));
            return true;
        }

        private static bool PatchServiceEventsResult(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var eeType = assembly.MainModule.GetType("EventEngine");
            if (eeType == null) return false;

            var method = eeType.Methods.FirstOrDefault(m => m.Name == "ServiceEvents");
            if (method == null || method.Body == null) return false;

            bool already = method.Body.Instructions.Any(i =>
                i.OpCode == OpCodes.Call && i.Operand is MethodReference mr && mr.Name == "FilterServiceEventsResult");
            if (already) return false;

            var entranceType = new TypeReference("Memoria.Archipelago", "APEntranceManager", assembly.MainModule, apAsmRef);
            var filterRef = new MethodReference("FilterServiceEventsResult", assembly.MainModule.TypeSystem.Int32, entranceType)
            {
                HasThis = false,
                ExplicitThis = false,
                CallingConvention = MethodCallingConvention.Default
            };
            filterRef.Parameters.Add(new ParameterDefinition(assembly.MainModule.TypeSystem.Int32));

            var il = method.Body.GetILProcessor();
            var lastRet = method.Body.Instructions.Last(i => i.OpCode == OpCodes.Ret);
            il.InsertBefore(lastRet, il.Create(OpCodes.Call, filterRef));
            return true;
        }

        private static bool PatchWMWorldInitialize(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var wmType = assembly.MainModule.GetType("WMWorld");
            if (wmType == null) return false;

            var method = wmType.Methods.FirstOrDefault(m => m.Name == "Initialize" && m.Parameters.Count == 0);
            if (method == null || method.Body == null || method.Body.Instructions.Count == 0) return false;

            bool already = method.Body.Instructions.Any(i =>
                i.OpCode == OpCodes.Call && i.Operand is MethodReference mr &&
                mr.DeclaringType.FullName == "Memoria.Archipelago.APEntranceManager" &&
                mr.Name == "OnWorldMapInitialize");
            if (already) return false;

            var entranceType = new TypeReference("Memoria.Archipelago", "APEntranceManager", assembly.MainModule, apAsmRef);
            var initHookRef = new MethodReference("OnWorldMapInitialize", assembly.MainModule.TypeSystem.Void, entranceType)
            {
                HasThis = false,
                ExplicitThis = false,
                CallingConvention = MethodCallingConvention.Default
            };

            var il = method.Body.GetILProcessor();
            var first = method.Body.Instructions[0];
            il.InsertBefore(first, il.Create(OpCodes.Call, initHookRef));
            return true;
        }

        private static bool PatchFrogCatchingMultiplier(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var globalType = assembly.MainModule.GetType("FF9StateGlobal");
            var frogHandlerType = globalType?.NestedTypes.FirstOrDefault(t => t.Name == "FrogHandler");
            if (frogHandlerType == null) return false;

            var method = frogHandlerType.Methods.FirstOrDefault(m => m.Name == "Increment" && m.Parameters.Count == 0 && m.HasBody);
            if (method == null || method.Body.Instructions.Count == 0) return false;

            bool already = method.Body.Instructions.Any(i =>
                i.OpCode == OpCodes.Call &&
                i.Operand is MethodReference mr &&
                mr.DeclaringType.FullName == "Memoria.Archipelago.APFrogManager" &&
                mr.Name == "GetEffectiveFrogIncrement");
            if (already) return false;

            var targetCall = method.Body.Instructions.FirstOrDefault(i =>
                i.OpCode == OpCodes.Call &&
                i.Operand is MethodReference mr &&
                mr.Name == "get_FrogCatchingIncrement");
            if (targetCall == null) return false;

            var ts = assembly.MainModule.TypeSystem;
            var frogMgrType = new TypeReference("Memoria.Archipelago", "APFrogManager", assembly.MainModule, apAsmRef);
            var getEffectiveRef = new MethodReference("GetEffectiveFrogIncrement", ts.Int32, frogMgrType)
            {
                HasThis = false,
                ExplicitThis = false,
                CallingConvention = MethodCallingConvention.Default
            };
            getEffectiveRef.Parameters.Add(new ParameterDefinition(ts.Int32));
            getEffectiveRef.Parameters.Add(new ParameterDefinition(ts.Int32));

            var il = method.Body.GetILProcessor();
            var loadCur = il.Create(OpCodes.Ldloc_0);
            var callHook = il.Create(OpCodes.Call, getEffectiveRef);
            il.InsertAfter(targetCall, loadCur);
            il.InsertAfter(loadCur, callHook);
            return true;
        }

        private static bool PatchChocoboHotColdPoints(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            var ebinType = assembly.MainModule.GetType("EBin");
            if (ebinType == null) return false;

            var method = ebinType.Methods.FirstOrDefault(m =>
                m.Name == "SetVariableValueInternal" && m.Parameters.Count == 5 && m.HasBody);
            if (method == null || method.Body.Instructions.Count == 0) return false;

            bool already = method.Body.Instructions.Any(i =>
                i.OpCode == OpCodes.Call &&
                i.Operand is MethodReference mr &&
                mr.DeclaringType.FullName == "Memoria.Archipelago.APChocoboManager" &&
                mr.Name == "AdjustEventVariableWrite");
            if (already) return false;

            var ts = assembly.MainModule.TypeSystem;
            var chocoMgrType = new TypeReference("Memoria.Archipelago", "APChocoboManager", assembly.MainModule, apAsmRef);
            var adjustRef = new MethodReference("AdjustEventVariableWrite", ts.Int32, chocoMgrType)
            {
                HasThis = false,
                ExplicitThis = false,
                CallingConvention = MethodCallingConvention.Default
            };
            adjustRef.Parameters.Add(new ParameterDefinition(new ArrayType(ts.Byte)));
            adjustRef.Parameters.Add(new ParameterDefinition(ts.Int32));
            adjustRef.Parameters.Add(new ParameterDefinition(ts.Int32));
            adjustRef.Parameters.Add(new ParameterDefinition(ts.Int32));
            adjustRef.Parameters.Add(new ParameterDefinition(ts.Int32));

            var il = method.Body.GetILProcessor();
            var first = method.Body.Instructions[0];
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_2));
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_3));
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_S, method.Parameters[3]));
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_S, method.Parameters[4]));
            il.InsertBefore(first, il.Create(OpCodes.Call, adjustRef));
            il.InsertBefore(first, il.Create(OpCodes.Starg_S, method.Parameters[3]));
            return true;
        }

    }
}
