// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;

namespace SpaceTangent.Application;

public enum EclipseMomentKind { FirstContact, CentralBegin, Maximum, CentralEnd, LastContact }
public enum EclipseStage { Before, PartialIngress, Central, PartialEgress, After }
public readonly record struct EclipseMoment(EclipseMomentKind Kind, JulianInstant Epoch);

/// <summary>A local solar eclipse and a two-minute tour that slows down during its central phase.</summary>
public sealed class SolarEclipseExperience
{
    public const double DurationSeconds = 120;
    public static DateOnly April2024 { get; } = new(2024, 4, 8);
    public static EarthSite Dallas { get; } = new(32.7767, -96.7970, .13);
    public static EarthSite NewYork { get; } = new(40.7128, -74.0060, .01);
    private readonly (double Seconds, JulianInstant Epoch)[] _timeline;
    private readonly DeltaTModel _deltaT;

    public DateOnly Date { get; }
    public EarthSite Site { get; }
    public SolarEclipseEvent Eclipse { get; }
    public IReadOnlyList<EclipseMoment> Moments { get; }
    public JulianInstant Start => _timeline[0].Epoch;
    public JulianInstant End => _timeline[^1].Epoch;

    internal SolarEclipseExperience(DateOnly date, EarthSite site, SolarEclipseEvent eclipse,
        JulianInstant from, JulianInstant to, DeltaTModel deltaT)
    {
        Date = date; Site = site; Eclipse = eclipse; _deltaT = deltaT;
        var moments = new List<EclipseMoment>();
        Add(EclipseMomentKind.FirstContact, eclipse.Partial.First);
        Add(EclipseMomentKind.CentralBegin, eclipse.Central?.First);
        Add(EclipseMomentKind.Maximum, eclipse.Partial.Peak);
        Add(EclipseMomentKind.CentralEnd, eclipse.Central?.Last);
        Add(EclipseMomentKind.LastContact, eclipse.Partial.Last);
        Moments = moments.AsReadOnly();
        var first = eclipse.Partial.First ?? from;
        var last = eclipse.Partial.Last ?? to;
        var start = first.AddSeconds(-60).CompareTo(from) < 0 ? from : first.AddSeconds(-60);
        var end = last.AddSeconds(60).CompareTo(to) > 0 ? to : last.AddSeconds(60);
        _timeline = eclipse.Central is { First: { } centralFirst, Last: { } centralLast }
            ? [(0, start), (5, first), (40, centralFirst), (60, eclipse.Partial.Peak),
                (80, centralLast), (115, last), (DurationSeconds, end)]
            : [(0, start), (5, first), (60, eclipse.Partial.Peak), (115, last), (DurationSeconds, end)];

        void Add(EclipseMomentKind kind, JulianInstant? epoch)
        { if (epoch is { } value) moments.Add(new(kind, value)); }
    }

    public static SolarEclipseExperience? Find(ISolarSystemEphemeris ephemeris, DateOnly date, EarthSite site,
        DeltaTModel deltaT, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(ephemeris);
        if (!site.IsValid() || site.HeightKilometers > 100) throw new ArgumentOutOfRangeException(nameof(site));
        var from = TimeConversion.FromUtc(new(date), TimeScale.Tdb);
        var to = TimeConversion.FromUtc(new(date.AddDays(1)), TimeScale.Tdb);
        if (from.CompareTo(ephemeris.Start) < 0 || to.CompareTo(ephemeris.End) > 0)
            throw new OperationUnavailableException("This date is outside the installed ephemeris coverage.");
        var events = ObservationEventSearch.FindSolarEclipses(ephemeris, site, deltaT, from, to, cancellation);
        return events.Count == 0 ? null : new(date, site, events[0], from, to, deltaT);
    }

