# SPDX-License-Identifier: GPL-2.0-or-later
"""Install pinned original mission kernels; no fitting or resampling of trajectories."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import tempfile
import urllib.request


def digest(path):
    value = hashlib.sha256()
    with path.open("rb") as source:
        for block in iter(lambda: source.read(1024 * 1024), b""):
            value.update(block)
    return value.hexdigest()


def install_file(destination, expected, write):
    """Publish verified bytes, refusing to replace different existing user data."""
    destination.parent.mkdir(parents=True, exist_ok=True)
    if destination.exists():
        if digest(destination) != expected:
            raise FileExistsError(f"Different data already exists: {destination}")
        return
    with tempfile.TemporaryDirectory(prefix="st-mission-", dir=destination.parent) as scratch:
        temporary = Path(scratch) / "verified.bin"
        write(temporary)
        if digest(temporary) != expected:
            raise ValueError(f"Source checksum changed: {destination.name}")
        # A hard link publishes a complete file exclusively; it cannot overwrite a concurrent file.
        os.link(temporary, destination)


def fetch(row, path):
    if not row["url"].startswith("https://naif.jpl.nasa.gov/pub/naif/"):
        raise ValueError("The mission manifest must use the official NAIF archive.")
    with urllib.request.urlopen(row["url"], timeout=120) as response, path.open("wb") as output:
        remaining = row["bytes"]
        while remaining:
            block = response.read(min(1024 * 1024, remaining))
            if not block:
                raise ValueError("The mission kernel download was truncated.")
            output.write(block)
            remaining -= len(block)
        if response.read(1):
            raise ValueError("The mission kernel download exceeded its pinned size.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--mission-directory", type=Path, required=True)
    parser.add_argument("--planet-directory", type=Path, help="Also install the precise Pluto centre kernel here.")
    args = parser.parse_args()
    manifest = json.loads(Path(__file__).with_name("new-horizons-source.json").read_text())
    for row in manifest["files"]:
        destination = args.mission_directory / row["file"]
        install_file(destination, row["sha256"], lambda path, row=row: fetch(row, path))
        print(f"Verified {destination.name}", flush=True)
    adapter = Path(__file__).resolve().parents[2] / "data/journeys/new-horizons.ssc"
    install_file(args.mission_directory / adapter.name, digest(adapter), lambda path: shutil.copyfile(adapter, path))
    if args.planet_directory is not None:
        source = args.mission_directory / "nh_plu047_od122.bsp"
        install_file(args.planet_directory / "center-9.bsp", digest(source), lambda path: shutil.copyfile(source, path))
    print("Add the mission directory in Packs and add-ons. The regular planet data must also provide center-5.bsp.")


if __name__ == "__main__":
    main()
