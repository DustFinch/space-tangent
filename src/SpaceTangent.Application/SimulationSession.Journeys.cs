// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;

namespace SpaceTangent.Application;

public sealed partial class SimulationSession
{
    /// <summary>Apply a precomputed journey pose, validating inputs before changing the observer or shared clocks.</summary>
    public void OpenJourneyCamera(int view, JulianInstant epoch, NavigationCamera camera, double fieldOfView)
    {
        _ = _views[view];
        if (!camera.IsValid()) throw new ArgumentOutOfRangeException(nameof(camera));
        if (!ObserverView.ValidFieldOfView(fieldOfView)) throw new ArgumentOutOfRangeException(nameof(fieldOfView));
        if (!Covers(World, epoch)) throw new OperationUnavailableException("The journey epoch is outside the installed ephemeris.");
        // Absolute camera poses need no target lookup. Scripted models may still
        // depend on callback order, even while the scientific clock is paused.
        if (camera.Target.HasValue || World.HasScriptedModels)
        {
            var snapshot = World.Graph.Evaluate(epoch, DeltaT);
            if (camera.Target is { } target && !World.TryNavigationState(target, snapshot, out _, DeltaT))
                throw new OperationUnavailableException("The journey camera target is unavailable at this time.");
        }
        SetPlaying(view, false);
        Seek(view, epoch);
        CancelFlight(view);
        LeaveShip(view);
        var observer = _views[view];
        _views[view] = observer with
        {
            Mode = CameraMode.Solar, Terrain = null, Navigation = camera, ScriptAimTarget = null,
            Selection = camera.Target ?? observer.Selection, FieldOfViewDegrees = fieldOfView,
            AutoOrbit = observer.AutoOrbit is { } orbit ? orbit with { Enabled = false } : null
        };
        _trackingEpochs[view] = camera is { Tracking: true, Target: { } id } ? (id, epoch) : null;
    }
}
