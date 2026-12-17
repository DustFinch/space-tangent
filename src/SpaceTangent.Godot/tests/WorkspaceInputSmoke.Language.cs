// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application.Localization;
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
        await ExerciseViews();
        Require(Find<Control>("ViewCanvas0").GlobalPosition.X < Find<Control>("ViewCanvas1").GlobalPosition.X,
            "Reading order must not reverse the position of physical views.");
        var expected = Session.CaptureScenario(1);
        await Click(Find<Button>("SettingsTab"));
        await ChooseLanguage(code == "en" ? "ru" : "en", settings);
        RequireScenario(expected, Session.CaptureScenario(1), "Switching interface language");
        await ChooseLanguage(code, settings);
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
