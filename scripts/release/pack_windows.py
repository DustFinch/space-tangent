# SPDX-License-Identifier: GPL-2.0-or-later
"""Assemble and independently read back a Windows release archive."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import shutil
import sys
import zipfile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts/data"))
import public_data

RELEASE = ROOT / "release"
MANAGED = "data_SpaceTangent.Godot_windows_x86_64/"
DEPS = MANAGED + "SpaceTangent.Godot.deps.json"
RUNTIME = "runtimepack.Microsoft.NETCore.App.Runtime.win-x64/10.0.16"
BINARY = {"SpaceTangent.exe", "SpaceTangent.console.exe", "SpaceTangent.pck",
          DEPS, MANAGED + "SpaceTangent.Godot.dll", MANAGED + "SpaceTangent.Application.dll",
          MANAGED + "SpaceTangent.Core.dll", MANAGED + "SpaceTangent.Contracts.dll",
          MANAGED + "coreclr.dll", MANAGED + "GodotSharp.dll", MANAGED + "MoonSharp.Interpreter.dll"}


def credits(version, app, core):
    if not all(re.fullmatch(r"[a-f0-9]{40}", sha) for sha in (app, core)):
        raise ValueError("Both source revisions are required.")
    manifest = json.loads((RELEASE / "credits.json").read_text(encoding="utf-8"))
    files = {name: (ROOT / source).read_bytes() for name, source in manifest["local"].items()}
    for name, source in manifest["upstream"].items():
        files[name] = (RELEASE / name).read_bytes()
        if hashlib.sha256(files[name]).hexdigest() != source["sha256"]:
            raise ValueError(f"Unexpected licence bytes for {name}.")
    template = (RELEASE / "THIRD_PARTY_NOTICES.txt").read_text(encoding="utf-8")
    files["THIRD_PARTY_NOTICES.txt"] = (template.replace("@APP_SHA@", app).replace("@CORE_SHA@", core)
                                        .replace("@VERSION@", version).encode("utf-8"))
    return files


def verify(archive, notices):
    inputs = {"data/" + name: row["sha256"] for name, row in public_data.inventory()}
    expected = BINARY | inputs.keys() | notices.keys()
    with zipfile.ZipFile(archive) as package:
        names = package.namelist()
        if len(set(names)) != len(names) or not expected.issubset(names):
            raise ValueError(f"Duplicate or missing package files: {sorted(expected.difference(names))}")
        for item in package.infolist():
            name = item.filename
            if (not item.file_size or "\\" in name or ":" in name or ".." in name.split("/")
                    or (name not in expected and not name.startswith(MANAGED))
                    or name.lower().endswith((".pdb", ".cs", ".ps1", ".py", ".log"))):
                raise ValueError(f"Unexpected package entry: {name}")
            if name in notices and package.read(item) != notices[name]:
                raise ValueError(f"Licence mismatch: {name}")
            if name in inputs:
                with package.open(item) as stream:
                    if hashlib.file_digest(stream, "sha256").hexdigest() != inputs[name]:
                        raise ValueError(f"Scientific input mismatch: {name}")
        libraries = json.loads(package.read(DEPS))["libraries"]
        if RUNTIME not in libraries:
            raise ValueError(f"Expected {RUNTIME}")
        if broken := package.testzip():
            raise ValueError(f"Damaged ZIP member: {broken}")


def assemble(stage, archive, notices):
    public_data.verify(stage / "data")
    for name, content in notices.items():
        path = stage / name
        path.parent.mkdir(parents=True, exist_ok=True)
        with path.open("xb") as target:
            target.write(content)
    # Normalize entry order and metadata, independent of the build machine's time zone.
    temporary = archive.with_suffix(".partial")
    with zipfile.ZipFile(temporary, "x", zipfile.ZIP_DEFLATED) as package:
        for path in sorted(stage.rglob("*")):
            if path.is_file():
                name = path.relative_to(stage).as_posix()
                info = zipfile.ZipInfo(name)
                info.compress_type = zipfile.ZIP_DEFLATED
                info.create_system = 3
                info.external_attr = 0o100644 << 16
                with path.open("rb") as source, package.open(info, "w") as target:
                    shutil.copyfileobj(source, target, 1024 * 1024)
    verify(temporary, notices)
    temporary.rename(archive)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--stage", type=Path)
    parser.add_argument("--archive", type=Path, required=True)
    for name in ("app", "core", "version"):
        parser.add_argument("--" + name, required=True)
    args = parser.parse_args()
    notices = credits(args.version, args.app, args.core)
    if args.stage:
        assemble(args.stage, args.archive, notices)
    else:
        verify(args.archive, notices)
    print(f"Verified {RUNTIME}, {len(notices)} notices and all public inputs.")
    print(f"{public_data.digest(args.archive)}  {args.archive.name}  {args.archive.stat().st_size} bytes")


if __name__ == "__main__":
    main()
