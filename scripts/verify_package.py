"""Sanity-check the built artifacts before they are deployed or sent to anyone.

Checks:
  * ff9.apworld contains ff9/__init__.py, ff9/client.py (with `def launch`),
    ff9/archipelago.json, and ff9/docs/* WebHost pages
  * ff9/archipelago.json inside the zip has APContainer version/compatible_version == 7
    and no legacy manifest_version field
  * ff9/test/ is excluded from ff9.apworld
  * the `from .client import launch` import is correctly cased in __init__.py
  * the mod zip contains every file the installers expect
  * the DLL inside the zip matches the freshly built Release DLL
Exit code 1 on any failure.
"""
import hashlib
import json
import os
import sys
import zipfile

root = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
with open(os.path.join(root, "VERSION")) as f:
    version = f.read().strip()
errors = []


def check(cond, msg):
    print(("  [ok]   " if cond else "  [FAIL] ") + msg)
    if not cond:
        errors.append(msg)


apworld = os.path.join(root, "dist", "ff9.apworld")
check(os.path.exists(apworld), "dist/ff9.apworld exists")
if os.path.exists(apworld):
    with zipfile.ZipFile(apworld) as z:
        names = set(z.namelist())
        for n in (
            "ff9/__init__.py",
            "ff9/client.py",
            "ff9/items.py",
            "ff9/locations.py",
            "ff9/regions.py",
            "ff9/archipelago.json",
            "ff9/docs/en_Final Fantasy IX.md",
            "ff9/docs/setup_en.md",
        ):
            check(n in names, f"apworld contains {n}")
        check(not any(n.startswith("ff9/test/") for n in names), "apworld excludes ff9/test/")
        if "ff9/archipelago.json" in names:
            manifest = json.loads(z.read("ff9/archipelago.json").decode("utf-8"))
            check(manifest.get("game") == "Final Fantasy IX", "zip archipelago.json game == 'Final Fantasy IX'")
            check(manifest.get("version") == 7, "zip archipelago.json version == 7")
            check(manifest.get("compatible_version") == 7, "zip archipelago.json compatible_version == 7")
            check("manifest_version" not in manifest, "zip archipelago.json has no manifest_version")
        if "ff9/client.py" in names:
            check("def launch(" in z.read("ff9/client.py").decode("utf-8", "replace"), "client.py defines launch()")
        if "ff9/__init__.py" in names:
            check("from .client import launch" in z.read("ff9/__init__.py").decode("utf-8", "replace"),
                  "__init__.py has `from .client import launch`")

zip_path = os.path.join(root, "dist", f"FF9_Archipelago_Memoria_Mod_v{version}.zip")
check(os.path.exists(zip_path), f"mod zip v{version} exists")
if os.path.exists(zip_path):
    with zipfile.ZipFile(zip_path) as z:
        names = set(z.namelist())
        for n in ("README.txt", "archipelago.ini", "Install_Mod.bat", "Uninstall.bat",
                  "x64/Patcher/Patcher.exe",
                  "x64/FF9_Data/Managed/Memoria.Archipelago.dll",
                  "x64/FF9_Data/Managed/Archipelago.MultiClient.Net.dll",
                  "Archipelago/ModDescription.xml"):
            check(n in names, f"zip contains {n}")
        check("x64/version.dll" not in names, "zip does not bundle x64/version.dll")
        check("x64/doorstop_config.ini" not in names, "zip does not bundle x64/doorstop_config.ini")
        check("ff9.apworld" not in names, "zip does not bundle ff9.apworld")
        check("Install_apworld.bat" not in names, "zip does not bundle Install_apworld.bat")
        built = os.path.join(root, "client", "bin", "Release", "net35", "Memoria.Archipelago.dll")
        if os.path.exists(built) and "x64/FF9_Data/Managed/Memoria.Archipelago.dll" in names:
            h1 = hashlib.sha256(z.read("x64/FF9_Data/Managed/Memoria.Archipelago.dll")).hexdigest()
            h2 = hashlib.sha256(open(built, "rb").read()).hexdigest()
            check(h1 == h2, "zip DLL matches latest Release build")

if errors:
    print(f"\n{len(errors)} check(s) FAILED")
    sys.exit(1)
print("\nAll package checks passed.")
