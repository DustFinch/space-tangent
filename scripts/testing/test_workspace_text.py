# SPDX-License-Identifier: GPL-2.0-or-later
"""Catch untranslated Godot controls, messages and overlay labels before packaging."""
from pathlib import Path
import re
import unittest

PROJECT = Path(__file__).resolve().parents[2] / "src" / "SpaceTangent.Godot"

# Catalogue names, scientific notation, shortcuts and internal UI keys.
KNOWN = {
    "MissionCameraRendering.cs": {"Cassini"},
    "SimulationViewport.JourneyPaths.cs": {"New Horizons"},
    "SimulationViewport.Navigation.cs": {"Sun", "Moon"},
    "SimulationViewport.cs": {"Sun", "Earth", "Moon", "Saturn barycenter"},
    "SolarSystemScene.Journeys.cs": {"Siding Spring", "La Silla"},
    "SolarSystemScene.PointerCoordinates.cs": {"Ser"},
    "SolarSystemScene.Tours.cs": {"SpaceTangent Lua"},
    "SolarSystemScene.cs": {"JPL DE440"},
    "ObserverViewHost.cs": {"JD TDB · Enter", "° FOV"},
    "JourneyGallery.cs": {"New Horizons"},
    "JourneyPlayer.cs": {"Toggle", "Angle", "Explore", "Resume", "Stay", "Return", "Clean"},
    "ObserverLayersPanel.cs": {"Starlink"},
    "ObserverTimePanel.cs": {"HH:MM:SS", "HH:mm:ss"},
    "SimulatorTheme.cs": {"Button", "Label"},
    "SimulatorWorkspace.cs": {"Fullscreen", "Tab", "Overview", "Page", "Journeys", "Search", "Enter", "Time"},
    "WorkspaceText.cs": {" in the planet data directory for a correctly centred flyby."},
}

# Match calls, comments and conventional C# literals. Keep quoted fragments inside
# interpolation holes with the outer string rather than treating them as controls.
TOKEN = re.compile(
    r'''//[^\n]*|/\*.*?\*/|'(?:\\.|[^'\\])*'|'''
    r'''(?P<literal>\$?@?"(?:\\.|[^"\\{]|\{\{|{(?:[^{}"]|"(?:\\.|[^"\\])*")*})*")|'''
    r'''(?P<call>\b\w+\s*\(|\()|(?P<end>\))''', re.S)
NON_UI = {
    "Choose", "AddPage", "Open", "Print", "PrintErr", "PushError", "PushWarning", "GetNode", "FindChild",
    "GetEnvironmentVariable", "SetShaderParameter", "StartsWith", "EndsWith", "Contains", "Equals",
}
WORDS = re.compile(r"[A-Za-z]{2,}[ ,:;·]+[A-Za-z]{2,}|^[A-Z][a-z]{2,}$|^[A-Z][a-z]+ [()°]+$")


def missing(name, source):
    calls = []
    for token in TOKEN.finditer(source):
        if token["call"]:
            calls.append(token[0][:-1].strip())
        elif token["end"] and calls:
            calls.pop()
        elif token["literal"]:
            if any(call in NON_UI or call.endswith("Exception") for call in calls):
                continue
            prefix = source[max(0, token.start() - 72):token.start()]
            suffix = source[token.end():token.end() + 10]
            if re.search(r"\b(?:Name\s*=|case)\s*$", prefix) or re.match(r"\s*=>", suffix):
                continue  # Node names and switch keys, including translated diagnostic lookups.
            value = token[0].split('"', 1)[1][:-1]
            if value in KNOWN.get(name, ()) or value.startswith(("res://", "user://", "https://")):
                continue
            words = re.sub(r"{[^{}]*}", " ", value).strip()
            if re.fullmatch(r"JD\s+TDB\.?", words):
                continue
            if WORDS.search(words) and not re.search("[А-Яа-яЁё]", words):
                yield f"{name}:{source.count(chr(10), 0, token.start()) + 1} {value[:100]}"


class WorkspaceTextTests(unittest.TestCase):
    def test_scanner_distinguishes_keys_from_display_text(self):
        sample = '''
            // Text = "Example"
            button.Name = "Export";
            button.Text = WorkspaceText.Choose("Export", "Экспорт");
            GD.Print($"Loaded {value} objects");
            button.TooltipText = $"Export {count} observations";
            label.Text = "Default";
            AddButton(settings, "Free flight", StartFreeFlight);
        '''
        self.assertEqual(len(list(missing("Sample.cs", sample))), 3)

    def test_production_text_is_localized(self):
        sources = [path for path in PROJECT.rglob("*.cs")
                   if not {"tests", ".godot", "bin", "obj"}.intersection(path.relative_to(PROJECT).parts)]
        self.assertTrue(sources)
        errors = [issue for path in sorted(sources)
                  for issue in missing(path.name, path.read_text(encoding="utf-8"))]
        self.assertFalse(errors, "\n" + "\n".join(errors))


if __name__ == "__main__":
    unittest.main()
