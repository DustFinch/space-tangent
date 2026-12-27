// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Application.Localization;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Time;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Tests;

public partial class WorkspaceInputSmoke
{
    private async Task ExerciseLanguage(string code, string settings)
    {
        var original = WorkspaceText.Pack.Language;
        Require(original.Code == code, $"Expected locale {code}, got {original.Code}.");
        var picker = Find<OptionButton>("InterfaceLanguage");
        Require(picker.ItemCount == InterfaceLanguage.Supported.Count &&
            picker.GetItemText(picker.Selected) == original.NativeName, "Invalid native language list.");
        CheckLabels();
        if (System.Environment.GetEnvironmentVariable("SPACETANGENT_JOURNEY_CAPTURE") is { Length: > 0 } output)
        {
            Directory.CreateDirectory(output);
            await ExerciseLocalizedPages(output, original);
            await ExerciseLocalizedJourneys(output, original, settings);
        }
        await ExerciseViews();
        CheckClockGap();
        Require(Find<Control>("ViewCanvas0").GlobalPosition.X < Find<Control>("ViewCanvas1").GlobalPosition.X,
            "Reading order must not reverse the position of physical views.");
        var expected = Session.CaptureScenario(1);
        await Click(Find<Button>("SettingsTab"));
        await ChooseLanguage(code == "en" ? "ru" : "en", settings);
        CheckClockGap();
        RequireScenario(expected, Session.CaptureScenario(1), "Switching interface language");
        await ChooseLanguage(code, settings);
        CheckClockGap();
        RequireScenario(expected, Session.CaptureScenario(1), "Restoring interface language");
        const string variable = "SPACETANGENT_SCIENCE_ROOT";
        string copy = Path.Combine(Path.GetDirectoryName(settings)!, "science");
        CopyDirectory(System.Environment.GetEnvironmentVariable(variable)!, copy);
        System.Environment.SetEnvironmentVariable(variable, copy);
        var before = Session.World;
        await Click(Find<Button>("AddOnsTab"));
        await Click(Find<Button>("ReloadAddOns"));
        await Until(() => !ReferenceEquals(before, Session.World), "Reloading original add-ons", 30);
        RequireScenario(expected, Session.CaptureScenario(1), "Reloading with localized controls");
        Require(File.ReadAllText(settings).Trim() == nameof(DeltaTModel.MorrisonStephenson2004) &&
            Find<Label>("WorkspaceStatus").Text == WorkspaceText.T("Workspace.AddOnsReloaded"),
            "The localized reload must confirm success and keep ΔT.");
        GD.Print($"SpaceTangent language input smoke passed {code} · Jason-1, full Moon, clocks, reload and ΔT");
    }

    private async Task ExerciseLocalizedPages(string output, InterfaceLanguage language)
    {
        string[] pages = ["Search", "Layers", "Location", "Time", "Events", "Eclipses", "Bookmarks", "AddOns", "Settings", "Audio", "Help"];
        var sizes = new List<(int Width, int Height, int Percent)> { (1280, 720, 100), (1600, 900, 100), (1920, 1080, 150) };
        if (language.RightToLeft || language.Code is "de" or "ja" or "th" or "hi" or "bn" or "zh-Hans" or "ko")
            sizes.Add((3840, 2160, 200));
        var page = Find<Control>("SearchPage");
        var query = Find<LineEdit>("ObjectQuery");
        if (!page.IsVisibleInTree()) await Click(Find<Button>("SearchTab"));
        await Click(query);
        string text = language.NativeName + " Jason-1 M31";
        await TypeText(text);
        Require(query.Text == text, "Unicode search input was changed.");
        await KeyPress(Key.A, ctrl: true);
        Require(query.GetSelectedText() == text, "Mixed-script selection must preserve logical order.");
        await KeyPress(Key.Backspace);
        Require(query.Text == "", "Clearing mixed-script input.");
        query.ReleaseFocus();
        var root = Tree.Root;
        var mode = root.ContentScaleMode;
        var dimensions = root.ContentScaleSize;
        foreach (var (w, h, percent) in sizes)
        {
            root.Size = new(w, h);
            root.ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
            root.ContentScaleSize = new(w * 100 / percent, h * 100 / percent);
            foreach (string id in pages)
            {
                var target = Find<Control>(id + "Page");
                if (!target.IsVisibleInTree()) await Click(Find<Button>(id + "Tab"));
                for (int i = 0; i < 3; i++) await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
                var rect = target.GetGlobalRect();
                var sidebar = Find<Control>("Sidebar").GetGlobalRect();
                Require(target.IsVisibleInTree() && target.IsLayoutRtl() == language.RightToLeft &&
                    rect.Size.X > 100 && rect.Position.X >= sidebar.Position.X - 1 && rect.End.X <= sidebar.End.X + 1,
                    $"{id}: page {rect} outside sidebar {sidebar} at {w}.");
                var bounds = Find<Control>("Workspace").GetGlobalRect();
                Require(bounds.Size.X <= root.ContentScaleSize.X + 1 && bounds.Size.Y <= root.ContentScaleSize.Y + 1,
                    $"{id}: workspace {bounds} exceeds {root.ContentScaleSize}.");
                if (id == "Settings" || w == 1280 && id is "Search" or "Time" or "Help")
                    await CaptureGallery(output, $"{id}-{w}");
            }
            GD.Print($"Localized pages {language.Code} {root.Size.X}x{root.Size.Y} {percent}%: {string.Join(",", pages)}");
        }
        root.Size = new(1600, 900);
        root.ContentScaleMode = mode;
        root.ContentScaleSize = dimensions;
        await Click(Find<Button>("SearchTab"));
    }

