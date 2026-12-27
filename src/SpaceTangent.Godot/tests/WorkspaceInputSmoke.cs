// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Time;
using SpaceTangent.Godot.Simulation;
using System.Text.Json.Nodes;

using SpaceTangent.Application.Addons;

namespace SpaceTangent.Godot.Tests;

public partial class WorkspaceInputSmoke : Node
{
    private static readonly ObjectId Jason = new("norad/26997");
    private SolarSystemScene _scene = null!;
    private SimulationSession Session => _scene.Session!;
    private SceneTree Tree => GetTree();

    public override async void _Ready()
    {
        const string settingsVariable = "SPACETANGENT_SETTINGS_PATH";
        const string scienceVariable = "SPACETANGENT_SCIENCE_ROOT";
        const string addonSettingsVariable = "SPACETANGENT_ADDONS_SETTINGS_PATH";
        const string bookmarkVariable = "SPACETANGENT_BOOKMARKS_PATH";
        string? oldBookmarks = System.Environment.GetEnvironmentVariable(bookmarkVariable);
        string? oldSettings = System.Environment.GetEnvironmentVariable(settingsVariable);
        string? oldAddonSettings = System.Environment.GetEnvironmentVariable(addonSettingsVariable);
        string? science = System.Environment.GetEnvironmentVariable(scienceVariable);
        int exitCode = 1;
        DirectoryInfo? scratch = null;
        try
        {
            Require(!string.IsNullOrWhiteSpace(science) && Directory.Exists(science),
                "Set SPACETANGENT_SCIENCE_ROOT to the original science add-ons.");
            scratch = Directory.CreateTempSubdirectory("SpaceTangent-ui-");
            string settings = Path.Combine(scratch.FullName, "delta-t.txt");
            string addonSettings = Path.Combine(scratch.FullName, "local-addons.json");
            string bookmarks = Path.Combine(scratch.FullName, "bookmarks.json");
            System.Environment.SetEnvironmentVariable(bookmarkVariable, bookmarks);
            System.Environment.SetEnvironmentVariable(settingsVariable, settings);
            System.Environment.SetEnvironmentVariable(addonSettingsVariable, addonSettings);

            Tree.Root.Size = new(1600, 900);
            Tree.Root.GuiEmbedSubwindows = true;
            _scene = GD.Load<PackedScene>("res://Main.tscn").Instantiate<SolarSystemScene>();
            AddChild(_scene);
            AddChild(new SmokeControllerFilter());
            await Until(() => _scene.InitializationFinished, "Simulation startup", 25);
            Require(_scene.Session is not null && Session.World.Satellites.Any(satellite => satellite.Id == Jason),
                "DE440 and the original Jason-1 add-on must load.");
            VerifyWorkspaceInput();
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_WORKSPACE_CAPTURE") is { Length: > 0 } output)
            {
                Directory.CreateDirectory(output);
                foreach (string tab in new[] { "Search", "Layers", "Location", "Settings", "Search" })
                {
                    var button = Find<Button>(tab + "Tab");
                    if (!button.ButtonPressed) await Click(button);
                    await CaptureGallery(output, tab);
                }
            }
            Tree.Root.NotifyMouseEntered();
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_EARTH_APPROACH") is { Length: > 0 } evidence)
            {
                await ExerciseEarthApproach(evidence);
                GD.Print("SpaceTangent orbit and observatory input smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_LANGUAGE_SMOKE") is { Length: > 0 } language)
            {
                await ExerciseLanguage(language, settings);
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_DISPLAY_SMOKE_ONLY") == "1")
            {
                await ExerciseDisplay(scratch.FullName);
                GD.Print("SpaceTangent display input smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_GALLERY_SMOKE_ONLY") == "1")
            {
                await ExerciseGallery(scratch.FullName);
                GD.Print("SpaceTangent gallery input smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_GLOBE_PROFILE_SMOKE_ONLY") == "1")
            {
                await ExerciseGlobeProfile(scratch.FullName);
                GD.Print("SpaceTangent globe profile passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_COMPACT_JOURNEY_SMOKE_ONLY") == "1")
            {
                await ExerciseCompactJourneys(scratch.FullName);
                GD.Print("SpaceTangent compact journeys input smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_NEBULA_JOURNEY_SMOKE_ONLY") == "1")
            {
                await ExerciseNebulaJourneys(scratch.FullName);
                GD.Print("SpaceTangent nebula journeys input smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_EVOLUTION_JOURNEY_SMOKE_ONLY") == "1")
            {
                await ExerciseSolarEvolution(scratch.FullName);
                GD.Print("SpaceTangent Solar evolution input smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_MANUAL_SCALE_SMOKE_ONLY") == "1")
            {
                await ExerciseManualScales(scratch.FullName);
                GD.Print("SpaceTangent manual scale smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_UNIVERSE_JOURNEY_SMOKE_ONLY") == "1")
            {
                await ExerciseUniverse(scratch.FullName);
                GD.Print("SpaceTangent universe input smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_LOCAL_GROUP_JOURNEY_SMOKE_ONLY") == "1")
            {
                await ExerciseLocalGroupJourney(scratch.FullName);
                GD.Print("SpaceTangent Local Group journey input smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_MISSION_JOURNEY_SMOKE_ONLY") == "1")
            {
                await ExerciseNewHorizonsJourney(scratch.FullName);
                GD.Print("SpaceTangent New Horizons journey input smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_HALLEY_JOURNEY_SMOKE_ONLY") == "1")
            {
                await ExerciseHalleyJourney(scratch.FullName);
                GD.Print("SpaceTangent Halley journey input smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_ECLIPSE_EXPERIENCE_SMOKE_ONLY") == "1")
            {
                await ExerciseSolarEclipseExperience(scratch.FullName);
                GD.Print("SpaceTangent solar eclipse experience input smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_OBSERVATION_EVENTS_SMOKE_ONLY") == "1")
            {
                await ExerciseObservationEvents(scratch.FullName);
                GD.Print("SpaceTangent observation events input smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_PLACE_MEMORY_SMOKE_ONLY") == "1")
            {
                await ExercisePlaceMemory(scratch.FullName);
                GD.Print("SpaceTangent observing place memory input smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_LIVE_SATELLITE_UPDATE_SMOKE") == "1")
            {
                await ExerciseLiveSatelliteUpdate();
                GD.Print("SpaceTangent live satellite update input smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_VIEW_TOOLS_SMOKE_ONLY") == "1")
            {
                await ExerciseMeasurements(scratch.FullName);
                await ExerciseViewLimit(scratch.FullName);
                GD.Print("SpaceTangent view tools input smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_UI_FAILURES_SMOKE_ONLY") == "1")
            {
                await ExerciseUiFailures(scratch.FullName, settings, bookmarks);
                GD.Print("SpaceTangent UI failure input smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_SURVEY_FAILURES_SMOKE_ONLY") == "1")
            {
                await ExerciseSurveyRemoteFailures(scratch.FullName);
                GD.Print("SpaceTangent survey failure input smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_VISIBLE_TONIGHT_SMOKE_ONLY") == "1")
            {
                await ExerciseVisibleTonight(scratch.FullName);
                GD.Print("SpaceTangent visible tonight input smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_SURFACE_OBSERVER_SMOKE_ONLY") == "1")
            {
                await ExerciseBodySurfaceObserver(scratch.FullName);
                GD.Print("SpaceTangent body observer input smoke passed");
                exitCode = 0;
                return;
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_OBSERVER_CHARTS_SMOKE_ONLY") == "1")
            {
                await ExerciseObserverCharts(scratch.FullName);
                GD.Print("SpaceTangent observer charts input smoke passed");
                exitCode = 0;
                return;
            }
            await ExerciseDuplicateSources(scratch.FullName, science!);
            await ExerciseSurveyOffline(scratch.FullName);

            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_STARTUP_WORKSPACE_SMOKE") is { Length: > 0 } profile)
            {
                await ExerciseStartupWorkspace(scratch.FullName, profile);
                exitCode = 0;
                return;
            }

            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_EARTH_PLACES_SMOKE_ONLY") == "1")
            {
                await ExerciseEarthPlaces(scratch.FullName);
                exitCode = 0;
                return;
            }

            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_CLASSIC_VIEWS_SMOKE_ONLY") == "1")
            {
                await ExerciseClassicViews(scratch.FullName);
                exitCode = 0;
                return;
            }

            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_MEDIA_SMOKE_ONLY") == "1")
            {
                var view = Session[0] with { Playing = false };
                string path = Path.Combine(scratch.FullName, "media-smoke.stscene");
                ScenarioFile.Save(path, new([view, view with { Places = view.Places.ForkIdentity() }], false, 0, 0, Session.DeltaT));
                Require(_scene.LoadScenario(path), "The media test must open two independent views.");
                await ExerciseScriptMedia(scratch.FullName);
                exitCode = 0;
                return;
            }

            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_PLUGIN_SMOKE_ONLY") == "1")
            {
                var left = Session[0] with { Playing = false };
                var right = new ObserverView(SurfaceProjection.FullMoonEpoch, CameraMode.Surface, SolarSystemSample.MoonId, false)
                    { EarthObserver = EarthObserverCamera.Moscow };
                string path = Path.Combine(scratch.FullName, "plugin-test.stscene");
                ScenarioFile.Save(path, new([left, right], false, 0, 0, Session.DeltaT));
                Require(_scene.LoadScenario(path), "The independent plugin test workspace must open.");
                await ExercisePlugins(scratch.FullName);
                exitCode = 0;
                return;
            }

            await ExerciseStartupFlight(scratch.FullName);
            await ExerciseNestedViews(scratch.FullName);
            await ExerciseViews();
            var expected = Session.CaptureScenario(1);
            Require(expected.ActiveView == 1 && !expected.Synchronized &&
                    expected.Views[0].Navigation is { Tracking: true } &&
                    expected.Views[1].Mode == CameraMode.Surface,
                "The capture must have Jason-1 tracking and an independent full-Moon view.");
            var copiedScience = Path.Combine(scratch.FullName, "science");
            CopyDirectory(science!, copiedScience);
            var oldWorld = Session.World;
            System.Environment.SetEnvironmentVariable(scienceVariable, copiedScience);
            await Click(Find<Button>("AddOnsTab"));
            await Click(Find<Button>("ReloadAddOns"));
            await Until(() => !ReferenceEquals(oldWorld, Session.World), "Republishing the add-on world", 20);
            Require(Find<Label>("WorkspaceStatus").Text == UI.WorkspaceText.Choose("Add-ons reloaded.", "Дополнения перечитаны."),
                "The reload control must report success.");
            RequireScenario(expected, Session.CaptureScenario(1), "Reloading add-ons");
            Require(File.ReadAllText(settings).Trim() == nameof(DeltaTModel.MorrisonStephenson2004),
                "The ΔT selection must persist to disk after reload.");
            GD.Print("UI: reloaded original add-ons and preserved both view states and ΔT");

            const string filename = "jason-and-moon.stscene";
            string scenario = Path.Combine(scratch.FullName, filename);
            await UseScenarioDialog("SaveScenario", 1, scratch.FullName, filename);
            await Until(() => File.Exists(scenario), "Saving through the file dialog");
            RequireScenario(expected, ScenarioFile.Load(scenario), "Saving through the file dialog");
            await Click(Find<Button>("SplitViews"));
            Require(Session.ViewCount == 1, "Closing the second view must change the current state.");
            await ChooseDeltaT(DeltaTModel.EspenakMeeus2006);
            await UseScenarioDialog("OpenScenario", 0, scratch.FullName, filename);
            await Until(() => Find<Label>("WorkspaceStatus").Text == UI.WorkspaceText.Choose("Scenario opened.", "Сцена открыта."), "Opening the saved scenario");
            RequireScenario(expected, Session.CaptureScenario(1), "Reopening the saved scenario");
            Require(_scene.Renderer(0).NavigationCameraCurrent && _scene.Renderer(0).SatelliteMesh(Jason).Visible,
                "The tracked Jason-1 camera and mesh must be restored.");
            Require(Find<OptionButton>("DeltaTModel").GetSelectedId() == (int)expected.DeltaT,
                "The ΔT control must reflect the restored scenario.");
            GD.Print("UI: saved, changed and reopened the scenario with both cameras and ΔT restored");

            var currentScene = JsonNode.Parse(File.ReadAllText(scenario))!.AsObject();
            var retiredScene = currentScene.DeepClone().AsObject();
            retiredScene["version"] = 52;
            retiredScene.Remove("format");
            const string retiredFilename = "retired-format.stscene";
            File.WriteAllText(Path.Combine(scratch.FullName, retiredFilename), retiredScene.ToJsonString());
            var beforeRetired = Session.CaptureScenario(0);
            await UseScenarioDialog("OpenScenario", 0, scratch.FullName, retiredFilename);
            Require(Find<Label>("WorkspaceStatus").Text.StartsWith(UI.WorkspaceText.Choose("Could not open scenario.", "Не удалось открыть сцену."), StringComparison.Ordinal),
                "A retired development scene must be rejected.");
            RequireScenario(beforeRetired, Session.CaptureScenario(0), "Rejecting a retired scenario");

            foreach (var view in currentScene["views"]!.AsArray())
            {
                view!.AsObject().Remove("earthObserver");
                view.AsObject().Remove("placeMemory");
                view.AsObject().Remove("sky");
                view.AsObject().Remove("playbackRate");
                view.AsObject().Remove("fieldOfViewDegrees");
            }
            const string currentFilename = "current-defaults.stscene";
            File.WriteAllText(Path.Combine(scratch.FullName, currentFilename), currentScene.ToJsonString());
            await UseScenarioDialog("OpenScenario", 0, scratch.FullName, currentFilename);
            Require(Find<Label>("WorkspaceStatus").Text == UI.WorkspaceText.Choose("Scenario opened.", "Сцена открыта."),
                "Opening the current scene with optional fields omitted failed: " + Find<Label>("WorkspaceStatus").Text);
            Require(Session[1].EarthObserver is null && Session[1].Mode == CameraMode.Surface &&
                    Session[0].Navigation == expected.Views[0].Navigation,
                "The current format must restore tracking and supply the default Earth camera when the site is omitted.");
            await ExerciseObserverSites(scratch.FullName, science!);
            await ExerciseBrightSky(scratch.FullName);
            string? mission = System.Environment.GetEnvironmentVariable("SPACETANGENT_MISSION_CATALOG");
            if (!string.IsNullOrWhiteSpace(mission))
                await ExerciseLocalAddOns(scratch.FullName, addonSettings, science!, mission);
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_PLANETARY_SMOKE") == "1")
                await ExercisePlanetNavigation(scratch.FullName);
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_SPATIAL_SKY_SMOKE") == "1")
                await ExerciseSpatialSky(scratch.FullName);
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_VIEW_FRAME_SMOKE") == "1")
            {
                string restore = Path.Combine(scratch.FullName, "before-view-frames.stscene");
                ScenarioFile.Save(restore, Session.CaptureScenario(0));
                await ExerciseViewFrames(scratch.FullName, bookmarks);
                Require(_scene.LoadScenario(restore), "The previous working scene must reopen after frame acceptance.");
            }
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_SSC_ADDON_PACK") is { Length: > 0 } bodyPack)
                await ExerciseSscBodies(scratch.FullName, bodyPack);
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_SAMPLED_MISSIONS_SMOKE") is { Length: > 0 } missions)
                await ExerciseSampledMissions(scratch.FullName, missions);
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_TLE_SMOKE") is { Length: > 0 } satellites)
                await ExerciseLocalTle(scratch.FullName, satellites);
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_TOUR_SOURCES") is { Length: > 0 } tours)
                await ExerciseOriginalTours(scratch.FullName, tours);
            if (!string.IsNullOrWhiteSpace(System.Environment.GetEnvironmentVariable("SPACETANGENT_PLANET_TEXTURES")))
                await ExerciseEarthOrbit();
            await ExerciseShipFlight();
            await ExerciseSurfaceSites(scratch.FullName);
            await ExerciseMeasurements(scratch.FullName);
            await ExerciseReferenceMarks(scratch.FullName);
            await ExerciseClockTools(scratch.FullName);
            await ExerciseObservationEvents(scratch.FullName);
            await ExerciseAlmanac(scratch.FullName);
            await ExerciseEarthPlaces(scratch.FullName);
            await ExerciseObserverNight(scratch.FullName);
            await ExerciseObserverCharts(scratch.FullName);
            await ExerciseBodySurfaceObserver(scratch.FullName);
            await ExerciseVisibleTonight(scratch.FullName);
            await ExerciseMeteors(scratch.FullName);
            await ExercisePanoramas(scratch.FullName);
            await ExerciseOptics(scratch.FullName);
            await ExercisePlugins(scratch.FullName);
            GD.Print($"SpaceTangent workspace input smoke passed ({DisplayServer.GetName()})");
            exitCode = 0;
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
        }
        finally
        {
            System.Environment.SetEnvironmentVariable(settingsVariable, oldSettings);
            System.Environment.SetEnvironmentVariable(addonSettingsVariable, oldAddonSettings);
            System.Environment.SetEnvironmentVariable(bookmarkVariable, oldBookmarks);
            System.Environment.SetEnvironmentVariable(scienceVariable, science);
            scratch?.Delete(recursive: true);
            ProbeHost.Complete(this, exitCode);
        }
    }

    private async Task ExerciseObserverSites(string directory, string originalScience)
    {
        var epochLeft = Session[0].Epoch;
        var epochRight = Session[1].Epoch;
        await Click(Find<SubViewportContainer>("ViewCanvas0"));
        await Click(Find<Button>("LocationTab"));
        var site = Find<OptionButton>("ObserverSite");
        await Click(site);
        await ChooseMenuItem(site.GetPopup(), 2);
        Require(Session[0].EarthObserver?.Site == EarthObserverCamera.Tromso.Site, "Selecting Tromsø must set the left site.");

        var preset = Session[0];
        await FillField("ObserverLatitude", "91");
        await Click(Find<Button>("ApplyObserver"));
        Require(Session[0] == preset && Find<Label>("WorkspaceStatus").Text.Contains(UI.WorkspaceText.Choose("latitude", "широта")),
            "An out-of-range site must leave the view unchanged and explain the error.");
        await FillField("ObserverLatitude", "69,6500");
        await FillField("ObserverLongitude", "18.9500");
        await FillField("ObserverHeight", "0.025");
        await FillField("ObserverAzimuth", "180");
        await FillField("ObserverElevation", "0");
        await Click(Find<Button>("ApplyObserver"));
        await Click(Find<CheckButton>("HorizonGrid"));
        await Click(Find<CheckButton>("CardinalPoints"));
        EarthObserverCamera left = Session[0].EarthObserver!.Value;
        Require(left.Site == new SpaceTangent.Core.Observing.EarthSite(69.65, 18.95, .025) &&
                left.AzimuthDegrees == 180 && left.ElevationDegrees == 0 &&
                left.HorizonGrid && left.CardinalPoints && Session[0].Mode == CameraMode.Surface &&
                Session[0].Epoch == epochLeft && Session[1].Epoch == epochRight && Session[1].EarthObserver is null,
            "The editable direction and overlays must affect only the left view and preserve both clocks.");

        await Click(Find<SubViewportContainer>("ViewCanvas1"));
        await Click(Find<Button>("ShowFullMoon"));
        Require(Session[1].EarthObserver == EarthObserverCamera.GreenwichFullMoon && Session[0].EarthObserver == left,
            "The full-Moon preset must restore Greenwich/UTC and its independent Moon direction in the right view only.");
        var search = Find<Button>("SearchTab");
        if (!search.ButtonPressed)
            await Click(search);
        await FillField("ObjectQuery", "Moon");
        var results = Find<Container>("ObjectResults");
        var moon = results.FindChildren("*", "Button", recursive: true, owned: false).OfType<Button>()
            .Single(button => button.TooltipText == "sol/moon");
        await Click(moon);
        await Click(Find<Button>("EphemeridesTab"));
        await Until(() => Find<Label>("HorizontalCoordinates").Text.Contains(UI.WorkspaceText.Choose("Azimuth", "Азимут")),
            "Showing the selected Moon's horizontal coordinates");
        Require(Find<Label>("CivilTwilight").Text.Contains(UI.WorkspaceText.Choose("Morning", "Утро")) && Find<Label>("CivilTwilight").Text.Contains(UI.WorkspaceText.Choose("Evening", "Вечер")),
            "The Greenwich ephemerides panel must show both civil twilight intervals.");

        var expected = Session.CaptureScenario(1);
        var oldWorld = Session.World;
        System.Environment.SetEnvironmentVariable("SPACETANGENT_SCIENCE_ROOT", originalScience);
        await Click(Find<Button>("AddOnsTab"));
        await Click(Find<Button>("ReloadAddOns"));
        await Until(() => !ReferenceEquals(oldWorld, Session.World), "Reloading with two Earth observers", 20);
        RequireScenario(expected, Session.CaptureScenario(1), "Reloading with two Earth observers");

        const string filename = "earth-observers.stscene";
        string path = Path.Combine(directory, filename);
        await UseScenarioDialog("SaveScenario", 1, directory, filename);
        RequireScenario(expected, ScenarioFile.Load(path), "Saving both Earth observers");
        await Click(Find<Button>("SplitViews"));
        await UseScenarioDialog("OpenScenario", 0, directory, filename);
        RequireScenario(expected, Session.CaptureScenario(1), "Reopening both Earth observers");
        if (System.Environment.GetEnvironmentVariable("SPACETANGENT_OBSERVER_SCENE") is { Length: > 0 } capture)
            File.Copy(path, capture, overwrite: true);
        GD.Print("UI: verified Greenwich and Tromsø, horizontal coordinates, twilight, and both observers after reload and reopen");
    }

    private async Task FillField(string name, string value)
    {
        var field = Find<LineEdit>(name);
        await Click(field);
        await KeyPress(Key.A, ctrl: true);
        await KeyPress(Key.Backspace);
        await TypeText(value);
        Require(field.Text == value, $"The {name} field received '{field.Text}' instead of '{value}' (focus: {field.HasFocus()}).");
    }

    private async Task ExerciseStartupFlight(string directory)
    {
        var earth = SolarSystemSample.EarthId;
        var start = Session[0];
        var renderer = _scene.Renderer(0);
        var canvas = Find<SubViewportContainer>("ViewCanvas0");
        Require(start.Selection == earth && start.Navigation is { Tracking: true } && renderer.NavigationCameraCurrent,
            "The first view must start near Earth with a live perspective camera.");
        string path = Path.Combine(directory, "start.stscene");
        ScenarioFile.Save(path, Session.CaptureScenario(0));

        var search = Find<Button>("SearchTab");
        if (!search.ButtonPressed)
            await Click(search);
        await FillField("ObjectQuery", "Pyra");
        var pyra = Result(Core.World.DemoWorlds.Pyra);
        string fictional = UI.WorkspaceText.Choose("Pyra · Fictional", "Pyra · Вымышленный мир");
        Require(pyra.Text == fictional, "A fictional search result must keep its catalogue name and identify the demo.");
        await Click(pyra);
        var details = Find<Button>("ObjectDetailsToggle");
        if (!details.ButtonPressed) await Click(details);
        Require(details.Text == fictional && Find<Label>("ObjectCardName").Text == fictional,
            "The object card and collapsed heading must identify the fictional world.");
        await Click(Find<Button>("CloseObjectCard"));
        await FillField("ObjectQuery", "Moon");
        await Click(Result(SolarSystemSample.MoonId));
        string moonName = UI.WorkspaceText.Choose("Moon", "Луна");
        Require(details.Text == moonName, "Real catalogue entries must show the localized name without the demo label.");
        await FillField("ObjectQuery", moonName);
        Require(Result(SolarSystemSample.MoonId).Text == moonName, "The translated name must resolve to the original lunar ID.");
        await Click(canvas);
        Require(Session[0].Selection == earth && Session[0].Navigation == start.Navigation,
            "Clicking Earth in the scene must select it without moving the observer.");

        Window root = Tree.Root;
        Vector2 center = root.GetScreenTransform().AffineInverse() * (canvas.GetScreenTransform() * (canvas.Size / 2));
        using (var wheel = new InputEventMouseButton
        {
            Position = center, GlobalPosition = center, ButtonIndex = MouseButton.WheelDown, Pressed = true
        })
        {
            root.PushInput(wheel, inLocalCoords: true);
            wheel.Pressed = false;
            root.PushInput(wheel, inLocalCoords: true);
        }
        Require(Session[0].Navigation!.Value.RangeKilometers > start.Navigation!.Value.RangeKilometers &&
                renderer.NavigationCameraCurrent, "Zooming away must keep the perspective camera live.");

        await FillField("ObjectQuery", "Saturn");
        await Click(Result(PlanetCatalogue.SaturnId));
        await Click(Find<Button>("GoToObject"));
        Require(Session.IsFlying(0) && renderer.NavigationCameraCurrent, "Flying to Saturn must start in the existing perspective view.");
        await Until(() => !Session.IsFlying(0), "Flying from Earth to Saturn");
        await FillField("ObjectQuery", "Earth");
        await Click(Result(earth));
        await Click(canvas);
        Require(Session[0].Selection == PlanetCatalogue.SaturnId && Session[0].Navigation?.Target == PlanetCatalogue.SaturnId &&
                Session[0].Epoch == start.Epoch && ReferenceEquals(renderer, _scene.Renderer(0)),
            "Saturn must be pickable in the same view and epoch after the flight.");
        await FillField("ObjectQuery", "");
        Require(_scene.LoadScenario(path), "The original startup pose must restore after the flight.");
        GD.Print("UI: launched at Earth, selected both globes in the viewport, and flew to Saturn in one perspective view");
    }

    private async Task ExerciseNestedViews(string directory)
    {
        string original = Path.Combine(directory, "before-nested.stscene");
        Require(_scene.SaveScenario(original), "Save the original workspace before testing nested views.");
        await KeyPress(Key.U, ctrl: true);
        await Click(Find<SubViewportContainer>("ViewCanvas1"));
        await KeyPress(Key.R, ctrl: true);
        Require(Session.ViewCount == 3 && Session.Layout.Second is { Direction: ViewSplit.Stacked, Second.View: 2 },
            $"Ctrl+R must split the active right-hand observer into two stacked views. Layout: {Session.Layout}.");
        var divider = Find<SplitContainer>("ViewDivider1");
        for (int frame = 0; frame < 4; frame++)
            await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        var upper = Find<SubViewportContainer>("ViewCanvas1");
        var lower = Find<SubViewportContainer>("ViewCanvas2");
        Session.SetFieldOfView(1, 37);
        Session.SetFieldOfView(2, 18);
        for (int frame = 0; frame < 2; frame++)
            await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        float upperBefore = upper.Size.Y, lowerBefore = lower.Size.Y;
        double siblingField = Session[0].EffectiveFieldOfView;
        await DragDivider(32);
        Require(Session.Layout.Second!.FirstShare > .5, "Moving the nested divider must update the saved split ratio.");
        int dpi = Tree.Root.CurrentScreen >= 0 ? DisplayServer.ScreenGetDpi(Tree.Root.CurrentScreen) : 0;
        double Expected(double initial, float oldHeight, float newHeight) => initial *
            PerspectiveViewScale.ScreenAngleDegrees(newHeight, dpi) / PerspectiveViewScale.ScreenAngleDegrees(oldHeight, dpi);
        await Until(() => upper.Size.Y > upperBefore && lower.Size.Y < lowerBefore &&
            Math.Abs(Session[1].EffectiveFieldOfView - Expected(37, upperBefore, upper.Size.Y)) < 1e-9 &&
            Math.Abs(Session[2].EffectiveFieldOfView - Expected(18, lowerBefore, lower.Size.Y)) < 1e-9,
            "Preserving each observer's physical magnification through divider drag");
        Require(Session[0].EffectiveFieldOfView == siblingField, "A separate branch must keep its own field.");
        GD.Print("UI: changed the real divider and preserved both physical zoom factors and the third field");

        double savedUpperField = Session[1].EffectiveFieldOfView;
        float savedUpperHeight = upper.Size.Y;
        string zoomScript = Path.Combine(directory, "nested-zoom.celx");
        var transient = RunZoom("""
            local views = celestia:getobservers()
            assert(#views == 3 and views[3]:isvalid())
            views[2]:setfov(math.rad(26), false)
            assert(math.abs(math.deg(views[2]:getfov()) - 26) < 1e-10)
            """);
        Require(transient.Error is null && Math.Abs(Session[1].EffectiveFieldOfView - 26) < 1e-9,
            $"Transient CELX field must take effect immediately. {transient.Error}");
        for (int frame = 0; frame < 3; frame++)
            await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        await DragDivider(-16);
        await Until(() => upper.Size.Y < savedUpperHeight &&
            Math.Abs(Session[1].EffectiveFieldOfView - Expected(savedUpperField, savedUpperHeight, upper.Size.Y)) < 1e-9,
            "Retaining the stored physical zoom after setfov(false)");

        var synchronized = RunZoom("""
            local views = celestia:getobservers()
            views[2]:setfov(math.rad(31), false)
            views[3]:setfov(math.rad(22))
            assert(math.abs(math.deg(views[2]:getfov()) - 31) < 1e-10)
            """);
        Require(synchronized.Error is null, $"Synchronizing physical zoom from CELX. {synchronized.Error}");
        for (int frame = 0; frame < 3; frame++)
            await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        float committedUpper = upper.Size.Y, committedLower = lower.Size.Y;
        await DragDivider(12);
        await Until(() => upper.Size.Y > committedUpper &&
            Math.Abs(Session[1].EffectiveFieldOfView - Expected(31, committedUpper, upper.Size.Y)) < 1e-9 &&
            Math.Abs(Session[2].EffectiveFieldOfView - Expected(22, committedLower, lower.Size.Y)) < 1e-9,
            "Keeping both distinct committed zoom factors after setfov with default syncZoom");
        Require(Session[0].EffectiveFieldOfView == siblingField, "Syncing the zoom baselines must preserve the sibling field.");
        GD.Print("UI: CELX syncZoom false retained the old baseline, while the default stored independent zoom for all three views.");

        LuaSessionScript RunZoom(string source)
        {
            File.WriteAllText(zoomScript, source);
            var script = LuaSessionScript.Load(zoomScript, Session, 0, hasSurface: true, _ => { });
            for (int frame = 0; !script.Finished && frame < 100; frame++)
                script.Step(0);
            Require(script.Finished, "The observer zoom script must finish.");
            return script;
        }

        async Task DragDivider(float pixels)
        {
            var dragger = divider.GetDragAreaControls().Single();
            Window root = Tree.Root;
            Vector2 point = root.GetScreenTransform().AffineInverse() * (dragger.GetScreenTransform() * (dragger.Size / 2));
            Vector2 movement = new(0, pixels);
            using var enter = new InputEventMouseMotion { Position = point, GlobalPosition = point };
            root.PushInput(enter, inLocalCoords: true);
            using var down = MouseButtonAt(point, true);
            root.PushInput(down, inLocalCoords: true);
            using var drag = new InputEventMouseMotion
            {
                Position = point + movement, GlobalPosition = point + movement, Relative = movement, ButtonMask = MouseButtonMask.Left
            };
            root.PushInput(drag, inLocalCoords: true);
            using var up = MouseButtonAt(point + movement, false);
            root.PushInput(up, inLocalCoords: true);
            await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
            await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        }

        await Click(Find<Button>("TimeTab"));
        await Click(Find<CheckButton>("SyncViewTime"));
        var clock = Session[0].Epoch;
        await Click(Find<Button>("AdvanceHour2"));
        Require(!Session.Synchronized && Session[0].Epoch == clock && Session[1].Epoch == clock &&
            Session[2].Epoch == clock.AddSeconds(3600), "The nested clock must step without moving either sibling.");
        var expected = Session.CaptureScenario(2);
        string path = Path.Combine(directory, "nested-views.stscene");
        Require(_scene.SaveScenario(path), "A three-view workspace must save its layout.");
        RequireScenario(expected, ScenarioFile.Load(path), "Reading the saved nested layout");

        var scriptFile = Path.Combine(directory, "nested-clock.lua");
        File.WriteAllText(scriptFile, "wait(30)");
        var survivingScript = LuaSessionScript.Load(scriptFile, Session, 1, hasSurface: true, _ => { });
        var removedScript = LuaSessionScript.Load(scriptFile, Session, 2, hasSurface: true, _ => { });
        await KeyPress(Key.Delete);
        Require(Session.ViewCount == 2 && Session[0] == expected.Views[0] && Session[1] == expected.Views[1] &&
            removedScript.View == -1 && survivingScript.View == 1,
            "Closing a view must preserve siblings and invalidate the closed Lua observer identity.");
        Require(_scene.LoadScenario(path), "The nested workspace must reopen from disk.");
        RequireScenario(expected, Session.CaptureScenario(2), "Restoring the nested workspace");
        var invalid = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        invalid["layout"]!["second"]!["second"]!["view"] = 0;
        string bad = Path.Combine(directory, "duplicate-view.stscene");
        File.WriteAllText(bad, invalid.ToJsonString());
        Require(!_scene.LoadScenario(bad), "A layout that duplicates a view and omits another must be rejected.");
        RequireScenario(expected, Session.CaptureScenario(2), "Rejecting a duplicate leaf");
        if (System.Environment.GetEnvironmentVariable("SPACETANGENT_NESTED_SCENE") is { Length: > 0 } capture)
            File.Copy(path, capture, overwrite: true);
        var third = Find<SubViewportContainer>("ViewCanvas2");
        var second = Find<SubViewportContainer>("ViewCanvas1");
        await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        Require(third.GlobalPosition.Y > second.GlobalPosition.Y && second.Size.Y > third.Size.Y,
            "The two restored right-hand observers must be stacked with the saved size order.");
        await KeyPress(Key.D, ctrl: true);
        Require(Session.ViewCount == 1 && Session[0] == expected.Views[2],
            "Collapsing the layout must keep the active observer and its clock.");
        Require(_scene.LoadScenario(original), "Restore the original workspace after the layout checks.");
        GD.Print("UI: restored a nested three-view layout, divider, independent clock and Lua observer identities");
    }

    private async Task ExerciseViews()
    {
        await KeyPress(Key.U, ctrl: true);
        Require(Session.ViewCount == 2, "Ctrl+U must create two views.");
        var time = Find<Button>("TimeTab");
        if (!time.ButtonPressed)
            await Click(time);
        await Click(Find<CheckButton>("SyncViewTime"));
        Require(!Session.Synchronized, "The time controls must allow independent clocks.");

        await Click(Find<Button>("SearchTab"));
        var query = Find<LineEdit>("ObjectQuery");
        await Click(query);
        Require(query.HasFocus(), "Clicking the search field must give it internal GUI focus.");
        await TypeText("26997");
        Require(query.Text == "26997", "The search field must receive the typed catalogue ID.");
        // A selection refresh can replace the result controls before a second right-click.
        if (Find<PanelContainer>("ObjectCard").IsVisibleInTree())
            await Click(Find<Button>("CloseObjectCard"));
        var otherViewBeforeFlight = Session[1];
        var menu = Find<PopupMenu>("ObjectActions");
        await Click(Result(Jason), MouseButton.Right);
        Require(Session[0].Selection == Jason && menu.Visible, "Right-click must select Jason-1 and open its actions.");
        Require(!Find<PanelContainer>("ObjectCard").IsVisibleInTree(), "The context action must not need the details card.");
        await ChooseMenuItem(menu, 0);
        Require(Session.IsFlying(0) && Session[1] == otherViewBeforeFlight,
            "The context menu must start the flight and preserve the other view.");
        await KeyPress(Key.Escape);
        Require(!Session.IsFlying(0) && Find<Label>("WorkspaceStatus").Text == UI.WorkspaceText.T("Workspace.FlightStopped"),
            "Escape must cancel the flight and report that it stopped.");
        await Click(Result(Jason), MouseButton.Right);
        await ChooseMenuItem(menu, 0);
        Require(Session.IsFlying(0), "The flight must be restartable after cancellation.");
        await Until(() => !Session.IsFlying(0), "Flying to Jason-1");
        Require(Session[0].Navigation is { Target: { } target } && target == Jason &&
                _scene.Renderer(0).NavigationCameraCurrent, "The flight must reach Jason-1.");
        await Click(Find<Button>("TrackObject"));
        var tracked = Session[0].Navigation;
        Require(tracked is { Tracking: true }, "Clicking Track must lock the camera onto Jason-1.");

        var right = Find<SubViewportContainer>("ViewCanvas1");
        await KeyPress(Key.Tab);
        await Click(Find<Button>("LocationTab"));
        await Click(Find<Button>("ShowFullMoon"));
        Require(Session[1].Mode == CameraMode.Surface && Session[1].Epoch == SurfaceProjection.FullMoonEpoch,
            "The right view must show the full-Moon preset.");
        var moon = Session[1];
        var epoch = Session[0].Epoch;
        await Click(Find<Button>("AdvanceHour0"));
        Require(Session[0].Epoch == epoch.AddSeconds(3600) && Session[1] == moon &&
                Session[0].Navigation is { Tracking: true } moved && moved.AnchorKilometers != tracked!.Value.AnchorKilometers,
            "The left hour step must track Jason-1 while preserving the right camera and time.");
        GD.Print("UI: split and switched by shortcut, canceled and completed the flight to Jason-1, and tracked it in an independent view");

        await Click(Find<Button>("TimeTab"));
        var sync = Find<CheckButton>("SyncViewTime");
        await Click(sync);
        Require(Session.Synchronized && Session[1].Epoch == Session[0].Epoch, "The sync toggle must join both clocks.");
        epoch = Session[0].Epoch;
        await Click(Find<Button>("AdvanceHour0"));
        Require(Session[0].Epoch == epoch.AddSeconds(3600) && Session[1].Epoch == Session[0].Epoch,
            "A step with sync enabled must advance both views.");
        await Click(sync);
        await Click(right);
        await Click(Find<Button>("LocationTab"));
        await Click(Find<Button>("ShowFullMoon"));
        Require(!Session.Synchronized && Session[0].Epoch != Session[1].Epoch &&
                Session[1].Epoch == SurfaceProjection.FullMoonEpoch, "Disabling sync must allow restoring the full Moon independently.");
        await ChooseDeltaT(DeltaTModel.MorrisonStephenson2004);
        GD.Print("UI: synchronized both views, restored independent epochs and selected Morrison–Stephenson ΔT");
    }

    private async Task ChooseDeltaT(DeltaTModel model)
    {
        var tab = Find<Button>("TimeTab");
        if (!tab.ButtonPressed)
            await Click(tab);
        var option = Find<OptionButton>("DeltaTModel");
        await Click(option);
        await ChooseMenuItem(option.GetPopup(), option.GetItemIndex((int)model));
        Require(Session.DeltaT == model && option.GetSelectedId() == (int)model, "The ΔT menu must apply the selected model.");
    }

    private async Task UseScenarioDialog(string dialogName, int menuIndex, string directory, string filename)
    {
        var tab = Find<Button>("BookmarksTab");
        if (!tab.ButtonPressed)
            await Click(tab);
        var menu = Find<MenuButton>("ScenarioMenu");
        var dialog = _scene.GetNode<FileDialog>(dialogName);
        IsolateController(dialog);
        // Supply the fixture directory without depending on a machine's default path.
        dialog.CurrentDir = directory;
        await Click(menu);
        await ChooseMenuItem(menu.GetPopup(), menuIndex);
        await Until(() => dialog.Visible, $"Opening {dialogName}");
        // Wait for the embedded window to settle before sending the filename.
        await Until(() => dialog.GetLineEdit().IsVisibleInTree(), "Displaying the scenario filename");
        var name = dialog.GetLineEdit();
        await Click(name);
        Require(name.HasFocus(), $"The {dialogName} filename field must receive focus.");
        await KeyPress(Key.A, ctrl: true);
        await TypeText(filename);
        Require(name.Text == filename, $"Expected {filename} in {dialogName}, received {name.Text}. Visible {dialog.Visible}, focus {dialog.GuiGetFocusOwner()?.Name}.");
        await KeyPress(Key.Enter);
    }

    private static void IsolateController(Window window)
    {
        if (!window.GetChildren().OfType<SmokeControllerFilter>().Any())
            window.AddChild(new SmokeControllerFilter());
    }

    private async Task ChooseMenuItem(PopupMenu menu, int index)
    {
        IsolateController(menu);
        Require(menu.Visible && index >= 0, "The requested popup item must be visible.");
        for (int attempt = 0; menu.GetFocusedItem() != index && attempt < menu.ItemCount; attempt++)
            await KeyPress(Key.Down);
        Require(menu.GetFocusedItem() == index, $"Keyboard navigation did not reach popup item {index}.");
        await KeyPress(Key.Enter);
    }

    private T Find<T>(string name) where T : Node =>
        _scene.FindChild(name, recursive: true, owned: false) as T
        ?? throw new InvalidOperationException($"Missing {typeof(T).Name} {name}.");

    private async Task Click(Control control, MouseButton button = MouseButton.Left)
    {
        string? section = control.Name.ToString() switch
        {
            "LayersTab" => "SearchTab",
            "HelpTab" => "SettingsTab",
            "TimeTab" or "EphemeridesTab" or "CalendarsTab" or "EventsTab" or "ChartsTab" or "EclipsesTab" => "LocationTab",
            "ScriptsTab" or "JourneysTab" => "BookmarksTab",
            "GoToObject" or "TrackObject" => "ObjectDetailsToggle",
            "LocalAddonKind" or "BrowseLocalAddon" or "UpdateSatelliteGroups" => "AddonImportOptions",
            _ => null
        };
        if (section is not null && !control.IsVisibleInTree())
            await Click(Find<Button>(section));
        await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        for (Node? parent = control.GetParent(); parent is not null; parent = parent.GetParent())
            if (parent is ScrollContainer scroll)
                scroll.EnsureControlVisible(control);
        await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        Require(control.IsVisibleInTree() && control.Size.X > 0 && control.Size.Y > 0,
            $"Cannot click hidden or empty control {control.Name} ({control.Size} {control.IsVisibleInTree()}).");
        Window root = Tree.Root;
        Vector2 point = control.GetViewport() == root
            ? control.GetGlobalTransformWithCanvas() * (control.Size / 2)
            : root.GetScreenTransform().AffineInverse() * (control.GetScreenTransform() * (control.Size / 2));
        using var move = new InputEventMouseMotion { Position = point, GlobalPosition = point };
        root.PushInput(move, inLocalCoords: true);
        using var down = MouseButtonAt(point, true, button);
        root.PushInput(down, inLocalCoords: true);
        using var up = MouseButtonAt(point, false, button);
        root.PushInput(up, inLocalCoords: true);
        await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
    }

    private static InputEventMouseButton MouseButtonAt(Vector2 point, bool down, MouseButton button = MouseButton.Left) => new()
    {
        Position = point, GlobalPosition = point, ButtonIndex = button,
        ButtonMask = !down ? 0 : button == MouseButton.Right ? MouseButtonMask.Right : MouseButtonMask.Left, Pressed = down
    };

    private static void VerifyWorkspaceInput()
    {
        Require(UI.WorkspaceText.TryNumber("2453167,5", out double day) && day == 2453167.5 &&
            UI.WorkspaceText.TryNumber("-0.125", out double height) && height == -.125 &&
            !UI.WorkspaceText.TryNumber("12,3.4", out _) && !UI.WorkspaceText.TryNumber("NaN", out _) &&
            !UI.WorkspaceText.TryNumber("1e999", out _), "Accept a single decimal mark and only finite coordinates.");

        const string output = "SPACETANGENT_OBSERVATIONS_OUTPUT";
        string? configured = System.Environment.GetEnvironmentVariable(output);
        try
        {
            System.Environment.SetEnvironmentVariable(output, "   ");
            Require(SolarSystemScene.ObservationsDirectory() == ProjectSettings.GlobalizePath("user://observations"),
                "Blank observation export settings must use the user directory for both CSV exports.");
        }
        finally { System.Environment.SetEnvironmentVariable(output, configured); }
    }

    private async Task TypeText(string text)
    {
        foreach (char character in text)
            await KeyPress((Key)char.ToUpperInvariant(character), character);
        if (GetViewport().GuiGetFocusOwner() is LineEdit field && field.Name == "ObjectQuery")
            await Until(() => Find<global::Godot.Timer>("ObjectSearchDelay").IsStopped(), "Publishing catalogue search results");
    }

    private async Task KeyPress(Key key, uint unicode = 0, bool ctrl = false, bool shift = false, bool alt = false)
    {
        using var down = new InputEventKey { Keycode = key, Unicode = unicode, CtrlPressed = ctrl, ShiftPressed = shift, AltPressed = alt, Pressed = true };
        Tree.Root.PushInput(down, inLocalCoords: true);
        using var up = new InputEventKey { Keycode = key, CtrlPressed = ctrl, ShiftPressed = shift, AltPressed = alt };
        Tree.Root.PushInput(up, inLocalCoords: true);
        await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
    }

    private Task Until(Func<bool> ready, string description, int timeoutSeconds = 6) =>
        ProbeHost.Until(this, ready, timeoutSeconds, $"{description} timed out.");

    private static void RequireScenario(SimulationScenario expected, SimulationScenario actual, string action)
    {
        if (!expected.Views.SequenceEqual(actual.Views))
            for (int index = 0; index < Math.Min(expected.Views.Count, actual.Views.Count); index++)
                foreach (var property in typeof(ObserverView).GetProperties())
                    if (!Equals(property.GetValue(expected.Views[index]), property.GetValue(actual.Views[index])))
                        GD.Print($"Scenario difference ({action}), view {index}, {property.Name}: {property.GetValue(expected.Views[index])} -> {property.GetValue(actual.Views[index])}");
        Require(expected.Views.SequenceEqual(actual.Views) && expected.DeltaT == actual.DeltaT &&
                expected.Synchronized == actual.Synchronized && expected.ClockOwner == actual.ClockOwner &&
                expected.ActiveView == actual.ActiveView && expected.SplitLayout == actual.SplitLayout && expected.Layout == actual.Layout,
            $"{action} must preserve both cameras, epochs, selections, sync settings and ΔT.");
    }

    private static void Require(bool condition, string message) => ProbeHost.Require(condition, message);
}