    /// <summary>Maps presentation seconds to physical time without changing any simulation playback rate.</summary>
    public JulianInstant EpochAt(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds is < 0 or > DurationSeconds)
            throw new ArgumentOutOfRangeException(nameof(seconds));
        if (seconds == DurationSeconds) return End;
        for (int i = 1; i < _timeline.Length; i++)
        {
            var (right, epoch) = _timeline[i];
            if (seconds > right) continue;
            var (left, previous) = _timeline[i - 1];
            return previous.AddSeconds(SecondsBetween(epoch, previous) * ((seconds - left) / (right - left)));
        }
        return End;
    }

    public double SecondsAt(JulianInstant epoch)
    {
        if (epoch.CompareTo(Start) <= 0) return 0;
        if (epoch.CompareTo(End) >= 0) return DurationSeconds;
        for (int i = 1; i < _timeline.Length; i++)
        {
            var (right, next) = _timeline[i];
            if (epoch.CompareTo(next) > 0) continue;
            var (left, previous) = _timeline[i - 1];
            double span = SecondsBetween(next, previous);
            return span <= 0 ? right : left + (right - left) * SecondsBetween(epoch, previous) / span;
        }
        return DurationSeconds;
    }

    public EclipseStage StageAt(JulianInstant epoch)
    {
        if (Eclipse.Partial.First is { } first && epoch.CompareTo(first) < 0) return EclipseStage.Before;
        if (Eclipse.Partial.Last is { } last && epoch.CompareTo(last) > 0) return EclipseStage.After;
        if (Eclipse.Central is { } central &&
            (central.First is not { } begin || epoch.CompareTo(begin) >= 0) &&
            (central.Last is not { } end || epoch.CompareTo(end) <= 0)) return EclipseStage.Central;
        return epoch.CompareTo(Eclipse.Partial.Peak) <= 0 ? EclipseStage.PartialIngress : EclipseStage.PartialEgress;
    }

    public EarthObserverCamera SunCamera(ISolarSystemEphemeris ephemeris, JulianInstant epoch, string name)
        => SunCamera(ephemeris, epoch, Site, name);

    public EarthObserverCamera SunCamera(ISolarSystemEphemeris ephemeris, JulianInstant epoch, EarthSite site, string name)
    {
        var sample = ephemeris.Sample(epoch);
        // Use the same light-time/aberration approximation as the ground renderer.
        var light = EarthSurfaceLighting.Sample(sample, site, _deltaT);
        var direction = ApparentSky.BodyOffset(sample.Sun, sample.Earth, light.PositionKilometers);
        var horizontal = EarthObserving.HorizontalDirection(light, direction)
            ?? throw new OperationUnavailableException("The Sun direction is unavailable at this site.");
        return new(site, horizontal.AzimuthDegrees ?? 180, horizontal.AltitudeDegrees)
        {
            MoonScale = 1, ApparentPlaces = true,
            CivilClock = new(name, "Etc/UTC", 0)
        };
    }

    // An illustrative high viewpoint above the ground observer. Follow Earth's
    // rotation at the event epoch without advancing a second presentation clock.
    public NavigationCamera EarthCamera(ISolarSystemEphemeris ephemeris, JulianInstant epoch)
    {
        var sample = ephemeris.Sample(epoch);
        var light = EarthSurfaceLighting.Sample(sample, Site, _deltaT);
        var outward = light.PositionKilometers / light.PositionKilometers.Length;
        var axis = Math.Abs(outward.Z) < .99 ? new Vector3d(0, 0, 1) : new Vector3d(1, 0, 0);
        var north = axis - outward * Vector3d.Dot(outward, axis);
        const double range = 31500;
        return new(sample.Earth.PositionKilometers, range, 0, 0, SolarSystemSample.EarthId, true)
        {
            Placement = new(outward * range, outward * -1, north / north.Length)
        };
    }

    private static double SecondsBetween(JulianInstant first, JulianInstant second) =>
        (double)first.DifferenceNanoseconds(second) / JulianInstant.NanosecondsPerSecond;
}
