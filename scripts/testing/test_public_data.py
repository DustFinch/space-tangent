# SPDX-License-Identifier: GPL-2.0-or-later
"""Validate the public data boundary offline, without user add-ons or an engine."""
import hashlib
import io
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "data"))
import public_data as data


class PublicDataTests(unittest.TestCase):
    def test_inventory(self):
        manifest = list(data.inventory())
        names = {path for path, _ in manifest}
        self.assertEqual(len(names), len(manifest))
        self.assertTrue({"de440.440", "surface/earth-clouds.jpg", "surface/moon.jpg", "planets/earth.jpg",
                         "ssc-bodies/halley.ssc", "ssc-bodies/new-horizons.ssc", "planets/center-5.bsp",
                         "planets/center-9.bsp"} <= names)
        for name, row in manifest:
            self.assertNotIn("..", Path(name).parts)
            self.assertFalse(Path(name).is_absolute())
            self.assertRegex(row["sha256"], "^[0-9a-f]{64}$")
        for line in (data.JOURNEYS / "new-horizons.ssc").read_text().splitlines():
            if line.strip().startswith("Kernel"):
                for file in line.split('"')[1::2]:
                    self.assertIn("ssc-bodies/" + file, names)

    def test_offline_build_rejects_bad_cache_and_extraneous_files(self):
        with tempfile.TemporaryDirectory() as temp, patch.object(data.urllib.request, "urlopen") as network:
            root = Path(temp)
            row = {"url": "https://ssd.jpl.nasa.gov/file", "sha256": hashlib.sha256(b"public").hexdigest()}
            with patch.object(data, "inventory", return_value=[("de440.440", row)]):
                with self.assertRaises(FileNotFoundError):
                    data.build(root / "absent", root, True)
                source = root / "file"
                source.write_bytes(b"private")
                with self.assertRaises(FileExistsError):
                    data.build(root / "bad", root, True)
                self.assertEqual(source.read_bytes(), b"private")
                source.write_bytes(b"public")
                out = root / "ok"
                data.build(out, root, True)
                extra = out / "settings.txt"
                extra.write_text("local")
                with self.assertRaises(ValueError):
                    data.verify(out)
                extra.unlink()
                (out / "de440.440").write_bytes(b"changed")
                with self.assertRaises(ValueError):
                    data.verify(out)
            network.assert_not_called()

    def test_kernel_ranges_require_exact_offsets_and_verified_bytes(self):
        part = dict(start=10, end=12, sha256=hashlib.sha256(b"abc").hexdigest())
        url = "https://naif.jpl.nasa.gov/kernel"
        for code, header, payload in [(200, "", b"abc"), (206, "bytes 0-2/20", b"abc"),
                                      (206, "bytes 10-12/20", b"def"), (206, "bytes 10-12/20", b"ab"),
                                      (206, "bytes 10-12/20", b"abcd")]:
            response = io.BytesIO(payload)
            response.status = code
            response.headers = {"Content-Range": header}
            with patch.object(data.urllib.request, "urlopen", return_value=response), self.assertRaises(ValueError):
                data.download(url, io.BytesIO(), 20, part)
