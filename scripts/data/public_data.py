# SPDX-License-Identifier: GPL-2.0-or-later
"""Build a standalone public data directory from verified sources, without consulting user profiles."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from urllib.parse import urlparse
import urllib.request

from fetch_new_horizons import digest, install_file

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
JOURNEYS = REPO / "data/journeys"


def download(url, output, size, interval=None):
    if not url.startswith(("https://ssd.jpl.nasa.gov/", "https://naif.jpl.nasa.gov/",
                           "https://www.solarsystemscope.com/textures/download/")):
        raise ValueError("Unexpected data host.")
    request = urllib.request.Request(url)
    remaining = size
    if interval:
        start, end = interval["start"], interval["end"]
        request.add_header("Range", f"bytes={start}-{end}")
        remaining = end - start + 1
    checksum = hashlib.sha256()
    with urllib.request.urlopen(request, timeout=180) as response:
        if interval and (response.status != 206 or response.headers.get("Content-Range") != f"bytes {start}-{end}/{size}"):
            raise ValueError("The kernel server did not deliver the requested range.")
        while remaining:
            block = response.read(min(remaining, 1024 * 1024))
            if not block:
                raise ValueError("Incomplete download.")
            remaining -= len(block)
            checksum.update(block)
            output.write(block)
        if response.read(1):
            raise ValueError("Downloaded more than the expected byte count.")
    if interval and checksum.hexdigest() != interval["sha256"]:
        raise ValueError("Jupiter kernel range checksum mismatch.")


def extract_jupiter(row, destination):
    # Only the DAF directory and target 599 arrays are needed. Never install the sparse source.
    with tempfile.TemporaryDirectory(dir=destination.parent) as tmp:
        source = Path(tmp) / "jup365-target599.bsp"
        with source.open("wb") as stream:
            stream.truncate(row["bytes"])
            for part in row["ranges"]:
                stream.seek(part["start"])
                download(row["url"], stream, row["bytes"], part)
        extractor = REPO / "deps/space-tangent-core/tools/reference/extract_spk_target.py"
        subprocess.run([sys.executable, "-B", str(extractor), str(source), "599", str(destination),
                        "--sha256", row["sparseSha256"], "--start-jd", "2447892.5", "--end-jd", "2469807.5"],
                       check=True)


def inventory():
    public = json.loads((HERE / "public-inputs.json").read_text(encoding="utf-8"))
    mission = json.loads((HERE / "new-horizons-source.json").read_text(encoding="utf-8"))
    for row in public["files"]:
        yield row["file"], row
    for row in mission["files"]:
        # Pluto's centre is read from the planet directory, independently of the spacecraft orbit.
        target = "planets/center-9.bsp" if row["file"] == "nh_plu047_od122.bsp" else "ssc-bodies/" + row["file"]
        yield target, row
    yield "planets/center-5.bsp", public["jupiter"]
    for name in ("halley.ssc", "new-horizons.ssc"):
        yield "ssc-bodies/" + name, {"adapter": name, "sha256": digest(JOURNEYS / name)}


def verify(directory):
    expected = {name: row["sha256"] for name, row in inventory()}
    actual = {file.relative_to(directory).as_posix() for file in directory.rglob("*") if file.is_file()}
    if expected.keys() != actual:
        raise ValueError(f"Unexpected or missing data files: {sorted(expected.keys() ^ actual)}")
    for name, checksum in expected.items():
        if digest(directory / name) != checksum:
            raise ValueError(f"Data checksum mismatch: {name}")
    return expected


def build(directory, cache, offline):
    directory.mkdir(parents=True, exist_ok=False)
    for name, row in inventory():
        target = directory / name
        if "adapter" in row:
            shutil.copyfile(JOURNEYS / row["adapter"], target)
            continue
        cached = cache / ("center-5.bsp" if "ranges" in row else Path(urlparse(row["url"]).path).name)

        def prepare(path):
            if offline:
                raise FileNotFoundError(f"Missing cached input: {cached.name}")
            if "ranges" in row:
                extract_jupiter(row, path)
            else:
                with path.open("wb") as stream:
                    download(row["url"], stream, row["bytes"])

        install_file(cached, row["sha256"], prepare)
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(cached, target)
        print(f"Verified {name}", flush=True)
    return verify(directory)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--cache", type=Path, default=REPO / ".ci/public-cache")
    parser.add_argument("--offline", action="store_true")
    parser.add_argument("--verify", action="store_true")
    args = parser.parse_args()
    checksums = verify(args.output) if args.verify else build(args.output, args.cache, args.offline)
    print(f"Verified {len(checksums)} public files.")


if __name__ == "__main__":
    main()
