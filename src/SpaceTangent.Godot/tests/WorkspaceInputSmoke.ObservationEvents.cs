// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Time;

namespace SpaceTangent.Godot.Tests;

public partial class WorkspaceInputSmoke
{
    private async Task ExerciseAlmanac(string directory)
    {
        string restore = Path.Combine(directory, "before-almanac.stscene");
        ScenarioFile.Save(restore, Session.CaptureScenario(0));
        try
        {
            var first = new ObserverView(TimeConversion.FromUtc(new(new(2024, 10, 16)), TimeScale.Tdb),
                CameraMode.Surface, SolarSystemSample.MoonId, false) { EarthObserver = EarthObserverCamera.Moscow };
            var second = new ObserverView(JulianInstant.FromJulianDate(2455754.35, TimeScale.Tdb),
                CameraMode.Satellites, Jason, false);
            string path = Path.Combine(directory, "almanac.stscene");
            ScenarioFile.Save(path, new([first, second], false, 0, 0, DeltaTModel.MorrisonStephenson2004));
            Require(_scene.LoadScenario(path), "The almanac scene must open.");
            await Click(Find<Button>("EventsTab"));
            await Click(Find<Button>("CalculateAlmanac"));
            var rows = Find<VBoxContainer>("AlmanacRows");
            await Until(() => rows.GetChildCount() > 0, "Calculating the nearby almanac", 60);
            var phase = rows.GetChildren().OfType<Button>().First(button => button.Text.EndsWith(UI.WorkspaceText.Choose("Full Moon", "Полнолуние"), StringComparison.Ordinal));
            await TurnSurfaceWithViewportInput();
            var turned = Session[0].EarthObserver;
            Require(turned != first.EarthObserver, "The almanac test must actually rotate its camera after the query.");
            await Click(phase);
            var expected = TimeConversion.FromUtc(new(new(2024, 10, 17), 11, 26), TimeScale.Tdb);
            Require(Math.Abs((double)Session[0].Epoch.DifferenceNanoseconds(expected) / JulianInstant.NanosecondsPerSecond) < 120 &&
                Session[0].EarthObserver == turned && Session[1] == second,
                "Opening a phase must seek the calculated instant and preserve both observers.");
            var held = Session[0];
            await KeyPress(Key.Tab);
            phase.EmitSignal(Button.SignalName.Pressed);
            Require(Session[0] == held && Session[1] == second, "An almanac row must reject the other view.");
            await KeyPress(Key.Tab);
            Require(await _scene.ReloadAddOns(null), "Reloading the almanac source.");
            var after = Session[0];
            phase.EmitSignal(Button.SignalName.Pressed);
            Require(Session[0] == after && Session[1] == second && Session.DeltaT == DeltaTModel.MorrisonStephenson2004,
                "Old almanac rows must reject a replaced world without moving either observer.");
            GD.Print("UI: calculated nearby events, opened the full Moon, rejected rows from another view and reloaded data.");
        }
        finally { Require(_scene.LoadScenario(restore), "The previous workspace must reopen after the almanac test."); }
    }

