// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Time;

namespace SpaceTangent.Godot.Tests;

public partial class WorkspaceInputSmoke
{
    private async Task ExerciseNewHorizonsJourney(string directory)
    {
        string output = System.Environment.GetEnvironmentVariable("SPACETANGENT_JOURNEY_CAPTURE") ?? directory;
        Directory.CreateDirectory(output);
        var story = NewHorizonsExperience.Create(Session.World);
        string path = Path.Combine(directory, "mission-workspace.stscene");
        var left = new ObserverView(story.Timeline.At(0).Epoch!.Value, CameraMode.Solar, SolarSystemSample.EarthId, false);
        var right = new ObserverView(JulianInstant.FromJulianDate(2455754.35, TimeScale.Tdb), CameraMode.Satellites, Jason, false);
        ScenarioFile.Save(path, new([left, right], false, 0, 0, DeltaTModel.MorrisonStephenson2004));
        Require(_scene.LoadScenario(path), "The mission workspace must open with independent Jason-1.");
        var other = Session[1]; var groundCamera = Session[0].ObserverCamera;
        await Click(Find<Button>("JourneysTab"));
        var choice = Find<OptionButton>("JourneyChoice");
        await Click(choice); await ChooseMenuItem(choice.GetPopup(), 1);
        Require(!Find<LineEdit>("JourneyDate").Visible && !Find<OptionButton>("JourneySite").Visible,
            "Mission playback must not ask for an unrelated Earth observing date or site.");
        await Click(Find<Button>("StartJourney"));
        await Click(Find<Button>("StopJourney"));
        await ToSignal(Tree.CreateTimer(.3), SceneTreeTimer.SignalName.Timeout);
        Require(Find<VBoxContainer>("JourneyChapters").GetChildCount() == 0 && Find<Button>("PlayJourney").Disabled && Session[1] == other,
            "Stop must cancel preparation or retire its result without publishing stale chapters.");
        await Click(Find<Button>("StartJourney"));
        await Until(() => Find<VBoxContainer>("JourneyChapters").GetChildCount() == story.Timeline.Chapters.Count,
            "Preparing reconstructed mission", 45);
        await Click(Find<Button>("PauseJourney"));
        var progress = Find<HSlider>("JourneyProgress");
        Require(progress.MaxValue == 900, "The mission presentation must last fifteen minutes.");
        foreach (var chapter in story.Timeline.Chapters)
        {
            await Click(Find<Button>("JourneyChapter_" + chapter.Id));
            var expected = story.ViewAt(Session.World, chapter.Seconds);
            Require(Session[0].Epoch == expected.Epoch && Session[0].Navigation == expected.Camera &&
                Session[0].Selection == story.Spacecraft && Session[0].Mode == CameraMode.Solar &&
                Session[0].ObserverCamera == groundCamera && Session[1] == other,
                "Each chapter must use the real spacecraft pose without changing the remembered ground site or independent observer.");
            if (chapter.Id is "nh-departure" or "nh-jupiter" or "nh-pluto")
            {
                using var image = await Capture(chapter.Id + ".png");
                double centre = CentralLight(image);
                Require(centre > .005, $"The encounter frame must contain the rendered physical globe: {chapter.Id}, {centre:F5}.");
                if (chapter.Id == "nh-departure")
                {
                    // Capture the gallery frame without the optional cloud map.
                    var sky = Session[0].Sky;
                    Session.SetSkyLayers(0, sky with { HideClouds = true });
                    _scene.Seek(0, expected.Epoch);
                    using var clear = await Capture("nh-departure-clear.png");
                    Require(CentralLight(clear) > .005 && Session[0].Navigation == expected.Camera,
                        "A cloud-free departure must retain the globe and mission framing.");
                    Session.SetSkyLayers(0, sky);
                }
                GD.Print($"New Horizons GPU: {chapter.Id}, distance {expected.DistanceKilometers:F1} km, FOV {expected.FieldOfViewDegrees:F2}, central light {centre:F5}.");
            }
        }
        await Click(Find<Button>("JourneyChapter_nh-pluto"));
        using (var frame = _scene.GetViewport().GetTexture().GetImage()) frame.SavePng(Path.Combine(output, "new-horizons-workspace.png"));
        await Click(Find<Button>("PlayJourney"));
        double start = progress.Value;
        await Until(() => progress.Value > start + .15, "Playing mission seconds");
        await Click(Find<Button>("PauseJourney"));
        var paused = Session[0].Epoch;
        await ToSignal(Tree.CreateTimer(.15), SceneTreeTimer.SignalName.Timeout);
        Require(Session[0].Epoch == paused && Session[1] == other, "Mission pause must freeze physical time too.");
        await Click(Find<Button>("PlayJourney"));
        Session.SelectObject(0, SolarSystemSample.EarthId);
        await ToSignal(Tree.CreateTimer(.15), SceneTreeTimer.SignalName.Timeout);
        Require(Session[0].Selection == SolarSystemSample.EarthId && Find<Button>("PauseJourney").Disabled,
            "Manual target selection must stop the guided camera rather than being overwritten next frame.");
        await Click(Find<Button>("PlayJourney"));
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus(); await KeyPress(Key.Tab);
        paused = Session[0].Epoch;
        await ToSignal(Tree.CreateTimer(.15), SceneTreeTimer.SignalName.Timeout);
        Require(Session[0].Epoch == paused && Session[1] == other && Find<Button>("PlayJourney").Disabled,
            "A running mission must stop when the active observer changes.");
        await KeyPress(Key.Tab);
        await Click(Find<Button>("RestartJourney"));
        Require(progress.Value < 5, "Restart must return to the Earth departure.");
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus(); await KeyPress(Key.Escape);
        paused = Session[0].Epoch;
        await ToSignal(Tree.CreateTimer(.15), SceneTreeTimer.SignalName.Timeout);
        Require(Session[0].Epoch == paused && Find<Button>("PauseJourney").Disabled, "Escape must stop mission playback.");
        await Click(Find<Button>("JourneysTab")); await Click(Find<Button>("JourneyChapter_nh-pluto"));
        await Click(Find<Button>("JourneySpace"));
        Require(Session[0].Navigation is { RangeKilometers: > 5e9 } && Session[1] == other, "Overview must open a wide physical camera in this view only.");
        using var overview = await Capture("mission-overview.png");
        Require(_scene.Renderer(0).JourneyOverviewPathCount == 9 && _scene.Renderer(1).JourneyOverviewPathCount == 0,
            "The physical mission path and eight planetary paths must belong to this observer only.");
        bool refused = false;
        try { _scene.Renderer(0).SetJourneyOverview(Enumerable.Repeat(story.OverviewPaths[0], 17).ToArray()); }
        catch (ArgumentOutOfRangeException) { refused = true; }
        Require(refused && _scene.Renderer(0).JourneyOverviewPathCount == 9, "An oversized path request must preserve the existing bounded overview.");
        _scene.Renderer(0).SetJourneyOverview(null);
        using var noPaths = await Capture("mission-overview-no-paths.png");
        int changed = 0;
        for (int y = 0; y < overview.GetHeight(); y += 2) for (int x = 0; x < overview.GetWidth(); x += 2)
            if (Math.Abs(overview.GetPixel(x, y).Luminance - noPaths.GetPixel(x, y).Luminance) > .02) changed++;
        Require(changed > 300, $"The overview must actually draw the physical paths: {changed} changed samples.");
        GD.Print($"New Horizons overview GPU: nine real paths, {changed} changed samples.");
        await Click(Find<Button>("JourneyChapter_nh-pluto"));
        Require(_scene.Renderer(0).JourneyOverviewPathCount == 0, "Returning onboard must retire the overview overlay.");
        var saved = Session.CaptureScenario(0); ScenarioFile.Save(path, saved);
        await Click(Find<Button>("AddOnsTab")); await Click(Find<Button>("ReloadAddOns"));
        await Until(() => Find<Label>("WorkspaceStatus").Text.StartsWith(UI.WorkspaceText.Choose("Add-ons reloaded.", "Дополнения перечитаны."), StringComparison.Ordinal), "Reloading at Pluto", 40);
        RequireScenario(saved, Session.CaptureScenario(0), "Reload during reconstructed mission with independent cameras and Delta-T");
        await Click(Find<Button>("JourneysTab"));
        Require(Find<Button>("PlayJourney").Disabled, "Reload must retire the old mission playback.");
        Require(_scene.LoadScenario(path), "The onboard camera must reopen from the saved scenario.");
        RequireScenario(saved, Session.CaptureScenario(0), "Mission camera and Delta-T scenario round trip");
        await Click(Find<CheckButton>("ShortMission"));
        await Click(Find<Button>("StartJourney"));
        await Until(() => progress.MaxValue == 90 && !Find<Button>("PauseJourney").Disabled, "Preparing the short mission", 45);
        progress.Value = 45;
        var midway = story.ViewAt(Session.World, 450);
        Require(Session[0].Navigation == midway.Camera && Session[0].Epoch == midway.Epoch &&
            Find<Label>("JourneyCaption").Text.Contains("T−"), "Short mission midpoint must retain Pluto telemetry.");
        await Click(Find<Button>("JourneySpace"));
        using (await Capture("midpoint-overview.png")) { }
        await Click(Find<Button>("JourneySpace"));
        Require(Session[0].Navigation == midway.Camera && Session[1] == other, "Second angle press returns onboard.");
        await Click(choice); await ChooseMenuItem(choice.GetPopup(), 0);
        await Click(Find<Button>("StartJourney"));
        await Until(() => Find<VBoxContainer>("JourneyChapters").GetChildCount() == 4, "Switching back to Halley", 45);
        await Click(Find<Button>("PauseJourney"));
        Require(progress.MaxValue == 120 && Session[0].Mode == CameraMode.Surface && Session[1] == other,
            "The shared picker must restore the ground journey and its shorter presentation clock.");
        var stopped = Session[0] with { Sky = saved.Views[0].Sky };
        Require(Session[0].Sky.HideClouds, "Halley must temporarily clear the weather after the mission.");
        await Click(Find<Button>("StopJourney"));
        Require(Session[0] == stopped && Session[1] == other && Find<VBoxContainer>("JourneyChapters").GetChildCount() == 0 &&
            Find<Button>("PlayJourney").Disabled, "Stop must retire the prepared journey while retaining the current cameras and clocks.");
        GD.Print("UI: New Horizons original SPKs, all chapters, physical encounter frames, pause/restart/Escape, bound observer, overview, reload/scene cameras and Delta-T passed.");

        async Task<Image> Capture(string filename)
        {
            for (int i = 0; i < 4; i++) await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var image = _scene.Renderer(0).GetViewport().GetTexture().GetImage();
            Require(image.SavePng(Path.Combine(output, filename)) == Error.Ok, "The mission GPU capture must save.");
            return image;
        }
        static double CentralLight(Image image)
        {
            double light = 0; int count = 0;
            int radius = Math.Max(4, image.GetHeight() / 12);
            for (int y = -radius; y <= radius; y += 2) for (int x = -radius; x <= radius; x += 2)
            {
                if (x*x + y*y > radius*radius) continue;
                light += image.GetPixel(image.GetWidth()/2+x, image.GetHeight()/2+y).Luminance; count++;
            }
            return light / count;
        }
    }
}
