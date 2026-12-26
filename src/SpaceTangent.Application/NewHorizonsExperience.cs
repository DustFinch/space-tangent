// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;

namespace SpaceTangent.Application;

public readonly record struct MissionJourneyView(JulianInstant Epoch, NavigationCamera Camera,
    ObjectId LookingAt, double DistanceKilometers, double FieldOfViewDegrees, bool Turning,
    double RelativeSpeedKilometersPerSecond, double SecondsToEncounter);
public sealed record JourneyPath(string Name, IReadOnlyList<Vector3d> PointsKilometers, Vector3d Color);

/// <summary>A full or condensed presentation following an installed spacecraft trajectory.</summary>
public sealed class NewHorizonsExperience
{
    public const double DurationSeconds = 900;
    public const double ShortSeconds = 90;
    public static ObjectId Jupiter { get; } = new("sol/jupiter");
    public static JulianInstant JupiterEncounter { get; } = Utc(2007, 2, 28, 5, 43, 40);
    public static JulianInstant PlutoEncounter { get; } = Utc(2015, 7, 14, 11, 49, 57);
    public ObjectId Spacecraft { get; }
    public JourneyTimeline Timeline { get; }
    public Vector3d JupiterPassKilometers { get; private set; }
    public Vector3d PlutoPassKilometers { get; private set; }
    public IReadOnlyList<JourneyPath> OverviewPaths { get; private set; } = [];

    private NewHorizonsExperience(ObjectId spacecraft, bool condensed)
    {
        Spacecraft = spacecraft;
        Timeline = new([
            new("nh-departure", "Leaving Earth", "Ride alongside the spacecraft after launch. Positions follow the installed trajectory; camera pointing is illustrative, not reconstructed attitude.", 0, Utc(2006, 1, 20)),
            new("nh-cruise", "Across the inner Solar System", "More than a year passes on the way to Jupiter. Presentation seconds and physical UTC time are different clocks.", 100, Utc(2006, 4, 8)),
            new("nh-jupiter-approach", "Approaching Jupiter", "The presentation slows for the gravity assist. The real flyby remains more than two million kilometres from Jupiter.", 220, JupiterEncounter.AddSeconds(-86400)),
            new("nh-jupiter", "Jupiter gravity assist", "28 February 2007: Jupiter bends the trajectory and increases the spacecraft's outward speed. The visible planet retains its physical size.", 280, JupiterEncounter),
            new("nh-jupiter-departure", "Leaving Jupiter behind", "Look back as Jupiter recedes. The spacecraft follows the reconstructed outbound path.", 340, JupiterEncounter.AddSeconds(86400)),
            new("nh-outer-cruise", "Eight years towards Pluto", "The long cruise is compressed. This is the actual transfer, not a straight line between the planets.", 430, Utc(2008, 1, 1)),
            new("nh-pluto-approach", "Approaching Pluto", "The camera turns towards Pluto and slows to show the encounter. The separate Pluto centre kernel prevents confusing the planet with its system barycentre.", 650, PlutoEncounter.AddSeconds(-86400)),
            new("nh-pluto-inbound", "The final hours", "Pluto grows from a distant point into a world. The field of view adapts to keep its physical globe readable.", 720, PlutoEncounter.AddSeconds(-7200)),
            new("nh-pluto", "Closest approach to Pluto", "14 July 2015: about 12,500 kilometres above Pluto's surface. Pause and inspect the encounter, or scrub backwards.", 780, PlutoEncounter),
            new("nh-pluto-outbound", "Beyond Pluto", "The camera looks back from the departing spacecraft. Its pointing is illustrative; the trajectory remains data driven.", 840, PlutoEncounter.AddSeconds(7200)),
            new("nh-end", "Into the Kuiper Belt", "The first Pluto encounter is complete. Stop here, restart, or compare the wider Solar System view.", DurationSeconds, Utc(2015, 9, 1))
        ]);
        if (condensed) Timeline = new(Timeline.Chapters.Select(c => c with { Seconds = c.Seconds * ShortSeconds / DurationSeconds }));
    }

