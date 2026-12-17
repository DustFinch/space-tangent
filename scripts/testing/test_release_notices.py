# SPDX-License-Identifier: GPL-2.0-or-later
"""The source checkout alone must contain all runtime licence texts."""
from pathlib import Path
import hashlib
import json
import re
import unittest
from unittest.mock import patch
import sys
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts/release"))
import pack_windows as pack

RELEASE = ROOT / "release"
CREDITS = json.loads((RELEASE / "credits.json").read_text(encoding="utf-8"))
NOTICES = (RELEASE / "THIRD_PARTY_NOTICES.txt").read_text(encoding="utf-8")


class ReleaseNoticeTests(unittest.TestCase):
    def test_export_dependencies_are_credited(self):
        lock = ROOT / "src/SpaceTangent.Godot/packages.export.lock.json"
        groups = json.loads(lock.read_text(encoding="utf-8-sig"))["dependencies"]
        names = {name.lower() for group in groups.values() for name in group}
        self.assertIn("moonsharp", names)
        for name in names:
            self.assertIn(name, NOTICES.lower())
        for token in ("@VERSION@", "@APP_SHA@", "@CORE_SHA@", "DE440", "TASS", "ERFA", "CC BY-SA"):
            self.assertIn(token, NOTICES)

    def test_notices_resolve_to_exact_sources(self):
        files = set(re.findall(r"licenses/[\w.-]+\.(?:txt|md)|COPYING\.txt", NOTICES))
        self.assertEqual(files, CREDITS["local"].keys() | CREDITS["upstream"].keys())
        self.assertIn("licenses/godot-copyright.txt", files)
        self.assertIn("licenses/runtime-notices.txt", files)
        for name, file in CREDITS["local"].items():
            self.assertTrue((ROOT / file).is_file(), name)
        for name, item in CREDITS["upstream"].items():
            self.assertEqual(hashlib.sha256((RELEASE / name).read_bytes()).hexdigest(), item["sha256"], name)
            self.assertTrue(item["url"].startswith("https://"))

    def test_windows_layout_and_zip(self):
        app, core = "1" * 40, "2" * 40
        notices = pack.credits("1.0.0-rc.1", app, core)
        self.assertIn("COPYING.txt", notices)
        self.assertIn("licenses/ERFA.txt", notices)
        template = notices["THIRD_PARTY_NOTICES.txt"].decode()
        self.assertIn(app, template)
        self.assertIn(core, template)
        self.assertNotIn("@VERSION@", template)
        script = (ROOT / "scripts/release/package-windows.ps1").read_text(encoding="utf-8")
        self.assertIn("scripts/release/pack_windows.py --stage", script)
        with tempfile.TemporaryDirectory() as temp, patch.object(pack.public_data, "inventory", return_value=[]):
            root = Path(temp)
            stage = root / "Windows"
            (stage / "data").mkdir(parents=True)
            for name in pack.BINARY:
                (stage / name).parent.mkdir(exist_ok=True, parents=True)
                (stage / name).write_bytes(b"fixture")
            (stage / pack.DEPS).write_text(json.dumps({"libraries": {pack.RUNTIME: {}}}))
            archive = root / "win.zip"
            pack.assemble(stage, archive, notices)
            pack.verify(archive, notices)
            with zipfile.ZipFile(archive, "a") as output:
                output.writestr("local-data-profile.json", "{}")
            with self.assertRaisesRegex(ValueError, "Unexpected package"):
                pack.verify(archive, notices)
