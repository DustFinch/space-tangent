// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;
using SpaceTangent.Core.World;

namespace SpaceTangent.Godot.Simulation;

/// <summary>A presentation-only descent. The session always owns the destination camera.</summary>
internal sealed class EarthApproach
{
    private const double Duration = 1.65;
    private const double Radius = EarthSurfaceLighting.EarthRadiusKilometers;
    private readonly NavigationCamera _orbit;
    private readonly EarthObserverCamera _observer;
    private readonly bool _landing;
    private readonly double _field;
    private double _elapsed;
    private readonly ColorRect _veil;

    private EarthApproach(ViewControls view, ObserverView space, EarthObserverCamera observer, bool landing)
    {
        _orbit = space.Navigation!.Value;
        _field = space.EffectiveFieldOfView;
        _observer = observer;
        _landing = landing;
        _veil = new ColorRect { Name = "ApproachVeil", MouseFilter = Control.MouseFilterEnum.Ignore, Color = Colors.Transparent };
        view.Canvas.AddChild(_veil);
        _veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    internal static void Begin(ViewControls view, ObserverView from, ObserverView to)
    {
        End(view);
        bool landing = to is { Mode: CameraMode.Surface, Navigation: null };
        var ground = landing ? to : from;
        var space = landing ? from : to;
        if (ground is not { Mode: CameraMode.Surface, Navigation: null } || !ground.ObserverCamera.IsEarth ||
            space.Navigation is not { Target: { } target, Placement: null, Tracking: true } orbit ||
            target != SolarSystemSample.EarthId || orbit.RangeKilometers is < Radius + 15 or > 1_000_000 ||
            space.ActiveOptics is not null || from.Epoch != to.Epoch ||
            view.Snapshot?.SolarSystem is not { } sample ||
            (orbit.AnchorKilometers - sample.Earth.PositionKilometers).Length > 1)
            return;
        view.Approach = new(view, space, ground.ObserverCamera, landing);
    }

    internal static void End(ViewControls view)
    {
        if (view.Approach is not { } active) return;
        active._veil.Hide();
        active._veil.QueueFree();
        view.Approach = null;
    }

    internal ObserverView Render(ViewControls view, ObserverView destination, WorldSnapshot snapshot,
        DeltaTModel model, double seconds)
    {
        _elapsed += Math.Clamp(seconds, 0, 0.1);
        bool valid = _landing
            ? destination is { Mode: CameraMode.Surface, Navigation: null } && destination.ObserverCamera == _observer
            : destination.Navigation is { } camera && camera.Target == _orbit.Target &&
              camera.AzimuthRadians == _orbit.AzimuthRadians && camera.ElevationRadians == _orbit.ElevationRadians &&
              camera.RangeKilometers == _orbit.RangeKilometers && camera.Placement is null;
        if (!valid || _elapsed >= Duration || snapshot.SolarSystem is not { } sample)
        {
            End(view);
            return destination;
        }

        SurfaceLighting site;
        try { site = EarthSurfaceLighting.Sample(sample, _observer.Site, model); }
        catch (ArgumentOutOfRangeException) { End(view); return destination; }

        // At the cloud deck the nadir camera gives way to the saved horizontal view.
        // Match twilight at the site; a night landing must never flash white.
        double phase = _landing ? _elapsed / Duration : 1 - _elapsed / Duration;
        float mist = Mathf.SmoothStep(0f, 1f, (float)(1 - Math.Abs(phase - 0.74) / 0.23));
        float sun = Mathf.SmoothStep(-0.15f, 0.36f, (float)site.SolarAltitudeRadians);
        _veil.Color = new Color(0.018f, 0.028f, 0.06f).Lerp(new Color(0.53f, 0.66f, 0.78f), sun) with { A = mist };
        if (phase >= 0.74)
            return destination with { Navigation = null, Mode = CameraMode.Surface, EarthObserver = _observer };

        var start = _orbit.ResolvePlacement(snapshot, model);
        var nadir = Basis.LookingAt(ToScene(start.Forward), ToScene(start.Up));
        var end = Basis.LookingAt(-ToScene(site.EastNorthUp.Z), ToScene(site.EastNorthUp.Y));
        float turn = Mathf.SmoothStep(0f, 0.54f, (float)phase);
        Basis frame = nadir.Slerp(end, turn).Orthonormalized();
        float descent = Mathf.SmoothStep(0f, 0.79f, (float)phase);
        double height = 12 * Math.Pow((_orbit.RangeKilometers - Radius) / 12, 1 - descent);
        double range = Radius + height;
        var pose = _orbit with
        {
            AnchorKilometers = sample.Earth.PositionKilometers,
            RangeKilometers = range,
            Placement = new(ToWorld(frame.Z) * range, ToWorld(-frame.Z), ToWorld(frame.Y))
        };
        return destination with { Mode = CameraMode.Solar, Navigation = pose, FieldOfViewDegrees = _field, Optics = null };

        static Vector3 ToScene(Vector3d v) => new((float)v.X, (float)v.Z, (float)-v.Y);
        static Vector3d ToWorld(Vector3 v) => new(v.X, -v.Z, v.Y);
    }
}
