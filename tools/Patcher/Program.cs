using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Memoria.Archipelago.Patcher
{
    /// <summary>
    /// Standalone CLI fallback patcher, deployer, and IL inspection tool for Assembly-CSharp.dll
    /// and Memoria.Prime.dll. Note: in-game runtime patching is handled by <c>APAutoPatcher</c> via Doorstop.
    /// </summary>
    class Program
    {
        static int Main(string[] args)
        {
            Console.WriteLine("==================================================");
            Console.WriteLine("Memoria Archipelago Engine Patcher & Deployer");
            Console.WriteLine("==================================================");

            string mode = "--patch";
            string explicitGameDir = null;

            if (args.Length > 0)
            {
                if (args[0].StartsWith("-"))
                {
                    mode = args[0].ToLowerInvariant();
                    if (args.Length > 1 && !args[1].StartsWith("-"))
                        explicitGameDir = args[1];
                }
                else
                {
                    explicitGameDir = args[0];
                }
            }

            string gameDir = FindGameDirectory(explicitGameDir);
            string managedDir = Path.Combine(gameDir, "x64", "FF9_Data", "Managed");
            string csharpDll = Path.Combine(managedDir, "Assembly-CSharp.dll");
            string targetDll = Path.Combine(managedDir, "Memoria.Prime.dll");
            string originalBak = Path.Combine(managedDir, "Memoria.Prime.original.bak");
            Console.WriteLine($"[INFO] Target Final Fantasy IX Directory: {gameDir}");

            switch (mode)
            {
                case "--list-methods":
                    ILInspector.ListClassMethods(csharpDll, args.Length > 1 ? args[1] : "HonoInputManager");
                    return 0;
                case "--list-fields":
                    ILInspector.ListClassFields(csharpDll, args.Length > 1 ? args[1] : "EventContext");
                    return 0;
                case "--find-field-refs":
                case "--find-field":
                    ILInspector.FindFieldReferences(csharpDll, args.Length > 1 ? args[1] : "w_moveCHRControl_Move");
                    return 0;
                case "--find-callers":
                case "--find-call":
                    ILInspector.FindCallers(csharpDll, args.Length > 1 ? args[1] : "FF9ChangeMap");
                    return 0;
                case "--find-missing-maps":
                    ILInspector.FindMissingMaps(csharpDll);
                    return 0;
                case "--inspect-method":
                {
                    string typeName = args.Length > 1 ? args[1] : "WMScriptDirector";
                    string methodName = args.Length > 2 ? args[2] : "HonoUpdate20FPS";
                    int startOffset = args.Length > 3 ? int.Parse(args[3], System.Globalization.NumberStyles.HexNumber) : 0;
                    int endOffset = args.Length > 4 ? int.Parse(args[4], System.Globalization.NumberStyles.HexNumber) : int.MaxValue;
                    ILInspector.InspectSpecificMethod(csharpDll, typeName, methodName, startOffset, endOffset);
                    return 0;
                }
                case "--search-types":
                    ILInspector.SearchTypes(csharpDll, args.Length > 1 ? args[1] : "Party");
                    return 0;
                case "--search-methods":
                    ILInspector.SearchMethods(csharpDll, args.Length > 1 ? args[1] : "Chocobo");
                    return 0;
                case "--search-int":
                    ILInspector.SearchInt(csharpDll, args.Length > 1 ? int.Parse(args[1]) : 4717);
                    return 0;
                case "--search-anims":
                    ILInspector.SearchAnims(csharpDll, args.Length > 1 ? args[1] : "W0_001");
                    return 0;
                case "--inspect-enum":
                    ILInspector.InspectEnum(csharpDll, args.Length > 1 ? args[1] : "CharacterId");
                    return 0;
                case "--inspect-nested-types":
                    ILInspector.InspectNestedTypes(csharpDll, args.Length > 1 ? args[1] : "MainMenuUI");
                    return 0;
                case "--find-type-refs":
                    ILInspector.FindTypeReferences(csharpDll, args.Length > 1 ? args[1] : "PartySettingUI");
                    return 0;
                case "--inspect-engine":
                    ILInspector.ListClassMethods(csharpDll, "ff9play");
                    return 0;
                case "--inspect-map":
                    ILInspector.InspectMapTransitions(csharpDll);
                    return 0;
            }

            if (!Directory.Exists(managedDir))
            {
                Console.WriteLine($"[ERROR] Managed directory not found at: {managedDir}");
                return 1;
            }

            if (!File.Exists(targetDll))
            {
                Console.WriteLine($"[ERROR] Target DLL not found at: {targetDll}");
                return 1;
            }

            switch (mode)
            {
                case "--restore":
                    if (!File.Exists(originalBak))
                    {
                        Console.WriteLine($"[ERROR] Original backup not found at: {originalBak}");
                        return 1;
                    }
                    File.Copy(originalBak, targetDll, true);
                    Console.WriteLine($"[RESTORE] Restored {targetDll} from {originalBak}.");
                    return 0;

                case "--inspect":
                    ILInspector.InspectAssembly(targetDll);
                    return 0;

                case "--patch":
                    try
                    {
                        if (!File.Exists(originalBak))
                        {
                            File.Copy(targetDll, originalBak);
                            Console.WriteLine($"[BACKUP] Created pristine backup at: {originalBak}");
                        }
                        else
                        {
                            Console.WriteLine($"[BACKUP] Pristine backup already exists at: {originalBak}");
                        }

                        PatchMemoriaPrime(targetDll);
                        PatchAssemblyCSharp(managedDir);
                        DeployAssemblies(managedDir);
                        DeployConfig(gameDir);
                        DeployAPWorld();

                        Console.WriteLine("\n[SUCCESS] Memoria.Archipelago deployment and hook injection complete!");
                        return 0;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"\n[ERROR] Patch failed: {ex}");
                        return 1;
                    }

                default:
                    Console.WriteLine($"Unknown mode: {mode}. Use --inspect, --patch, or --restore.");
                    return 1;
            }
        }

        static void PatchMemoriaPrime(string targetDll)
        {
            Console.WriteLine($"Reading {targetDll}...");

            var readerParams = new ReaderParameters { ReadWrite = false };
            AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(targetDll, readerParams);

            var type = assembly.MainModule.GetType("Memoria.Prime.GameLoopManager");
            if (type == null)
            {
                throw new Exception("Type 'Memoria.Prime.GameLoopManager' not found in Memoria.Prime.dll");
            }

            var method = type.Methods.FirstOrDefault(m => m.Name == "RaiseStartEvent");
            if (method == null)
            {
                throw new Exception("Method 'RaiseStartEvent' not found in GameLoopManager");
            }

            // Check if already patched
            bool alreadyPatched = method.Body.Instructions.Any(ins =>
                ins.OpCode == OpCodes.Call &&
                ins.Operand is MethodReference mr &&
                mr.DeclaringType.FullName == "Memoria.Archipelago.APBootstrap" &&
                mr.Name == "Initialize");

            if (alreadyPatched)
            {
                Console.WriteLine("[PATCH] APBootstrap.Initialize() call is already present in RaiseStartEvent. Skipping IL injection.");
                return;
            }

            Console.WriteLine("[PATCH] Injecting APBootstrap.Initialize() into GameLoopManager.RaiseStartEvent()...");

            // Create reference to Memoria.Archipelago assembly
            var apAsmRef = assembly.MainModule.AssemblyReferences.FirstOrDefault(a => a.Name == "Memoria.Archipelago");
            if (apAsmRef == null)
            {
                apAsmRef = new AssemblyNameReference("Memoria.Archipelago", new Version(0, 1, 0, 0));
                assembly.MainModule.AssemblyReferences.Add(apAsmRef);
            }

            var apBootstrapType = new TypeReference("Memoria.Archipelago", "APBootstrap", assembly.MainModule, apAsmRef);
            var initMethodRef = new MethodReference("Initialize", assembly.MainModule.TypeSystem.Void, apBootstrapType)
            {
                HasThis = false,
                ExplicitThis = false,
                CallingConvention = MethodCallingConvention.Default
            };

            var il = method.Body.GetILProcessor();
            var firstInstruction = method.Body.Instructions[0];
            var callInstruction = il.Create(OpCodes.Call, initMethodRef);
            il.InsertBefore(firstInstruction, callInstruction);

            string tempFile = targetDll + ".tmp";
            assembly.Write(tempFile);
            assembly.Dispose();

            SafeDeployFile(tempFile, targetDll);
            try { File.Delete(tempFile); } catch { }
            Console.WriteLine("[PATCH] Successfully updated Memoria.Prime.dll with APBootstrap.Initialize() call.");
        }

        static void PatchAssemblyCSharp(string managedDir)
        {
            string targetDll = Path.Combine(managedDir, "Assembly-CSharp.dll");
            string backupPath = Path.Combine(managedDir, "Assembly-CSharp.dll.archipelago_backup");
            string legacyBak = Path.Combine(managedDir, "Assembly-CSharp.original.bak");

            if (!File.Exists(backupPath))
            {
                if (File.Exists(legacyBak))
                {
                    File.Copy(legacyBak, backupPath, true);
                    Console.WriteLine($"[BACKUP] Adopted existing pristine backup into dedicated backup: {backupPath}");
                }
                else
                {
                    File.Copy(targetDll, backupPath, true);
                    Console.WriteLine($"[BACKUP] Created dedicated non-destructive backup at: {backupPath}");
                }
            }
            else
            {
                Console.WriteLine($"[BACKUP] Dedicated backup already exists at: {backupPath}");
            }

            Console.WriteLine($"Reading {targetDll}...");
            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(managedDir);
            var readerParams = new ReaderParameters { ReadWrite = false, AssemblyResolver = resolver };
            var assembly = AssemblyDefinition.ReadAssembly(targetDll, readerParams);

            var apAsmRef = assembly.MainModule.AssemblyReferences.FirstOrDefault(a => a.Name == "Memoria.Archipelago");
            if (apAsmRef == null)
            {
                apAsmRef = new AssemblyNameReference("Memoria.Archipelago", new Version(0, 1, 0, 0));
                assembly.MainModule.AssemblyReferences.Add(apAsmRef);
            }

            bool modified = Memoria.Archipelago.APCecilPatcher.ApplyAllPatches(assembly, apAsmRef);

            if (modified)
            {
                string tempFile = targetDll + ".tmp";
                assembly.Write(tempFile);
                assembly.Dispose();

                SafeDeployFile(tempFile, targetDll);
                try { File.Delete(tempFile); } catch { }
                Console.WriteLine("[PATCH] Successfully updated Assembly-CSharp.dll with direct detours.");
            }
            else
            {
                assembly.Dispose();
                Console.WriteLine("[PATCH] No new modifications needed for Assembly-CSharp.dll.");
            }
        }

        static void SafeDeployFile(string src, string dest)
        {
            if (string.Equals(Path.GetFullPath(src), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            try
            {
                File.Copy(src, dest, true);
            }
            catch (Exception ex)
            {
                string tempOld = dest + "." + Guid.NewGuid().ToString("N") + ".old";
                try
                {
                    File.Move(dest, tempOld);
                    File.Copy(src, dest, true);
                    try { File.Delete(tempOld); } catch { }
                }
                catch (Exception moveEx)
                {
                    if (File.Exists(dest))
                    {
                        Console.WriteLine($"  [*] Using existing {Path.GetFileName(dest)} in target managed directory ({ex.Message}).");
                    }
                    else
                    {
                        Console.WriteLine($"  [-] ERROR deploying {Path.GetFileName(dest)}: {moveEx.Message}.");
                        throw;
                    }
                }
            }
        }

        static string FindGameDirectory(string explicitPath)
        {
            if (!string.IsNullOrEmpty(explicitPath) && Directory.Exists(explicitPath))
            {
                if (File.Exists(Path.Combine(explicitPath, "x64", "FF9_Data", "Managed", "Memoria.Prime.dll")))
                    return explicitPath;
                if (File.Exists(Path.Combine(explicitPath, "Memoria.Prime.dll")))
                    return Directory.GetParent(Directory.GetParent(Directory.GetParent(explicitPath)?.FullName ?? "")?.FullName ?? "")?.FullName ?? explicitPath;
            }

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            if (File.Exists(Path.Combine(baseDir, "x64", "FF9_Data", "Managed", "Memoria.Prime.dll")))
                return baseDir;

            string parent = Directory.GetParent(baseDir)?.FullName;
            if (!string.IsNullOrEmpty(parent) && File.Exists(Path.Combine(parent, "x64", "FF9_Data", "Managed", "Memoria.Prime.dll")))
                return parent;

            string grandParent = Directory.GetParent(parent ?? "")?.FullName;
            if (!string.IsNullOrEmpty(grandParent) && File.Exists(Path.Combine(grandParent, "x64", "FF9_Data", "Managed", "Memoria.Prime.dll")))
                return grandParent;

            string cwd = Directory.GetCurrentDirectory();
            if (File.Exists(Path.Combine(cwd, "x64", "FF9_Data", "Managed", "Memoria.Prime.dll")))
                return cwd;

            try
            {
                using (var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 377840")
                              ?? Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 377840"))
                {
                    if (key != null)
                    {
                        string loc = key.GetValue("InstallLocation") as string;
                        if (!string.IsNullOrEmpty(loc) && File.Exists(Path.Combine(loc, "x64", "FF9_Data", "Managed", "Memoria.Prime.dll")))
                            return loc;
                    }
                }
            }
            catch { }

            string[] standardPaths = new[]
            {
                @"C:\Program Files (x86)\Steam\steamapps\common\Final Fantasy IX",
                @"C:\Program Files\Steam\steamapps\common\Final Fantasy IX",
                @"D:\SteamLibrary\steamapps\common\Final Fantasy IX",
                @"E:\SteamLibrary\steamapps\common\Final Fantasy IX",
                @"F:\SteamLibrary\steamapps\common\Final Fantasy IX",
                @"D:\Games\Steam\steamapps\common\Final Fantasy IX"
            };

            foreach (var path in standardPaths)
            {
                if (Directory.Exists(path) && File.Exists(Path.Combine(path, "x64", "FF9_Data", "Managed", "Memoria.Prime.dll")))
                    return path;
            }

            try
            {
                Console.WriteLine("\n[?] Could not automatically locate Final Fantasy IX installation folder.");
                Console.Write("Please enter your Final Fantasy IX game directory path: ");
                string input = Console.ReadLine()?.Trim('"', ' ', '\'');
                if (!string.IsNullOrEmpty(input) && Directory.Exists(input))
                {
                    if (File.Exists(Path.Combine(input, "x64", "FF9_Data", "Managed", "Memoria.Prime.dll")))
                        return input;
                }
            }
            catch { }

            return @"C:\Program Files (x86)\Steam\steamapps\common\Final Fantasy IX";
        }

        static void DeployAssemblies(string managedDir)
        {
            string[] requiredFiles = new[]
            {
                "Memoria.Archipelago.dll",
                "Archipelago.MultiClient.Net.dll",
                "websocket-sharp.dll",
                "Newtonsoft.Json.dll"
            };

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string solutionRoot = FindSolutionRoot();

            string[] sourceCandidates = new[]
            {
                baseDir,
                Path.Combine(baseDir, "Managed"),
                Path.Combine(baseDir, "Assemblies"),
                Path.Combine(solutionRoot, "client", "bin", "Release", "net35"),
                Path.Combine(solutionRoot, "client", "bin", "Debug", "net35")
            };

            Console.WriteLine($"\n[DEPLOY] Locating and copying mod assemblies to {managedDir}:");
            foreach (var file in requiredFiles)
            {
                string foundSrc = null;
                foreach (var candidate in sourceCandidates)
                {
                    if (Directory.Exists(candidate))
                    {
                        string testPath = Path.Combine(candidate, file);
                        if (File.Exists(testPath))
                        {
                            foundSrc = testPath;
                            break;
                        }
                    }
                }

                if (foundSrc != null)
                {
                    string dest = Path.Combine(managedDir, file);
                    if (!string.Equals(Path.GetFullPath(foundSrc), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            SafeDeployFile(foundSrc, dest);
                            long size = new FileInfo(dest).Length;
                            Console.WriteLine($"  [+] Deployed {file} ({size:N0} bytes) from {Path.GetDirectoryName(foundSrc)}");
                        }
                        catch (Exception ex)
                        {
                            if (File.Exists(dest))
                            {
                                Console.WriteLine($"  [*] Using existing {file} in target managed directory ({ex.Message}).");
                            }
                            else
                            {
                                throw;
                            }
                        }
                    }
                    else
                    {
                        Console.WriteLine($"  [*] {file} is already in target managed directory.");
                    }
                }
                else
                {
                    Console.WriteLine($"  [-] WARNING: Source file missing: {file}");
                }
            }
        }

        static void DeployConfig(string gameDir)
        {
            string configPath = Path.Combine(gameDir, "archipelago.ini");
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string srcIni = Path.Combine(baseDir, "archipelago.ini");

            if (!File.Exists(configPath))
            {
                if (File.Exists(srcIni))
                {
                    File.Copy(srcIni, configPath);
                    Console.WriteLine($"[CONFIG] Deployed {srcIni} -> {configPath}");
                }
                else
                {
                    string defaultCfg = @"; Final Fantasy IX Archipelago Configuration
[Archipelago]
Host = 127.0.0.1
Port = 38281
Slot = Zidane
Password = 
AutoConnect = 0
";
                    File.WriteAllText(configPath, defaultCfg);
                    Console.WriteLine($"[CONFIG] Created default {configPath}");
                }
            }
            else
            {
                Console.WriteLine($"[CONFIG] Existing config preserved at: {configPath}");
            }
        }

        static void DeployAPWorld()
        {
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string solutionRoot = FindSolutionRoot();
                string[] candidates = new[]
                {
                    Path.Combine(baseDir, "ff9.apworld"),
                    Path.Combine(solutionRoot, "dist", "ff9.apworld")
                };

                string srcApworld = candidates.FirstOrDefault(File.Exists);
                string destDir = @"C:\ProgramData\Archipelago\custom_worlds";
                if (srcApworld != null && Directory.Exists(destDir))
                {
                    string destApworld = Path.Combine(destDir, "ff9.apworld");
                    File.Copy(srcApworld, destApworld, true);
                    Console.WriteLine($"[APWORLD] Deployed {srcApworld} -> {destApworld}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[APWORLD] Note: Could not copy ff9.apworld: {ex.Message}");
            }
        }

        static string FindSolutionRoot()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            while (!string.IsNullOrEmpty(dir))
            {
                if (Directory.Exists(Path.Combine(dir, "client")) && Directory.Exists(Path.Combine(dir, "world")))
                    return dir;
                dir = Path.GetDirectoryName(dir);
            }
            return Directory.GetCurrentDirectory();
        }

    }
}
