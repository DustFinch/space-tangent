// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;

namespace SpaceTangent.Application;

/// <summary>A real imported comet observed during a calculated dark-sky interval.</summary>
public sealed class HalleyExperience
{
    public static DateOnly ApparitionDate { get; } = new(1986, 4, 8);
    public static EarthSite SidingSpring { get; } = new(-31.2733, 149.0644, 1.165);
    public static EarthSite LaSilla { get; } = new(-29.2567, -70.7346, 2.4);
    public const double DurationSeconds = 120;
    public ObjectId Comet { get; }
    public EarthSite Site { get; }
    public JourneyTimeline Timeline { get; }
    public double PeakAltitudeDegrees { get; }
    private readonly DeltaTModel _deltaT;

    private HalleyExperience(ObjectId comet, EarthSite site, DeltaTModel deltaT, JulianInstant start,
        JulianInstant peak, JulianInstant end, double altitude)
    {
        Comet = comet; Site = site; _deltaT = deltaT; PeakAltitudeDegrees = altitude;
        Timeline = new([
            new("dark-sky", "A comet in the southern sky", "A clear-sky view of the 1986 apparition. The imported orbit determines the nucleus position; tail shape and brightness are illustrative.", 0, start),
            new("tracking", "Follow the comet", "The Earth rotates beneath the comet. Tracking keeps the nucleus centred while the surrounding stars move.", 30, start.AddSeconds(Seconds(peak, start) * .5)),
            new("best-view", "The best view tonight", "Dust and ion tails point away from the Sun. They do not simply trail behind the comet's orbital motion.", 60, peak),
            new("departure", "Watch the changing sky", "Pause, move the time slider or compare the three-dimensional view. Escape stops the presentation without moving the other camera.", DurationSeconds, end)
        ]);
    }

    internal static InstalledSscBody? ImportedComet(SimulationWorld world) =>
        world.SscBodies.FirstOrDefault(body => body.Kind == CatalogueKind.Comet &&
            body.Definition.Names.Split(':').Any(name => name.Equals("Halley", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("1P Halley", StringComparison.OrdinalIgnoreCase) || name.Equals("1P/Halley", StringComparison.OrdinalIgnoreCase)));

    /// <summary>Find the highest dark-sky position in the selected UTC day and a contiguous visible interval.</summary>
    public static HalleyExperience Find(SimulationWorld world, DateOnly date, EarthSite site,
        DeltaTModel deltaT, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!site.IsValid() || site.HeightKilometers > 100) throw new ArgumentOutOfRangeException(nameof(site));
        var from = TimeConversion.FromUtc(new(date), TimeScale.Tdb);
        var to = TimeConversion.FromUtc(new(date.AddDays(1)), TimeScale.Tdb);
        if (from.CompareTo(world.Ephemeris.Start) < 0 || to.CompareTo(world.Ephemeris.End) > 0)
            throw new OperationUnavailableException("This date is outside the installed ephemeris coverage.");
        var body = ImportedComet(world)
            ?? throw new OperationUnavailableException("Install an original Halley comet catalogue to start this journey.");
        JulianInstant? peak = null;
        double altitude = -90;
        for (int minute = 0; minute < 1440; minute += 10)
        {
            var epoch = from.AddSeconds(minute * 60);
            if (Visible(epoch) is { } current && current > altitude) { peak = epoch; altitude = current; }
        }
        if (peak is not { } best)
            throw new OperationUnavailableException("The imported comet is not above 15° in a dark sky at this site on this UTC date. Try 8 April 1986 at Siding Spring or La Silla.");
        var start = best; var end = best;
        for (int direction = -1; direction <= 1; direction += 2)
            for (int minute = 10; minute <= 90; minute += 10)
            {
                var epoch = best.AddSeconds(direction * minute * 60);
                if (epoch.CompareTo(from) < 0 || epoch.CompareTo(to) > 0 || Visible(epoch) is null) break;
                if (direction < 0) start = epoch; else end = epoch;
            }
        if (Seconds(end, start) < 1200)
            throw new OperationUnavailableException("The dark-sky interval is too short for this journey. Try another date or site.");
        return new(body.Id, site, deltaT, start, best, end, altitude);

        double? Visible(JulianInstant epoch)
        {
            cancellation.ThrowIfCancellationRequested();
            var snapshot = world.AlmanacGraph.Evaluate(epoch, deltaT);
            if (!snapshot.TryState(body.Id, out var comet) || snapshot.SolarSystem is not { } sample) return null;
            if (CometTailShape.Sample(comet, sample.Sun, body.Definition.RadiusKilometers) is null) return null;
            var light = EarthSurfaceLighting.Sample(sample, site, deltaT);
            if (light.SolarAltitudeRadians > -12 * Math.PI / 180) return null;
            var horizontal = EarthObserving.HorizontalDirection(light, ApparentSky.BodyOffset(comet, sample.Earth, light.PositionKilometers));
            return horizontal is { AltitudeDegrees: >= 15 } value ? value.AltitudeDegrees : null;
        }
    }

    public NavigationCamera TailCamera(SimulationWorld world, JulianInstant epoch, bool oblique)
    {
        var snapshot = world.Graph.Evaluate(epoch, _deltaT);
        if (!snapshot.TryState(Comet, out var comet) || snapshot.SolarSystem is not { } sample ||
            CometTailShape.Sample(comet, sample.Sun, world.TargetRadiusKilometers(Comet)) is not { } tail)
            throw new OperationUnavailableException("The imported comet has no state at this time.");
        var normal = Vector3d.Cross(tail.Away, tail.Trail);
        if (normal.Length < 1e-8) throw new OperationUnavailableException("The comet direction is unavailable.");
        normal /= normal.Length;
        var line = oblique ? normal * .6 + tail.Away * .8 : normal;
        var offset = (tail.Away * .7 + line * 3.25) * tail.LengthKilometers;
        return new NavigationCamera(comet.PositionKilometers, offset.Length, 0, 0, Comet, true)
            { Placement = new(offset, line * -1, tail.Trail) };
    }

    public EarthObserverCamera CameraAt(SimulationWorld world, JulianInstant epoch, string name)
    {
        var snapshot = world.Graph.Evaluate(epoch, _deltaT);
        if (!snapshot.TryState(Comet, out var comet) || snapshot.SolarSystem is not { } sample)
            throw new OperationUnavailableException("The imported comet has no state at this time.");
        var light = EarthSurfaceLighting.Sample(sample, Site, _deltaT);
        var horizontal = EarthObserving.HorizontalDirection(light, ApparentSky.BodyOffset(comet, sample.Earth, light.PositionKilometers))
            ?? throw new OperationUnavailableException("The comet direction is unavailable.");
        return new(Site, horizontal.AzimuthDegrees ?? 180, horizontal.AltitudeDegrees)
        { ApparentPlaces = true, MoonScale = 1, CivilClock = new(name, "Etc/UTC", 0) };
    }

    private static double Seconds(JulianInstant a, JulianInstant b) =>
        (double)a.DifferenceNanoseconds(b) / JulianInstant.NanosecondsPerSecond;
}
