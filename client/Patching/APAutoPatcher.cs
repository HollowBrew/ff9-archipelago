using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Automatic, self-healing patcher executed by Unity Doorstop on game startup.
    /// Ensures Assembly-CSharp.dll contains all required Archipelago hooks without requiring
    /// the player to run any external installer or patcher executable.
    /// 
    /// If Memoria updates or another gameplay mod (e.g. Alternate Fantasy) modifies Assembly-CSharp.dll,
    /// this self-healer runs before Unity JIT-loads the assembly, backing it up safely to
    /// Assembly-CSharp.dll.archipelago_backup and surgically injecting the required detours in-process.
    /// </summary>
    public static class APAutoPatcher
    {
        public const string BackupExtension = ".archipelago_backup";

        private static string[] _missingRequiredPatchSymbols = new string[0];

        public static string[] MissingRequiredPatchSymbols => _missingRequiredPatchSymbols;

        public static bool HasMissingRequiredPatches =>
            _missingRequiredPatchSymbols != null && _missingRequiredPatchSymbols.Length > 0;

        public static bool IsPatchSymbolMissing(string symbol)
        {
            if (string.IsNullOrEmpty(symbol) || _missingRequiredPatchSymbols == null || _missingRequiredPatchSymbols.Length == 0)
                return false;

            for (int i = 0; i < _missingRequiredPatchSymbols.Length; i++)
            {
                if (string.Equals(_missingRequiredPatchSymbols[i], symbol, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Verifies that <c>Assembly-CSharp.dll</c> has all Archipelago Cecil detours injected,
        /// patching it in-process before Unity loads it (or falling back to external Patcher.exe).
        /// </summary>
        public static bool EnsurePatched(string gameDir, string managedDir)
        {
            try
            {
                string targetDll = Path.Combine(managedDir, "Assembly-CSharp.dll");
                if (!File.Exists(targetDll))
                {
                    APBootstrap.Log($"[APAutoPatcher] Assembly-CSharp.dll not found at: {targetDll}");
                    VerifyPatchedAssembly(managedDir);
                    return false;
                }

                // 1. Fast check if already patched
                if (IsAlreadyPatched(targetDll))
                {
                    APBootstrap.Log("[APAutoPatcher] Assembly-CSharp.dll is already patched with Archipelago detours. Ready to launch!");
                    VerifyPatchedAssembly(managedDir);
                    return true;
                }

                APBootstrap.Log("[APAutoPatcher] Archipelago hooks missing in Assembly-CSharp.dll. Self-healing in-process on boot...");

                // 2. Perform direct in-process Cecil patching
                try
                {
                    bool patched = PatchAssemblyCSharpDirect(managedDir, targetDll);
                    if (patched)
                    {
                        APBootstrap.Log("[APAutoPatcher] In-process self-healing patch succeeded! Game hooks are active.");
                        VerifyPatchedAssembly(managedDir);
                        return true;
                    }
                }
                catch (Exception inProcEx)
                {
                    APBootstrap.Log($"[APAutoPatcher] In-process patching exception: {inProcEx.Message}\n{inProcEx.StackTrace}");
                }

                // 3. Fallback: if in-process patch did not succeed, try finding external Patcher.exe
                string patcherExe = FindPatcherExecutable(gameDir, managedDir);
                if (!string.IsNullOrEmpty(patcherExe) && File.Exists(patcherExe))
                {
                    APBootstrap.Log($"[APAutoPatcher] Falling back to external patcher: {patcherExe} --patch \"{gameDir}\"");
                    bool extResult = RunExternalPatcher(patcherExe, gameDir);
                    VerifyPatchedAssembly(managedDir);
                    return extResult;
                }

                VerifyPatchedAssembly(managedDir);
                return false;
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APAutoPatcher] Error in EnsurePatched: {ex}");
                VerifyPatchedAssembly(managedDir);
                return false;
            }
        }

        private static readonly string[] RequiredPatchSymbols = new[]
        {
            "Detour_FF9Item_Add_Generic",
            "Detour_SetNextMap",
            "FilterFrameResult",
            "CheckUserControl",
            "Detour_w_frameChocoboCheck",
            "FilterServiceEventsResult",
            "OnWorldMapInitialize",
            "Detour_FF9Play_SetParty",
            "Detour_FF9Play_Add",
            "Detour_FF9Play_Delete",
            "FilterFF9PlayChangeEquipSet",
            "OnPostSetupPartyUID",
            "OnBeforeGetObjByUID",
            "ShouldBypassEmptyPartySlotRequest",
            "EnsureBattlePartyReady",
            "OnBeforePartySettingShow",
            "ShouldSuppressBattleCharacterSpoof",
            "OnAfterSetTargetHelp",
            "OnAfterUpdateTargetStates",
            "OnBattleEnd",
            "OnNewGameClicked",
            "SafeAddAnimationClip",
            "SafeGetCharPtr",
            "SafeShadowOffField",
            "SafeShadowOnField",
            "OnSaveCompleted",
            "OnAutosaveCompleted",
            "OnLoadCompleted",
            "OnAutoloadCompleted",
            "CheckTitleNewGameAllowed",
            "CheckTitleLoadAllowed",
            "OnTitleUIUpdate",
            "OnBeforeShopInitializeData",
            "OnAfterShopDisplayList",
            "OnAfterShopDisplayItemDetail",
            "OnAfterShopStartCountItem",
            "OnAfterShopDisplayConfirmDialog",
            "OnBeforeShopKeyConfirm",
            "OnBeforeShopDisplayCharacterInfo",
            "Detour_AddGil",
            "GetCustomImportantItemName",
            "GetCustomImportantItemHelp",
            "RewriteDialogPhraseIfPending",
            "OnDialogSetPhrase",
            "OnAfterGetChoose",
            "OnQuadMistSetCard",
            "OnQuadMistAddCard",
            "OnBeforeBattleSetBonus",
            "OnAfterEnemyDataLoad",
            "GetEffectiveFrogIncrement",
            "AdjustEventVariableWrite"
        };

        /// <summary>
        /// Scans <paramref name="assemblyPath"/> as ASCII for all required detour symbols.
        /// Returns true if the file was successfully scanned, with any missing symbols in <paramref name="missingSymbols"/>.
        /// </summary>
        public static bool TryGetMissingPatchSymbols(string assemblyPath, out string[] missingSymbols)
        {
            missingSymbols = new string[0];
            try
            {
                using (var fs = new FileStream(assemblyPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    byte[] buffer = new byte[Math.Min(fs.Length, 10 * 1024 * 1024)];
                    int read = fs.Read(buffer, 0, buffer.Length);
                    string content = Encoding.ASCII.GetString(buffer, 0, read);
                    List<string> missing = new List<string>();
                    foreach (string symbol in RequiredPatchSymbols)
                    {
                        if (!content.Contains(symbol))
                            missing.Add(symbol);
                    }
                    missingSymbols = missing.ToArray();
                    return true;
                }
            }
            catch
            {
                missingSymbols = new string[0];
                return false;
            }
        }

        /// <summary>
        /// Verifies the patched <c>Assembly-CSharp.dll</c> in <paramref name="managedDir"/> and updates
        /// <see cref="MissingRequiredPatchSymbols"/>. Returns the missing symbol list (empty if clean or absent).
        /// </summary>
        public static string[] VerifyPatchedAssembly(string managedDir)
        {
            string targetDll = string.IsNullOrEmpty(managedDir)
                ? null
                : Path.Combine(managedDir, "Assembly-CSharp.dll");

            if (string.IsNullOrEmpty(targetDll) || !File.Exists(targetDll))
            {
                _missingRequiredPatchSymbols = new string[0];
                return _missingRequiredPatchSymbols;
            }

            if (TryGetMissingPatchSymbols(targetDll, out string[] missing))
            {
                _missingRequiredPatchSymbols = missing;
            }
            else
            {
                _missingRequiredPatchSymbols = new string[0];
            }

            return _missingRequiredPatchSymbols;
        }

        /// <summary>
        /// Performs a fast ASCII scan of <paramref name="assemblyPath"/> for all required detour symbols
        /// to avoid full Mono.Cecil parsing on every boot when already patched.
        /// </summary>
        public static bool IsAlreadyPatched(string assemblyPath)
        {
            return TryGetMissingPatchSymbols(assemblyPath, out string[] missing) && missing.Length == 0;
        }

        /// <summary>
        /// Direct in-process Cecil patching of Assembly-CSharp.dll.
        /// Executed before Unity initializes types or locks the file in memory.
        /// </summary>
        public static bool PatchAssemblyCSharpDirect(string managedDir, string targetDll)
        {
            string backupPath = Path.Combine(managedDir, "Assembly-CSharp.dll" + BackupExtension);
            string legacyBak = Path.Combine(managedDir, "Assembly-CSharp.original.bak");

            // Non-destructive backup: create dedicated backup only if it does not already exist
            if (!File.Exists(backupPath))
            {
                if (File.Exists(legacyBak))
                {
                    File.Copy(legacyBak, backupPath, true);
                    APBootstrap.Log($"[APAutoPatcher] Adopted existing pristine backup into dedicated backup: {backupPath}");
                }
                else
                {
                    File.Copy(targetDll, backupPath, true);
                    APBootstrap.Log($"[APAutoPatcher] Created non-destructive backup at: {backupPath}");
                }
            }

            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(managedDir);
            var readerParams = new ReaderParameters { ReadWrite = false, InMemory = true, AssemblyResolver = resolver };

            using (var assembly = AssemblyDefinition.ReadAssembly(targetDll, readerParams))
            {
                var apAsmRef = assembly.MainModule.AssemblyReferences.FirstOrDefault(a => a.Name == "Memoria.Archipelago");
                if (apAsmRef == null)
                {
                    apAsmRef = new AssemblyNameReference("Memoria.Archipelago", new Version(0, 1, 0, 0));
                    assembly.MainModule.AssemblyReferences.Add(apAsmRef);
                }

                bool modified = APCecilPatcher.ApplyAllPatches(assembly, apAsmRef);

                if (modified)
                {
                    string tempFile = targetDll + ".tmp";
                    assembly.Write(tempFile);
                    APCecilPatcher.SafeDeployFile(tempFile, targetDll);
                    try { File.Delete(tempFile); } catch { }
                    APBootstrap.Log("[APAutoPatcher] Successfully wrote patched Assembly-CSharp.dll to disk.");
                    return true;
                }
                else
                {
                    APBootstrap.Log("[APAutoPatcher] No new modifications needed for Assembly-CSharp.dll.");
                    return true;
                }
            }
        }

        private static bool RunExternalPatcher(string patcherExe, string gameDir)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = patcherExe,
                    Arguments = $"--patch \"{gameDir}\"",
                    WorkingDirectory = Path.GetDirectoryName(patcherExe),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                using (var process = Process.Start(psi))
                {
                    string stdout = process.StandardOutput.ReadToEnd();
                    string stderr = process.StandardError.ReadToEnd();
                    process.WaitForExit(30000);

                    APBootstrap.Log($"[APAutoPatcher] Fallback patcher output:\n{stdout}");
                    if (!string.IsNullOrEmpty(stderr))
                    {
                        APBootstrap.Log($"[APAutoPatcher] Fallback patcher errors:\n{stderr}");
                    }

                    return process.ExitCode == 0;
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APAutoPatcher] Error running external patcher: {ex}");
                return false;
            }
        }

        private static string FindPatcherExecutable(string gameDir, string managedDir)
        {
            string p1 = Path.Combine(Path.Combine(gameDir, "Patcher"), "Patcher.exe");
            if (File.Exists(p1)) return p1;

            string p2 = Path.Combine(Path.Combine(Path.Combine(gameDir, "x64"), "Patcher"), "Patcher.exe");
            if (File.Exists(p2)) return p2;

            string p3 = Path.Combine(Path.Combine(managedDir, "Patcher"), "Patcher.exe");
            if (File.Exists(p3)) return p3;

            string p4 = Path.Combine(managedDir, "Patcher.exe");
            if (File.Exists(p4)) return p4;

            string p5 = Path.Combine(gameDir, "Patcher.exe");
            if (File.Exists(p5)) return p5;

            return null;
        }
    }
}
