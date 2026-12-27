#!/usr/bin/env python3
"""Build OnyxAim from source.

Requires Windows, the .NET 9 SDK and the original base files in ``vendor/``:

    vendor/G-Macro v2.5.4.dll
    vendor/G-Macro v2.5.4.exe
    vendor/G-Macro v2.5.4.deps.json
    vendor/G-Macro v2.5.4.runtimeconfig.json
    vendor/GSafeObfuscate.Runtime.dll
    vendor/<the rest of the .NET runtime files and language folders>

The script builds OnyxAim.License + OnyxAim.Patcher, patches the base assemblies
and assembles a runnable folder (default: ``dist/OnyxAim``).
"""
import argparse
import json
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
REQUIRED = [
    "G-Macro v2.5.4.dll",
    "G-Macro v2.5.4.exe",
    "G-Macro v2.5.4.deps.json",
    "G-Macro v2.5.4.runtimeconfig.json",
    "GSafeObfuscate.Runtime.dll",
]


def run(cmd):
    print(">", " ".join(str(c) for c in cmd))
    subprocess.run(cmd, cwd=ROOT, check=True)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--vendor", default=str(ROOT / "vendor"), help="folder with the original base files")
    ap.add_argument("--out", default=None, help="output folder (default: dist/OnyxAim or dist/OnyxAim-Test)")
    ap.add_argument("--test", action="store_true", help="skip the administrator check (for local UI tests)")
    args = ap.parse_args()

    vendor = Path(args.vendor).resolve()
    missing = [name for name in REQUIRED if not (vendor / name).exists()]
    if missing:
        sys.exit("Missing base files in %s:\n  - %s" % (vendor, "\n  - ".join(missing)))

    work = ROOT / "out"
    license_out = work / "license"
    patcher_out = work / "patcher"
    build_out = work / "build"
    for folder in (license_out, patcher_out, build_out):
        folder.mkdir(parents=True, exist_ok=True)

    run(["dotnet", "build", str(ROOT / "src" / "OnyxAim.License" / "OnyxAim.License.csproj"), "-c", "Release", "-o", str(license_out)])
    run(["dotnet", "build", str(ROOT / "src" / "Patcher" / "Patcher.csproj"), "-c", "Release", "-o", str(patcher_out)])

    patcher = patcher_out / "OnyxAim.Patcher.exe"
    patcher_cmd = [
        str(patcher),
        str(vendor / "G-Macro v2.5.4.dll"),
        str(vendor / "GSafeObfuscate.Runtime.dll"),
        str(build_out / "OnyxAim.dll"),
        str(build_out / "GSafeObfuscate.Runtime.dll"),
        str(ROOT / "assets" / "onyxaim.ico"),
    ]
    if args.test:
        patcher_cmd.append("--no-admin")
    run(patcher_cmd)

    if args.out:
        stage = Path(args.out).resolve()
    else:
        stage = ROOT / "dist" / ("OnyxAim-Test" if args.test else "OnyxAim")
    if stage.exists():
        shutil.rmtree(stage)
    stage.mkdir(parents=True)

    # Copy the original runtime files, then drop in the patched assemblies.
    for item in vendor.iterdir():
        dest = stage / item.name
        if item.is_dir():
            shutil.copytree(item, dest)
        else:
            shutil.copy2(item, dest)
    for name in ("OnyxAim.dll", "GSafeObfuscate.Runtime.dll"):
        shutil.copy2(build_out / name, stage / name)
    shutil.copy2(license_out / "OnyxAim.License.dll", stage / "OnyxAim.License.dll")
    shutil.copy2(ROOT / "assets" / "BACA-SAYA.txt", stage / "BACA-SAYA.txt")

    # Apphost: rename the embedded managed DLL ("G-Macro v2.5.4.dll" -> "OnyxAim.dll").
    host = bytearray((vendor / "G-Macro v2.5.4.exe").read_bytes())
    old = b"G-Macro v2.5.4.dll\x00"
    new = b"OnyxAim.dll\x00"
    idx = host.find(old)
    if idx < 0:
        sys.exit("apphost embedded DLL name not found")
    if host.find(old, idx + 1) >= 0:
        sys.exit("apphost embedded DLL name appears more than once")
    host[idx:idx + len(old)] = new + b"\x00" * (len(old) - len(new))
    (stage / "OnyxAim.exe").write_bytes(host)

    # runtimeconfig keeps the same content; only the name changes.
    shutil.copy2(vendor / "G-Macro v2.5.4.runtimeconfig.json", stage / "OnyxAim.runtimeconfig.json")

    # deps.json: rename the app entry and register OnyxAim.License.
    deps = json.loads((vendor / "G-Macro v2.5.4.deps.json").read_text(encoding="utf-8-sig"))
    for target in deps["targets"].values():
        key = "G-Macro v2.5.4/2.5.4"
        if key in target:
            entry = target.pop(key)
            entry["runtime"] = {"OnyxAim.dll": {}}
            entry["dependencies"]["OnyxAim.License"] = "1.0.0"
            target["OnyxAim/1.0.0"] = entry
            target["OnyxAim.License/1.0.0"] = {"runtime": {"OnyxAim.License.dll": {}}}
    libraries = deps["libraries"]
    libraries["OnyxAim/1.0.0"] = libraries.pop("G-Macro v2.5.4/2.5.4")
    libraries["OnyxAim.License/1.0.0"] = {"type": "project", "serviceable": False, "sha512": ""}
    (stage / "OnyxAim.deps.json").write_text(json.dumps(deps, indent=2, ensure_ascii=False), encoding="utf-8")

    print("Build selesai:", stage)


if __name__ == "__main__":
    main()