    private async Task ExerciseLocalizedJourneys(string output, InterfaceLanguage language, string settings)
    {
        var offers = JourneyOffer.Inspect(Session.World, true, _scene.Renderer(0).CompactTables is not null);
        Require(offers.Count == Enum.GetValues<JourneyId>().Length && offers.All(x => x.Available), "The locale matrix needs all journeys.");
        foreach (var offer in offers)
        {
            await Click(Find<Button>("ShowJourneys"));
            if (offer.Id == JourneyId.Eclipse) await CaptureGallery(output, "Gallery");
            await Click(Find<Button>("Watch" + offer.Id));
            await Until(() => _scene.FindChild("JourneyPlayer", true, false) is PanelContainer { Visible: true } &&
                Find<HSlider>("PlayerProgress").Value > 0, "Opening " + offer.Id, 45);
            await Click(Find<Button>("PlayerToggle"));
            var slider = Find<HSlider>("PlayerProgress");
            slider.Value = offer.Seconds * .5;
            await CaptureGallery(output, "player-" + offer.Id);
            var chapters = Find<OptionButton>("PlayerChapters");
            string chapter = chapters.GetItemText(chapters.Selected);
            var caption = Find<Label>("PlayerCaption");
            var player = Find<Control>("JourneyPlayer").GetGlobalRect();
            Require(chapter.Length > 0 && caption.Text.Length > 0 && player.Position.Y > 0 &&
                player.End.Y <= _scene.Size.Y + 1 && player.Size.X <= _scene.Size.X + 1,
                $"Clipped player or missing captions for {offer.Id}: {player}.");
            if (offer.Id is JourneyId.Eclipse or JourneyId.Evolution)
            {
                await Click(Find<Button>("PlayerExplore"));
                await Click(Find<Button>("SettingsTab"));
                var before = Session.CaptureScenario(0);
                await ChooseLanguage(language.Code == "en" ? "ru" : "en", settings);
                RequireScenario(before, Session.CaptureScenario(0), $"Exploring {offer.Id}");
                await Click(Find<Button>("PlayerResume"));
                await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
                Require(slider.IsVisibleInTree() && Math.Abs(slider.Value - offer.Seconds * .5) < 5,
                    $"Lost position on resume for {offer.Id}.");
                await Click(Find<Button>("PlayerExplore"));
                await Click(Find<Button>("SettingsTab"));
                await ChooseLanguage(language.Code, settings);
                await Click(Find<Button>("PlayerResume"));
                await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
                Require(slider.IsVisibleInTree() && chapters.GetItemText(chapters.Selected) == chapter,
                    $"Lost chapter on return for {offer.Id}.");
            }
            await Click(Find<Button>("PlayerReturn"));
            GD.Print($"Localized route {language.Code} {offer.Id} rendered and sampled.");
        }
    }

    private async Task ChooseLanguage(string code, string settings)
    {
        var picker = Find<OptionButton>("InterfaceLanguage");
        int index = InterfaceLanguage.Supported.Select(item => item.Code).ToList().IndexOf(code);
        await Click(picker);
        await ChooseMenuItem(picker.GetPopup(), index);
        Require(picker.Selected == index && WorkspaceText.Pack.Language.Code == code &&
            LanguagePreference.Read(settings + ".language", "xx").Code == code &&
            File.ReadAllText(settings + ".language") == code, "Language choice must apply immediately and persist.");
        CheckLabels();
    }

    private void CheckClockGap()
    {
        double days = Math.Abs((double)Session[0].Epoch.DifferenceNanoseconds(Session[1].Epoch)) /
            JulianInstant.NanosecondsPerSecond / 86400;
        string expected = days.ToString("F2", WorkspaceText.Pack.Culture) + " " + WorkspaceText.T("Workspace.D");
        Require(days >= 1 && _scene.FindChildren("*", "Label", recursive: true, owned: false).OfType<Label>()
            .Any(label => label.IsVisibleInTree() && label.Text.Contains("Δ ") && label.Text.Contains(expected)),
            $"Expected the inter-view clock difference in the selected language: {expected}.");
    }

    private void CheckLabels()
    {
        Require(Find<Button>("SettingsTab").TooltipText == WorkspaceText.T("Workspace.Settings") &&
            Find<Button>("ShowFullMoon").Text == WorkspaceText.T("Earth.FullMoonGreenwich") &&
            Find<OptionButton>("DeltaTModel").GetItemText(1) == WorkspaceText.T("Time.TMorrisonStephenson"),
            "Stale language in the rail, observing site or clock menu.");
        foreach (var control in _scene.FindChildren("*", "Control", recursive: true, owned: false).OfType<Control>())
        {
            string label = control switch
            {
                Button button => button.Text,
                Label text => text.Text,
                LineEdit edit => edit.PlaceholderText,
                _ => ""
            };
            Require(!label.Contains('\uE000') && !control.TooltipText.Contains('\uE000'),
                $"Unresolved text on {control.GetPath()}: {label}.");
        }
    }
}
