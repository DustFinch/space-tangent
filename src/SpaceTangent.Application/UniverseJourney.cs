// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Observing;

namespace SpaceTangent.Application;

public enum UniverseDisplay { Observed, Cinematic, Structure }

/// <summary>One reversible camera track, sampled by the presentation clock and the wheel.</summary>
public sealed class UniverseJourney
{
    public const double Duration = 720;
    public const double Megaparsec = 3.0856775814913673e19;
    public const double InitialRadius = 21_000;
    private readonly Vector3d _earth;
    private readonly NavigationPlacement _day;
    private static readonly NavigationPlacement Pole = new(default, new(0, 0, -1), new(-1, 0, 0));
    private static readonly NavigationPlacement Disk = new(default, GalacticLight.ToEquatorial.Z * -1,
        GalacticLight.ToEquatorial.Y);

    // Time slows at the largest scales to give individual structures screen time.
    // Interpolate log distance with monotone Hermite tangents across chapter boundaries.
    private static readonly (double Seconds, double Km, string Id, string Title, string Caption)[] Stops =
    [
        (0, InitialRadius, "earth", "Earth", "Scroll to change scale. Drag to orbit. Time on Earth stays fixed."),
        (48, 1_100_000, "moon", "Earth and Moon", "Look for the Moon as our planet recedes."),
        (110, 1.4e10, "solar", "Solar System", "Our Sun becomes one point among many."),
        (195, 32 * StellarEntry.KilometersPerLightYear, "stars", "Nearby stars", "Light now takes years to cross the view."),
        (295, .043 * Megaparsec, "disk", "Milky Way", "The bright bar and spiral arms form one disk."),
        (365, 1.8 * Megaparsec, "group", "Local Group", "The Milky Way, Andromeda and Triangulum share a group."),
        (435, 28 * Megaparsec, "virgo", "Virgo Cluster", "The cluster around M87 lies about 16.5 million parsecs away."),
        (485, 54 * Megaparsec, "local", "Local Supercluster", "Nearby groups and Virgo form a flattened sheet."),
        (552, 145 * Megaparsec, "basin", "Laniakea", "Illustrative flow lines converge near the Great Attractor."),
        (650, 435 * Megaparsec, "wall", "Sloan Great Wall", "A thin equatorial slice reveals the wall in the galaxy survey."),
        (Duration, 885 * Megaparsec, "web", "Cosmic web", "Knots and filaments surround voids. Gaps in survey coverage are not voids.")
    ];

    public static JourneyTimeline Story { get; } = new(Stops.Select(s =>
        new JourneyChapter("universe-" + s.Id, s.Title, s.Caption, s.Seconds)));

    public UniverseJourney(Vector3d earth, Vector3d sun)
    {
        if (!earth.IsFinite || !sun.IsFinite || (sun - earth).Length < 1)
            throw new ArgumentException("Distinct Earth and Sun positions are required.");
        _earth = earth;
        var forward = (earth - sun) / (earth - sun).Length;
        var east = Vector3d.Cross(forward, Math.Abs(forward.Z) < .96 ? new(0, 0, 1) : new(0, 1, 0));
        _day = new(default, forward, Vector3d.Cross(east / east.Length, forward));
    }

    private static double Slope(int index)
    {
        double Secant(int i) => Math.Log(Stops[i + 1].Km / Stops[i].Km) / (Stops[i + 1].Seconds - Stops[i].Seconds);
        if (index == 0) return Secant(0);
        if (index == Stops.Length - 1) return Secant(index - 1);
        double a = Secant(index - 1), b = Secant(index);
        return 2 * a * b / (a + b);
    }

    public static double RadiusAt(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0 || seconds > Duration)
            throw new ArgumentOutOfRangeException(nameof(seconds));
        int i = 0;
        while (seconds > Stops[i + 1].Seconds) i++;
        double span = Stops[i + 1].Seconds - Stops[i].Seconds;
        double t = (seconds - Stops[i].Seconds) / span;
        double delta = Math.Log(Stops[i + 1].Km / Stops[i].Km);
        return Stops[i].Km * Math.Exp(delta * t*t*(3 - 2*t) +
            span * t*(1-t) * ((1-t)*Slope(i) - t*Slope(i + 1)));
    }

    public static double TimeAtRadius(double km)
    {
        if (!double.IsFinite(km)) throw new ArgumentOutOfRangeException(nameof(km));
        if (km <= InitialRadius) return 0;
        if (km >= Stops[^1].Km) return Duration;
        double lo = 0, hi = Duration;
        for (int i = 0; i < 42; i++)
        {
            double mid = (lo + hi) / 2;
            if (RadiusAt(mid) < km) lo = mid; else hi = mid;
        }
        return (lo + hi) / 2;
    }

    public NavigationCamera CameraAt(double seconds, double yaw = 0, double pitch = 0)
    {
        double range = RadiusAt(seconds);
        var orientation = seconds < 295 ? _day.Interpolate(Disk, Blend(seconds, 55, 295))
            : Disk.Interpolate(Pole, Blend(seconds, 305, 430));
        var rotated = orientation.Turn(yaw, pitch, false);
        // Keep local coordinates precise until the Solar System is subpixel. Shift the pivot
        // towards the northern survey cap when approaching the equatorial wall.
        double regional = Blend(seconds, 378, 430) * (1 - Blend(seconds, 480, 550));
        var centre = _earth + new Vector3d(-8, -1, 0) * (Megaparsec * regional)
            + new Vector3d(-238, -12, 0) * (Megaparsec * Blend(seconds, 560, 650) * (1 - Blend(seconds, 655, 720)));
        return new(centre, range, 0, 0, null, false)
        {
            Placement = rotated with { OffsetKilometers = rotated.Forward * -range }
        };
    }

    public static double Blend(double value, double start, double end)
    {
        double t = Math.Clamp((value-start)/(end-start), 0, 1);
        return t*t*(3-2*t);
    }
}

/// <summary>Accumulate wheel impulses in log space. Frame rate only controls sampling.</summary>
public sealed class UniverseZoom
{
    private double? _target;
    public bool Moving => _target.HasValue;
    public void Stop() => _target = null;

    public void Scroll(double seconds, double notches, bool fine)
    {
        if (!double.IsFinite(notches) || notches == 0) return;
        double current = Math.Log(UniverseJourney.RadiusAt(seconds));
        double start = _target ?? current;
        if (Math.Sign(start-current) != Math.Sign(notches)) start = current;
        _target = Math.Clamp(start + notches * FlightZoom.WheelGain * (fine ? .14 : 1.9),
            Math.Log(UniverseJourney.InitialRadius), Math.Log(UniverseJourney.RadiusAt(UniverseJourney.Duration)));
    }

    public double Advance(double seconds, double elapsed)
    {
        if (_target is not { } target || elapsed <= 0) return seconds;
        double current = Math.Log(UniverseJourney.RadiusAt(seconds));
        double delta = target - current;
        double maxStep = FlightZoom.WheelRate * Math.Min(.1, elapsed);
        double step = Math.Clamp(delta * (1 - Math.Exp(-9 * elapsed)), -maxStep, maxStep);
        if (Math.Abs(delta-step) < .0005)
        {
            Stop();
            return UniverseJourney.TimeAtRadius(Math.Exp(target));
        }
        return UniverseJourney.TimeAtRadius(Math.Exp(current + step));
    }
}
