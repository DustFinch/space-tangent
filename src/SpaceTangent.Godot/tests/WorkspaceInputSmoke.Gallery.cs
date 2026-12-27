// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;

namespace SpaceTangent.Godot.Tests;

public partial class WorkspaceInputSmoke
{
    private async Task ExerciseLocalAudio(string path, string output)
    {
        await Click(Find<Button>("SettingsTab"));
        await Click(Find<Button>("AudioTab"));
        var music = Find<AudioStreamPlayer>("MusicPlayer");
        var ambience = Find<AudioStreamPlayer>("AmbiencePlayer");
        Require(music.Stream is null && ambience.Stream is null, "Local tracks must start empty.");
        var file = Find<FileDialog>("MusicDialog");
        file.EmitSignal(FileDialog.SignalName.FileSelected, path);
        Find<FileDialog>("AmbienceDialog").EmitSignal(FileDialog.SignalName.FileSelected, path);
        Find<HSlider>("MusicLevel").Value = 15;
        Find<HSlider>("AmbienceLevel").Value = 75;
        await Until(() => music.Playing && ambience.Playing && ambience.VolumeDb > music.VolumeDb + 10, "Two independent audio levels");
        var track = music.Stream;
        file.EmitSignal(FileDialog.SignalName.FileSelected, "https://example.invalid/sound.wav");
        Require(Find<Label>("MusicError").Visible && music.Stream == track, "An invalid choice must retain the working player.");
        await Click(Find<Button>("MusicPause"));
        await Until(() => music.StreamPaused && !ambience.StreamPaused, "Pausing music alone");
        await Click(Find<Button>("MusicPlay"));
        await Until(() => music.Playing && !music.StreamPaused, "Resuming music");
        file.EmitSignal(FileDialog.SignalName.FileSelected, path);
        await CaptureGallery(output, "local-audio");
        await Click(Find<Button>("MusicStop"));
        await Click(Find<Button>("AmbienceStop"));
        Require(!music.Playing && !ambience.Playing, "Stopping both tracks");
        await Click(Find<Button>("SearchTab"));
        GD.Print("UI: user-selected WAV, independent levels, rejected URL, pause, resume, replacement and stop passed.");
    }

    private async Task Pad(JoyButton button)
    {
        foreach (bool pressed in new[] { true, false })
        {
            using var input = new InputEventJoypadButton { ButtonIndex = button, Pressed = pressed, Device = Simulation.SmokeControllerFilter.TestPad };
            Tree.Root.PushInput(input, inLocalCoords: true);
        }
        await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
    }

    private async Task CleanCaptures(string output)
    {
        const string variable = "SPACETANGENT_CAPTURE_OUTPUT";
        string? previous = System.Environment.GetEnvironmentVariable(variable);
        string directory = Directory.CreateDirectory(Path.Combine(output, "clean")).FullName;
        System.Environment.SetEnvironmentVariable(variable, directory);
        try
        {
            var player = Find<PanelContainer>("JourneyPlayer");
            await KeyPress(Key.F10, ctrl: true);
            await Until(() => player.Visible && Directory.GetFiles(directory, "*.png").Length > 0, "Restoring controls after PNG");
            await KeyPress(Key.F10, ctrl: true, shift: true);
            await Until(() => _scene.RecordedFrames >= 6, "Encoding clean video", 15);
            Require(!player.Visible && !Find<Control>("Toolbar").IsVisibleInTree(), "Clean video must hide controls.");
            await KeyPress(Key.F10, ctrl: true, shift: true);
            await Until(() => player.Visible && Directory.GetFiles(directory, "*.avi").Length > 0, "Finalizing clean video", 15);
            var file = File.ReadAllBytes(Directory.GetFiles(directory, "*.avi").First());
            int header = file.AsSpan().IndexOf("avih"u8);
            Require(header >= 0 && BitConverter.ToInt32(file, header + 32) == 1 && file.AsSpan().IndexOf("vids"u8) >= 0,
                "Only a video stream may be stored.");
            using var photo = Image.LoadFromFile(Directory.GetFiles(directory, "*.png").First());
            Require(BitConverter.ToInt32(file, header + 40) == photo.GetWidth() && BitConverter.ToInt32(file, header + 44) == photo.GetHeight(),
                "The AVI must retain the clean photo resolution under display scaling.");
            GD.Print("UI: clean PNG, video-only AVI and restoration of the player passed.");
        }
        finally { System.Environment.SetEnvironmentVariable(variable, previous); }
    }

