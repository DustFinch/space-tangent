# SPDX-License-Identifier: GPL-2.0-or-later
"""Validate the embedded offline translation contract without running an engine."""
from collections import Counter
import csv
import hashlib
import json
from pathlib import Path
import re
import struct
import unittest

ROOT = Path(__file__).resolve().parents[2]
BASE = ROOT / "src/SpaceTangent.Application/Localization"
GODOT = ROOT / "src/SpaceTangent.Godot"
FONTS = GODOT / "UI/Fonts"
LANGUAGES = dict(re.findall(r'^        new\("([^"]+)", "([^"]+)"\)', (BASE / "LanguagePack.cs").read_text(encoding="utf-8"), re.M))
GROUPS = ("interface", "astronomy", "journeys")
PLURAL = "ObjectSearch.Count."
FORMS = {
    "ar": "zero one two few many other",
    "ru": "one few many other", "uk": "one few many other", "pl": "one few many other",
    "cs": "one few other", **dict.fromkeys(("fr", "it", "es", "es-419", "pt-BR", "pt-PT"), "one many other"),
}


def read(path):
    def unique(pairs):
        if len(pairs) != len(dict(pairs)):
            raise ValueError(f"Duplicate key in {path}")
        return dict(pairs)
    return json.loads(path.read_text(encoding="utf-8"), object_pairs_hook=unique)


def unicode_glyphs(path):
    """Read Unicode BMP and full-repertoire cmaps, skipping the missing glyph."""
    data = path.read_bytes()

    def u16(i):
        return struct.unpack_from(">H", data, i)[0]

    def u32(i):
        return struct.unpack_from(">I", data, i)[0]

    cmap = next(u32(i + 8) for i in range(12, 12 + u16(4) * 16, 16) if data[i:i+4] == b"cmap")
    offsets = {cmap + u32(i + 4) for i in range(cmap + 4, cmap + 4 + u16(cmap + 2) * 8, 8)
               if u16(i) == 0 or (u16(i) == 3 and u16(i + 2) in (1, 10))}
    for start in offsets:
        if u16(start) == 12:
            for i in range(start + 16, start + 16 + u32(start + 12) * 12, 12):
                yield from range(u32(i) + (u32(i + 8) == 0), u32(i + 4) + 1)
        if u16(start) == 4:
            size = u16(start + 6)
            for i in range(start + 14, start + 14 + size, 2):
                first, last = u16(i + size + 2), u16(i)
                delta, index = u16(i + size * 2 + 2), i + size * 3 + 2
                offset = u16(index)
                for code in range(first, last + 1):
                    glyph = u16(index + offset + 2 * (code - first)) if offset else code
                    if (glyph or not offset) and (glyph + delta) % 65536:
                        yield code


class LocaleTests(unittest.TestCase):
    def test_exact_keys_nonempty_and_reorderable_fields(self):
        self.assertEqual(len(LANGUAGES), 25)
        self.assertIn("en", LANGUAGES)
        self.assertIn("ru", LANGUAGES)
        self.assertEqual(len(LANGUAGES), len(set(LANGUAGES.values())))
        for group in GROUPS:
            source = read(BASE / group / "en.json")
            self.assertEqual({p.stem for p in (BASE / group).glob("*.json")}, set(LANGUAGES))
            for lang in LANGUAGES:
                actual = read(BASE / group / (lang + ".json"))
                expected = set(source)
                if group == "interface":
                    expected.update(PLURAL + form for form in FORMS.get(lang, "one other").split())
                self.assertEqual(expected, set(actual), (lang, group))
                for k, text in actual.items():
                    label = (lang, k)
                    self.assertTrue(text.strip(), label)
                    self.assertNotRegex(text, r"[\u0000-\u0008\u000b-\u001f\ufffd\u202a-\u202e\u2066-\u2069]", label)
                    fields = re.findall(r"\{[a-zA-Z0-9_]+\}", text)
                    self.assertEqual(Counter(fields), Counter(re.findall(r"\{[^{}]+\}", source.get(k, "{count}"))), label)
                    self.assertEqual((text.count("{"), text.count("}")), (len(fields), len(fields)), label)

    def test_only_reviewed_words_and_designations_match_english(self):
        actual = {}
        for group in GROUPS:
            source = read(BASE / group / "en.json")
            for lang in sorted(set(LANGUAGES) - {"en"}):
                for key, value in read(BASE / group / (lang + ".json")).items():
                    if value == source.get(key):
                        actual.setdefault(key, []).append(lang)
        self.assertEqual(read(ROOT / "scripts/testing/unchanged-text.json"), actual)

    def test_name_sources_and_sparse_overrides(self):
        names = read(BASE / "names/en.json")
        with (ROOT / "docs/localization/sky-names.tsv").open(encoding="utf-8") as file:
            table = list(csv.DictReader(file, delimiter="\t"))
        self.assertEqual(names, {row["key"]: row["catalogue_name"] for row in table})
        self.assertTrue(all(re.fullmatch("Q[0-9]+", row["wikidata"]) for row in table))
        with (GODOT / "SkyData/bright-stars.tsv").open(encoding="utf-8") as file:
            stars = {"ObjectName.hip/" + row["hip"]: row["name"] for row in csv.DictReader(file, delimiter="\t") if row["name"]}
        self.assertEqual(len(stars), 340)
        self.assertEqual(stars, {k: v for k, v in names.items() if k.startswith("ObjectName.hip/")})
        figures = {item["id"] for item in read(GODOT / "SkyData/constellation-lines.json")["features"]}
        self.assertEqual(len(figures), 88)
        self.assertEqual({"Constellation." + code for code in figures}, {k for k in names if k.startswith("Constellation.")})
        for lang in LANGUAGES:
            labels = read(BASE / "names" / (lang + ".json"))
            self.assertFalse(labels.keys() - names.keys(), lang)
            self.assertTrue(all(value.strip() for value in labels.values()), lang)

    def test_shipped_fonts_and_character_coverage(self):
        all_fonts = set()
        manifest = (FONTS / "Noto/README.md").read_text(encoding="utf-8")
        for path in FONTS.rglob("*.ttf"):
            if path.parent.name == "Noto":
                self.assertIn(hashlib.sha256(path.read_bytes()).hexdigest(), manifest)
                self.assertTrue(path.with_name(path.stem + "-OFL.txt").is_file())
            all_fonts.update(unicode_glyphs(path))
        for lang, native in LANGUAGES.items():
            texts = [native, "ΔT −12–100° · × ½ →"]
            for group in (*GROUPS, "names"):
                texts.extend(read(BASE / group / (lang + ".json")).values())
            required = {ord(c) for s in texts for c in s if not c.isspace() and c not in "\u200c\u200d"}
            self.assertFalse(required - all_fonts, (lang, "".join(map(chr, sorted(required - all_fonts)))))

    def test_literal_keys_exist(self):
        keys = set().union(*(read(BASE / group / "en.json") for group in GROUPS))
        for folder in ("UI", "Simulation"):
            for path in (GODOT / folder).rglob("*.cs"):
                used = set(re.findall(r'\bT\("([\w.]+)"\s*[,)]', path.read_text(encoding="utf-8")))
                self.assertFalse(used - keys, path)


if __name__ == "__main__":
    unittest.main()
