// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Core.Addons;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;
using SpaceTangent.Contracts;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    // Calculating contacts or preparing a route does not take over the keyboard.
    // Only the presentation that last positioned this view can resume with Space.
    private enum GuidedPlayback { None, Journey, Eclipse }
    private GuidedPlayback _guidedPlayback;

    private bool ToggleGuidedPlayback()
    {
        var view = Session![_active];
        if (view.Playing) return false;
        switch (_guidedPlayback)
        {
            case GuidedPlayback.Journey when ValidJourney() && AtJourneyPose(view):
                if (_journeyPlayback!.Playing) PauseJourney();
                else PlayJourney();
                return true;
            case GuidedPlayback.Eclipse when ValidEclipse() && AtEclipsePose(view):
                if (_eclipseWatching)
                {
                    _eclipseWatching = false;
                    UpdateEclipseControls();
                }
                else PlayEclipse();
                return true;
            default:
                return false;
        }
    }

    private bool AtJourneyPose(ObserverView view) =>
        view.Epoch == _journeyExpectedEpoch && view.Mode == _journeyExpectedMode &&
        view.Navigation == _journeyExpectedNavigation && view.Selection == _journeyExpectedSelection &&
        (view.Mode != CameraMode.Surface || view.ObserverCamera == _journeyExpectedSurface);

    private EarthObserverCamera? _journeyExpectedSurface;
    private readonly record struct JourneyContext(SimulationWorld World, int View, int Generation, DeltaTModel DeltaT, int Kind,
        DateOnly Date, EarthSite Site, string SiteName, ObjectId? Object = null, bool Condensed = false);
    private readonly ObserverCalculationSlot _journeySearch = new();
    private JourneyContext? _journeyContext;
    private HalleyExperience? _halleyJourney;
    private NewHorizonsExperience? _missionJourney;
    private LocalGroupExperience? _galacticJourney;
    private SolarEvolutionExperience? _evolutionJourney;
    private NebulaExperience? _nebulaJourney;
    private OptionButton _evolutionView = null!;
    private SimulationViewport? _journeyRenderer;
    private JourneyPlayback? _journeyPlayback;
    private JulianInstant _journeyExpectedEpoch;
    private CameraMode _journeyExpectedMode;
    private NavigationCamera? _journeyExpectedNavigation;
    private ObjectId? _journeyExpectedSelection;
    private string _journeyDistance = "";
    private LineEdit _journeyDate = null!;
    private OptionButton _journeySite = null!, _journeyChoice = null!, _journeyQuality = null!;
    private Label _journeySummary = null!, _journeyCaption = null!, _journeyDescription = null!, _journeyNotes = null!;
    private VBoxContainer _journeyChapters = null!;
    private int _cometAngle;
    private CheckButton _shortMission = null!;
    private HSlider _journeyProgress = null!;
    private Button _journeyPlay = null!, _journeyPause = null!, _journeySpace = null!, _journeyStart = null!;

    // Retain the existing indices, including the compact-object tour at 6.
    private static int NebulaIndex(int choice) => choice switch
    {
        4 or 5 => choice - 4,
        >= 7 when choice - 5 < NebulaExperience.Featured.Count => choice - 5,
        _ => -1
    };

    private static int JourneyIndex(int nebula) => nebula < 2 ? nebula + 4 : nebula + 5;

    private void BuildJourneyControls()
    {
        var page = _workspace.AddPage("Journeys", WorkspaceText.T("Workspace.Journeys"), "Bookmarks");
        _journeyChoice = new() { Name = "JourneyChoice" };
        _journeyChoice.AddItem(WorkspaceText.T("Journeys.HalleyFromEarth2Min"));
        _journeyChoice.AddItem(WorkspaceText.T("ObjectName.craft/NewHorizons") + " · 15:00 / 01:30");
        _journeyChoice.AddItem(WorkspaceText.T("Journeys.TheLocalGroup4Min"));
        _journeyChoice.AddItem(WorkspaceText.T("Journeys.SolarEvolutionIllustrative3Min"));
        _journeyChoice.AddItem(WorkspaceText.T("Journeys.RingNebula2Min"));
        _journeyChoice.AddItem(WorkspaceText.T("Journeys.DumbbellNebula2Min"));
        _journeyChoice.AddItem(WorkspaceText.T("Journeys.BlackHoles2Min"));
        foreach (var id in NebulaExperience.Featured.Skip(2))
            _journeyChoice.AddItem(WorkspaceText.T("ObjectName." + id.Value) + " · 02:00");
        _journeyChoice.FitToLongestItem = false;
        _journeyChoice.ClipText = true;
        page.AddChild(_journeyChoice);
        _shortMission = new() { Name = "ShortMission", Text = WorkspaceText.T("ObjectName.craft/NewHorizons") + " · 01:30" };
        _shortMission.Toggled += _ => ChooseJourney();
        page.AddChild(_shortMission);
        BuildCompactJourneyControls(page);
        BuildUniverseControls(page);
        _evolutionView = new() { Name = "EvolutionView", Visible = false };
        _evolutionView.AddItem(WorkspaceText.T("Journeys.InnerSolarSystem"));
        _evolutionView.AddItem(WorkspaceText.T("Journeys.AllEightOrbits"));
        _evolutionView.AddItem(WorkspaceText.T("Journeys.EarthMoonComparison"));
        _evolutionView.ItemSelected += _ => { if (ValidJourney() && _evolutionJourney is not null) { ApplyJourneyPosition(); Refresh(); } };
        page.AddChild(_evolutionView);
        _journeyDescription = SimulatorTheme.Detail(""); page.AddChild(_journeyDescription);
        _journeyDate = new() { Name = "JourneyDate", Text = "1986-04-08", PlaceholderText = WorkspaceText.T("Eclipses.YyyyMmDd") };
        _journeyDate.TextChanged += _ => InvalidateJourney(); page.AddChild(_journeyDate);
        _journeySite = new() { Name = "JourneySite" };
        _journeySite.AddItem("Siding Spring"); _journeySite.AddItem("La Silla");
        _journeySite.AddItem(WorkspaceText.T("Eclipses.ThisViewSEarthSite"));
        _journeySite.ItemSelected += _ => InvalidateJourney(); page.AddChild(_journeySite);
        _journeyQuality = new() { Name = "JourneyQuality" };
        foreach (string quality in new[] { WorkspaceText.T("Journeys.FastVolumes"), WorkspaceText.T("Journeys.BalancedVolumes"), WorkspaceText.T("Journeys.DetailedVolumes") })
            _journeyQuality.AddItem(quality);
        _journeyQuality.Select(1);
        _journeyQuality.ItemSelected += index =>
        {
            if (!CanStartSceneWork) return;
            Session!.SetSkyLayers(_active, Session[_active].Sky with { GalaxyQuality = index == 0 ? GalacticVolumeQuality.Fast : index == 2 ? GalacticVolumeQuality.Detailed : GalacticVolumeQuality.Balanced });
            Refresh();
        };
        page.AddChild(_journeyQuality);
        _journeyStart = AddButton(page, "", () => _ = StartJourney()); _journeyStart.Name = "StartJourney";
        _journeySummary = SimulatorTheme.Detail(WorkspaceText.T("Journeys.ChooseADateAndSiteThen"));
        _journeySummary.Name = "JourneySummary"; page.AddChild(_journeySummary);
        var transport = new HBoxContainer(); page.AddChild(transport);
        _journeyPlay = AddButton(transport, WorkspaceText.T("Journeys.Play"), PlayJourney); _journeyPlay.Name = "PlayJourney";
        _journeyPause = AddButton(transport, WorkspaceText.T("Eclipses.Pause"), PauseJourney); _journeyPause.Name = "PauseJourney";
        AddButton(transport, WorkspaceText.T("Journeys.Restart"), () => { if (ValidJourney()) { _journeyPlayback!.Seek(0); PlayJourney(); } }).Name = "RestartJourney";
        AddButton(transport, WorkspaceText.T("Journeys.Stop"), InvalidateJourney).Name = "StopJourney";
        _journeyProgress = new() { Name = "JourneyProgress", MinValue = 0, MaxValue = HalleyExperience.DurationSeconds, Step = .01 };
        _journeyProgress.ValueChanged += seconds => { if (ValidJourney()) { _universeZoom.Stop(); _journeyPlayback!.Seek(seconds); ApplyJourneyPosition(); Refresh(); } };
        page.AddChild(_journeyProgress);
        _journeyCaption = SimulatorTheme.Detail(""); _journeyCaption.Name = "JourneyCaption"; page.AddChild(_journeyCaption);
        _journeyChapters = new() { Name = "JourneyChapters" }; page.AddChild(_journeyChapters);
        _journeySpace = AddButton(page, "", CompareJourneyInSpace);
        _journeySpace.Name = "JourneySpace";
        _journeyNotes = SimulatorTheme.Detail(""); page.AddChild(_journeyNotes);
        _journeyChoice.ItemSelected += _ => ChooseJourney();
        ChooseJourney();
        UpdateJourneyControls();
    }

    private void ChooseJourney()
    {
        InvalidateJourney();
        DescribeJourney();
    }

    private void DescribeJourney()
    {
        bool mission = _journeyChoice.Selected == 1;
        bool galactic = _journeyChoice.Selected == 2;
        bool evolution = _journeyChoice.Selected == 3;
        bool nebula = NebulaIndex(_journeyChoice.Selected) >= 0;
        UpdateCompactJourneyControls();
        _shortMission.Visible = mission;
        _evolutionView.Visible = evolution;
        bool universe = _journeyChoice.Selected == UniverseIndex;
        _universeStyle.Visible = universe;
        _journeyQuality.Visible = galactic || nebula || universe;
        _journeyDate.Visible = _journeySite.Visible = _journeyChoice.Selected == 0;
        if (universe)
        {
            _journeyStart.Text = WorkspaceText.T("Journeys.Play");
            _journeySpace.Text = WorkspaceText.T("Chapter.universe-wall.title");
            _journeyDescription.Text = WorkspaceText.T("Universe.Controls");
            _journeyNotes.Text = WorkspaceText.T("Universe.Model");
            return;
        }
        if(_journeyChoice.Selected==6)
        {
            _journeyStart.Text=WorkspaceText.T("Journeys.StartTheBlackHoleTour");
            _journeySpace.Text=WorkspaceText.T("Journeys.WideViewThisView");
            _journeyDescription.Text=WorkspaceText.T("Journeys.ApproachTheDiskInspectTheLensed");
            _journeyNotes.Text=WorkspaceText.T("Journeys.MassDistanceAndSuppliedSpinOrientation");
            return;
        }
        if (nebula)
        {
            _journeyStart.Text = WorkspaceText.T("Journeys.EnterTheNebula");
            _journeySpace.Text = WorkspaceText.T("Journeys.OutsideViewThisView");
            _journeyDescription.Text = WorkspaceText.T("Journeys.CircleTheCloudCrossItsOuter");
            _journeyNotes.Text = WorkspaceText.T("Journeys.TheCatalogueSuppliesPlacementAndSize");
            return;
        }
        if (evolution)
        {
            _journeyStart.Text = WorkspaceText.T("Journeys.StartIllustrativeEvolution");
            _journeySpace.Text = WorkspaceText.T("Journeys.ReturnToScientificView");
            _journeyDescription.Text = WorkspaceText.T("Journeys.AnExplicitlyIllustrativeAgeScaleA");
            _journeyNotes.Text = WorkspaceText.T("Journeys.NoFarFutureDe440EvaluationAges");
            return;
        }
        if (galactic)
        {
            _journeyStart.Text = WorkspaceText.T("Journeys.StartTheLocalGroupFlight");
            _journeySpace.Text = WorkspaceText.T("Journeys.LocalGroupOverviewThisView");
            _journeyDescription.Text = WorkspaceText.T("Journeys.LeaveTheSolarNeighbourhoodLookBack");
            _journeyNotes.Text = WorkspaceText.T("Journeys.DistancesAndGalaxyAxesFollowThe");
            return;
        }
        _journeyStart.Text = mission ? WorkspaceText.T("Journeys.StartNewHorizons")
            : WorkspaceText.T("Journeys.StartHalleyJourney");
        _journeySpace.Text = mission ? WorkspaceText.T("Journeys.SolarSystemOverviewThisView")
            : WorkspaceText.T("Journeys.CompareInSpaceThisView");
        _journeyDescription.Text = !mission ? WorkspaceText.T("Journeys.WatchThe1986ApparitionFromA") :
            _shortMission.ButtonPressed ? WorkspaceText.T("JourneyGallery.EarthToPlutoSpice") + " · 01:30" :
            WorkspaceText.T("Journeys.RideBesideNewHorizonsFromEarth");
        _journeyNotes.Text = mission ? WorkspaceText.T("Journeys.TheInstalledTrajectorySuppliesPositionsCamera") : WorkspaceText.T("Journeys.PositionsFollowTheImportedOrbitTail");
    }

    private JourneyContext? CurrentJourneyContext()
    {
        if (Session is not { } session) return null;
        if (_journeyChoice.Selected > 0)
            return new(session.World, session.ViewIdentity(_active), _loadGeneration, session.DeltaT, _journeyChoice.Selected, new(2006, 1, 20), default, "",
                _journeyChoice.Selected==6 ? BlackHoleExperience.Featured[_compactObject.Selected] : null,
                _journeyChoice.Selected == 1 && _shortMission.ButtonPressed);
        if (!DateOnly.TryParseExact(WorkspaceText.Digits(_journeyDate.Text), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date)) return null;
        var observer = session[_active].ObserverCamera;
        if (_journeySite.Selected == 2 && !observer.IsEarth) return null;
        var site = _journeySite.Selected switch { 0 => HalleyExperience.SidingSpring, 1 => HalleyExperience.LaSilla, _ => observer.Site };
        string name = _journeySite.Selected switch { 0 => "Siding Spring", 1 => "La Silla", _ => observer.CivilClock?.Name ?? Application.Localization.LanguagePack.Load("en").Text("Eclipses.Observer") };
        return new(session.World, session.ViewIdentity(_active), _loadGeneration, session.DeltaT, 0, date, site, name);
    }

    private bool ValidJourney() => CanStartSceneWork && _journeyContext is not null &&
        _journeyPlayback is not null && _journeyContext == CurrentJourneyContext();

    private void PauseJourney() { _universeZoom.Stop(); _journeyPlayback?.Pause(); UpdateJourneyControls(); }

    private void InvalidateJourney()
    {
        ResetUniverse();
        if (_guidedPlayback == GuidedPlayback.Journey)
        {
            Session?.ClearGuidedSky();
            _guidedPlayback = GuidedPlayback.None;
        }
        _journeyRenderer?.SetJourneyOverview(null); _journeyRenderer?.SetEvolution(null); _journeyRenderer?.SetCompactJourneyTime(null); _journeyRenderer?.NebulaSeconds = 0; _journeyRenderer = null;
        _journeySearch.Cancel(); _journeyPlayback?.Pause();
        _cometAngle = 0;
        _journeyPlayback = null; _halleyJourney = null; _missionJourney = null; _galacticJourney = null; _evolutionJourney = null; _nebulaJourney = null; _compactJourney = null; _journeyContext = null; _journeyDistance = ""; _measurement = default;
        foreach (Node child in _journeyChapters.GetChildren()) { _journeyChapters.RemoveChild(child); child.QueueFree(); }
        _journeySummary.Text = WorkspaceText.T("Journeys.StartTheSelectedJourney");
        UpdateJourneyControls();
        if (CanStartSceneWork) _refreshPending = true;
    }

    private async Task StartJourney()
    {
        if (!CanStartSceneWork) return;
        InvalidateJourney();
        if (_journeyChoice.Selected == 0 && _surfaceTextures is null) { _journeySummary.Text = WorkspaceText.T("Journeys.InstallTheSurfaceSkyTexturesTo"); return; }
        if (CurrentJourneyContext() is not { } context) { _journeySummary.Text = WorkspaceText.T("Eclipses.EnterYyyyMmDdAndChoose"); return; }
        using var cancellation = _journeySearch.Begin();
        using var resourceUse = _addonResources.Borrow(context.World.DistantStars);
        _journeySummary.Text = WorkspaceText.T("Journeys.PreparingJourney");
        try
        {
            HalleyExperience? halley = null; NewHorizonsExperience? mission = null; LocalGroupExperience? galactic = null;
            if (context.Kind == 0)
                halley = await Task.Run(() => HalleyExperience.Find(context.World, context.Date, context.Site, context.DeltaT, cancellation.Token), cancellation.Token);
            else if (context.Kind == 1)
                mission = await Task.Run(() => NewHorizonsExperience.Create(context.World, cancellation.Token, context.Condensed), cancellation.Token);
            else if (context.Kind == 2)
                galactic = new(context.World.StellarOrigin, context.World.DeepSky);
            else if (context.Kind == UniverseIndex)
            {
                var solar = context.World.Ephemeris.Sample(Session![_active].Epoch);
                _universeJourney = new(solar.Earth.PositionKilometers, solar.Sun.PositionKilometers);
            }
            else if (context.Kind == 3)
                _evolutionJourney = new();
            else if (NebulaIndex(context.Kind) >= 0)
                _nebulaJourney = new(context.World.DeepSky.Find(NebulaExperience.Featured[NebulaIndex(context.Kind)]) ??
                    throw new OperationUnavailableException(WorkspaceText.T("Journeys.TheSelectedPlanetaryNebulaIsAbsent")), context.World.StellarOrigin);
            else
            {
                if(_views[_active].Renderer.CompactTables is null) throw new OperationUnavailableException(WorkspaceText.T("Journeys.TheCompactObjectRendererIsUnavailable"));
                if(_views[_active].Snapshot is not { } snapshot || !ReferenceEquals(_views[_active].SnapshotWorld,context.World))
                    throw new OperationUnavailableException(WorkspaceText.T("Journeys.TheObserverSnapshotIsNotReady"));
                _compactJourney=BlackHoleExperience.FromSnapshot(context.World,snapshot,context.Object!.Value);
            }
            if (cancellation.IsCancellationRequested || !CanStartSceneWork || context != CurrentJourneyContext()) return;
            var timeline = _universeJourney is not null ? UniverseJourney.Story : halley?.Timeline ?? mission?.Timeline ?? galactic?.Timeline ?? _evolutionJourney?.Timeline ?? _nebulaJourney?.Timeline ?? _compactJourney!.Timeline;
            _journeyContext = context; _halleyJourney = halley; _missionJourney = mission; _galacticJourney = galactic; _journeyPlayback = new(timeline);
            _journeyRenderer = _views[_active].Renderer;
            _journeyProgress.MaxValue = timeline.DurationSeconds;
            DescribeActiveJourney(context);
            foreach (var chapter in timeline.Chapters)
            {
                var button = AddButton(_journeyChapters, JourneyTitle(chapter), () =>
                { if (ValidJourney()) { _universeZoom.Stop(); _cometAngle = 0; _journeyPlayback!.Seek(chapter.Seconds); ApplyJourneyPosition(); Refresh(); } });
                button.Name = "JourneyChapter_" + chapter.Id;
            }
            PlayJourney();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error) when (IsLoadError(error))
        {
            if (!cancellation.IsCancellationRequested && CanStartSceneWork && context == CurrentJourneyContext())
                _journeySummary.Text = WorkspaceText.T("Journeys.JourneyUnavailable") + WorkspaceText.JourneyError(error.Message);
        }
    }

    private void DescribeActiveJourney(JourneyContext context)
    {
        _journeySummary.Text = _halleyJourney is not null ? WorkspaceText.T("Journeys.Halley") + context.SiteName + "\n" +
            FormattableString.Invariant($"{context.Date:yyyy-MM-dd} · UTC · ") + WorkspaceText.Quantity($"{_halleyJourney.PeakAltitudeDegrees:F1}°") : _missionJourney is not null ?
            (context.Condensed ? WorkspaceText.T("JourneyGallery.EarthToPlutoSpice") + " · 01:30" :
            WorkspaceText.T("Journeys.NewHorizons20062015ImportedTrajectory")) :
            _universeJourney is not null ? WorkspaceText.T("Universe.Controls") :
            _galacticJourney is not null ? WorkspaceText.T("Journeys.MilkyWayAndromedaIllustrativeFlightPhysical") :
            _evolutionJourney is not null ? WorkspaceText.T("Journeys.SolarEvolutionIllustrativeScientificDateAnd") :
            _nebulaJourney is not null ? WorkspaceText.T("ObjectName." + _nebulaJourney.Model.Source.Id.Value) + WorkspaceText.T("Journeys.IllustrativeVolumePhysicalDateHeld") :
            _compactObject.GetItemText(_compactObject.Selected) + WorkspaceText.T("Journeys.SupportedCameraTourPhysicalDateHeld");
    }

    private enum Measure { None, Universe, Age, BlackHole, Nebula, Galaxies, Flyby }

    // Retain the numbers, not the translated text, when changing language during a pause.
    private readonly record struct JourneyMeasurement(Measure Kind, double Value, double Second = 0,
        double Third = 0, ObjectId? Body = null, bool Turning = false)
    {
        public string Describe()
        {
            string Countdown(double seconds)
            {
                var span = TimeSpan.FromSeconds(Math.Abs(seconds));
                var days = WorkspaceText.T("Workspace.D");
                return WorkspaceText.Quantity($"{(seconds >= 0 ? "T−" : "T+")}{span.Days} {days} {span.Hours:00}:{span.Minutes:00}:{span.Seconds:00}");
            }

            string ly = WorkspaceText.T("Journeys.Ly");
            string km = WorkspaceText.T("Journeys.Km");
            return Kind switch
            {
                Measure.Universe => ScaleLabel(Value),
                Measure.Age => WorkspaceText.T("Journeys.IllustrativeFutureAge") +
                    WorkspaceText.Quantity($"{WorkspaceText.Age(Value)} {WorkspaceText.T("Journeys.Gyr")}"),
                Measure.BlackHole => WorkspaceText.Quantity($"{Value:F1} r_s · r_s = {Second:N0} {km}") +
                    "\n" + WorkspaceText.T("Journeys.CatalogueMass") + WorkspaceText.Quantity($"{Third:G4} M☉"),
                Measure.Nebula => WorkspaceText.T("Journeys.FromTheNebulaCentre") + WorkspaceText.Quantity($"{Value:F2} {ly}"),
                Measure.Galaxies => WorkspaceText.T("Journeys.FromTheSun") + WorkspaceText.Quantity($"{Value:N1} {ly}") +
                    "\n" + WorkspaceText.T("Journeys.ToAndromeda") + WorkspaceText.Quantity($"{Second:N0} {ly}"),
                Measure.Flyby => (Turning ? WorkspaceText.T("Journeys.TurningTowards") : "") +
                    (Body == NewHorizonsExperience.Jupiter ? WorkspaceText.T("Journeys.Jupiter") :
                        Body == SolarSystemSample.EarthId ? WorkspaceText.T("Journeys.Earth") : WorkspaceText.T("Journeys.Pluto")) +
                    " · " + WorkspaceText.Quantity($"{Value:N0} {km} · {Second:F2} km/s") +
                    (Body == SolarSystemSample.EarthId ? "" : " · " + Countdown(Third)),
                _ => ""
            };
        }
    }

    private JourneyMeasurement _measurement;

    private bool ApplyJourneyPosition()
    {
        try
        {
            var session = Session!; var epoch = _journeyPlayback!.Position.Epoch ?? session[_active].Epoch;
            _eclipseWatching = false;
            _views[_active].Renderer.SetJourneyOverview(null);
            if (_universeJourney is not null) PositionUniverse(session);
            else if (_evolutionJourney is not null)
            {
                session.SetPlaying(_active, false);
                var frame = _evolutionJourney.At(_journeyPlayback.Seconds);
                _views[_active].Renderer.SetEvolution(frame, (EvolutionView)_evolutionView.Selected, _journeyPlayback.Seconds);
                _measurement = new(Measure.Age, frame.FutureGigayears);
                _journeyExpectedMode = session[_active].Mode;
            }
            else if(_compactJourney is not null)
            {
                var camera=_compactJourney.CameraAt(_journeyPlayback.Seconds);
                session.OpenJourneyCamera(_active,epoch,camera,55);
                _views[_active].Renderer.SetCompactJourneyTime(_journeyPlayback.Seconds);
                _measurement = new(Measure.BlackHole, camera.RangeKilometers / _compactJourney.Hole.SchwarzschildRadiusKilometers,
                    _compactJourney.Hole.SchwarzschildRadiusKilometers, _compactJourney.Hole.MassSolar);
                _journeyExpectedMode=CameraMode.Solar;
            }
            else if (_nebulaJourney is not null)
            {
                _views[_active].Renderer.NebulaSeconds = _journeyPlayback.Seconds;
                var camera = _nebulaJourney.CameraAt(_journeyPlayback.Seconds);
                session.OpenJourneyCamera(_active, epoch, camera, _nebulaJourney.FieldOfViewAt(_journeyPlayback.Seconds));
                _measurement = new(Measure.Nebula, camera.Placement!.Value.OffsetKilometers.Length / StellarEntry.KilometersPerLightYear);
                _journeyExpectedMode = CameraMode.Solar;
            }
            else if (_galacticJourney is not null)
            {
                var view = _galacticJourney.ViewAt(_journeyPlayback.Seconds);
                session.OpenJourneyCamera(_active, epoch, view.Camera, view.FieldOfViewDegrees);
                session.SelectObject(_active, _journeyPlayback.Seconds >= 185 ? new ObjectId("dso/m31") : SolarSystemSample.SunId);
                _measurement = new(Measure.Galaxies, view.SolarDistanceLightYears, view.AndromedaDistanceLightYears);
                _journeyExpectedMode = CameraMode.Solar;
            }
            else if (_missionJourney is not null)
            {
                var view = _missionJourney.ViewAt(session.World, _journeyPlayback.Seconds);
                session.OpenJourneyCamera(_active, epoch, view.Camera, view.FieldOfViewDegrees);
                _measurement = new(Measure.Flyby, view.DistanceKilometers, view.RelativeSpeedKilometersPerSecond,
                    view.SecondsToEncounter, view.LookingAt, view.Turning);
                _journeyExpectedMode = CameraMode.Solar;
            }
            else if (_cometAngle != 0)
            {
                var camera = _halleyJourney!.TailCamera(session.World, epoch, _cometAngle == 2);
                session.OpenJourneyCamera(_active, epoch, camera, 45);
                _journeyExpectedMode = CameraMode.Solar;
            }
            else
            {
                var camera = _halleyJourney!.CameraAt(session.World, epoch, _journeyContext!.Value.SiteName);
                session.SetPlaying(_active, false); session.Seek(_active, epoch);
                session.SetEarthObserver(_active, camera);
                session.SetMode(_active, CameraMode.Surface); session.SetFieldOfView(_active, 25);
                session.SelectObject(_active, _halleyJourney.Comet);
                _journeyExpectedMode = CameraMode.Surface;
            }
            _journeyDistance = _cometAngle == 0 ? _measurement.Describe() : WorkspaceText.T("Journeys.TailKey");
            if (_evolutionJourney is not null) session.ClearGuidedSky();
            else session.ShowGuidedSky(_active, _compactJourney is not null ? GuidedSky.Compact :
                _universeJourney is not null || _galacticJourney is not null || _nebulaJourney is not null ? GuidedSky.Volume :
                _missionJourney is not null ? GuidedSky.Mission : GuidedSky.Comet);
            ClearCameraInertia(_views[_active]);
            _journeyExpectedEpoch = session[_active].Epoch;
            _journeyExpectedNavigation = session[_active].Navigation;
            _journeyExpectedSelection = session[_active].Selection;
            _journeyExpectedSurface = session[_active].ObserverCamera;
            _guidedPlayback = GuidedPlayback.Journey;
            return true;
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _journeyPlayback?.Pause(); _journeyContext = null;
            _journeySummary.Text = WorkspaceText.T("Journeys.JourneyStopped") + WorkspaceText.JourneyError(error.Message);
            UpdateJourneyControls(); return false;
        }
    }

    private void PlayJourney()
    {
        if (!ValidJourney()) return;
        _eclipseWatching = false;
        _universeZoom.Stop();
        _journeyPlayback!.Play(); ApplyJourneyPosition(); Refresh();
    }

    private bool AdvanceJourney(double delta)
    {
        if (StepUniverseZoom(delta)) return true;
        if (_journeyPlayback?.Playing != true) return false;
        if (!ValidJourney() || Session![_active].Playing || !AtJourneyPose(Session[_active]))
        { _journeyPlayback.Pause(); if (_evolutionJourney is not null) _journeyRenderer?.SetEvolution(null); return true; }
        if (!_journeyPlayback.Advance(delta)) return false;
        ApplyJourneyPosition(); return true;
    }

    private void CompareJourneyInSpace()
    {
        if (!ValidJourney()) return;
        PauseJourney();
        if (_universeJourney is not null) { _journeyPlayback!.Seek(650); ApplyJourneyPosition(); Refresh(); return; }
        if (_evolutionJourney is not null) { InvalidateJourney(); Refresh(); return; }
        if (_nebulaJourney is not null) { _journeyPlayback!.Seek(_nebulaJourney.PortraitSeconds); ApplyJourneyPosition(); Refresh(); return; }
        if (_compactJourney is not null) { _journeyPlayback!.Seek(0); ApplyJourneyPosition(); Refresh(); return; }
        var session = Session!;
        if (_galacticJourney is not null)
        { _journeyPlayback!.Seek(185); ApplyJourneyPosition(); Refresh(); return; }
        if (_missionJourney is not null)
        {
            if (_views[_active].Renderer.JourneyOverviewPathCount > 0)
            { ApplyJourneyPosition(); Refresh(); return; }
            var sun = session.World.Ephemeris.Sample(session[_active].Epoch).Sun.PositionKilometers;
            double radius = _missionJourney.OverviewPaths.SelectMany(path => path.PointsKilometers).Max(point => (point - sun).Length);
            var size = _views[_active].Renderer.GetViewport().GetVisibleRect().Size;
            double halfField = Math.Atan(Math.Tan(55 * Math.PI / 360) * Math.Min(1, size.X / Math.Max(1, size.Y)));
            double range = radius / Math.Sin(halfField) * 1.12;
            session.OpenMissionViewpoint(_active, new(WorkspaceText.T("Journeys.MissionOverview"), SolarSystemSample.SunId, null, range, 15, 55, false));
            session.SelectObject(_active, _missionJourney.Spacecraft);
            session.ShowGuidedSky(_active, GuidedSky.MissionOverview);
            _views[_active].Renderer.SetJourneyOverview(_missionJourney.OverviewPaths);
            session.SetFieldOfView(_active, 55); Refresh(); return;
        }
        _cometAngle = (_cometAngle + 1) % 3;
        ApplyJourneyPosition(); Refresh();
    }

    private readonly record struct JourneyControls(JourneyPlayback? Playback, bool Valid, bool Playing,
        GalacticVolumeQuality? Quality, CompactRenderQuality? Compact, CompactEmissionMode? Emission, bool HideCorona, bool HideJets);
    private readonly record struct JourneyReadout(JourneyChapter Chapter, string Distance, JulianInstant Epoch,
        DeltaTModel DeltaT, bool TimeChanged);
    private JourneyControls? _lastJourneyControls;
    private JourneyReadout? _lastJourneyReadout;

    private void UpdateJourneyControls()
    {
        if (_journeyPlay is null || !CanStartSceneWork) return;
        bool valid = ValidJourney();
        if (_universeJourney is not null && (!valid || !AtJourneyPose(Session![_active]))) _journeyRenderer?.SetUniverse(null);
        if (valid && _evolutionJourney is not null &&
            (Session![_active].Epoch != _journeyExpectedEpoch || Session[_active].Mode != _journeyExpectedMode ||
             Session[_active].Navigation != _journeyExpectedNavigation || Session[_active].Selection != _journeyExpectedSelection))
            _journeyRenderer?.SetEvolution(null);
        if (!valid)
        {
            _journeyPlayback?.Pause();
            if (_journeyContext is { } context && (context.World != Session!.World || context.DeltaT != Session.DeltaT || context.Generation != _loadGeneration ||
                    !Enumerable.Range(0, Session.ViewCount).Any(i => Session.ViewIdentity(i) == context.View)))
            { _journeyRenderer?.SetJourneyOverview(null); _journeyRenderer?.SetEvolution(null); _journeyRenderer?.SetCompactJourneyTime(null); _journeyRenderer?.NebulaSeconds = 0; _journeyRenderer = null; }
        }
        var active = Session![_active];
        var sky = active.Sky;
        if (_halleyJourney is not null || _missionJourney is not null)
        {
            bool onboard = _missionJourney is not null && _views[_active].Renderer.JourneyOverviewPathCount > 0;
            string label = onboard ? "Journeys.Onboard" : _missionJourney is not null ? "Journeys.SolarSystemOverviewThisView" :
                _cometAngle == 2 ? "Workspace.Observatory" : _cometAngle == 1 ? "Journeys.HalleyTails" : "Journeys.CompareInSpaceThisView";
            _journeySpace.Text = WorkspaceText.T(label);
        }
        var controls = new JourneyControls(_journeyPlayback, valid, _journeyPlayback?.Playing == true,
            sky.GalaxyQuality, sky.CompactQuality, sky.CompactEmission, sky.HideCompactCorona, sky.HideCompactJets);
        if (_lastJourneyControls != controls)
        {
            _lastJourneyControls = controls;
            _journeyPlay.Disabled = !valid || controls.Playing;
            _journeyPause.Disabled = !controls.Playing;
            _journeySpace.Disabled = !valid;
            _journeyProgress.Editable = valid;
            _journeyQuality.Select(sky.GalaxyQuality switch { GalacticVolumeQuality.Fast => 0, GalacticVolumeQuality.Detailed => 2, _ => 1 });
            UpdateCompactJourneyControls();
            foreach (var button in _journeyChapters.GetChildren().OfType<Button>()) button.Disabled = !valid;
        }
        _journeyProgress.SetValueNoSignal(_journeyPlayback?.Seconds ?? 0);
        JourneyReadout? readout = valid ? new(_journeyPlayback!.Position.Chapter, _journeyDistance, active.Epoch,
            Session.DeltaT, active.Epoch != _journeyExpectedEpoch) : null;
        if (_lastJourneyReadout == readout) return;
        _lastJourneyReadout = readout;
        if (readout is not { } current) { _journeyCaption.Text = ""; return; }
        var text = WorkspaceText.Chapter(current.Chapter);
        _journeyCaption.Text = current.TimeChanged
            ? WorkspaceText.T("Journeys.ViewTimeChangedChooseAChapter")
            : text.Title + "\n" + text.Caption + "\n" + (current.Distance.Length > 0 ? current.Distance + "\n" : "") +
                CivilTimeLabel(current.Epoch, current.DeltaT);
    }

    private static string JourneyTitle(JourneyChapter chapter) => WorkspaceText.Chapter(chapter).Title;
}
