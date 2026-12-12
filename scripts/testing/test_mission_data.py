# SPDX-License-Identifier: GPL-2.0-or-later
import hashlib
import importlib.util
import io
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

spec = importlib.util.spec_from_file_location("mission_data", Path(__file__).parents[1] / "data/fetch_new_horizons.py")
mission = importlib.util.module_from_spec(spec)
spec.loader.exec_module(mission)


class MissionDataTests(unittest.TestCase):
    def test_verified_publication_and_cache_never_replace_existing_data(self):
        with tempfile.TemporaryDirectory() as root:
            path = Path(root) / "mission.bsp"
            expected = hashlib.sha256(b"original").hexdigest()
            mission.install_file(path, expected, lambda temporary: temporary.write_bytes(b"original"))
            mission.install_file(path, expected, lambda _: self.fail("A verified cache must not download again."))
            with self.assertRaises(FileExistsError):
                mission.install_file(path, hashlib.sha256(b"other").hexdigest(), lambda _: self.fail("Refuse before downloading."))
            self.assertEqual(path.read_bytes(), b"original")

    def test_bad_checksum_never_publishes_a_kernel(self):
        with tempfile.TemporaryDirectory() as root:
            path = Path(root) / "mission.bsp"
            with self.assertRaises(ValueError):
                mission.install_file(path, "0" * 64, lambda temporary: temporary.write_bytes(b"wrong"))
            self.assertFalse(path.exists())
            self.assertEqual(list(Path(root).iterdir()), [])

    def test_exclusive_publication_does_not_replace_a_concurrent_file(self):
        with tempfile.TemporaryDirectory() as root:
            path = Path(root) / "mission.bsp"
            def concurrent(temporary):
                temporary.write_bytes(b"original")
                path.write_bytes(b"concurrent")
            with self.assertRaises(FileExistsError):
                mission.install_file(path, hashlib.sha256(b"original").hexdigest(), concurrent)
            self.assertEqual(path.read_bytes(), b"concurrent")

    def test_download_size_is_bounded_and_truncation_is_rejected(self):
        with tempfile.TemporaryDirectory() as root:
            path = Path(root) / "download"
            row = dict(url="https://naif.jpl.nasa.gov/pub/naif/example.bsp", bytes=4)
            for payload in [b"123", b"12345"]:
                with patch.object(mission.urllib.request, "urlopen", return_value=io.BytesIO(payload)):
                    with self.assertRaises(ValueError):
                        mission.fetch(row, path)
            with patch.object(mission.urllib.request, "urlopen", return_value=io.BytesIO(b"1234")):
                mission.fetch(row, path)
            self.assertEqual(path.read_bytes(), b"1234")

    def test_unrelated_download_hosts_are_refused(self):
        with self.assertRaises(ValueError):
            mission.fetch(dict(url="https://example.com/kernel", bytes=1), Path("unused"))


if __name__ == "__main__":
    unittest.main()