    private async Task ExerciseGallery(string directory)
    {
        string output = System.Environment.GetEnvironmentVariable("SPACETANGENT_JOURNEY_CAPTURE") ?? directory;
        Directory.CreateDirectory(output);
        Require(Session[0].Selection == SolarSystemSample.EarthId && _scene.Renderer(0).NavigationCameraCurrent,
            "The gallery must not replace the first perspective view of Earth.");
        if (System.Environment.GetEnvironmentVariable("SPACETANGENT_TEST_WAV") is { Length: > 0 } sound)
            await ExerciseLocalAudio(sound, output);
        foreach (var (w, h, scale) in new[] { (1280, 720, 1f), (1920, 1080, 1f), (1920, 1080, 1.5f) })
        {
            Tree.Root.Size = new(w, h);
            Tree.Root.ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
            Tree.Root.ContentScaleSize = new((int)(w / scale), (int)(h / scale));
            string label = $"{w}-{(int)(scale * 100)}";
            await CaptureGallery(output, "start-" + label);
            // Resizing changes perspective scale. Compare at the same viewport size.
            var original = Session.CaptureScenario(0);
            foreach (string id in new[] { "ShowJourneys", "FlyFreely", "ObservatoryMode", "OpenSceneFile" })
                Require(Find<Button>(id).IsVisibleInTree(), "Missing workspace entry point " + id);
            var viewport = Find<Control>("ViewCanvas0");
            var originalBounds = viewport.GetGlobalRect();
            await Click(Find<Button>(w == 1280 ? "JourneysRail" : "ShowJourneys"));
            await CaptureGallery(output, "gallery-" + label);
            var active = Find<PanelContainer>("JourneyGallery");
            Require(active.IsVisibleInTree() && Find<Button>("WatchEclipse").HasFocus(),
                $"The first gallery choice must be keyboard accessible at {label}. Visible={active.Visible}, focus={GetViewport().GuiGetFocusOwner()?.Name}");
            var bounds = active.GetGlobalRect();
            Require(bounds.End.X <= originalBounds.Position.X && viewport.GetGlobalRect() == originalBounds,
                "The gallery must replace the sidebar without moving or resizing the view.");
            foreach (JourneyId id in Enum.GetValues<JourneyId>())
            {
                var card = Find<Button>("Watch" + id);
                Require(card.IsVisibleInTree() && card.GetGlobalRect().End.X <= bounds.End.X &&
                    Find<TextureRect>("Preview" + id).Texture is not null && Find<Label>("Availability" + id).Text.Length > 0,
                    $"Missing or clipped {id} preview at {label}.");
            }
            await KeyPress(Key.Tab);
            Require(Find<Button>("WatchHalley").HasFocus(), "Tab must move between cards.");
            for (int i = 2; i < Enum.GetValues<JourneyId>().Length; i++) await KeyPress(Key.Tab);
            var last = Find<Button>("WatchUniverse");
            Require(last.HasFocus() && bounds.Encloses(last.GetGlobalRect()), "Keyboard focus must reveal the final card.");
            await KeyPress(Key.Escape);
            Require(!active.Visible && Find<Button>("ShowJourneys").HasFocus(), "Escape must return to the opener.");
            RequireScenario(original, Session.CaptureScenario(0), "Browsing the gallery");
        }
        await Click(Find<Button>("SearchTab"));
        await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        var collapsed = Find<Control>("ViewCanvas0").GetGlobalRect();
        await Click(Find<Button>("JourneysRail"));
        await CaptureGallery(output, "gallery-collapsed");
        Require(Find<Control>("ViewCanvas0").GetGlobalRect() == collapsed,
            "The gallery must not resize a view with its sidebar collapsed.");
        await Click(Find<Button>("GalleryBack"));
        await Click(Find<Button>("SearchTab"));
        await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        var source = Session.CaptureScenario(0);
        await Pad(JoyButton.Start);
        await Pad(JoyButton.DpadDown);
        Require(Find<Button>("WatchHalley").HasFocus(), "Controller must follow the gallery focus order.");
        await Pad(JoyButton.DpadUp);
        await Pad(JoyButton.B);
        await Click(Find<Button>("ShowJourneys"));
        await KeyPress(Key.Enter);
        await Until(() => Session[0].Mode == CameraMode.Surface && Find<HSlider>("EclipseProgress").Value > 0,
            "Starting the featured eclipse directly from the gallery", 45);
        Require(Session[0].ObserverCamera.Site == SolarEclipseExperience.Dallas && Session[0].Selection == SolarSystemSample.SunId,
            "The featured eclipse must start in Dallas.");
        await KeyPress(Key.Space);
        Require(!Session[0].Playing && Find<Button>("PauseEclipse").Disabled, "The gallery must hand keyboard control to playback.");
        await CaptureGallery(output, "eclipse");
        var player = Find<PanelContainer>("JourneyPlayer");
        Require(player.IsVisibleInTree() && !Find<Control>("Toolbar").IsVisibleInTree(), "The player must replace ordinary tools.");
        await Click(Find<CheckButton>("PlayerSubtitles"));
        Require(!Find<Label>("PlayerCaption").IsVisibleInTree(), "Captions must be optional.");
        await Click(Find<CheckButton>("PlayerSubtitles"));
        await Click(Find<CheckButton>("PlayerGentle"));
        Require(Find<CheckButton>("PlayerGentle").ButtonPressed, "Reduced playback must be available.");
        var slider = Find<HSlider>("PlayerProgress");
        slider.Value = 60;
        var peak = Session[0];
        await Pad(JoyButton.RightShoulder);
        Require(slider.Value > 60, "Controller advances one chapter.");
        await KeyPress(Key.Pageup);
        Require(slider.Value <= 60, "Keyboard returns one chapter.");
        slider.Value = 60;
        await Pad(JoyButton.X);
        Require(!Find<Label>("PlayerCaption").Visible, "Controller toggles captions.");
        await Pad(JoyButton.DpadUp);
        Require(Find<Label>("PlayerCaption").Visible && Find<OptionButton>("PlayerCaptionSize").Selected == 1,
            "Controller enlarges and shows captions.");
        var music = Find<AudioStreamPlayer>("MusicPlayer");
        if (music.Stream is not null)
        {
            Find<Button>("MusicPlay").EmitSignal(BaseButton.SignalName.Pressed);
            await Until(() => music.StreamPaused, "Pausing local playback with the presentation");
        }
        await Pad(JoyButton.A);
        await Until(() => slider.Value > 60, "Controller resume");
        if (music.Stream is not null) await Until(() => !music.StreamPaused, "Resuming local playback");
        await Pad(JoyButton.A);
        slider.Value = 60;
        await CleanCaptures(output);
        if (music.Stream is not null)
        {
            Require(music.StreamPaused, "Paused chapter and clean capture must hold the local track.");
            Find<Button>("MusicStop").EmitSignal(BaseButton.SignalName.Pressed);
        }
        Require(Session[0] == peak, "Clean photo and video must retain the paused camera and epoch.");
        await CaptureGallery(output, "player-peak");
        await KeyPress(Key.F9);
        await CaptureGallery(output, "player-clean");
        Require(!player.Visible && !Find<Control>("Navigation").IsVisibleInTree() && Session[0] == peak,
            "Removing the interface must preserve the eclipse camera.");
        await KeyPress(Key.F9);
        await Click(Find<Button>("PlayerExplore"));
        Require(Find<Control>("Toolbar").IsVisibleInTree() && Session[0] == peak, "Exploration must begin at the paused event.");
        _scene.Seek(0, peak.Epoch.AddSeconds(3600));
        await Click(Find<Button>("PlayerResume"));
        await Until(() => slider.Value > 60, "Resuming the eclipse at the saved position");
        await Click(Find<Button>("PlayerToggle"));
        Require(Session[0].Epoch.CompareTo(peak.Epoch.AddSeconds(300)) < 0, "Resume must return from manual time.");
        await Click(Find<Button>("PlayerReturn"));
        await CaptureGallery(output, "returned");
        RequireScenario(source, Session.CaptureScenario(0), "Returning from the gallery eclipse");
        Require(!player.Visible, "Returning must close the transport.");
        await FillField("ObjectQuery", "Moon");
        await Click(Result(SolarSystemSample.MoonId));
        Require(Find<Button>("QuickTrack").IsVisibleInTree() && Find<Button>("QuickFly").IsVisibleInTree(),
            "Search must offer flight and tracking without opening the details panel.");
        await Click(Find<Button>("QuickFly"));
        Require(Session.IsFlying(0), "Quick flight must start from the left panel.");
        await Click(Find<Button>("QuickFly"));
        Require(!Session.IsFlying(0), "The quick action must stop the current flight.");
        var firstCamera = Session[0].Navigation;
        await Click(Find<Button>("QuickCompare"));
        Require(Session.ViewCount == 2 && Session.IsFlying(1) && Session[0].Navigation == firstCamera,
            "Compare must fly a copy of the active view and leave the original in place.");
        await Click(Find<Button>("QuickTrack"));
        Require(Session[1].Navigation is { Tracking: true } tracked && tracked.Target == SolarSystemSample.MoonId,
            "The tracking button must act on the new view.");
        _scene.Synchronize(false, 0);
        _scene.Seek(1, Session[0].Epoch.AddSeconds(3600));
        _scene.Seek(0, Session[0].Epoch);
        _scene.SetDeltaT(Core.Time.DeltaTModel.MorrisonStephenson2004);
        await CaptureGallery(output, "two-views");
        var paired = Session.CaptureScenario(0);
        await Click(Find<Button>("ExpandActiveView"));
        await CaptureGallery(output, "expanded");
        Require(Find<Control>("ViewCanvas0").IsVisibleInTree() && !Find<Control>("ViewCanvas1").IsVisibleInTree(),
            "Expansion must temporarily hide the other observer.");
        await KeyPress(Key.Tab);
        Require(!Find<Control>("ViewCanvas0").IsVisibleInTree() && Find<Control>("ViewCanvas1").IsVisibleInTree(),
            "A solo view must follow Tab.");
        await KeyPress(Key.Tab);
        await Click(Find<Button>("ExpandActiveView"));
        await CaptureGallery(output, "restored-pair");
        RequireScenario(paired, Session.CaptureScenario(0), "Restoring the layout after expansion");
        await Click(Find<Button>("ShowJourneys"));
        await Pad(JoyButton.A);
        await Until(() => player.Visible && slider.Value > 0, "Opening Dallas for comparison", 45);
        slider.Value = 60;
        await Pad(JoyButton.Y);
        await CaptureGallery(output, "dallas-new-york");
        Require(Session.ViewCount == 3 && Session[0].Epoch == Session[2].Epoch &&
            Session[0].ObserverCamera.Site == SolarEclipseExperience.Dallas &&
            Session[2].ObserverCamera.Site == SolarEclipseExperience.NewYork &&
            !Find<Control>("ViewCanvas1").IsVisibleInTree() && Find<Control>("ViewCanvas2").IsVisibleInTree(),
            "Compare Dallas and New York without removing the independent observer.");
        slider.Value = 40;
        Require(Session[0].Epoch == Session[2].Epoch && Session[0].Epoch != peak.Epoch,
            "Both observers must follow the eclipse slider.");
        await Click(Find<Button>("PlayerAngle"));
        slider.Value = 60;
        await CaptureGallery(output, "dallas-orbit");
        Require(Session[2].Mode == CameraMode.Solar && Session[2].Navigation?.Target == SolarSystemSample.EarthId &&
            Session[0].Epoch == Session[2].Epoch && Session[0].Epoch == peak.Epoch, "Earth must follow the Dallas clock.");
        await Click(Find<Button>("PlayerToggle"));
        await Until(() => slider.Value > 60, "Advancing the paired cameras", 10);
        await KeyPress(Key.Space);
        Require(Session[0].Epoch == Session[2].Epoch && Session[1] == paired.Views[1],
            "The companion alone must follow the tour with independent clocks.");
        await Click(Find<Button>("PlayerAngle"));
        Require(Session.ViewCount == 2 && player.Visible, "Returning to Dallas alone must retire only the companion.");
        await Click(Find<Button>("PlayerAngle"));
        await Click(Find<Button>("PlayerReturn"));
        await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        RequireScenario(paired, Session.CaptureScenario(0), "Returning from a paired eclipse");
        var offers = JourneyOffer.Inspect(Session.World, true, _scene.Renderer(0).CompactTables is not null);
        foreach (var offer in offers.Where(x => x.Available && x.Id != JourneyId.Eclipse))
        {
            await Click(Find<Button>("ShowJourneys"));
            if (offer.Id == JourneyId.Nebula)
            {
                var menu = Find<OptionButton>("GalleryNebula");
                Require(menu.ItemCount == NebulaExperience.Featured.Count && !menu.IsItemDisabled(4),
                    "The gallery must offer all eight fields including the Eagle.");
                await Click(menu);
                await ChooseMenuItem(menu.GetPopup(), 4);
                await CaptureGallery(output, "gallery-eagle");
            }
            await Click(Find<Button>("Watch" + offer.Id));
            await Until(() => player.Visible && slider.Value > 0, "Opening " + offer.Id, 45);
            await Click(Find<Button>("PlayerToggle"));
            slider.Value = offer.Seconds * .5;
            if (offer.Id == JourneyId.Nebula)
                Require(Session[0].Navigation?.Target == new ObjectId("dso/m16"),
                    "The player must open the field chosen in the gallery.");
            if (offer.Id == JourneyId.Evolution) await DragEvolution(0, MouseButton.Left);
            await CaptureGallery(output, "player-" + offer.Id);
            Require(Session[1] == paired.Views[1] && !Session[0].Playing && slider.Value == offer.Seconds * .5,
                "A gallery seek must preserve the independent view for " + offer.Id);
            await Click(Find<Button>("PlayerAngle"));
            await Click(Find<Button>("PlayerExplore"));
            await Click(Find<Button>("PlayerResume"));
            await Click(Find<Button>("PlayerReturn"));
            await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
            RequireScenario(paired, Session.CaptureScenario(0), "Returning from " + offer.Id);
            GD.Print($"Gallery: {offer.Id} seek, angle, explore, resume and return passed.");
        }
        await Click(Find<Button>("ShowJourneys"));
        if (Find<PanelContainer>("JourneyGallery").FindChild("WatchShortMission", true, false) is Button shortRoute)
        {
            await Click(shortRoute);
            await Until(() => player.Visible && slider.MaxValue == 90 && slider.Value > 0, "Opening the short mission", 45);
            slider.Value = 45;
            Require(Find<Label>("PlayerTime").Text.Contains("km/s"), "Show relative speed in the player.");
            await CaptureGallery(output, "mission-90s");
            Require(Find<Panel>("MissionLocator").Visible, "The empty cruise sky needs a position on the trajectory.");
            await Click(Find<Button>("PlayerClean"));
            Require(!Find<Panel>("MissionLocator").Visible, "Hide the locator in clean captures.");
            await KeyPress(Key.F9);
            await Click(Find<Button>("PlayerReturn"));
            await Click(Find<Button>("ShowJourneys"));
        }
        await Click(Find<Button>("WatchEclipse"));
        await Until(() => player.Visible && slider.Value > 0, "Reopening Dallas", 45);
        slider.Value = 60;
        var destination = Session.CaptureScenario(0);
        await Click(Find<Button>("PlayerStay"));
        RequireScenario(destination, Session.CaptureScenario(0), "Staying at the eclipse");
        Require(!player.Visible, "Stay must exit the player.");
        await Click(Find<Button>("ShowJourneys"));
        await Click(Find<Button>("WatchEclipse"));
        await Until(() => player.Visible && slider.Value > 0, "Opening the gallery before add-on reload", 45);
        slider.Value = 60;
        await KeyPress(Key.Escape);
        Require(Find<Button>("PlayerResume").IsVisibleInTree(), "Escape must offer a way back to the route.");
        var atReload = Session.CaptureScenario(0);
        Require(await _scene.ReloadAddOns(), "Reload must retire the old gallery visit.");
        RequireScenario(atReload, Session.CaptureScenario(0), "Reloading while exploring from the gallery");
        Require(!player.Visible && !Find<Button>("PlayerResume").IsVisibleInTree(),
            "The player must never resume a camera from a retired world.");
        await CheckEarthViews(directory, output);
    }

