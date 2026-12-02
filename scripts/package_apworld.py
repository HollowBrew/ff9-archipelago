import json
import os
import zipfile


AP_CONTAINER_VERSION = 7


def package_apworld():
    solution_dir = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
    world_dir = os.path.join(solution_dir, "world")
    dist_dir = os.path.join(solution_dir, "dist")
    os.makedirs(dist_dir, exist_ok=True)

    apworld_path = os.path.join(dist_dir, "ff9.apworld")
    print(f"Packaging '{world_dir}' into '{apworld_path}'...")

    with zipfile.ZipFile(apworld_path, "w", zipfile.ZIP_DEFLATED) as zf:
        for root, dirs, files in os.walk(world_dir):
            dirs[:] = sorted(
                d for d in dirs if d not in ("__pycache__", "test") and not d.startswith(".")
            )
            for filename in sorted(files):
                if filename.endswith(".pyc") or filename.startswith("test_"):
                    continue
                src = os.path.join(root, filename)
                rel = os.path.relpath(src, world_dir).replace(os.sep, "/")
                arcname = f"ff9/{rel}"
                if rel == "archipelago.json":
                    with open(src, "r", encoding="utf-8") as mf:
                        manifest = json.load(mf)
                    manifest["version"] = AP_CONTAINER_VERSION
                    manifest["compatible_version"] = AP_CONTAINER_VERSION
                    zf.writestr(arcname, json.dumps(manifest, indent=2) + "\n")
                else:
                    zf.write(src, arcname)
                print(f"  [+] Added {arcname}")

    print(f"\n[SUCCESS] Built {apworld_path} ({os.path.getsize(apworld_path):,} bytes)")


if __name__ == "__main__":
    package_apworld()