    internal static CatalogueObject? ImportedMission(SimulationWorld world) =>
        world.Catalogue.Objects.FirstOrDefault(body => body.Kind == CatalogueKind.Spacecraft &&
            body.Name.Replace(" ", "", StringComparison.Ordinal).Equals("NewHorizons", StringComparison.OrdinalIgnoreCase));

    internal static string? MissingKernel(SimulationWorld world) =>
        PlanetEphemerides.CenterAt(world.Planets, Jupiter, JupiterEncounter)?.RequiredKernel ??
        PlanetEphemerides.CenterAt(world.Planets, NaturalBodyCatalogue.PlutoId, PlutoEncounter)?.RequiredKernel;

    public static NewHorizonsExperience Create(SimulationWorld world, CancellationToken cancellation = default, bool condensed = false)
    {
        ArgumentNullException.ThrowIfNull(world);
        cancellation.ThrowIfCancellationRequested();
        var target = ImportedMission(world)
            ?? throw new OperationUnavailableException("Install the New Horizons reconstructed SPICE catalogue to start this journey.");
        if (MissingKernel(world) is { } kernel)
            throw new OperationUnavailableException($"Install {kernel} in the planet data directory for a correctly centred flyby.");
        var journey = new NewHorizonsExperience(target.Id, condensed);
        // Check the whole transfer, including every chapter; unavailable inputs never start playback.
        var missionPoints = new List<Vector3d>();
        foreach (double seconds in Enumerable.Range(0, 257).Select(i => i * journey.Timeline.DurationSeconds / 256)
                     .Concat(journey.Timeline.Chapters.Select(chapter => chapter.Seconds)))
        {
            cancellation.ThrowIfCancellationRequested();
            var view = journey.ViewAt(world, seconds);
            if (view.Epoch == JupiterEncounter) journey.JupiterPassKilometers = view.Camera.AnchorKilometers;
            if (view.Epoch == PlutoEncounter) journey.PlutoPassKilometers = view.Camera.AnchorKilometers;
            if (missionPoints.Count < 257) missionPoints.Add(view.Camera.AnchorKilometers);
        }
        var paths = new List<JourneyPath> { new("New Horizons", missionPoints.AsReadOnly(), new(1, .7, .2)) };
        var sun = world.Ephemeris.Sample(PlutoEncounter).Sun.PositionKilometers;
        foreach (var planet in PlanetCatalogue.Planets)
        {
            double half = planet.PeriodDays * 43200;
            var start = PlutoEncounter.AddSeconds(-half); var end = PlutoEncounter.AddSeconds(half);
            if (start.CompareTo(world.Ephemeris.Start) < 0) start = world.Ephemeris.Start;
            if (end.CompareTo(world.Ephemeris.End) > 0) end = world.Ephemeris.End;
            double span = (double)end.DifferenceNanoseconds(start) / JulianInstant.NanosecondsPerSecond;
            var points = new Vector3d[121];
            for (int i = 0; i < points.Length; i++)
            {
                cancellation.ThrowIfCancellationRequested();
                var sample = world.Ephemeris.Sample(i == 120 ? end : start.AddSeconds(span * i / 120));
                points[i] = sun + sample.RelativeState(planet.SystemId, SolarSystemSample.SunId).PositionKilometers;
            }
            var color = new Vector3d(Convert.ToInt32(planet.Color[..2], 16) / 255d,
                Convert.ToInt32(planet.Color[2..4], 16) / 255d, Convert.ToInt32(planet.Color[4..6], 16) / 255d);
            paths.Add(new(planet.Name, Array.AsReadOnly(points), color));
        }
        journey.OverviewPaths = paths.AsReadOnly();
        return journey;
    }