    private async Task ExerciseEarthApproach(string output)
    {
        Directory.CreateDirectory(output);
        Session.SetPlaying(0, false);
        var epoch = Session[0].Epoch;
        var direction = new Vector3d(1, 0, 0);
        Require(Simulation.SurfaceProjection.ApparentMoonScale(4, direction, direction) == 1 &&
            Simulation.SurfaceProjection.ApparentMoonScale(4, direction, direction * -1) == 4 &&
            Simulation.SurfaceProjection.ApparentMoonScale(4, direction, new(Math.Cos(.044), Math.Sin(.044), 0)) is > 1 and < 4,
            "Magnification must smoothly fade near conjunction and stay unchanged at opposition.");
        var canvas = Find<SubViewportContainer>("ViewCanvas0");
        var label = Find<Label>("ViewEpoch0");
        bool Active() => canvas.GetNodeOrNull<ColorRect>("ApproachVeil") is { Visible: true };
        await Click(Find<Button>("ObservatoryMode"));
        Require(Active() && Session[0].Navigation is null && Session[0].Mode == CameraMode.Surface,
            "The saved view must be at the destination during the descent.");
        var saved = Session.CaptureScenario(0);
        await CaptureGallery(output, "descent");
        await Until(() => !Active(), "Settling at the Earth site", 12);
        RequireScenario(saved, Session.CaptureScenario(0), "Descent must not change time, the site or the saved camera");
        Require(label.Text.Contains("×4", StringComparison.Ordinal) && label.TooltipText.Contains("×4", StringComparison.Ordinal),
            $"Missing enlarged Moon caption: {label.Text}");
        await CaptureGallery(output, "observatory");
        await Click(Find<Button>("SpaceMode"));
        Require(Active() && Session[0].Navigation?.Target == SolarSystemSample.EarthId, "Return flight must target Earth.");
        await Until(() => !Active(), "Returning from the Earth site", 12);
        Require(Session[0].Epoch == epoch && label.TooltipText.Length == 0, "Surface-only scale survived the return flight.");
        await Click(Find<Button>("ObservatoryMode"));
        await Click(canvas);
        Require(!Active(), "Pointer input must dismiss the presentation immediately.");
        Session.SetEarthObserver(0, Session[0].ObserverCamera with { MoonScale = 1 });
        _scene.Seek(0, epoch);
        Require(label.Text.Contains("×1", StringComparison.Ordinal) && label.TooltipText == UI.WorkspaceText.T("ViewHost.TrueMoonSize"),
            "The physical lunar disc must be identified explicitly.");
    }

