// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Core.Ephemerides;

namespace SpaceTangent.Godot.Tests;

public partial class WorkspaceInputSmoke
{
    private async Task ExerciseGallery(string directory)
    {
        string output = System.Environment.GetEnvironmentVariable("SPACETANGENT_JOURNEY_CAPTURE") ?? directory;
        Directory.CreateDirectory(output);
        Require(Session[0].Selection == SolarSystemSample.EarthId && _scene.Renderer(0).NavigationCameraCurrent,
            "The gallery must not replace the first perspective view of Earth.");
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
            await Click(Find<Button>("ShowJourneys"));
            await CaptureGallery(output, "gallery-" + label);
            var active = Find<PanelContainer>("JourneyGallery");
            Require(active.IsVisibleInTree() && Find<Button>("WatchEclipse").HasFocus(),
                $"The first gallery choice must be keyboard accessible at {label}. Visible={active.Visible}, focus={GetViewport().GuiGetFocusOwner()?.Name}");
            var bounds = active.GetGlobalRect();
            foreach (JourneyId id in Enum.GetValues<JourneyId>())
            {
                var card = Find<Button>("Watch" + id);
                Require(card.IsVisibleInTree() && bounds.Encloses(card.GetGlobalRect()) &&
                    Find<TextureRect>("Preview" + id).Texture is not null && Find<Label>("Availability" + id).Text.Length > 0,
                    $"Missing or clipped {id} preview at {label}.");
            }
            await KeyPress(Key.Tab);
            Require(Find<Button>("WatchHalley").HasFocus(), "Tab must move between cards.");
            await KeyPress(Key.Escape);
            Require(!active.Visible && Find<Button>("ShowJourneys").HasFocus(), "Escape must return to the opener.");
            RequireScenario(original, Session.CaptureScenario(0), "Browsing the gallery");
        }
        var source = Session.CaptureScenario(0);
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
        await Click(Find<Button>("WatchEclipse"));
        await Until(() => player.Visible && slider.Value > 0, "Opening Dallas for comparison", 45);
        slider.Value = 60;
        await Click(Find<Button>("PlayerAngle"));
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
            await Click(Find<Button>("Watch" + offer.Id));
            await Until(() => player.Visible && slider.Value > 0, "Opening " + offer.Id, 45);
            await Click(Find<Button>("PlayerToggle"));
            slider.Value = offer.Seconds * .5;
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
    }

    private async Task CaptureGallery(string output, string name)
    {
        for (int i = 0; i < 4; i++) await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var image = GetViewport().GetTexture().GetImage();
        Require(image.SavePng(Path.Combine(output, name + ".png")) == Error.Ok, "Saving gallery evidence.");
    }
}
