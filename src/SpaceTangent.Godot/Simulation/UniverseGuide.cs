// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.World;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

/// <summary>Project landmarks and illustrative flow tracers with the same pose as the survey.</summary>
internal partial class UniverseGuide : Control
{
    private static readonly Vector3d Virgo = Direction(187.706, 12.391, 16.5);
    private static readonly Vector3d Norma = Direction(243.5, -60.9, 70);
    private static readonly Vector3d Andromeda = Direction(10.685, 41.269, .77);
    private static readonly Vector3d Triangulum = Direction(23.462, 30.66, .85);
    private static readonly Color Ice = new("91dfff"), Gold = new("ffc275");
    private readonly List<Rect2> _occupied = [];
    private readonly List<(Vector3d Point, string Name)> _solar = [];
    private static readonly string[] Bodies = ["earth", "moon", "sun", "jupiter", "saturn", "uranus", "neptune"];
    private Vector3d _eye, _look, _east, _up;
    private double _time, _focal, _scale;
    private bool _structure, _clean;
    private Vector2 _center;

    private static Vector3d Direction(double ra, double dec, double distance)
    {
        double a = ra * Math.PI / 180, b = dec * Math.PI / 180;
        return new Vector3d(Math.Cos(a) * Math.Cos(b), Math.Sin(a) * Math.Cos(b), Math.Sin(b)) * distance;
    }

    internal void UpdatePose(WorldSnapshot snapshot, Vector3d origin, Vector3d eye, Basis camera, float tangent,
        double seconds, UniverseDisplay display, double scale, bool clean, bool manual = false, bool orbits = true)
    {
        Visible = display != UniverseDisplay.Observed;
        if (!Visible) return;
        _manual = manual;
        _orbits = orbits;
        _time = seconds;
        _structure = display == UniverseDisplay.Structure;
        _clean = clean;
        _eye = eye;
        _look = DirectionOf(-camera.Z);
        _east = DirectionOf(camera.X);
        _up = DirectionOf(camera.Y);
        _scale = scale;
        _center = GetViewportRect().Size * .5f;
        _focal = _center.Y / tangent;
        _solar.Clear();
        if (manual && seconds < 220) PrepareSystem(snapshot, origin);
        else if (seconds < 170)
            foreach (string body in Bodies)
                if (snapshot.TryState(new ObjectId("sol/" + body), out var state))
                    _solar.Add(((state.PositionKilometers - origin) / UniverseJourney.Megaparsec, body));
        QueueRedraw();

        static Vector3d DirectionOf(Vector3 v) => new(v.X, -v.Z, v.Y);
    }

    private Vector2? Project(Vector3d point)
    {
        Vector3d delta = point - _eye;
        double depth = Vector3d.Dot(delta, _look);
        if (depth < .01 * _scale) return null;
        return _center + new Vector2((float)(Vector3d.Dot(delta, _east) * _focal / depth),
            (float)(-Vector3d.Dot(delta, _up) * _focal / depth));
    }

    public override void _Draw()
    {
        _occupied.Clear();
        _picks.Clear();
        if (_manual && _time < 220)
        {
            DrawSystem();
            return;
        }
        if (_time < 170)
        {
            foreach (var (position, name) in _solar)
            {
                double start = name switch { "earth" => 6, "moon" => 30, "sun" => 69, _ => 86 };
                double finish = name switch { "earth" => 95, "moon" => 76, "sun" => 170, _ => 150 };
                Mark(position, "ObjectName.sol/" + name, Fade(start, finish), name == "sun" ? Gold : Ice,
                    name == "sun" ? 7 : 3, name == "earth" && _time < 43 || name == "moon" && _time < 52);
            }
            return;
        }
        float group = Fade(316, 416);
        float disk = Fade(316, 544);
        float virgo = Fade(396, 578);
        float basin = Fade(493, 613);
        float wall = Fade(591, 714);
        if (!_manual && basin > 0) Flows(basin);
        if (_structure)
        {
            // Scale guides, not membership boundaries.
            Ring(default, 1.05, group);
            Ring(Virgo, 2.4, virgo);
            Ring(Virgo * .46, 19, Fade(450, 531));
            Ring(Norma * .46, 80, basin);
        }
        if (_manual)
        {
            Landmark(UniverseSurvey.HomeCentre, "dso/milky-way", "Chapter.universe-disk.title", disk, Gold);
            Landmark(Andromeda, "dso/m31", "ObjectName.dso/m31", group, Ice);
        }
        else Mark(default, "Chapter.universe-disk.title", disk, Gold, 7);
        if (!_manual) Mark(Andromeda, "ObjectName.dso/m31", group, Ice, 8);
        Mark(Triangulum, "ObjectName.dso/m33", group, Ice, 5);
        Mark(Virgo, "Chapter.universe-virgo.title", virgo, Gold, 6);
        Mark(Norma, "Universe.Attractor", basin, Gold, 6);
        if (_structure || _manual) Mark(Direction(195, 0, 312), "Chapter.universe-wall.title", wall, Gold, 3);
    }

