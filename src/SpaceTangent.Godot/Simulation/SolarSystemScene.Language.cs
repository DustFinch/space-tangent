// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application.Localization;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private readonly ControlTranslations _translations = new();
    private static string LanguagePath => SettingsPath() + ".language";

    private void ReadLanguage()
    {
        string[] args = System.Environment.GetCommandLineArgs().Concat(OS.GetCmdlineArgs()).TakeWhile(arg => arg != "--").ToArray();
        int option = Array.IndexOf(args, "--language");
        string? forced = option >= 0 && option + 1 < args.Length ? args[option + 1] :
            System.Environment.GetEnvironmentVariable("SPACETANGENT_LANGUAGE");
        SetLanguage(LanguagePreference.Read(LanguagePath, OS.GetLocale(), forced));
    }

    private void SetLanguage(InterfaceLanguage choice)
    {
        WorkspaceText.Select(choice);
        TranslationServer.SetLocale(choice.Code.Replace('-', '_'));
        LayoutDirection = choice.RightToLeft ? LayoutDirectionEnum.Rtl : LayoutDirectionEnum.Ltr;
    }

    private void AddLanguageChoice(Container parent)
    {
        parent.AddChild(SimulatorTheme.Section(WorkspaceText.T("Language.Title")));
        var picker = new OptionButton { Name = "InterfaceLanguage", FitToLongestItem = false,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        parent.AddChild(picker);
        foreach (var language in InterfaceLanguage.Supported)
        {
            picker.AddItem(language.NativeName);
            if (language == WorkspaceText.Pack.Language) picker.Select(picker.ItemCount - 1);
        }
        picker.ItemSelected += index => ChangeLanguage(InterfaceLanguage.Supported[(int)index]);
    }

    private void ChangeLanguage(InterfaceLanguage choice)
    {
        if (choice == WorkspaceText.Pack.Language) return;
        // The toolbar and status line can wrap differently in the new language.
        // Establish their new height without treating that as a physical camera resize.
        ResetPerspectiveScale();
        SetLanguage(choice);
        SimulatorTheme.RefreshFonts(Theme);
        _translations.Apply();
        foreach (var view in _views) view.Panel.LayoutDirection = LayoutDirection;
        _viewHost.Translations.Apply();
        _workspace.LanguageChanged();
        _objectSearch.Refresh();
        _timePanel.LanguageChanged();
        _lastJourneyReadout = null;
        _lastJourneyControls = null;
        DescribeJourney();
        _lastEclipseControls = null;
        if (_eclipseResult is { } result)
            DescribeEclipse(result.Context, result.Story);
        if (_journeyContext is { } context)
        {
            DescribeActiveJourney(context);
            _journeyDistance = _cometAngle == 0 ? _measurement.Describe() : WorkspaceText.T("Journeys.TailKey");
        }
        if (_journeyPlayback is { } route)
        {
            int chapter = 0;
            foreach (Button button in _journeyChapters.GetChildren().OfType<Button>())
                if (!button.IsQueuedForDeletion() && chapter < route.Timeline.Chapters.Count)
                    button.Text = JourneyTitle(route.Timeline.Chapters[chapter++]);
        }
        if (_visit is { } visit && _player is not null) DescribePlayer(visit);
        UpdateLoadedInputs();
        Refresh();
        _status.Text = LanguagePreference.TrySave(LanguagePath, choice)
            ? WorkspaceText.T("Language.Changed", ("language", choice.NativeName))
            : WorkspaceText.T("Language.Temporary");
    }
}
