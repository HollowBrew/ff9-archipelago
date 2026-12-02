import os
import shutil
import zipfile

solution_dir = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
doorstop_dir = os.path.join(solution_dir, "tools", "Doorstop")
patcher_release_dir = os.path.join(solution_dir, "tools", "Patcher", "bin", "Release", "net472")
mod_release_dir = os.path.join(solution_dir, "client", "bin", "Release", "net35")
dist_dir = os.path.join(solution_dir, "dist")
os.makedirs(dist_dir, exist_ok=True)

with open(os.path.join(solution_dir, "VERSION")) as _vf:
    VERSION = _vf.read().strip()
zip_path = os.path.join(dist_dir, f"FF9_Archipelago_Memoria_Mod_v{VERSION}.zip")

patcher_files = [
    "Patcher.exe",
    "Patcher.exe.config",
    "Mono.Cecil.dll",
    "Mono.Cecil.Mdb.dll",
    "Mono.Cecil.Pdb.dll",
    "Mono.Cecil.Rocks.dll",
]

managed_assemblies = [
    "Memoria.Archipelago.dll",
    "Archipelago.MultiClient.Net.dll",
    "websocket-sharp.dll",
    "Newtonsoft.Json.dll",
    "Mono.Cecil.dll",
    "Mono.Cecil.Mdb.dll",
    "Mono.Cecil.Pdb.dll",
    "Mono.Cecil.Rocks.dll",
]

default_ini = """; Final Fantasy IX Archipelago Mod Configuration
; (You can also use the Archipelago Launcher Client without editing this file)
[Archipelago]
Host = 127.0.0.1
Port = 38281
Slot = Zidane
Password = 
AutoConnect = 0
"""

readme = """========================================================================
   Final Fantasy IX - Archipelago Multiworld Randomizer (Doorstop Edition)
========================================================================

PREREQUISITE:
------------------------------------------------------------------------
This mod is built on top of the Memoria Mod engine for Final Fantasy IX.
Before installing this Archipelago mod:
- If you have a clean/vanilla Steam installation, install Memoria first:
  Download the latest "Memoria.Patcher.exe" from:
  https://github.com/Albeoris/Memoria/releases
  Place it in your FINAL FANTASY IX folder and run it once.
- If you already have Memoria installed (you see Memoria.ini in your folder),
  you are ready to proceed with the steps below!

INSTALLATION:
------------------------------------------------------------------------
1. Extract ALL contents of this zip directly into your "FINAL FANTASY IX"
   folder (where FF9_Launcher.exe and Memoria.ini are located).
   Ensure "x64/version.dll" is placed inside your game's "x64/" folder.
2. Double-click "Install_Mod.bat" inside your "FINAL FANTASY IX" folder
   to back up clean assemblies and apply the Archipelago hooks.
3. Install "ff9.apworld" (distributed separately) into your Archipelago
   "custom_worlds/" folder (or double-click ff9.apworld to install it
   with Archipelago Launcher).
4. Launch Final Fantasy IX from Steam and click "New Game"!

That is all!
When you launch the game, Unity Doorstop automatically initializes the mod
and ensures all game hooks are active before the main menu loads.

HOW TO PLAY:
------------------------------------------------------------------------
Option A: Using Archipelago Launcher (RECOMMENDED):
  1. Open ArchipelagoLauncher.exe.
  2. Click "Final Fantasy IX Client" from the list of clients.
  3. Enter your multiworld server address, slot name (e.g. Zidane), and connect.
  4. Launch Final Fantasy IX from Steam.
     The game connects to the Launcher Client automatically!

Option B: Direct In-Game Connection:
  1. Open archipelago.ini in your Final Fantasy IX game folder.
  2. Enter your Host, Port, and Slot name.
  3. Set AutoConnect = 1 (or press F5 in-game to connect).
  4. Launch Final Fantasy IX!

MOD COMPATIBILITY & COEXISTENCE:
------------------------------------------------------------------------
1. Visual & Audio Mods (100% Compatible):
   - Moguri Mod 9.0 (HD backgrounds, FMVs, UI, textures, fonts)
   - Memoria HD textures & battle backgrounds
   - 4K / 30fps / 60fps FMV packs
   - Voice Acting mods
   * These mods modify StreamingAssets and textures. They never collide with
     Archipelago's gameplay logic.

2. Gameplay & Overhaul Mods (Load-Order Sensitive):
   - Alternate Fantasy (by Tirlititi), CanaryMod, and custom battle balance mods.
   * Installation Order: Install Alternate Fantasy / gameplay mods FIRST, then
     install Archipelago.
   * Why: Archipelago's in-engine self-healer attaches surgical hooks (item dispatch
     and entrance gating) on top of Alternate Fantasy without touching or overwriting
     Alternate Fantasy's custom damage formulas or battle scripts.

3. Memoria Updates & Auto-Healing:
   - When Memoria updates via Memoria.Patcher.exe or launcher options change,
     Memoria may refresh Assembly-CSharp.dll.
   - Archipelago's Doorstop boot-patcher automatically detects this on the next
     launch and self-heals in-process in milliseconds. No manual re-patching needed!

TROUBLESHOOTING:
------------------------------------------------------------------------
- Mod didn't load / regular game started?
  1. Make sure "version.dll" is located inside the "x64/" subfolder:
     <FINAL FANTASY IX>/x64/version.dll
  2. If Windows blocked the downloaded files: right-click the zip before 
     extracting -> Properties -> check "Unblock" -> Apply.
  3. Check for "ap_logs\\Archipelago.log" or "ap_logs\\Archipelago_Doorstop_Error.log" in your 
     game folder to see diagnostic messages.

UNINSTALL:
------------------------------------------------------------------------
To uninstall the mod, double-click "Uninstall.bat" inside your
"FINAL FANTASY IX" folder.
It automatically restores your original Assembly-CSharp.dll and Memoria.Prime.dll
from the dedicated non-destructive backup (.archipelago_backup) and removes all
Archipelago mod files.
Your game will instantly return to its exact pre-Archipelago state!
"""

