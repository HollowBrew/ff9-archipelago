using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Memoria.Archipelago.Patcher
{
    internal static class ILInspector
    {
        public static void InspectAssembly(string dllPath)
        {
            Console.WriteLine($"Inspecting assembly: {dllPath}");
            using var assembly = AssemblyDefinition.ReadAssembly(dllPath);
            var type = assembly.MainModule.GetType("Memoria.Prime.GameLoopManager");
            if (type == null)
            {
                Console.WriteLine("Type 'Memoria.Prime.GameLoopManager' not found!");
                return;
            }

            var method = type.Methods.FirstOrDefault(m => m.Name == "RaiseStartEvent");
            if (method == null)
            {
                Console.WriteLine("Method 'RaiseStartEvent' not found in GameLoopManager!");
                return;
            }

            Console.WriteLine($"Method 'RaiseStartEvent' found. Instructions ({method.Body.Instructions.Count}):");
            foreach (var ins in method.Body.Instructions)
            {
                Console.WriteLine($"  {ins.Offset:X4}: {ins.OpCode} {ins.Operand}");
            }
        }

        public static void InspectEngineClasses(string dllPath)
        {
            Console.WriteLine($"Inspecting CharacterId in: {dllPath}");
            using var assembly = AssemblyDefinition.ReadAssembly(dllPath);

            var cid = assembly.MainModule.Types.FirstOrDefault(t => t.Name == "CharacterId");
            if (cid != null)
            {
                foreach (var f in cid.Fields)
                {
                    Console.WriteLine($"  {f.Name} = {f.Constant}");
                }
            }
        }

        public static void InspectSpecificMethod(string dllPath, string typeName, string methodName, int startOffset = 0, int endOffset = int.MaxValue)
        {
            Console.WriteLine($"Inspecting {typeName}.{methodName} in: {dllPath}");
            using var assembly = AssemblyDefinition.ReadAssembly(dllPath);
            var type = assembly.MainModule.GetTypes().FirstOrDefault(t => t.Name == typeName || t.FullName == typeName || t.FullName.EndsWith("/" + typeName));
            if (type == null)
            {
                Console.WriteLine($"Type '{typeName}' not found!");
                return;
            }

            var methods = type.Methods.Where(m => m.Name == methodName).ToList();
            if (methods.Count == 0)
            {
                Console.WriteLine($"Method '{methodName}' not found in {typeName}!");
                return;
            }

            foreach (var method in methods)
            {
                string pList = string.Join(", ", method.Parameters.Select(p => $"{p.ParameterType.Name} {p.Name}"));
                Console.WriteLine($"\n--- Method: {method.Name}({pList}) ({method.Body?.Instructions.Count ?? 0} ins) ---");
                if (method.Body != null)
                {
                    for (int i = 0; i < method.Body.Instructions.Count; i++)
                    {
                        var ins = method.Body.Instructions[i];
                        if (ins.Offset >= startOffset && ins.Offset <= endOffset)
                        {
                            if (ins.Operand is Instruction[] targets)
                            {
                                Console.WriteLine($"  {ins.Offset:X4}: {ins.OpCode} [{string.Join(", ", targets.Select((t, idx) => $"{idx}->{t.Offset:X4}"))}]");
                            }
                            else
                            {
                                Console.WriteLine($"  {ins.Offset:X4}: {ins.OpCode} {ins.Operand}");
                            }
                        }
                    }
                }
            }
        }

        public static void InspectEnum(string dllPath, string enumName)
        {
            Console.WriteLine($"Inspecting enum '{enumName}' in: {dllPath}");
            using var assembly = AssemblyDefinition.ReadAssembly(dllPath);
            var type = assembly.MainModule.Types.FirstOrDefault(t => t.Name == enumName);
            if (type == null)
            {
                Console.WriteLine($"Enum '{enumName}' not found.");
                return;
            }
            foreach (var f in type.Fields.Where(f => f.IsStatic))
            {
                Console.WriteLine($"  {f.Name} = {f.Constant} (0x{f.Constant:X})");
            }
        }

        public static void InspectNestedTypes(string dllPath, string parentTypeName)
        {
            Console.WriteLine($"Inspecting nested types of '{parentTypeName}' in: {dllPath}");
            using var assembly = AssemblyDefinition.ReadAssembly(dllPath);
            var parent = assembly.MainModule.Types.FirstOrDefault(t => t.Name == parentTypeName);
            if (parent == null)
            {
                Console.WriteLine($"Parent type '{parentTypeName}' not found.");
                return;
            }
            foreach (var nt in parent.NestedTypes)
            {
                Console.WriteLine($"  {nt.Name} (IsEnum: {nt.IsEnum})");
                if (nt.IsEnum)
                {
                    foreach (var f in nt.Fields.Where(f => f.IsStatic))
                    {
                        Console.WriteLine($"    {f.Name} = {f.Constant}");
                    }
                }
            }
        }

        public static void SearchMethods(string dllPath, string keyword)
        {
            Console.WriteLine($"Searching methods containing '{keyword}' in: {dllPath}");
            using var assembly = AssemblyDefinition.ReadAssembly(dllPath);
            foreach (var t in assembly.MainModule.Types)
            {
                foreach (var m in t.Methods)
                {
                    if (m.Name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        Console.WriteLine($"  {t.FullName}.{m.Name}");
                    }
                }
            }
        }

        public static void SearchTypes(string dllPath, string keyword)
        {
            Console.WriteLine($"Searching types containing '{keyword}' in: {dllPath}");
            using var assembly = AssemblyDefinition.ReadAssembly(dllPath);
            foreach (var t in assembly.MainModule.Types)
            {
                if (t.Name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Console.WriteLine($"  {t.FullName}");
                }
            }
        }

        public static void FindTypeReferences(string dllPath, string typeName)
        {
            Console.WriteLine($"Searching for references to type '{typeName}' in: {dllPath}");
            using var assembly = AssemblyDefinition.ReadAssembly(dllPath);
            foreach (var t in assembly.MainModule.Types)
            {
                foreach (var m in t.Methods)
                {
                    if (m.Body == null) continue;
                    foreach (var ins in m.Body.Instructions)
                    {
                        string opStr = ins.Operand?.ToString() ?? "";
                        if (opStr.Contains(typeName))
                        {
                            Console.WriteLine($"  In {t.FullName}.{m.Name} ({ins.OpCode} {opStr})");
                        }
                    }
                }
            }
        }

        public static void ListClassMethods(string dllPath, string typeName)
        {
            Console.WriteLine($"Listing methods of '{typeName}' in: {dllPath}");
            using var assembly = AssemblyDefinition.ReadAssembly(dllPath);

            var type = assembly.MainModule.GetTypes().FirstOrDefault(t => t.Name == typeName);
            if (type == null)
            {
                Console.WriteLine($"Type '{typeName}' not found!");
                return;
            }

            foreach (var m in type.Methods)
            {
                string pList = string.Join(", ", m.Parameters.Select(p => $"{p.ParameterType.Name} {p.Name}"));
                Console.WriteLine($"  {m.ReturnType.Name} {m.Name}({pList})");
            }
        }

        public static void SearchInt(string dllPath, int targetVal)
        {
            Console.WriteLine($"Searching for integer {targetVal} in: {dllPath}");
            using var assembly = AssemblyDefinition.ReadAssembly(dllPath);
            foreach (var t in assembly.MainModule.Types)
            {
                foreach (var m in t.Methods)
                {
                    if (m.Body == null || m.Name == ".cctor" && t.Name == "FF9DBAll") continue;
                    foreach (var ins in m.Body.Instructions)
                    {
                        if (ins.OpCode == OpCodes.Ldc_I4 && ins.Operand is int v && v == targetVal)
                        {
                            Console.WriteLine($"  {t.FullName}.{m.Name} at {ins.Offset:X4}");
                        }
                    }
                }
            }
        }

        public static void SearchAnims(string dllPath, string keyword)
        {
            Console.WriteLine($"Searching animations matching '{keyword}' in: {dllPath}");
            using var assembly = AssemblyDefinition.ReadAssembly(dllPath);
            var type = assembly.MainModule.GetTypes().FirstOrDefault(t => t.Name == "FF9DBAll");
            if (type == null) return;
            var cctor = type.Methods.FirstOrDefault(m => m.Name == ".cctor");
            if (cctor?.Body == null) return;

            var ins = cctor.Body.Instructions;
            for (int i = 0; i < ins.Count; i++)
            {
                if (ins[i].OpCode == OpCodes.Ldstr && ins[i].Operand is string s && s.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // Look backwards for ldc.i4
                    int animId = -1;
                    for (int j = i - 1; j >= 0 && j >= i - 5; j--)
                    {
                        if (ins[j].OpCode == OpCodes.Ldc_I4)
                        {
                            animId = (int)ins[j].Operand;
                            break;
                        }
                        if (ins[j].OpCode.Name.StartsWith("ldc.i4."))
                        {
                            string sub = ins[j].OpCode.Name.Substring(7);
                            if (int.TryParse(sub, out int val)) { animId = val; break; }
                        }
                    }
                    Console.WriteLine($"  ID {animId}: \"{s}\"");
                }
            }
        }

        public static void ListClassFields(string dllPath, string typeName)
        {
            Console.WriteLine($"Listing fields of '{typeName}' in: {dllPath}");
            var assembly = AssemblyDefinition.ReadAssembly(dllPath);

            var type = assembly.MainModule.GetTypes().FirstOrDefault(t => t.Name == typeName || t.FullName == typeName);
            if (type == null)
            {
                string primePath = Path.Combine(Path.GetDirectoryName(dllPath), "Memoria.Prime.dll");
                if (File.Exists(primePath))
                {
                    assembly.Dispose();
                    assembly = AssemblyDefinition.ReadAssembly(primePath);
                    type = assembly.MainModule.GetTypes().FirstOrDefault(t => t.Name == typeName || t.FullName == typeName);
                }
            }
            if (type == null)
            {
                Console.WriteLine($"Type '{typeName}' not found!");
                assembly.Dispose();
                return;
            }

            foreach (var f in type.Fields)
            {
                Console.WriteLine($"  {f.FieldType.Name} {f.Name} = {f.Constant}");
            }
            assembly.Dispose();
        }

        public static void FindFieldReferences(string dllPath, string fieldName)
        {
            Console.WriteLine($"Searching for references to '{fieldName}' in: {dllPath}");
            using var assembly = AssemblyDefinition.ReadAssembly(dllPath);

            foreach (var t in assembly.MainModule.Types)
            {
                foreach (var m in t.Methods)
                {
                    if (m.Body != null && m.Body.Instructions.Any(i => 
                        (i.Operand as FieldReference)?.Name == fieldName))
                    {
                        Console.WriteLine($"  {t.FullName}.{m.Name}");
                    }
                }
            }
        }

        public static void FindCallers(string dllPath, string methodName)
        {
            Console.WriteLine($"Searching for callers of '{methodName}' in: {dllPath}");
            using var assembly = AssemblyDefinition.ReadAssembly(dllPath);

            foreach (var t in assembly.MainModule.Types)
            {
                foreach (var m in t.Methods)
                {
                    if (m.Body != null)
                    {
                        for (int i = 0; i < m.Body.Instructions.Count; i++)
                        {
                            var ins = m.Body.Instructions[i];
                            if ((ins.Operand as MethodReference)?.Name == methodName)
                            {
                                Console.WriteLine($"  {t.FullName}.{m.Name} at {ins.Offset:X4} ({ins.OpCode})");
                                int start = Math.Max(0, i - 10);
                                int end = Math.Min(m.Body.Instructions.Count - 1, i + 10);
                                for (int j = start; j <= end; j++)
                                {
                                    Console.WriteLine($"    {(j == i ? "=>" : "  ")} {m.Body.Instructions[j].Offset:X4}: {m.Body.Instructions[j].OpCode} {m.Body.Instructions[j].Operand}");
                                }
                            }
                        }
                    }
                }
            }
        }

        public static bool TryGetLdcI4(Instruction ins, out int val)
        {
            val = 0;
            if (ins == null) return false;
            if (ins.OpCode == OpCodes.Ldc_I4_0) { val = 0; return true; }
            if (ins.OpCode == OpCodes.Ldc_I4_1) { val = 1; return true; }
            if (ins.OpCode == OpCodes.Ldc_I4_2) { val = 2; return true; }
            if (ins.OpCode == OpCodes.Ldc_I4_3) { val = 3; return true; }
            if (ins.OpCode == OpCodes.Ldc_I4_4) { val = 4; return true; }
            if (ins.OpCode == OpCodes.Ldc_I4_5) { val = 5; return true; }
            if (ins.OpCode == OpCodes.Ldc_I4_6) { val = 6; return true; }
            if (ins.OpCode == OpCodes.Ldc_I4_7) { val = 7; return true; }
            if (ins.OpCode == OpCodes.Ldc_I4_8) { val = 8; return true; }
            if (ins.OpCode == OpCodes.Ldc_I4_M1) { val = -1; return true; }
            if (ins.OpCode == OpCodes.Ldc_I4_S) { val = (sbyte)ins.Operand; return true; }
            if (ins.OpCode == OpCodes.Ldc_I4) { val = (int)ins.Operand; return true; }
            return false;
        }

        public static void InspectMapTransitions(string dllPath)
        {
            Console.WriteLine($"Inspecting ALEX and LIND in: {dllPath}");
            using var assembly = AssemblyDefinition.ReadAssembly(dllPath);

            var db = assembly.MainModule.Types.FirstOrDefault(t => t.Name == "FF9DBAll");
            if (db != null)
            {
                var cctor = db.Methods.FirstOrDefault(m => m.Name == ".cctor");
                if (cctor != null)
                {
                    Console.WriteLine("\n[+] ALEX and LIND map entries:");
                    for (int i = 0; i < cctor.Body.Instructions.Count - 2; i++)
                    {
                        var ins1 = cctor.Body.Instructions[i];
                        var ins2 = cctor.Body.Instructions[i + 1];
                        var ins3 = cctor.Body.Instructions[i + 2];
                        if (TryGetLdcI4(ins1, out int id) && ins2.OpCode == OpCodes.Ldstr && ins3.OpCode == OpCodes.Callvirt && (ins3.Operand as MethodReference)?.Name == "Add")
                        {
                            string name = (string)ins2.Operand;
                            if (name.StartsWith("EVT_ALEX") || name.StartsWith("EVT_LIND"))
                            {
                                Console.WriteLine($"  [{id,4}] {name}");
                            }
                        }
                    }
                }
            }
        }

        public static void FindMissingMaps(string csharpDll)
        {
            var r = new ReaderParameters { ReadWrite = false };
            using (var asm = AssemblyDefinition.ReadAssembly(csharpDll, r))
            {
                var fbgKeys = new System.Collections.Generic.HashSet<int>();
                var mesKeys = new System.Collections.Generic.HashSet<int>();
                var eventDB = new System.Collections.Generic.Dictionary<int, string>();

                TypeDefinition eeUtils = asm.MainModule.Types.FirstOrDefault(t => t.Name == "EventEngineUtils");
                if (eeUtils != null)
                {
                    MethodDefinition cctor = eeUtils.Methods.FirstOrDefault(m => m.Name == ".cctor");
                    if (cctor != null)
                    {
                        for (int i = 0; i < cctor.Body.Instructions.Count; i++)
                        {
                            var ins = cctor.Body.Instructions[i];
                            if (ins.OpCode == OpCodes.Callvirt && ins.Operand != null && ins.Operand.ToString().Contains("Dictionary`2<System.Int32,System.String>::Add"))
                            {
                                int key;
                                if (i >= 2 && TryGetLdcI4(cctor.Body.Instructions[i - 2], out key))
                                    fbgKeys.Add(key);
                            }
                            if (ins.OpCode == OpCodes.Callvirt && ins.Operand != null && ins.Operand.ToString().Contains("Dictionary`2<System.Int32,System.Int32>::Add"))
                            {
                                int key;
                                if (i >= 2 && TryGetLdcI4(cctor.Body.Instructions[i - 2], out key))
                                    mesKeys.Add(key);
                            }
                        }
                    }
                }

                TypeDefinition ff9db = asm.MainModule.Types.FirstOrDefault(t => t.Name == "FF9DBAll");
                if (ff9db != null)
                {
                    MethodDefinition cctor = ff9db.Methods.FirstOrDefault(m => m.Name == ".cctor");
                    if (cctor != null)
                    {
                        for (int i = 0; i < cctor.Body.Instructions.Count; i++)
                        {
                            var ins = cctor.Body.Instructions[i];
                            if (ins.OpCode == OpCodes.Callvirt && ins.Operand != null && ins.Operand.ToString().Contains("Dictionary`2<System.Int32,System.String>::Add"))
                            {
                                int key;
                                if (i >= 2 && TryGetLdcI4(cctor.Body.Instructions[i - 2], out key))
                                {
                                    string val = cctor.Body.Instructions[i - 1].Operand as string;
                                    if (val != null && val.StartsWith("EVT_"))
                                        eventDB[key] = val;
                                }
                            }
                        }
                    }
                }

                Console.WriteLine($"EventDB total maps: {eventDB.Count}");
                Console.WriteLine($"eventIDToFBGID keys: {fbgKeys.Count}");
                Console.WriteLine($"eventIDToMESID keys: {mesKeys.Count}");

                Console.WriteLine("\nMaps present in EventDB but MISSING from eventIDToFBGID:");
                foreach (var kvp in eventDB)
                {
                    if (!fbgKeys.Contains(kvp.Key))
                    {
                        Console.WriteLine($"  Map {kvp.Key}: {kvp.Value} (MESID missing: {!mesKeys.Contains(kvp.Key)})");
                    }
                }
            }
        }


    }
}
