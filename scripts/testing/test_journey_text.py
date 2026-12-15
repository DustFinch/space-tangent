# SPDX-License-Identifier: GPL-2.0-or-later
"""Check all shipped chapters, including routes requiring optional data."""
import re
import unittest
from pathlib import Path


SRC = Path(__file__).resolve().parents[2] / "src"


class JourneyTextTests(unittest.TestCase):
    def test_titles_and_captions_in_both_languages(self):
        chapters = {}
        for path in (SRC / "SpaceTangent.Application").glob("*Experience.cs"):
            source = path.read_text(encoding="utf-8")
            for key, title, caption in re.findall(
                r'new(?: JourneyChapter)?\(\s*"([\w-]+)",\s*"([^"]*)",\s*"([^"]*)"', source
            ):
                self.assertNotIn(key, chapters)
                self.assertTrue(title.strip() and caption.strip(), key)
                chapters[key] = (title, caption)
        self.assertGreaterEqual(len(chapters), 45)
        text = (SRC / "SpaceTangent.Godot/UI/WorkspaceText.cs").read_text(encoding="utf-8")
        localized = re.findall(r'"([\w-]+)" => \("([^"]*)",\s*"([^"]*)"\)', text)
        self.assertCountEqual([key for key, _, _ in localized], list(chapters))
        for key, title, caption in localized:
            self.assertRegex(title, "[А-Яа-яЁё]", key)
            self.assertRegex(caption, "[А-Яа-яЁё]", key)
