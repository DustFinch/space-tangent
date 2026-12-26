// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Time;

namespace SpaceTangent.Godot.Tests;

public partial class WorkspaceInputSmoke
{
    private async Task ExerciseHalleyJourney(string directory)
    {
        string output = System.Environment.GetEnvironmentVariable("SPACETANGENT_JOURNEY_CAPTURE") ?? directory;
        Directory.CreateDirectory(output);
        string path = Path.Combine(directory, "halley-workspace.stscene");
        var left = new ObserverView(TimeConversion.FromUtc(new(HalleyExperience.ApparitionDate), TimeScale.Tdb), CameraMode.Solar, SolarSystemSample.EarthId, false);
        var right = new ObserverView(JulianInstant.FromJulianDate(2455754.35, TimeScale.Tdb), CameraMode.Satellites, Jason, false);
        ScenarioFile.Save(path, new([left, right], false, 0, 0, DeltaTModel.MorrisonStephenson2004));
        Require(_scene.LoadScenario(path), "Halley and independent Jason-1 must open.");
        var other = Session[1];
        await Click(Find<Button>("JourneysTab"));
        var dateField = Find<LineEdit>("JourneyDate");
        dateField.GrabFocus();
        dateField.CaretColumn = dateField.Text.Length;
        await KeyPress(Key.Space, ' ');
        Require(dateField.Text.EndsWith(' ') && !Session[0].Playing, "Space must type in an editor without starting time.");
        await FillField("JourneyDate", "1986-04-08");
        dateField.ReleaseFocus();
        await KeyPress(Key.Space);
        Require(Session[0].Playing && Session[1] == other, "Space without a presentation controls ordinary time.");
        await KeyPress(Key.Space);
        Require(!Session[0].Playing && Session[1] == other, "Space must pause the ordinary clock again.");
        await Click(Find<Button>("StartJourney"));
        var chapters = Find<VBoxContainer>("JourneyChapters");
        await Until(() => chapters.GetChildCount() == 4 || Find<Label>("JourneySummary").Text.Contains(UI.WorkspaceText.Choose("unavailable:", "недоступно:"), StringComparison.Ordinal), "Preparing real Halley night", 45);
        Require(chapters.GetChildCount() == 4, Find<Label>("JourneySummary").Text);
        var best = Find<Button>("JourneyChapter_best-view");
        best.GrabFocus();
        await KeyPress(Key.Space, ' ');
        Require(Find<Button>("PauseJourney").Disabled && !Session[0].Playing && Session[1] == other,
            "Space on a chapter button must activate the button without advancing physical time.");
        best.ReleaseFocus();
        _scene.MeasurePausedControls();
        var caption = Find<Label>("JourneyCaption");
        var original = (Session[0].Epoch, caption.Text);
        _scene.Seek(0, original.Epoch.AddSeconds(60));
        Require(caption.Text.Contains(UI.WorkspaceText.Choose("View time changed", "Время вида изменилось"), StringComparison.Ordinal),
            "Manual time changes must invalidate the paused chapter readout.");
        await Click(best);
        Require(Session[0].Epoch == original.Epoch && caption.Text == original.Text,
            "Replaying the chapter must restore its time and caption.");
        Require(Session[0].Mode == CameraMode.Surface && Session[0].Selection is { } selected &&
            selected.Value.Contains("halley", StringComparison.OrdinalIgnoreCase) &&
            Session[0].ObserverCamera.Site == HalleyExperience.SidingSpring && Session[1] == other,
            "The imported comet must be tracked from the chosen ground site without changing Jason-1.");
        using var cometFrame = await Capture("halley-ground.png");
        using (var frame = _scene.GetViewport().GetTexture().GetImage()) frame.SavePng(Path.Combine(output, "halley-workspace.png"));
        var sky = Session[0].Sky;
        Session.SetSkyLayers(0, sky with { HideCometTails = true });
        _scene.SetMode(0, CameraMode.Surface);
        using var noTail = await Capture("halley-no-tail.png");
        double difference = Difference(cometFrame, noTail, excludeCentre: true);
        Require(difference > .00002, $"The ground GPU frame must contain an extended tail, not just a label or coma: {difference:F6}.");
        GD.Print($"Halley ground GPU: extended tail difference {difference:F6}.");
        Session.SetSkyLayers(0, sky);
        await Click(Find<Button>("PlayJourney"));
        var progress = Find<HSlider>("JourneyProgress");
        Session.SetSkyLayers(0, Session[0].Sky with { HideCometTails = true });
        double start = progress.Value;
        await Until(() => progress.Value > start + .15, "Running shared journey transport");
        Require(Session[0].Sky.HideCometTails, "New frames must respect a manually hidden comet tail.");
        Session.SetSkyLayers(0, Session[0].Sky with { HideCometTails = false });
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
        await KeyPress(Key.Space);
        double frozen = progress.Value;
        await ToSignal(Tree.CreateTimer(.15), SceneTreeTimer.SignalName.Timeout);
        Require(Find<Button>("PauseJourney").Disabled && progress.Value == frozen &&
            !Session[0].Playing && Session[1] == other, "Space pauses the journey, not the physical clock.");
        await KeyPress(Key.Space);
        await Until(() => progress.Value > frozen, "Space must resume the journey from the paused frame");
        await Click(Find<Button>("PauseJourney"));
        var paused = Session[0].Epoch;
        await ToSignal(Tree.CreateTimer(.15), SceneTreeTimer.SignalName.Timeout);
        Require(Session[0].Epoch == paused && Session[1] == other, "Pause must preserve both independent clocks.");
        await Click(Find<Button>("PlayJourney"));
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
        await KeyPress(Key.Tab);
        paused = Session[0].Epoch;
        await ToSignal(Tree.CreateTimer(.15), SceneTreeTimer.SignalName.Timeout);
        Require(Session[0].Epoch == paused && Session[1] == other && Find<Button>("PlayJourney").Disabled,
            "Switching views must stop the bound journey without moving the newly active observer.");
        await KeyPress(Key.Tab);
        await Click(Find<Button>("RestartJourney"));
        Require(progress.Value < 5, "Restart must return to the opening chapter.");
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
        await KeyPress(Key.Escape);
        paused = Session[0].Epoch;
        await ToSignal(Tree.CreateTimer(.15), SceneTreeTimer.SignalName.Timeout);
        Require(Session[0].Epoch == paused && Find<Button>("PauseJourney").Disabled, "Escape must stop presentation playback.");
        await Click(Find<Button>("JourneysTab"));
        await Click(Find<Button>("JourneyChapter_best-view"));
        await Click(Find<Button>("TimeTab"));
        await Click(Find<CheckButton>("SyncViewTime"));
        await Click(Find<Button>("JourneysTab"));
        await Click(Find<Button>("JourneyChapter_tracking"));
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
        double tracking = progress.Value;
        await KeyPress(Key.Space);
        await Until(() => progress.Value > tracking, "Playing a chapter with linked clocks");
        await KeyPress(Key.Space);
        var linked = Session[0].Epoch;
        await ToSignal(Tree.CreateTimer(.15), SceneTreeTimer.SignalName.Timeout);
        Require(!Session[0].Playing && !Session[1].Playing && Session[0].Epoch == linked &&
            Session[1].Epoch == linked, "Space must freeze linked clocks at the same guided epoch.");
        Require(Session.Synchronized && Session[0].Epoch == Session[1].Epoch &&
            Session[1].ObserverCamera == other.ObserverCamera && Session[1].Selection == other.Selection &&
            Session[1].Navigation == other.Navigation && Session[1].Mode == other.Mode &&
            Session.DeltaT == DeltaTModel.MorrisonStephenson2004,
            "Synchronized journey chapters must share only time and retain the other camera and Delta-T.");
        await Click(Find<Button>("TimeTab")); await Click(Find<CheckButton>("SyncViewTime"));
        Session.Seek(1, other.Epoch);
        // The standard clock switch can normalize nullable rate/light-time bookkeeping.
        // Keep the post-switch state as the exact baseline for subsequent camera operations.
        other = Session[1];
        await Click(Find<Button>("JourneysTab")); await Click(Find<Button>("JourneyChapter_best-view"));
        await Click(Find<Button>("JourneySpace"));
        Require(Session[0].Navigation is { Tracking: true } && Session[0].Mode != CameraMode.Surface && Session[1] == other,
            "Space comparison must use a real perspective camera in this view only.");
        using var space = await Capture("halley-space.png");
        var firstPose = Session[0];
        await Click(Find<Button>("JourneySpace"));
        using var side = await Capture("halley-oblique.png");
        Require(Session[0].Navigation != firstPose.Navigation && Session[0].Epoch == firstPose.Epoch &&
            Find<Label>("JourneyCaption").Text.Contains(UI.WorkspaceText.T("Journeys.TailKey")),
            "The second tail camera must explain both ribbons at the same epoch.");
        await Click(Find<Button>("JourneySpace"));
        Require(Session[0].Mode == CameraMode.Surface && Session[0].Epoch == firstPose.Epoch && Session[1] == other,
            "The third angle press must return to the observing site.");
        await Click(Find<Button>("JourneyChapter_best-view"));
        var expected = Session.CaptureScenario(0);
        Require(Session[0].Sky.HideClouds && !expected.Views[0].Sky.HideClouds,
            "The comet journey must not save its temporary clear-sky layer.");
        ScenarioFile.Save(path, expected);
        await Click(Find<Button>("AddOnsTab")); await Click(Find<Button>("ReloadAddOns"));
        await Until(() => Find<Label>("WorkspaceStatus").Text.StartsWith(UI.WorkspaceText.Choose("Add-ons reloaded.", "Дополнения перечитаны."), StringComparison.Ordinal), "Reloading at Halley", 30);
        RequireScenario(expected, Session.CaptureScenario(0), "Halley reload with independent cameras, clocks and Delta-T");
        await Click(Find<Button>("JourneysTab"));
        Require(Find<Button>("PlayJourney").Disabled, "Reload must invalidate the old journey generation.");
        Require(_scene.LoadScenario(path), "The saved Halley camera must reopen.");
        RequireScenario(expected, Session.CaptureScenario(0), "Halley scene round trip");
        await FillField("JourneyDate", "invalid");
        await Click(Find<Button>("StartJourney"));
        Require(Find<Button>("PlayJourney").Disabled && Session[1] == other, "Invalid dates must not start stale journeys.");
        GD.Print("UI: original Halley, ground tail, chapters, pause/restart/Escape, perspective comparison and reload/scene cameras/Delta-T passed.");

        async Task<Image> Capture(string filename)
        {
            for (int i = 0; i < 4; i++) await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var image = _scene.Renderer(0).GetViewport().GetTexture().GetImage();
            Require(image.SavePng(Path.Combine(output, filename)) == Error.Ok, "The journey GPU capture must save.");
            return image;
        }
        static double Difference(Image first, Image second, bool excludeCentre)
        {
            double total = 0; int count = 0;
            for (int y = 0; y < first.GetHeight(); y += 2) for (int x = 0; x < first.GetWidth(); x += 2)
            {
                double dx = (x - first.GetWidth() * .5) / first.GetHeight(), dy = (y - first.GetHeight() * .5) / first.GetHeight();
                if (excludeCentre && dx * dx + dy * dy < .0025) continue;
                var a = first.GetPixel(x, y); var b = second.GetPixel(x, y);
                total += Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B); count++;
            }
            return total / (count * 3);
        }
    }
}