    public MissionJourneyView ViewAt(SimulationWorld world, double seconds)
    {
        ArgumentNullException.ThrowIfNull(world);
        var epoch = Timeline.At(seconds).Epoch!.Value;
        seconds *= DurationSeconds / Timeline.DurationSeconds;
        if (epoch.CompareTo(world.Ephemeris.Start) < 0 || epoch.CompareTo(world.Ephemeris.End) > 0)
            throw new OperationUnavailableException("The installed ephemeris does not cover this mission interval.");
        var snapshot = world.Graph.Evaluate(epoch);
        var lookingAt = seconds < 100 ? SolarSystemSample.EarthId : seconds < 430 ? Jupiter : NaturalBodyCatalogue.PlutoId;
        if (!snapshot.TryState(Spacecraft, out var craft) || !snapshot.TryState(lookingAt, out var planet))
            throw new OperationUnavailableException("The imported trajectory or encounter body has no state at this time. Install the complete reconstructed mission data.");
        // A small offset rides beside the probe. No spacecraft attitude is inferred from its orbit.
        var pole = new Vector3d(0, -Math.Sin(EclipticJ2000.ObliquityRadians), Math.Cos(EclipticJ2000.ObliquityRadians));
        var offset = pole * .025;
        var ray = planet.PositionKilometers - craft.PositionKilometers - offset;
        double distance = ray.Length;
        if (!double.IsFinite(distance) || distance <= world.TargetRadiusKilometers(lookingAt))
            throw new OperationUnavailableException("The mission camera would be inside the encounter body.");
        var forward = ray / distance;
        double field = Field(lookingAt, distance);
        bool turning = seconds is > 90 and < 110 or > 420 and < 440;
        if (turning)
        {
            bool first = seconds < 110;
            ObjectId from = first ? SolarSystemSample.EarthId : Jupiter;
            ObjectId to = first ? Jupiter : NaturalBodyCatalogue.PlutoId;
            double fraction = (seconds - (first ? 90 : 420)) / 20;
            fraction = fraction * fraction * (3 - 2 * fraction);
            var a = Ray(from); var b = Ray(to);
            var left = a / a.Length; var right = b / b.Length;
            var axis = Vector3d.Cross(left, right);
            if (axis.Length < 1e-10) axis = Vector3d.Cross(left, pole);
            if (axis.Length < 1e-10) axis = Vector3d.Cross(left, new(1, 0, 0));
            axis /= axis.Length;
            double angle = Math.Acos(Math.Clamp(Vector3d.Dot(left, right), -1, 1)) * fraction;
            forward = left * Math.Cos(angle) + Vector3d.Cross(axis, left) * Math.Sin(angle);
            forward /= forward.Length;
            field = Field(from, a.Length) * (1 - fraction) + Field(to, b.Length) * fraction;
        }
        var up = pole - forward * Vector3d.Dot(pole, forward);
        if (up.Length < 1e-6) up = new Vector3d(1, 0, 0) - forward * forward.X;
        up /= up.Length;
        var camera = new NavigationCamera(craft.PositionKilometers, .025, 0, 0, Spacecraft, true)
            { Placement = new(offset, forward, up) };
        var encounter = lookingAt == NaturalBodyCatalogue.PlutoId ? PlutoEncounter : JupiterEncounter;
        return new(epoch, camera, lookingAt, distance, field, turning,
            (craft.VelocityKilometersPerSecond - planet.VelocityKilometersPerSecond).Length,
            (double)encounter.DifferenceNanoseconds(epoch) / JulianInstant.NanosecondsPerSecond);

        Vector3d Ray(ObjectId id) => snapshot.TryState(id, out var state)
            ? state.PositionKilometers - craft.PositionKilometers - offset
            : throw new OperationUnavailableException("An encounter body is unavailable during the camera turn.");
        double Field(ObjectId id, double range) => Math.Clamp(
            2 * Math.Asin(Math.Clamp(world.TargetRadiusKilometers(id) / range, 0, 1)) * 180 / Math.PI * 3.2, 5, 55);
    }

    private static JulianInstant Utc(int year, int month, int day, int hour = 0, int minute = 0, int second = 0) =>
        TimeConversion.FromUtc(new(new DateOnly(year, month, day), hour, minute, second), TimeScale.Tdb);
}
