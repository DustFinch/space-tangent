// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private readonly record struct EclipseContext(SimulationWorld World, int View, EarthSite Site,
        DateOnly Date, string Name, DeltaTModel DeltaT, int Generation);
    private readonly ObserverCalculationSlot _eclipseSearch = new();
    private (EclipseContext Context, SolarEclipseExperience Story)? _eclipseResult;
    private LineEdit _eclipseDate = null!;
    private OptionButton _eclipseSite = null!;
    private Label _eclipseSummary = null!, _eclipsePhase = null!;
    private VBoxContainer _eclipseContacts = null!;
    private Button _eclipsePlay = null!, _eclipsePause = null!;
    private HSlider _eclipseProgress = null!;
    private bool _eclipseWatching;
    private EarthObserverCamera? _eclipseExpectedSurface;

    private bool AtEclipsePose(ObserverView view) =>
        view.Epoch == _eclipseExpectedEpoch && view.Mode == CameraMode.Surface &&
        view.Navigation is null && view.Selection == SolarSystemSample.SunId &&
        view.ObserverCamera == _eclipseExpectedSurface;
    private double _eclipseSeconds;
    private JulianInstant _eclipseExpectedEpoch;

    private void BuildEclipseControls()
    {
        var page = _workspace.AddPage("Eclipses", WorkspaceText.T("Eclipses.Eclipses"), "Location");
        page.AddChild(SimulatorTheme.Section(WorkspaceText.T("Eclipses.ASolarEclipseFromTheGround")));
        page.AddChild(SimulatorTheme.Detail(WorkspaceText.T("Eclipses.Try8April2024InDallas")));
        _eclipseDate = new() { Name = "EclipseDate", Text = "2024-04-08", PlaceholderText = WorkspaceText.T("Eclipses.YyyyMmDd") };
        _eclipseDate.TextChanged += _ => InvalidateEclipse();
        page.AddChild(_eclipseDate);
        _eclipseSite = new() { Name = "EclipseSite" };
        _eclipseSite.AddItem(WorkspaceText.T("Eclipses.Dallas"));
        _eclipseSite.AddItem(WorkspaceText.T("Eclipses.NewYork"));
        _eclipseSite.AddItem(WorkspaceText.T("Eclipses.ThisViewSEarthSite"));
        _eclipseSite.ItemSelected += _ => InvalidateEclipse();
        page.AddChild(_eclipseSite);
        AddButton(page, WorkspaceText.T("Eclipses.FindEclipse"), () => _ = FindEclipse()).Name = "FindEclipse";
        _eclipseSummary = SimulatorTheme.Detail(WorkspaceText.T("Eclipses.ChooseADateAndObservingPlace"));
        _eclipseSummary.Name = "EclipseSummary";
        page.AddChild(_eclipseSummary);
        var transport = new HBoxContainer(); page.AddChild(transport);
        _eclipsePlay = AddButton(transport, WorkspaceText.T("Eclipses.Watch2Min"), PlayEclipse);
        _eclipsePlay.Name = "PlayEclipse";
        _eclipsePause = AddButton(transport, WorkspaceText.T("Eclipses.Pause"), () => { _eclipseWatching = false; UpdateEclipseControls(); });
        _eclipsePause.Name = "PauseEclipse";
        _eclipseProgress = new() { Name = "EclipseProgress", MinValue = 0, MaxValue = SolarEclipseExperience.DurationSeconds, Step = .01 };
        _eclipseProgress.ValueChanged += seconds => { if (ValidEclipse()) OpenEclipseAt(seconds); };
        page.AddChild(_eclipseProgress);
        _eclipsePhase = SimulatorTheme.Detail(""); _eclipsePhase.Name = "EclipsePhase"; page.AddChild(_eclipsePhase);
        _eclipseContacts = new() { Name = "EclipseContacts" }; page.AddChild(_eclipseContacts);
        page.AddChild(SimulatorTheme.Detail(WorkspaceText.T("Eclipses.AClearSkyCloseUpUses")));
        UpdateEclipseControls();
    }

    private EclipseContext? CurrentEclipseContext()
    {
        if (Session is not { } session || !DateOnly.TryParseExact(WorkspaceText.Digits(_eclipseDate.Text), "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return null;
        var camera = session[_active].ObserverCamera;
        if (_eclipseSite.Selected == 2 && !camera.IsEarth) return null;
        var site = _eclipseSite.Selected switch { 0 => SolarEclipseExperience.Dallas, 1 => SolarEclipseExperience.NewYork, _ => camera.Site };
        // This name enters the observer clock and may be saved in a scenario.
        var canonical = Application.Localization.LanguagePack.Load("en");
        string name = _eclipseSite.Selected switch
        {
            0 => canonical.Text("Eclipses.Dallas"), 1 => canonical.Text("Eclipses.NewYork"),
            _ => camera.CivilClock?.Name ?? canonical.Text("Eclipses.Observer")
        };
        return new(session.World, session.ViewIdentity(_active), site, date, name, session.DeltaT, _loadGeneration);
    }

    private bool ValidEclipse() => CanStartSceneWork && _eclipseResult is { } result && result.Context == CurrentEclipseContext();

    private void InvalidateEclipse()
    {
        if (!CanStartSceneWork) return;
        _eclipseSearch.Cancel(); _eclipseWatching = false; _eclipseResult = null;
        if (_guidedPlayback == GuidedPlayback.Eclipse)
        {
            Session?.ClearGuidedSky();
            _guidedPlayback = GuidedPlayback.None;
            _refreshPending = true;
        }
        foreach (Node child in _eclipseContacts.GetChildren()) { _eclipseContacts.RemoveChild(child); child.QueueFree(); }
        _eclipseSummary.Text = WorkspaceText.T("Eclipses.CalculateForTheSelectedDateAnd");
        UpdateEclipseControls();
    }

    private async Task FindEclipse()
    {
        if (!CanStartSceneWork) return;
        InvalidateEclipse();
        if (CurrentEclipseContext() is not { } context)
        {
            _eclipseSummary.Text = WorkspaceText.T("Eclipses.EnterYyyyMmDdAndChoose");
            return;
        }
        using var cancellation = _eclipseSearch.Begin();
        using var resourceUse = _addonResources.Borrow(context.World.DistantStars);
        _eclipseSummary.Text = WorkspaceText.T("Eclipses.CalculatingEclipseContacts");
        try
        {
            var story = await Task.Run(() => SolarEclipseExperience.Find(context.World.Ephemeris, context.Date,
                context.Site, context.DeltaT, cancellation.Token), cancellation.Token);
            if (cancellation.IsCancellationRequested || !CanStartSceneWork) return;
            if (context != CurrentEclipseContext())
            {
                _eclipseSummary.Text = WorkspaceText.T("Eclipses.ViewOrObservingConditionsChangedRecalculate");
                return;
            }
            if (story is null)
            {
                _eclipseSummary.Text = WorkspaceText.T("Eclipses.NoVisibleSolarEclipseHereOn");
                return;
            }
            _eclipseResult = (context, story);
            _eclipseSeconds = 0;
            foreach (var moment in story.Moments)
            {
                var button = AddButton(_eclipseContacts, "", () =>
                { if (ValidEclipse()) OpenEclipseAt(story.SecondsAt(moment.Epoch)); });
                button.Name = "Eclipse" + moment.Kind;
            }
            DescribeEclipse(context, story);
            UpdateEclipseControls();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error) when (IsLoadError(error))
        {
            if (CanStartSceneWork && context == CurrentEclipseContext())
                _eclipseSummary.Text = WorkspaceText.T("Eclipses.CouldNotCalculateEclipse") + WorkspaceText.JourneyError(error.Message);
        }
    }

    private static string EclipseMomentTitle(EclipseMomentKind kind, EclipseClass eclipse) => kind switch
    {
        EclipseMomentKind.FirstContact => WorkspaceText.T("Eclipses.FirstContact"),
        EclipseMomentKind.CentralBegin => eclipse == EclipseClass.Total
            ? WorkspaceText.T("Eclipses.TotalityBegins")
            : WorkspaceText.T("Eclipses.AnnularityBegins"),
        EclipseMomentKind.Maximum => WorkspaceText.T("Eclipses.Maximum"),
        EclipseMomentKind.CentralEnd => eclipse == EclipseClass.Total
            ? WorkspaceText.T("Eclipses.TotalityEnds")
            : WorkspaceText.T("Eclipses.AnnularityEnds"),
        _ => WorkspaceText.T("Eclipses.LastContact")
    };

    private void OpenEclipseAt(double seconds)
    {
        _eclipseWatching = false;
        if (!ValidEclipse() || _surfaceTextures is null) return;
        _eclipseSeconds = seconds;
        ApplyEclipseEpoch(_eclipseResult!.Value.Story.EpochAt(seconds));
        Refresh();
    }

    private void ApplyEclipseEpoch(JulianInstant epoch)
    {
        var (context, story) = _eclipseResult!.Value;
        _journeyPlayback?.Pause();
        var session = Session!;
        var clock = session[_active].ObserverCamera.CivilClock;
        session.SetPlaying(_active, false);
        session.Seek(_active, epoch);
        var camera = story.SunCamera(session.World.Ephemeris, epoch, context.Name);
        if (_eclipseSite.Selected == 2) camera = camera with { CivilClock = clock };
        session.SetEarthObserver(_active, camera);
        session.SetMode(_active, CameraMode.Surface);
        session.SetFieldOfView(_active, 2);
        session.SelectObject(_active, SolarSystemSample.SunId);
        session.ShowGuidedSky(_active, GuidedSky.Eclipse);
        ClearCameraInertia(_views[_active]);
        _eclipseExpectedEpoch = session[_active].Epoch;
        _eclipseExpectedSurface = session[_active].ObserverCamera;
        _guidedPlayback = GuidedPlayback.Eclipse;
        UpdateEclipseComparison();
    }

    private void PlayEclipse()
    {
        if (!ValidEclipse() || _surfaceTextures is null) return;
        if (_eclipseSeconds >= SolarEclipseExperience.DurationSeconds) _eclipseSeconds = 0;
        ApplyEclipseEpoch(_eclipseResult!.Value.Story.EpochAt(_eclipseSeconds));
        _eclipseWatching = true;
        Refresh();
    }

    private bool AdvanceEclipse(double delta)
    {
        if (!_eclipseWatching) return false;
        if (!ValidEclipse() || Session![_active].Playing || !AtEclipsePose(Session[_active]))
        { _eclipseWatching = false; return true; }
        _eclipseSeconds = Math.Min(SolarEclipseExperience.DurationSeconds, _eclipseSeconds + Math.Max(0, delta));
        ApplyEclipseEpoch(_eclipseResult!.Value.Story.EpochAt(_eclipseSeconds));
        if (_eclipseSeconds >= SolarEclipseExperience.DurationSeconds) _eclipseWatching = false;
        return true;
    }

    private readonly record struct EclipseControls(SolarEclipseExperience? Story, bool Valid, bool Watching, bool Surface);
    private EclipseControls? _lastEclipseControls;
    private JulianInstant? _shownEclipseEpoch;
    private void DescribeEclipse(EclipseContext context, SolarEclipseExperience story)
    {
        string kind = story.Eclipse.Class switch
        {
            EclipseClass.Total => WorkspaceText.T("Eclipses.TotalSolarEclipse"),
            EclipseClass.Annular => WorkspaceText.T("Eclipses.AnnularSolarEclipse"),
            _ => WorkspaceText.T("Eclipses.PartialSolarEclipse")
        };
        _calculatedSummary = kind + " · " + (_eclipseSite.Selected < 2 ? _eclipseSite.GetItemText(_eclipseSite.Selected) : context.Name) + "\n" + WorkspaceText.T("Eclipses.MaximumCovered") +
            WorkspaceText.Quantity($"{story.Eclipse.Obscuration * 100:F1}%");
        foreach (var (button, moment) in _eclipseContacts.GetChildren().OfType<Button>().Zip(story.Moments))
            button.Text = EclipseMomentTitle(moment.Kind, story.Eclipse.Class) + "\n" + CivilTimeLabel(moment.Epoch, context.DeltaT);
    }

    private string _calculatedSummary = "";

    private void UpdateEclipseControls()
    {
        if (_eclipsePlay is null || !CanStartSceneWork) return;
        bool valid = ValidEclipse();
        if (!valid) _eclipseWatching = false;
        _eclipseProgress.SetValueNoSignal(_eclipseSeconds);
        var controls = new EclipseControls(_eclipseResult?.Story, valid, _eclipseWatching, _surfaceTextures is not null);
        if (_lastEclipseControls != controls)
        {
            _lastEclipseControls = controls;
            _shownEclipseEpoch = null;
            _eclipsePlay.Disabled = !valid || !controls.Surface || _eclipseWatching;
            _eclipsePause.Disabled = !_eclipseWatching;
            _eclipseProgress.Editable = valid;
            foreach (var button in _eclipseContacts.GetChildren().OfType<Button>()) button.Disabled = !valid || !controls.Surface;
            if (!valid) _eclipsePhase.Text = "";
            if (_eclipseResult is not null)
                _eclipseSummary.Text = valid ? _calculatedSummary :
                    WorkspaceText.T("Eclipses.ViewOrObservingConditionsChangedRecalculate");
        }
        if (!valid || _shownEclipseEpoch == Session![_active].Epoch) return;
        _shownEclipseEpoch = Session![_active].Epoch;
        var story = _eclipseResult!.Value.Story;
        if (Session![_active].Epoch.CompareTo(story.Start) < 0 || Session[_active].Epoch.CompareTo(story.End) > 0)
        {
            _eclipsePhase.Text = WorkspaceText.T("Eclipses.ChooseAContactOrWatchFrom");
            return;
        }
        string phase = story.StageAt(Session![_active].Epoch) switch
        {
            EclipseStage.Before => WorkspaceText.T("Eclipses.BeforeFirstContact"),
            EclipseStage.PartialIngress => WorkspaceText.T("Eclipses.TheMoonCoversTheSun"),
            EclipseStage.Central => story.Eclipse.Class == EclipseClass.Total
                ? WorkspaceText.T("Eclipses.TotalityTheSolarCorona")
                : WorkspaceText.T("Eclipses.CentralPhaseARingOfSunlight"),
            EclipseStage.PartialEgress => WorkspaceText.T("Eclipses.TheSunEmerges"),
            _ => WorkspaceText.T("Eclipses.TheEclipseHasEnded")
        };
        _eclipsePhase.Text = phase + "\n" + CivilTimeLabel(Session[_active].Epoch, Session.DeltaT);
    }
}
