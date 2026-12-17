# SPDX-License-Identifier: GPL-2.0-or-later
"""The source checkout alone must contain all runtime licence texts."""
from pathlib import Path
import hashlib
import json
import re
import unittest

ROOT = Path(__file__).resolve().parents[2]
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