    private async Task CheckEarthViews(string directory, string output)
    {
        var path = Path.Combine(directory, "earth-views.stscene");
        var epoch = JulianInstant.FromJulianDate(2455755, TimeScale.Tdb);
        var sample = Session.World.Ephemeris.Sample(epoch);
        var axes = EarthSurfaceLighting.Sample(sample, new(0, 0, 0), Session.DeltaT).EarthToWorld;
        const double range = 49000;
        var camera = new NavigationCamera(sample.Earth.PositionKilometers, range, 0, 0, SolarSystemSample.EarthId, true)
        {
            Placement = new(axes.Z * range, axes.Z * -1, axes.X * Math.Cos(.31) + axes.Y * Math.Sin(.31))
        };
        var earth = new ObserverView(epoch, CameraMode.Solar, SolarSystemSample.EarthId, false)
            { Navigation = camera, FieldOfViewDegrees = 17 };
        await Render(earth, "earth-pole");
        await Render(earth with { Navigation = null, Mode = CameraMode.Surface, FieldOfViewDegrees = 120,
            EarthObserver = new(new EarthSite(0, 51.48, 0), 180, -10) }, "earth-ground");

        async Task Render(ObserverView view, string name)
        {
            ScenarioFile.Save(path, new([view], false, 0, 0, Session.DeltaT));
            Require(_scene.LoadScenario(path), "Loading " + name);
            for (int i = 0; i < 6; i++) await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var frame = _scene.Renderer(0).GetViewport().GetTexture().GetImage();
            Require(frame.SavePng(Path.Combine(output, name + ".png")) == Error.Ok, "Saving " + name);
            int width = frame.GetWidth(), height = frame.GetHeight();
            if (view.Mode == CameraMode.Surface)
            {
                double mean = Enumerable.Range(1, 19).Average(i => frame.GetPixel(width * i / 20, height * 4 / 5).Luminance);
                Require(mean > .08, $"The ground under the day sky must be lit, got {mean:F4}.");
                return;
            }
            // Look for isolated dark quads on the June polar meridian, clear of the terminator.
            int dots = 0;
            for (int y = 8; y < height / 8; y++)
            {
                int x = (int)Math.Round(width * .5 - y * Math.Tan(.31));
                int row = height / 2 + y;
                var middle = Enumerable.Range(x - 2, 5).Min(i => frame.GetPixel(i, row).Luminance);
                var sides = Math.Min(frame.GetPixel(x - 4, row).Luminance, frame.GetPixel(x + 4, row).Luminance);
                if (middle < sides - .085f) dots++;
            }
            GD.Print($"Polar meridian outliers: {dots}.");
            Require(dots <= 3, "The date line must not leave a dotted stripe across the pole.");
        }
    }

    private async Task CaptureGallery(string output, string name)
    {
        for (int i = 0; i < 4; i++) await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var image = GetViewport().GetTexture().GetImage();
        Require(image.SavePng(Path.Combine(output, name + ".png")) == Error.Ok, "Saving gallery evidence.");
    }
}
