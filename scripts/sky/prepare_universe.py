# SPDX-License-Identifier: GPL-2.0-or-later
"""Build a compact offline galaxy sample. Inputs and attribution in docs/UNIVERSE.md."""
from pathlib import Path
import argparse
import gzip
import hashlib
import math
import struct

SOURCES = {
    "neargalcat.tdat.gz": "fd8f0144e007cba84a2bce57efdb9f143c0ad6202c12d2ddfe063d755cb3cf33",
    "twomassrsc.tdat.gz": "7ae5f2560b4abc4d6857a665139ffcd77f870a4be90a5501c46e9d7c702e75e7",
    "BGS-pic.fits": "c6cc7dd88aebdba54f28c1deba57e6736a33ac068caff8ea07b00f96a2cad138",
    "BGS-SGC.fits": "5ee13c45198b35ee745a2f182c5359c625d45672275cdf5ee3cf4ca1baeaf67c",
}


def table(path):
    with gzip.open(path, "rt", encoding="latin1") as source:
        for line in source:
            if line.startswith("line[1] = "):
                keys = line.split(" = ")[1].split()
            if line.startswith("<DATA>"):
                break
        for line in source:
            if line.startswith("<END>"):
                return
            yield dict(zip(keys, line.split("|")))


def byte(value):
    return min(255, max(0, round(value)))


def point(ra, dec, mpc, scale, hue, weight):
    a, d = math.radians(ra), math.radians(dec)
    r = mpc * scale
    return struct.pack("<hhhBB", round(r * math.cos(d) * math.cos(a)),
                       round(r * math.cos(d) * math.sin(a)), round(r * math.sin(d)),
                       byte(hue), byte(weight))


def near(path):
    # The four volumetric galaxies are already drawn at their catalogue positions.
    for row in table(path):
        if row["name"] in ("MESSIER031", "Milky Way", "LMC", "SMC"):
            continue
        r = float(row["distance"] or 0)
        if .01 < r <= 11:
            mag = float(row["abs_bmag"] or -12)
            yield point(float(row["ra"]), float(row["dec"]), r, 2500,
                        85 if row["name"] == "MESSIER033" else 148, (-mag - 8) * 21)


def local(path):
    for row in table(path):
        r = float(row["radial_velocity"] or 0) / 70
        if 11 < r < 140:
            yield point(float(row["ra"]), float(row["dec"]), r, 200,
                        183, 270 - 35 * (float(row["ks_mag_0"] or 11) - 7))


def comoving(z):
    # Flat Lambda-CDM, Simpson quadrature in redshift.
    def inv_e(t):
        return 1 / math.sqrt(.3 * (1 + t)**3 + .7)
    return 299792.458 / 70 * z / 6 * (1 + 4 * inv_e(z / 2) + inv_e(z))


def deep(path):
    # Byte layout pinned to the checked DR1 BGS_BRIGHT clustering tables, v1.2.
    with path.open("rb") as source:
        header = source.read(8640)
        if not header.startswith(b"SIMPLE") or int(header[3130:3150]) != 117:
            raise ValueError("Unexpected FITS table")
        for _ in range(int(header[3210:3230])):
            row = source.read(117)
            target, z, ra, dec = struct.unpack_from(">qd8xdd", row)
            if not .032 < z <= .135:
                continue
            # Preserve the equatorial strip at high density. Select by target ID, not sky order.
            strip = abs(dec) < 6 and 125 < ra < 245 and .05 < z < .11
            if (target * 2654435761 % 2**32) / 2**32 > (.68 if strip else .13):
                continue
            r = comoving(z)
            if r < 140:
                continue
            g, red = struct.unpack_from(">ff", row, 81)
            colour = 60 + 165 * math.log10(red / g) * 2.5 if min(g, red) > 0 else 142
            yield point(ra, dec, r, 55, colour, 45 + 53 * math.log10(1 + max(0, red)))


def write(root, output):
    for name, digest in SOURCES.items():
        with (root / name).open("rb") as source:
            if hashlib.file_digest(source, "sha256").hexdigest() != digest:
                raise ValueError("Wrong source file " + name)
    nearby, groups, north, south = [root / name for name in SOURCES]
    blocks = [b"".join(near(nearby)), b"".join(local(groups)),
              b"".join(deep(north)) + b"".join(deep(south))]
    counts = [len(block) // 8 for block in blocks]
    output.write_bytes(struct.pack("<4sIII", b"STU1", *counts) + b"".join(blocks))
    print(counts, hashlib.sha256(output.read_bytes()).hexdigest())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    write(args.source, args.output)
