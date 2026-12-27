// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.World;

namespace SpaceTangent.Application;

/// <summary>Wheel and scale-bar travel in natural log distance, independent of the presentation clock.</summary>
public sealed class FlightZoom
{
    // Scale both the queued log distance and its speed limit so a wheel
    // gesture travels less without extending the time spent coasting.
    public const double WheelGain = 1d / 3;

    // At the default 49-degree field the two survey caps still fill most of
    // the viewport height. Keep the larger camera domain for imported poses.
    public const double MaxManualRange = 1389.72 * UniverseJourney.Megaparsec;
    private const double SeekRate = 7;
    internal const double WheelRate = SeekRate * WheelGain;
    private bool _seeking;
    private double _remaining;
    private double _burst;
    private bool _fine;
    public bool Moving => _remaining != 0;

    public void Stop() => _remaining = _burst = 0;

    public void Seek(double range, double destination)
    {
        if (!(range > 0 && destination > 0) || !double.IsFinite(range) || !double.IsFinite(destination))
            throw new ArgumentOutOfRangeException(nameof(destination));
        _seeking = true;
        _burst = 0;
        _remaining = Math.Log(Math.Clamp(destination, NavigationCamera.MinRange, NavigationCamera.MaxRange) / range);
    }

    public void Scroll(double notches, bool fine)
    {
        if (!double.IsFinite(notches) || notches == 0) return;
        if (_seeking || fine != _fine || Math.Sign(notches) != Math.Sign(_remaining)) Stop();
        _seeking = false;
        _fine = fine;
        // Keep individual ticks useful near a planet. Integrating a linear ramp gives the same
        // travel for a single high resolution event and the equivalent burst of discrete ticks.
        static double Ramp(double x) => x < 5 ? .22 * x + .168 * x * x : 5.3 + 1.9 * (x - 5);
        double count = Math.Min(40, Math.Abs(notches));
        double travel = fine ? count * .045 : Ramp(_burst + count) - Ramp(_burst);
        _burst = Math.Min(5, _burst + count);
        _remaining = Math.Clamp(_remaining + Math.CopySign(travel * WheelGain, notches), -65, 65);
    }

    public double Step(double elapsed)
    {
        if (!Moving || !(elapsed > 0) || !double.IsFinite(elapsed)) return 1;
        double dt = Math.Min(.1, elapsed);
        double limit = (_seeking ? SeekRate : WheelRate) * dt;
        double step = Math.Clamp(_remaining * (1 - Math.Exp(-12 * dt)), -limit, limit);
        _remaining -= step;
        _burst *= Math.Exp(-3 * dt);
        if (Math.Abs(_remaining) < .00005)
        {
            step += _remaining;
            Stop();
        }
        return Math.Exp(step);
    }
}

public sealed partial class SimulationSession
{
    private static readonly ObjectId[] FlightBodies =
    [
        SolarSystemSample.SunId, SolarSystemSample.EarthId, SolarSystemSample.MoonId,
        new("sol/mercury"), new("sol/venus"), new("sol/mars"), new("sol/jupiter"),
        new("sol/saturn"), new("sol/uranus"), new("sol/neptune")
    ];

    // Keep an inertial pivot even after detaching from an object. Repeated zoom steps
    // must not subtract two megaparsec coordinates to recover a kilometre-scale eye.
    public bool DollyManual(int view, double factor)
    {
        if (!(factor > 0) || !double.IsFinite(factor) || factor == 1 || InShip(view)) return false;
        var observer = _views[view];
        if (observer.Navigation is not { } camera) return false;
        if (factor > 1)
        {
            // A saved camera beyond the wheel limit can still move back in
            // gradually. Never pull it inward in response to an outward tick.
            if (camera.RangeKilometers >= FlightZoom.MaxManualRange) return false;
            factor = Math.Min(factor, FlightZoom.MaxManualRange / camera.RangeKilometers);
        }
        if (camera.Target.HasValue || camera.Placement is not { UsesFrame: false } pose)
        {
            AdjustCamera(view, 0, 0, factor);
            return camera != _views[view].Navigation;
        }

        var eye = camera.AnchorKilometers + pose.OffsetKilometers;
        var pivot = camera.AnchorKilometers;
        double distance = camera.RangeKilometers;
        if ((pose.OffsetKilometers + pose.Forward * distance).Length > 1e-10 * distance)
            pivot = eye + pose.Forward * distance;
        double minimum = NavigationCamera.MinRange;
        if (observer.Selection is { } id &&
            World.TryNavigationState(id, World.Graph.Evaluate(observer.Epoch, DeltaT), out var target, DeltaT))
        {
            var towards = target.PositionKilometers - eye;
            if (towards.Length > 0 && Vector3d.Dot(towards, pose.Forward) > .999999999 * towards.Length &&
                (pivot - target.PositionKilometers).Length <= 1e-4)
            {
                pivot = target.PositionKilometers;
                minimum = MinimumRange(id);
            }
        }
        double range = Math.Clamp(distance * factor, Math.Min(distance, minimum), NavigationCamera.MaxRange);
        if (range == distance) return false;
        var next = camera with
        {
            AnchorKilometers = pivot, RangeKilometers = range,
            Placement = pose with { OffsetKilometers = pose.Forward * -range }
        };
        if (!next.IsValid()) return false;
        CancelFlight(view);
        _views[view] = observer with { Navigation = next };
        return true;
    }

    private (double Distance, double Clearance) FlightProximity(ObserverView observer, Vector3d eye, WorldSnapshot snapshot)
    {
        double nearest = double.PositiveInfinity;
        double clearance = double.PositiveInfinity;
        foreach (var id in FlightBodies)
            if (snapshot.TryState(id, out var state))
                Include(state.PositionKilometers, NavigationCamera.BodyRadiusKilometers(id));
        if (observer.Selection is { } selected && World.TryNavigationState(selected, snapshot, out var target, DeltaT))
            Include(target.PositionKilometers, World.DeepSky.Find(selected) is null ? World.TargetRadiusKilometers(selected) : 0);
        return (nearest, Math.Max(1e-8, double.IsFinite(clearance) ? clearance : Math.Max(1, nearest)));

        void Include(Vector3d point, double radius)
        {
            double distance = (point - eye).Length;
            nearest = Math.Min(nearest, distance);
            // Imported frames may start inside a body. Allow an exit instead of
            // pinning the camera there. Approach an exterior surface asymptotically.
            if (distance > radius) clearance = Math.Min(clearance, distance - radius);
        }
    }

    public double SelectionDistance(int view, WorldSnapshot snapshot)
    {
        var observer = _views[view];
        if (observer.Navigation is not { } camera) return 0;
        if (observer.Selection is not { } id || !World.TryNavigationState(id, snapshot, out var state, DeltaT))
            return camera.RangeKilometers;
        return ((state.PositionKilometers - camera.AnchorKilometers) -
            camera.ResolvePlacement(snapshot, DeltaT).OffsetKilometers).Length;
    }
}
