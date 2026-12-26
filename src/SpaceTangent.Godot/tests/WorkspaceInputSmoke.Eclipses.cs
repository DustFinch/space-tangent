// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Time;

namespace SpaceTangent.Godot.Tests;

public partial class WorkspaceInputSmoke
{
    private async Task ExerciseSolarEclipseExperience(string directory)
    {
        string output = System.Environment.GetEnvironmentVariable("SPACETANGENT_ECLIPSE_CAPTURE") ?? directory;
        Directory.CreateDirectory(output);
        var date = SolarEclipseExperience.April2024;
        var left = new ObserverView(TimeConversion.FromUtc(new(date, 16), TimeScale.Tdb), CameraMode.Solar, SolarSystemSample.EarthId, false);
        var right = new ObserverView(JulianInstant.FromJulianDate(2455754.35, TimeScale.Tdb), CameraMode.Satellites, Jason, false);
        string path = Path.Combine(directory, "eclipse-workspace.stscene");
        ScenarioFile.Save(path, new([left, right], false, 0, 0, DeltaTModel.MorrisonStephenson2004));
        Require(_scene.LoadScenario(path), "The eclipse workspace and independent Jason-1 view must open.");
        var before = Session.CaptureScenario(0);
        var other = Session[1];
        await Click(Find<Button>("EclipsesTab"));
        await Click(Find<Button>("FindEclipse"));
        var contacts = Find<VBoxContainer>("EclipseContacts");
        await Until(() => contacts.GetChildCount() == 5, "Finding all Dallas contacts", 45);
        RequireScenario(before, Session.CaptureScenario(0), "Calculating without moving cameras or time");
        Require(Find<Label>("EclipseSummary").Text.Contains("100.0%", StringComparison.Ordinal), "Dallas must have a total eclipse.");
        var summary = Find<Label>("EclipseSummary");
        string calculated = summary.Text;
        var model = Session.DeltaT;
        _scene.SetDeltaT(DeltaTModel.EspenakMeeus2006);
        Require(Find<Button>("EclipseMaximum").Disabled && summary.Text != calculated,
            "The eclipse result must not apply under a different Delta-T model.");
        _scene.SetDeltaT(model);
        Require(!Find<Button>("EclipseMaximum").Disabled && summary.Text == calculated,
            "Returning to the original calculation must also restore its summary.");

        var story = SolarEclipseExperience.Find(Session.World.Ephemeris, date, SolarEclipseExperience.Dallas, Session.DeltaT)!;
        var slider = Find<HSlider>("EclipseProgress");
        await Click(Find<Button>("EclipseFirstContact"));
        slider.Value = 0;
        using var unocculted = await Capture("solar-before.png");
        foreach (var moment in story.Moments)
        {
            GD.Print($"Dallas {moment.Kind} at {TimeConversion.ToUtc(moment.Epoch)}.");
            await Click(Find<Button>("Eclipse" + moment.Kind));
            double error = Math.Abs((double)Session[0].Epoch.DifferenceNanoseconds(moment.Epoch) / JulianInstant.NanosecondsPerSecond);
            Require(error < .001 && Session[0].Mode == CameraMode.Surface && Session[0].Navigation is null &&
                Session[0].Selection == SolarSystemSample.SunId && Session[0].ObserverCamera.Site == SolarEclipseExperience.Dallas &&
                Session[0].ObserverCamera.MoonScale == 1 && Session[1] == other,
                "Each contact must point the active camera at the Sun without changing independent Jason-1.");
        }
        await Click(Find<Button>("EclipseMaximum"));
        using var totality = await Capture("solar-totality.png");
        double lit = Centre(unocculted), dark = Centre(totality);
        Require(lit > .5 && dark < lit * .4, $"The Moon must occult the rendered photosphere: {lit:F4}/{dark:F4}.");
        double corona = Ring(totality, .18), outerSky = Ring(totality, .3);
        Require(corona > outerSky * 1.15, $"A visible corona must surround totality: {corona:F4}/{outerSky:F4}.");
        using (var frame = _scene.GetViewport().GetTexture().GetImage()) frame.SavePng(Path.Combine(output, "solar-eclipse-workspace.png"));
        GD.Print($"Solar eclipse GPU: photosphere {lit:F4}, occulted {dark:F4}, corona {corona:F4}, outer sky {outerSky:F4}.");

        var peak = Session[0].Epoch;
        Session.SetEarthObserver(0, Session[0].ObserverCamera with { ElevationDegrees = 0 });
        Session.SetFieldOfView(0, 90);
        _scene.Seek(0, peak);
        using var twilight = await Capture("solar-horizon.png");
        var belt = twilight.GetPixel(twilight.GetWidth()/2, twilight.GetHeight()/2 - 4);
        Require(belt.R > belt.B && belt.R > .28, "Totality must leave a warm horizon.");
        Session.OpenJourneyCamera(0, peak, story.EarthCamera(Session.World.Ephemeris, peak), 36);
        _scene.Seek(0, peak);
        using var shadow = await Capture("solar-orbit.png");
        var earth = (ShaderMaterial)_scene.Renderer(0).EarthOrbitGlobe.MaterialOverride;
        Require(earth.GetShaderParameter("solar_eclipse_active").AsBool(), "Orbit needs the lunar shadow.");
        earth.SetShaderParameter("solar_eclipse_active", false);
        using var control = await Capture("solar-orbit-control.png");
        earth.SetShaderParameter("solar_eclipse_active", true);
        GD.Print($"Dallas shadow from orbit {Centre(shadow):F4}, control {Centre(control):F4}.");
        Require(Centre(shadow) < Centre(control) * .75, "The ground below the Moon must darken from orbit.");
        await Click(Find<Button>("EclipseMaximum"));
        slider.Value = 0;
        await Click(Find<Button>("PlayEclipse"));
        await Until(() => slider.Value > .15, "Advancing the eclipse tour");
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
        await KeyPress(Key.Space);
        var spacePaused = Session[0].Epoch;
        await ToSignal(Tree.CreateTimer(.15), SceneTreeTimer.SignalName.Timeout);
        Require(Find<Button>("PauseEclipse").Disabled && !Session[0].Playing &&
            Session[0].Epoch == spacePaused && Session[1] == other,
            "Space must pause the eclipse without starting a physical clock.");
        await KeyPress(Key.Space);
        await Until(() => Session[0].Epoch != spacePaused, "Resuming eclipse time with Space");
        Require(!Session[0].Playing && !Find<Button>("PauseEclipse").Disabled,
            "Space must resume guided eclipse playback.");
        await Click(Find<Button>("PauseEclipse"));
        var paused = Session[0].Epoch;
        await ToSignal(Tree.CreateTimer(.15), SceneTreeTimer.SignalName.Timeout);
        Require(Session[0].Epoch == paused && Session[1] == other, "Pause must stop the tour without moving the other view.");
        await Click(Find<Button>("PlayEclipse"));
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
        await KeyPress(Key.Escape);
        paused = Session[0].Epoch;
        await ToSignal(Tree.CreateTimer(.15), SceneTreeTimer.SignalName.Timeout);
        Require(Session[0].Epoch == paused && Find<Button>("PauseEclipse").Disabled,
            "Escape must stop guided playback too.");
        await Click(Find<Button>("EclipsesTab"));
        await Click(Find<Button>("EclipseMaximum"));
        var expected = Session.CaptureScenario(0);
        Require(Session[0].Sky.HideClouds && expected.Views[0].Sky == before.Views[0].Sky,
            "The eclipse clear-sky preview must not change weather in the saved workspace.");
        ScenarioFile.Save(path, expected);
        await Click(Find<Button>("AddOnsTab"));
        await Click(Find<Button>("ReloadAddOns"));
        await Until(() => Find<Label>("WorkspaceStatus").Text.StartsWith(UI.WorkspaceText.Choose("Add-ons reloaded.", "Дополнения перечитаны."), StringComparison.Ordinal), "Reloading at totality", 30);
        RequireScenario(expected, Session.CaptureScenario(0), "Reloading at totality with independent Jason-1");
        await Click(Find<Button>("EclipsesTab"));
        Require(Find<Button>("PlayEclipse").Disabled, "Results from the old data generation must be invalidated.");
        Require(_scene.LoadScenario(path), "The saved eclipse camera must reopen.");
        RequireScenario(expected, Session.CaptureScenario(0), "Reopening the eclipse with ΔT and physical disk sizes");

        var places = Find<OptionButton>("EclipseSite");
        await Click(places); await ChooseMenuItem(places.GetPopup(), 1);
        await Click(Find<Button>("FindEclipse"));
        await Until(() => contacts.GetChildCount() == 3, "Finding New York partial contacts", 45);
        Require(contacts.FindChild("EclipseCentralBegin", false, false) is null &&
            contacts.FindChild("EclipseCentralEnd", false, false) is null,
            "A partial eclipse must not offer a central phase.");
        await Click(Find<Button>("EclipseMaximum"));
        using var partial = await Capture("solar-partial.png");

        await FillField("EclipseDate", "2024-04-09");
        await Click(Find<Button>("FindEclipse"));
        await Until(() => !Find<Label>("EclipseSummary").Text.Contains("…", StringComparison.Ordinal), "Completing a no-eclipse date", 45);
        Require(contacts.GetChildCount() == 0 && Find<Button>("PlayEclipse").Disabled, "A day without an eclipse must not retain old contacts.");
        await FillField("EclipseDate", "not-a-date");
        await Click(Find<Button>("FindEclipse"));
        Require(Find<Button>("PlayEclipse").Disabled && Session[1] == other,
            "Invalid dates must not enable playback or change the independent observer.");
        GD.Print("UI: Dallas contacts, physical totality and corona, partial New York, pause, independent Jason-1, scene/reload ΔT and invalid inputs passed.");

        async Task<Image> Capture(string filename)
        {
            for (int i = 0; i < 3; i++) await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var image = _scene.Renderer(0).GetViewport().GetTexture().GetImage();
            Require(image.SavePng(Path.Combine(output, filename)) == Error.Ok, "The eclipse capture must save.");
            return image;
        }
        static double Centre(Image image)
        {
            double total = 0;
            for (int y = -8; y <= 8; y++) for (int x = -8; x <= 8; x++)
                total += image.GetPixel(image.GetWidth()/2+x, image.GetHeight()/2+y).Luminance;
            return total / (17*17);
        }
        static double Ring(Image image, double fraction)
        {
            double total = 0;
            for (int i = 0; i < 32; i++)
            {
                double angle = i * Math.Tau / 32;
                int x = Math.Clamp(image.GetWidth()/2 + (int)(Math.Cos(angle)*image.GetHeight()*fraction), 0, image.GetWidth()-1);
                int y = Math.Clamp(image.GetHeight()/2 + (int)(Math.Sin(angle)*image.GetHeight()*fraction), 0, image.GetHeight()-1);
                total += image.GetPixel(x,y).Luminance;
            }
            return total / 32;
        }
    }
}
