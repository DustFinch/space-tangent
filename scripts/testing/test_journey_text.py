# SPDX-License-Identifier: GPL-2.0-or-later
"""Check all shipped chapters, including routes requiring optional data."""
import json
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
        route = (SRC / "SpaceTangent.Application/UniverseJourney.cs").read_text(encoding="utf-8")
        stops = re.findall(r'^\s*\((?:Duration|\d+), [^,]+, "([\w-]+)", "([^"]+)", "([^"]+)"\)', route, re.M)
        self.assertEqual(len(stops), 11)
        for key, title, caption in stops:
            self.assertNotIn(f"universe-{key}", chapters)
            chapters[f"universe-{key}"] = title, caption
        self.assertGreaterEqual(len(chapters), 56)
        catalogues = SRC / "SpaceTangent.Application/Localization/journeys"
        for path in catalogues.glob("*.json"):
            messages = json.loads(path.read_text(encoding="utf-8"))
            expected = {f"Chapter.{key}.{part}" for key in chapters for part in ("title", "caption")}
            self.assertEqual(expected, {k for k in messages if k.startswith("Chapter.")}, path)
            for key, original in chapters.items():
                for part, source in zip(("title", "caption"), original):
                    value = messages[f"Chapter.{key}.{part}"]
                    self.assertTrue(value.strip(), key)
                    if path.stem == "en":
                        self.assertEqual(source, value, key)
                    elif path.stem == "ru":
                        self.assertRegex(value, "[А-Яа-яЁё]", key)
        self.assertTrue(all((catalogues / f"{code}.json").exists() for code in ("en", "ru")))