    private async Task ExerciseObservationEvents(string directory)
    {
        string restore = Path.Combine(directory, "before-observation-events.stscene");
        ScenarioFile.Save(restore, Session.CaptureScenario(0));
        try
        {
            var date = new DateOnly(2024, 4, 8);
            var before = TimeConversion.FromUtc(new(date, 17), TimeScale.Tdb);
            var site = new EarthObserverCamera(new(25 + 17.4 / 60, -(104 + 7.7 / 60), 0), 149, 70);
            var left = new ObserverView(before, CameraMode.Surface, SolarSystemSample.SunId, false) { EarthObserver = site };
            var right = new ObserverView(JulianInstant.FromJulianDate(2455754.35, TimeScale.Tdb), CameraMode.Satellites, Jason, false);
            string path = Path.Combine(directory, "observation-events.stscene");
            ScenarioFile.Save(path, new([left, right], false, 0, 0, DeltaTModel.MorrisonStephenson2004));
            Require(_scene.LoadScenario(path), "The surface eclipse and independent Jason-1 view must open.");
            GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
            var status = Find<Label>("WorkspaceStatus");
            await KeyPress(Key.E, ctrl: true);
            await Until(() => status.Text.StartsWith(UI.WorkspaceText.Choose("Total solar eclipse", "Полное солнечное затмение"), StringComparison.Ordinal), "Finding the April 2024 eclipse");
            await KeyPress(Key.Tab);
            await KeyPress(Key.E, ctrl: true, shift: true);
            Require(Session[0].Epoch == before && Session[1].Epoch == right.Epoch,
                "The eclipse result must belong to the observer who searched for it.");
            await KeyPress(Key.Tab);
            await KeyPress(Key.E, ctrl: true, shift: true);
            var expected = TimeConversion.FromUtc(new(date, 18, 17, 15), TimeScale.Tdb);
            double seconds = (double)Session[0].Epoch.DifferenceNanoseconds(expected) / JulianInstant.NanosecondsPerSecond;
            Require(Math.Abs(seconds) < 100 && Session[0].EarthObserver == site &&
                Session[0].Selection == SolarSystemSample.SunId && Session[1] == right &&
                Session.DeltaT == DeltaTModel.MorrisonStephenson2004,
                "Seeking the eclipse must preserve the observer site, independent Jason-1 camera and ΔT.");
            GD.Print(FormattableString.Invariant($"UI: searched and opened the April 2024 eclipse with the other view unchanged; peak offset {seconds:F1} s from the published reference"));
            if (System.Environment.GetEnvironmentVariable("SPACETANGENT_IRIDIUM_ROOT") is { Length: > 0 } iridium)
            {
                const string tleVariable = "SPACETANGENT_TLE_ROOT";
                string? previousRoot = System.Environment.GetEnvironmentVariable(tleVariable);
                try
                {
                    System.Environment.SetEnvironmentVariable(tleVariable, iridium);
                    Require(await _scene.ReloadAddOns(null), "Loading the historical satellite catalogue.");
                    Require(Session.World.LocalSatellites.Any(SpaceTangent.Core.Observing.ObservationEventSearch.HasFlarePanels),
                        "The historical TLE source must supply first-generation Iridium spacecraft.");
                    var historical = left with
                    {
                        Epoch = JulianInstant.FromJulianDate(2457547.0 + 68.184 / 86400, TimeScale.Tdb),
                        Selection = null,
                        EarthObserver = EarthObserverCamera.Moscow
                    };
                    ScenarioFile.Save(path, new([historical, right], false, 0, 0, DeltaTModel.MorrisonStephenson2004));
                    Require(_scene.LoadScenario(path), "The historical observation must open.");
                    GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
                    await KeyPress(Key.E, ctrl: true);
                    Require(status.Text.StartsWith(UI.WorkspaceText.Choose("Searching observation events", "Поиск событий для наблюдения"), StringComparison.Ordinal),
                        $"Historical search did not start: {status.Text}");
                    var elapsed = System.Diagnostics.Stopwatch.StartNew();
                    int timeout = System.Environment.GetEnvironmentVariable("SPACETANGENT_COVERAGE_CAPTURE") == "1" ? 180 : 60;
                    await Until(() => !status.Text.StartsWith(UI.WorkspaceText.Choose("Searching observation events", "Поиск событий для наблюдения"), StringComparison.Ordinal),
                        "Finding an antenna reflection in the original TLE catalogue", timeout);
                    GD.Print($"UI: historical Iridium search completed in {elapsed.Elapsed.TotalSeconds:F1} seconds.");
                    Require(status.Text.Contains(UI.WorkspaceText.Choose(" flare · magnitude ", " вспышка · блеск "), StringComparison.Ordinal),
                        $"Expected a historical flare: {status.Text}");
                    await KeyPress(Key.E, ctrl: true, shift: true);
                    Require(Session[0].Epoch.CompareTo(historical.Epoch) > 0 &&
                        Session[0].Selection?.Value.StartsWith("norad/", StringComparison.Ordinal) == true &&
                        Session[0].EarthObserver is { } focused && focused.Site == EarthObserverCamera.Moscow.Site &&
                        focused.AzimuthDegrees != EarthObserverCamera.Moscow.AzimuthDegrees &&
                        Session[1] == right && Session.DeltaT == DeltaTModel.MorrisonStephenson2004,
                        "Seeking a flare must center the ground camera and preserve the other view and time model.");
                    GD.Print("UI: found a historical Iridium flare in the full group, jumped to its peak and centered it.");
                }
                finally
                {
                    System.Environment.SetEnvironmentVariable(tleVariable, previousRoot);
                    Require(await _scene.ReloadAddOns(null), "Restoring the earlier TLE catalogue.");
                }
            }
        }
        finally
        {
            Require(_scene.LoadScenario(restore), "The earlier workspace must reopen after the event test.");
        }
    }
}
