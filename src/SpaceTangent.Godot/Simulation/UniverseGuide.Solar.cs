// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.World;

namespace SpaceTangent.Godot.Simulation;

internal partial class UniverseGuide
{
    private static readonly (string Name, string Hue)[] Planets =
    [
        ("sun", "ffca74"), ("earth", "67ccff"), ("moon", "dddfe4"), ("jupiter", "ebae88"),
        ("saturn", "eed199"), ("uranus", "6be0de"), ("neptune", "809dff"),
        ("mars", "ff8561"), ("venus", "f9d5a5"), ("mercury", "ccb9aa")
    ];

    private readonly List<(ObjectId Id, Vector2 Pixel)> _picks = [];
    private readonly List<(ObjectId Id, Vector3d Center, Vector3d Relative, Vector3d Velocity, Color Tint)> _system = [];
    private readonly List<Vector2> _arc = [];
    private bool _manual, _orbits;

    internal ObjectId? Pick(Vector2 pixel)
    {
        if (!_manual || !Visible) return null;
        ObjectId? result = null;
        float best = 81;
        foreach (var (id, point) in _picks)
        {
            float d = pixel.DistanceSquaredTo(point);
            if (d >= best) continue;
            best = d;
            result = id;
        }
        return result;
    }

    private void PrepareSystem(WorldSnapshot snapshot, Vector3d origin)
    {
        _system.Clear();
        if (snapshot.SolarSystem is not { } solar) return;
        foreach (var (name, hue) in Planets)
        {
            var id = new ObjectId("sol/" + name);
            if (!snapshot.TryState(id, out var state)) continue;
            var parent = id == SolarSystemSample.MoonId ? solar.Earth : solar.Sun;
            var relative = state - parent;
            _system.Add((id, (state.PositionKilometers - origin) / UniverseJourney.Megaparsec,
                relative.PositionKilometers, relative.VelocityKilometersPerSecond, new Color(hue)));
        }
    }

    private void DrawSystem()
    {
        if (_orbits && !_clean)
            foreach (var (id, center, r, v, tint) in _system)
                if (id != SolarSystemSample.SunId)
                    DrawOrbit(center, r, v, tint, id == SolarSystemSample.MoonId ? 403503.24 : 132712440018.0);
        foreach (var (id, point, relative, _, tint) in _system)
        {
            if (Project(point) is not { } screen || !GetViewportRect().HasPoint(screen)) continue;
            double distance = (point - _eye).Length * UniverseJourney.Megaparsec;
            bool sun = id == SolarSystemSample.SunId;
            double orbit = sun ? 3e13 : relative.Length;
            float alpha = (float)(UniverseJourney.Blend(distance, sun ? 4e7 : 6e4, sun ? 2e8 : 2e5) *
                (1 - UniverseJourney.Blend(distance / orbit, 22, 65)));
            if (alpha <= 0) continue;
            double radius = _focal * NavigationCamera.BodyRadiusKilometers(id) / distance;
            int size = sun ? 9 : id == SolarSystemSample.EarthId ? 5 : 4;
            if (radius < size)
            {
                float glow = (float)(1 - UniverseJourney.Blend(radius, .25, size));
                Mark(point, "ObjectName." + id.Value, alpha * glow, tint, size);
                if (alpha > .1) _picks.Add((id, screen));
            }
        }
    }

    // Osculating curves in the instantaneous orbital plane. Recompute from the
    // observer's ephemeris rather than assuming a flat or circular Solar System.
    private void DrawOrbit(Vector3d point, Vector3d r, Vector3d v, Color tint, double mu)
    {
        double radius = r.Length;
        var h = Vector3d.Cross(r, v);
        if (radius < 1 || h.Length < 1) return;
        double pixels = radius / (UniverseJourney.Megaparsec * _scale) * _focal;
        float alpha = (float)(UniverseJourney.Blend(pixels, 10, 48) *
            (1 - UniverseJourney.Blend(pixels, _center.Y * 1.8, _center.Y * 4)));
        if (alpha <= 0) return;
        var x = r / radius;
        var y = Vector3d.Cross(h / h.Length, x);
        var eccentricity = Vector3d.Cross(v, h) / mu - x;
        if (eccentricity.Length >= .99) return;
        double semilatus = Vector3d.Dot(h, h) / mu;
        int count = Math.Clamp((int)(Math.Sqrt(pixels) * 10), 80, 512);
        _arc.Clear();
        for (int i = 0; i <= count; i++)
        {
            var (sin, cos) = Math.SinCos(i * Math.Tau / count);
            var axis = x * cos + y * sin;
            var offset = axis * (semilatus / (1 + Vector3d.Dot(eccentricity, axis)));
            if (Project(point + (offset - r) / UniverseJourney.Megaparsec) is { } pixel &&
                GetViewportRect().Grow(100).HasPoint(pixel))
                _arc.Add(pixel);
            else Flush();
        }
        Flush();

        void Flush()
        {
            if (_arc.Count > 1)
                DrawPolyline(_arc.ToArray(), new Color(tint, .36f * alpha), 1.15f, true);
            _arc.Clear();
        }
    }
}
