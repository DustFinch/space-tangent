// SPDX-License-Identifier: GPL-2.0-or-later
namespace SpaceTangent.Godot.Simulation;

// Excluded from ExportRelease together with the probes. The unimplemented
// partial checkpoint and its calls disappear entirely from production exports.
public partial class SolarSystemScene
{
    internal Action<int>? AddonBindingCheckpoint { get; set; }
    internal AddonGeneration? PublishedAddons => _addOns;
    internal AddonGeneration? RetiringAddons => _addonPublication.Retiring;
    internal LocalAddonSettings AppliedAddonSettings => _localAddons;
    internal Task CheckLateObserverCallbacks() => Task.WhenAll(FindNearbyEvents(), FindNextObserverEvent(),
        CalculateObserverCharts(), FindObserverNight(), CalculateTonight());
    internal void MeasurePausedControls()
    {
        for (int i = 0; i < 50; i++) { UpdateJourneyControls(); UpdateEclipseControls(); }
        for (int series = 0; series < 3; series++)
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) { UpdateJourneyControls(); UpdateEclipseControls(); }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
            double elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            global::Godot.GD.Print($"Paused controls: {elapsed:F3} us, {allocated / 1000.0:F1} B per pair.");
        }
    }

    partial void OnAddonBinding(int view) => AddonBindingCheckpoint?.Invoke(view);
}
