// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Time;
using SpaceTangent.Godot.Simulation;

namespace SpaceTangent.Godot.Tests;

public partial class WorkspaceInputSmoke
{
    private async Task ExerciseSolarEvolution(string directory)
    {
        string output = System.Environment.GetEnvironmentVariable("SPACETANGENT_JOURNEY_CAPTURE") ?? directory;
        Directory.CreateDirectory(output);
        string path = Path.Combine(directory, "before-evolution.stscene");
        var epoch = JulianInstant.FromJulianDate(2455754.35, TimeScale.Tdb);
        ScenarioFile.Save(path, new([
            new(epoch, CameraMode.Satellites, Jason, false),
            new(SurfaceProjection.FullMoonEpoch, CameraMode.Solar, SolarSystemSample.MoonId, false)], false, 0, 0, DeltaTModel.MorrisonStephenson2004));
        Require(_scene.LoadScenario(path), "The scientific workspace must open before illustrative evolution.");
        var moonSample = Session.World.Ephemeris.Sample(SurfaceProjection.FullMoonEpoch);
        var towardEarth = (moonSample.Earth - moonSample.Moon).PositionKilometers;
        var forward = towardEarth / -towardEarth.Length;
        var up = new Vector3d(0, 0, 1) - forward * Vector3d.Dot(new(0, 0, 1), forward); up /= up.Length;
        Session.OpenJourneyCamera(1, SurfaceProjection.FullMoonEpoch,
            new(moonSample.Moon.PositionKilometers, towardEarth.Length, 0, 0, SolarSystemSample.MoonId, true)
            { Placement = new(towardEarth * ((towardEarth.Length - 30_000) / towardEarth.Length), forward, up) }, 2);
        var before = Session.CaptureScenario(0); var renderer = _scene.Renderer(0);
        var model = new SolarEvolutionExperience();
        await Click(Find<Button>("JourneysTab"));
        var picker = Find<OptionButton>("JourneyChoice"); await Click(picker); await ChooseMenuItem(picker.GetPopup(), 3);
        await Click(Find<Button>("StartJourney")); await Click(Find<Button>("PauseJourney"));
        Require(renderer.EvolutionVisible, "The separate illustrative render world must be visible.");
        await Click(Find<Button>("JourneyChapter_ev-present"));
        using (var original = await Capture("original-angle.png"))
        {
            await DragEvolution(0, MouseButton.Left);
            using var turned = await Capture("rotated-angle.png");
            Require(Changed(original, turned) > .001, "Dragging must rotate the illustrated orbits while paused.");
            await Click(Find<Button>("JourneyChapter_ev-three"));
            await Click(Find<Button>("JourneyChapter_ev-present"));
            using var restored = await Capture("rotated-after-seek.png");
            Require(Changed(turned, restored) < .0005, "Seeking back must preserve the viewing angle.");
            var canvas = Find<Control>("ViewCanvas0");
            await Click(canvas, MouseButton.WheelUp);
            using var magnified = await Capture("magnified.png");
            Require(Changed(turned, magnified) > .0005, "The wheel must zoom the illustration.");
            var center = canvas.GetGlobalTransformWithCanvas() * (canvas.Size / 2);
            using var reset = MouseButtonAt(center, true);
            reset.DoubleClick = true;
            Tree.Root.PushInput(reset, inLocalCoords: true);
            using var release = MouseButtonAt(center, false);
            Tree.Root.PushInput(release, inLocalCoords: true);
            using var initial = await Capture("reset-angle.png");
            Require(Changed(original, initial) < .0005, "Double click must restore the original presentation camera.");
            RequireScenario(before, Session.CaptureScenario(0), "Manipulating the illustration");
        }
        var frames = new Dictionary<string, Image>();
        try
        {
            foreach (var chapter in model.Timeline.Chapters)
            {
                await Click(Find<Button>("JourneyChapter_" + chapter.Id));
                RequireScenario(before, Session.CaptureScenario(0), "A future age must not alter either scientific camera, clock or Delta-T");
                Require(renderer.EvolutionVisible, "Every evolution chapter must render.");
                frames.Add(chapter.Id, await Capture(chapter.Id + ".png"));
            }
            var seek = Find<HSlider>("JourneyProgress");
            seek.Value = 152;
            using var shell = await Capture("envelope.png");
            seek.Value = 180;
            seek.Value = 152;
            using var again = await Capture("envelope-replay.png");
            Require(Changed(again, shell) < .0005 && Changed(shell, frames["ev-end"]) > .006,
                "The fading envelope must reproduce on seek and clear around the cooling remnant.");
            foreach (float k in new[] { 5000f, 5772f, 10000f })
            {
                var a = Simulation.SolarEvolutionPresentation.DisplayColor(k - 1);
                var b = Simulation.SolarEvolutionPresentation.DisplayColor(k + 1);
                Require(Math.Abs(a.G-b.G) + Math.Abs(a.B-b.B) < .004, "Temperature should change continuously.");
            }
            double giant = Changed(frames["ev-present"], frames["ev-peak"]);
            double dwarf = Changed(frames["ev-peak"], frames["ev-dwarf"]);
            Require(giant > .01 && dwarf > .01, $"The actual giant growth and remnant must change the GPU scene: {giant:F5}/{dwarf:F5}.");
            GD.Print($"Solar evolution GPU: giant difference {giant:F5}, remnant difference {dwarf:F5}.");
        }
        finally { foreach (var frame in frames.Values) frame.Dispose(); }
        var view = Find<OptionButton>("EvolutionView"); await Click(view); await ChooseMenuItem(view.GetPopup(), 2);
        await Click(Find<Button>("JourneyChapter_ev-present"));
        using var presentMoon = await Capture("moon-present.png");
        await Click(Find<Button>("JourneyChapter_ev-three"));
        // Hold the illustrative orbital phase to isolate the age-dependent separation in the image comparison.
        renderer.SetEvolution(model.At(50), EvolutionView.EarthMoon, 0);
        using var futureMoon = await Capture("moon-future-same-phase.png");
        double moon = Changed(presentMoon, futureMoon);
        Require(moon > .0005, $"The changed Moon separation must move rendered geometry at a fixed phase, {moon:F6}.");
        GD.Print($"Solar evolution GPU: age-dependent Moon separation difference {moon:F6}.");
        await Click(view); await ChooseMenuItem(view.GetPopup(), 1);
        await Click(Find<Button>("JourneyChapter_ev-dwarf"));
        using (var whole = await Capture("outer-orbits.png")) { }
        await Click(Find<Button>("JourneySpace"));
        Require(!renderer.EvolutionVisible && Find<VBoxContainer>("JourneyChapters").GetChildCount() == 0,
            "Return must close the illustration and discard its timeline.");
        RequireScenario(before, Session.CaptureScenario(0), "Return to the original scientific workspace");
        await Click(Find<Button>("StartJourney")); await Click(Find<Button>("PauseJourney"));
        await Click(Find<Button>("JourneyChapter_ev-giant"));
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus(); await KeyPress(Key.Tab);
        Require(!Find<HSlider>("JourneyProgress").Editable && Session[1] == before.Views[1], "The presentation must not bind itself to the other observer.");
        await KeyPress(Key.Tab); await Click(Find<Button>("PlayJourney"));
        var slider = Find<HSlider>("JourneyProgress"); double seconds = slider.Value;
        await Until(() => slider.Value > seconds + .2, "Playing illustrative evolution without advancing physical time");
        double moving = slider.Value;
        await DragEvolution(0, MouseButton.Right);
        await Until(() => slider.Value > moving + .2, "Rotating without pausing illustrative time");
        RequireScenario(before, Session.CaptureScenario(0), "Rotating a running illustration");
        await KeyPress(Key.Escape);
        Require(!Find<Button>("PlayJourney").Disabled, "Escape must pause the prepared presentation.");
        RequireScenario(before, Session.CaptureScenario(0), "Playback and Escape retain both scientific observers");
        using (var workspace = _scene.GetViewport().GetTexture().GetImage()) workspace.SavePng(Path.Combine(output, "evolution-workspace.png"));
        await Click(Find<Button>("AddOnsTab")); await Click(Find<Button>("ReloadAddOns"));
        await Until(() => Find<Label>("WorkspaceStatus").Text.StartsWith(UI.WorkspaceText.Choose("Add-ons reloaded.", "Дополнения перечитаны."), StringComparison.Ordinal), "Reloading during illustrative evolution", 45);
        Require(!_scene.Renderer(0).EvolutionVisible, "Reload must retire the transient illustrative world.");
        RequireScenario(before, Session.CaptureScenario(0), "Reload returns to the saved scientific cameras, epochs and Delta-T");
        using (var restored = await Capture("scientific-restored.png")) { }
        await Click(Find<Button>("JourneysTab")); await Click(Find<Button>("StartJourney")); await Click(Find<Button>("PauseJourney"));
        await Click(Find<Button>("SearchTab"));
        await FillField("ObjectQuery", "Earth"); await Click(Result(SolarSystemSample.EarthId));
        Require(!renderer.EvolutionVisible && Session[1] == before.Views[1], "Manual target selection must uncover the ordinary view without changing the other camera.");
        await Click(Find<Button>("JourneysTab")); await Click(Find<Button>("StopJourney"));
        Require(!renderer.EvolutionVisible, "Stop must also retire an interrupted illustration.");
        await Click(Find<Button>("TimeTab"));
        var startEpoch = Session[0].Epoch;
        await Click(Find<Button>("TimeRate1000000"));
        await Until(() => Session[0].Epoch.CompareTo(startEpoch) > 0, "Advancing physical ephemeris time");
        Require(Session.CurrentPlaybackRate(0) == 1_000_000 && !renderer.EvolutionVisible &&
            Session[1] == before.Views[1], "Fast forward must stay in the physical observer without starting evolution.");
        await Click(Find<Button>("TimeRate1"));
        Require(Session.CurrentPlaybackRate(0) == 1, "Restore real time.");
        GD.Print("UI: illustrative Solar evolution, all chapters, actual giant/remnant and lunar geometry, three views, transport, bound observer, unchanged scientific epochs/cameras/Delta-T and reload passed.");

        async Task<Image> Capture(string filename)
        {
            for (int i = 0; i < 6; i++) await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var image = renderer.GetViewport().GetTexture().GetImage();
            Require(image.SavePng(Path.Combine(output, filename)) == Error.Ok, "The evolution capture must save."); return image;
        }
        static double Changed(Image a, Image b)
        {
            double sum = 0; int count = 0;
            // Exclude the text legend: accept geometry, not only changed captions.
            for (int y = a.GetHeight() / 3; y < a.GetHeight(); y += 2) for (int x = 0; x < a.GetWidth(); x += 2)
            { sum += Math.Abs(a.GetPixel(x, y).Luminance - b.GetPixel(x, y).Luminance); count++; }
            return sum / count;
        }
    }

    private async Task DragEvolution(int index, MouseButton button)
    {
        var canvas = Find<Control>("ViewCanvas" + index);
        var start = canvas.GetGlobalTransformWithCanvas() * (canvas.Size * .45f);
        var end = canvas.GetGlobalTransformWithCanvas() * (canvas.Size * new Vector2(.64f, .31f));
        using var down = MouseButtonAt(start, true, button);
        using var drag = new InputEventMouseMotion { Position = end, GlobalPosition = end, Relative = end - start,
            ButtonMask = down.ButtonMask };
        using var up = MouseButtonAt(end, false, button);
        Tree.Root.PushInput(down, inLocalCoords: true);
        Tree.Root.PushInput(drag, inLocalCoords: true);
        Tree.Root.PushInput(up, inLocalCoords: true);
        await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
    }
}
