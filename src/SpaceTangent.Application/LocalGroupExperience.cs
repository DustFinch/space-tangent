// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Observing;

namespace SpaceTangent.Application;

public readonly record struct GalacticJourneyView(NavigationCamera Camera, double FieldOfViewDegrees,
    double SolarDistanceLightYears, double AndromedaDistanceLightYears);

/// <summary>A scale-aware illustrative camera flight; it does not advance physical simulation time.</summary>
public sealed class LocalGroupExperience
{
    public const double DurationSeconds = 240;
    private const double ApproachHeight = 38;
    private const double KilometersPerKiloparsec = GalacticLight.KiloparsecLightYears * StellarEntry.KilometersPerLightYear;
    private readonly Vector3d _stellarOrigin;
    private readonly Vector3d _andromedaCentre;
    private readonly (Vector3d Eye, Vector3d Aim, double Field)[] _poses;
    public JourneyTimeline Timeline { get; }
    public Vector3d AndromedaCentreKilometers { get; }

    public LocalGroupExperience(Vector3d stellarOrigin, DeepSkyIndex? catalogue = null)
    {
        if (!stellarOrigin.IsFinite || stellarOrigin.Length > 1e23) throw new ArgumentOutOfRangeException(nameof(stellarOrigin));
        _stellarOrigin = stellarOrigin;
        var sun = GalacticLight.SunKiloparsecs;
        catalogue ??= DeepSkyIndex.Default;
        var andromeda = LiveGalaxyGeometry.FromCatalogue(catalogue)[2];
        var centre = andromeda.CentreKiloparsecs;
        _andromedaCentre = centre;
        AndromedaCentreKilometers = stellarOrigin + catalogue.Find(new("dso/m31"))!.PositionKilometers;
        var across = Vector3d.Cross(centre, new(0, 0, 1)); across /= across.Length;
        _poses = [
            (sun + new Vector3d(0, 0, 1e-9), default, 85),
            (sun + new Vector3d(.003, .002, .001), default, 85),
            (sun + new Vector3d(.5, 0, .4), default, 85),
            (new(-3, -15, 27), default, 75),
            (new(0, -40, 70), default, 75),
            (centre * .5 + across * 650, centre * .5, 85),
            (centre - andromeda.Normal * ApproachHeight + andromeda.Major * 10, centre, 75),
            (centre + andromeda.Major * 10 - andromeda.Normal * .45, centre, 85),
            (centre + andromeda.Major * 8.5 + andromeda.Normal * 2.45, default, 4.5)
        ];
        Timeline = new([
            new("lg-solar", "The Solar neighbourhood", "Leave the Solar System on an illustrative camera flight. The physical clock stays fixed; distances use the installed spatial coordinate system.", 0),
            new("lg-stars", "Nearby stars", "A few light years from the Sun, the foreground star field changes by parallax. This camera travels faster than light; it is not a spacecraft simulation.", 35),
            new("lg-disk", "Inside the Milky Way", "Hundreds of parsecs reveal the disk and dust from a new direction. The large-scale stellar and dust structure is illustrative.", 70),
            new("lg-outside", "Outside the Milky Way", "Look back at the Galaxy's disk, spiral structure and central bar. The camera has left the local stellar catalogue behind.", 115),
            new("lg-halo", "The galactic halo", "The entire Milky Way now fits in the view. Nearby clouds and distant galaxies retain their catalogue scale.", 150),
            new("lg-group", "The Local Group", "A wide detour frames the Milky Way and Andromeda together. Their separation is measured in millions of light years; this is a camera tour, not a cosmological evolution.", 185),
            new("lg-andromeda", "Approaching Andromeda", "Approach the same three-dimensional Andromeda model used by the sky catalogue. Its tilted disk, central bulge and dusty ring gain depth as the viewpoint changes.", 220),
            new("lg-arrival", "Within Andromeda's disk", "The viewpoint is now inside the galaxy's outer volume, near its stellar disk. Pause, look around or return to an earlier chapter. The original simulation date is unchanged.", 233),
            new("lg-home", "Looking back", "Beyond the dust ring, the Milky Way is a distant island. Select the first chapter to fly again.", DurationSeconds)
        ]);
    }

    public GalacticJourneyView ViewAt(double seconds)
    {
        var position = Timeline.At(seconds);
        int index = 0;
        while (index + 1 < Timeline.Chapters.Count && Timeline.Chapters[index + 1].Seconds <= seconds) index++;
        var a = _poses[index]; var b = _poses[Math.Min(index + 1, _poses.Length - 1)];
        double u = position.Fraction;
        double t = index >= _poses.Length - 4 ? u*u*u*(10 + u*(-15 + 6*u)) : u*u*(3 - 2*u);
        var sun = GalacticLight.SunKiloparsecs;
        Vector3d eye;
        if (index < 3)
        {
            // Logarithmic distance avoids spending the stellar segment at almost its final scale.
            var left = a.Eye - sun; var right = b.Eye - sun;
            var direction = left / left.Length * (1 - t) + right / right.Length * t;
            direction /= direction.Length;
            eye = sun + direction * Math.Exp(Math.Log(left.Length) * (1 - t) + Math.Log(right.Length) * t);
        }
        else if (index == _poses.Length - 3)
        {
            // Decelerate before entering the ring. A linear descent crosses most of it in one frame.
            var altitude = Math.Exp(Math.Log(ApproachHeight) * (1 - t) + Math.Log(.45) * t);
            eye = b.Eye + (a.Eye - b.Eye) * ((altitude - .45) / (ApproachHeight - .45));
        }
        else eye = a.Eye * (1 - t) + b.Eye * t;
        var aim = a.Aim * (1 - t) + b.Aim * t;
        if (index == _poses.Length - 2)
        {
            // Turn on unit bearings. Mixing the targets directly would snap to the distant galaxy.
            var from = a.Aim - eye; var to = b.Aim - eye;
            aim = eye + from / from.Length * (1 - t) + to / to.Length * t;
        }
        var forward = GalacticLight.ToEquatorial.Transform(aim - eye); forward /= forward.Length;
        var up = GalacticLight.ToEquatorial.Z - forward * Vector3d.Dot(GalacticLight.ToEquatorial.Z, forward);
        if (up.Length < 1e-6) up = GalacticLight.ToEquatorial.Y - forward * Vector3d.Dot(GalacticLight.ToEquatorial.Y, forward);
        up /= up.Length;
        double solarDistance = (eye - sun).Length;
        double range = Math.Clamp(solarDistance * KilometersPerKiloparsec * .02, 149_597_870.7, 1e18);
        var camera = new NavigationCamera(World(eye), range, 0, 0, null, false) { Placement = new(default, forward, up) };
        return new(camera, a.Field + (b.Field - a.Field) * t, solarDistance * GalacticLight.KiloparsecLightYears,
            (eye - _andromedaCentre).Length * GalacticLight.KiloparsecLightYears);
    }

    private Vector3d World(Vector3d galactocentric) => _stellarOrigin +
        GalacticLight.ToEquatorial.Transform(galactocentric - GalacticLight.SunKiloparsecs) * KilometersPerKiloparsec;
}