print(f"Building Complete Doorstop Auto-Patcher Distribution Zip: {zip_path}...")

with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as zf:
    # 1. Root configuration & documentation & helper scripts
    zf.writestr("README.txt", readme)
    _cl = os.path.join(solution_dir, "CHANGELOG.md")
    if os.path.exists(_cl):
        zf.write(_cl, "CHANGELOG.txt")
    zf.writestr("archipelago.ini", default_ini)
    uninstall_bat = os.path.join(solution_dir, "scripts", "Uninstall.bat")
    install_mod_bat = os.path.join(solution_dir, "scripts", "Install_Mod.bat")
    zf.write(uninstall_bat, "Uninstall.bat")
    zf.write(install_mod_bat, "Install_Mod.bat")
    print("  [+] Added README.txt, archipelago.ini, Uninstall.bat, Install_Mod.bat")

    # 1b. Memoria Mod Directory registration & World Environment overrides
    mod_desc_file = os.path.join(solution_dir, "Archipelago", "ModDescription.xml")
    if os.path.exists(mod_desc_file):
        zf.write(mod_desc_file, "Archipelago/ModDescription.xml")
        print("  [+] Added Archipelago/ModDescription.xml (Memoria Mod Manager registration)")
    env_file = os.path.join(solution_dir, "Archipelago", "StreamingAssets", "Data", "World", "Environment.txt")
    if os.path.exists(env_file):
        zf.write(env_file, "Archipelago/StreamingAssets/Data/World/Environment.txt")
        print("  [+] Added Archipelago/StreamingAssets/Data/World/Environment.txt (Unblocked WorldDisc1 + Memoria effect)")

    # 2. Doorstop proxy as version.dll and doorstop_config.ini in x64/
    doorstop_dll = os.path.join(doorstop_dir, "x64", "version.dll")
    doorstop_ini = os.path.join(doorstop_dir, "doorstop_config.ini")
    zf.write(doorstop_dll, "x64/version.dll")
    zf.write(doorstop_ini, "x64/doorstop_config.ini")
    print(f"  [+] Added x64/version.dll ({os.path.getsize(doorstop_dll):,} bytes) and x64/doorstop_config.ini")

    # 3. Patcher & Cecil dependencies in x64/Patcher/ for background auto-patching
    for f in patcher_files:
        src = os.path.join(patcher_release_dir, f)
        if os.path.exists(src):
            arcname = f"x64/Patcher/{f}"
            zf.write(src, arcname)
            print(f"  [+] Added {arcname} ({os.path.getsize(src):,} bytes)")
        else:
            raise FileNotFoundError(f"Missing required patcher file: {src}")

    # 4. Mod assemblies in x64/FF9_Data/Managed/
    for f in managed_assemblies:
        src = os.path.join(mod_release_dir, f)
        if os.path.exists(src):
            arcname = f"x64/FF9_Data/Managed/{f}"
            zf.write(src, arcname)
            print(f"  [+] Added {arcname} ({os.path.getsize(src):,} bytes)")
        else:
            raise FileNotFoundError(f"Missing required mod assembly: {src}")

print(f"\n[SUCCESS] Generated complete Doorstop Auto-Patcher package:")
print(f"  File: {zip_path}")
print(f"  Size: {os.path.getsize(zip_path):,} bytes")