    private void Landmark(Vector3d point, string id, string label, float alpha, Color colour)
    {
        if (alpha <= 0 || Project(point) is not { } center) return;
        Mark(point, label, alpha, colour, 5, _clean || (point - _eye).Length < .55);
        if (alpha > .1) _picks.Add((new ObjectId(id), center));
    }

    private float Fade(double from, double to) => (float)(UniverseJourney.Blend(_time, from, from + 16) *
        (1 - UniverseJourney.Blend(_time, to - 16, to)));

    private void Mark(Vector3d point, string key, float alpha, Color colour, int size, bool resolved = false)
    {
        if (alpha <= 0 || Project(point) is not { } center || !GetViewportRect().HasPoint(center)) return;
        if (!resolved && !(_clean && _manual && _time > 220))
        {
            for (int i = 9; i > 0; i--)
                DrawCircle(center, size * i * .52f, new Color(colour, .18f * alpha / i), true, -1, true);
            DrawCircle(center, size * .39f, new Color(colour, alpha), true, -1, true);
        }
        if (_clean || !_manual && !_structure && _time > 170) return;
        string text = WorkspaceText.T(key);
        var font = GetThemeFont("font", nameof(Label));
        const int px = 15;
        var extent = font.GetStringSize(text, fontSize: px) + new Vector2(14, 8);
        foreach (var sign in new[] { new Vector2(1,-1), new(1,1), new(-1,-1), new(-1,1) })
        {
            var end = center + sign * new Vector2(35, 29);
            var box = new Rect2(end - new Vector2(sign.X < 0 ? extent.X : 0, extent.Y / 2), extent);
            if (!GetViewportRect().Encloses(box.Grow(4)) || _occupied.Any(r => box.Intersects(r))) continue;
            _occupied.Add(box.Grow(4));
            DrawLine(center + sign * 6, end, new Color(colour, .6f * alpha), 1, true);
            DrawRect(box, new Color(.02f, .045f, .08f, .86f * alpha));
            DrawString(font, box.Position + new Vector2(7, 4 + font.GetAscent(px)), text,
                fontSize: px, modulate: new Color(colour, alpha));
            break;
        }
    }

    private void Ring(Vector3d center, double radius, float alpha)
    {
        if (alpha <= 0 || Project(center) is not { } point) return;
        float pixels = (float)(_focal * radius / (center - _eye).Length);
        for (int i = 0; i < 48; i++)
            DrawArc(point, pixels, i * Mathf.Tau / 48, (i + .56f) * Mathf.Tau / 48,
                5, new Color(Ice, alpha * .45f), 1, true);
    }

    private void Flows(float alpha)
    {
        // A schematic convergent field. No inferred peculiar velocities are attached to the points.
        for (int i = 0; i < 32; i++)
        {
            var start = Direction(i * 137.508, Math.Asin((i - 15.5) / 16) * 180 / Math.PI, 72) + Norma * .34;
            var bow = Vector3d.Cross(start, new(0, 0, 1)) * .24;
            Vector3d Path(double t) => start * (1 - t) + Norma * t + bow * Math.Sin(t * Math.PI);
            float strength = alpha * (_structure ? .4f : .2f);
            Vector2? last = null;
            for (int j = 0; j <= 36; j++)
            {
                var point = Project(Path(j / 36.0));
                if (point is { } stop && last is { } begin)
                    DrawLine(begin, stop, new Color(Ice, strength * (.18f + j / 50f)), 1.2f, true);
                last = point;
            }
            double phase = (_time / 15 + i * .618) % 1;
            if (Project(Path(phase)) is { } head && Project(Path(phase - .052)) is { } tail)
            {
                var shade = new Color(Gold, .78f * alpha);
                DrawLine(tail, head, shade, 1.6f, true);
                if (_structure && tail.DistanceTo(head) > 8)
                {
                    var arrow = (tail - head).Normalized() * 6;
                    DrawLine(head, head + arrow.Rotated(.5f), shade, 1.5f, true);
                    DrawLine(head, head + arrow.Rotated(-.5f), shade, 1.5f, true);
                }
            }
        }
    }
}
