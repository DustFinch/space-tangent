# SPDX-License-Identifier: GPL-2.0-or-later
"""Package the nearest and brightest stars from prepare_spatial.py's HYG 4.1 table."""
import gzip
import hashlib
from pathlib import Path
import sys


def package(source, output):
    data = source.read_bytes()
    if hashlib.sha256(data).hexdigest() != "164a6166831320126af6be4b0653aa58a09407f93cde9e7a2614739811909a32":
        raise ValueError("Expected the pinned HYG 4.1 astrometry table")
    header, *rows = data.splitlines()
    keep = [header]
    for row in rows:
        fields = row.split(b"\t")
        if float(fields[2]) <= 24 or float(fields[9]) <= 7:
            keep.append(row)
    with output.open("wb") as stream:
        with gzip.GzipFile(filename="", mode="wb", fileobj=stream, mtime=0) as table:
            table.write(b"\n".join(keep) + b"\n")
    print(len(keep) - 1, "stars")


if __name__ == "__main__":
    package(Path(sys.argv[1]), Path(sys.argv[2]))
