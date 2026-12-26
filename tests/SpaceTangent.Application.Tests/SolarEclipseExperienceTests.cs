// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class SolarEclipseExperienceTests
{
    private static readonly DateOnly Date = SolarEclipseExperience.April2024;
    private static readonly JulianInstant From = TimeConversion.FromUtc(new(Date), TimeScale.Tdb);
    private static readonly JulianInstant Peak = From.AddSeconds(13 * 3600 + 120);

    private static SolarEclipseExperience Story(bool central = true, bool clipped = false)
    {
        var partial = new ObservationInterval(clipped ? null : From.AddSeconds(12 * 3600), Peak,
            clipped ? null : From.AddSeconds(14 * 3600));
        ObservationInterval? total = central ? new(From.AddSeconds(13 * 3600), Peak, From.AddSeconds(13 * 3600 + 240)) : null;
        return new(Date, SolarEclipseExperience.Dallas,
            new(partial, total, central ? EclipseClass.Total : EclipseClass.Partial, central ? 1 : .8, 60),
            From, From.AddSeconds(86400), DeltaTModel.MorrisonStephenson2004);
    }

    [Fact]
    public void TheFullTourHasPhysicalEndpointsAndSlowsDownDuringTotality()
    {
        var story = Story();
        Assert.Equal(From.AddSeconds(12 * 3600 - 60), story.EpochAt(0));
        Assert.Equal(From.AddSeconds(14 * 3600 + 60), story.EpochAt(120));
        Assert.Equal(Peak, story.EpochAt(60));
        Assert.Equal(From.AddSeconds(13 * 3600), story.EpochAt(40));
        Assert.Equal(From.AddSeconds(13 * 3600 + 240), story.EpochAt(80));
        Assert.True(Seconds(story.EpochAt(20), story.EpochAt(19)) >
            Seconds(story.EpochAt(60), story.EpochAt(59)) * 10);
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void ScrubbingIsMonotonicAndContactTimesRoundTrip(bool central)
    {
        var story = Story(central);
        var previous = story.Start;
        for (int i = 0; i <= 240; i++)
        {
            double elapsed = i / 2d;
            var epoch = story.EpochAt(elapsed);
            Assert.True(epoch.CompareTo(previous) >= 0);
            Assert.InRange(Math.Abs(story.SecondsAt(epoch) - elapsed), 0, 1e-6);
            previous = epoch;
        }
        foreach (var moment in story.Moments)
            Assert.InRange(Math.Abs(Seconds(story.EpochAt(story.SecondsAt(moment.Epoch)), moment.Epoch)), 0, 1e-6);
    }

    [Fact]
    public void PartialEclipsesDoNotInventCentralContacts()
    {
        var story = Story(false);
        Assert.Equal(new[] { EclipseMomentKind.FirstContact, EclipseMomentKind.Maximum, EclipseMomentKind.LastContact },
            story.Moments.Select(moment => moment.Kind));
        Assert.Equal(EclipseStage.Before, story.StageAt(story.Start));
        Assert.Equal(EclipseStage.PartialIngress, story.StageAt(Peak));
        Assert.Equal(EclipseStage.PartialEgress, story.StageAt(Peak.AddSeconds(1)));
        Assert.Equal(EclipseStage.After, story.StageAt(story.End));
    }

    [Fact]
    public void TotalityIsBoundedByItsCalculatedContacts()
    {
        var story = Story();
        Assert.Equal(EclipseStage.PartialIngress, story.StageAt(From.AddSeconds(13 * 3600 - 1)));
        Assert.Equal(EclipseStage.Central, story.StageAt(From.AddSeconds(13 * 3600)));
        Assert.Equal(EclipseStage.Central, story.StageAt(Peak));
        Assert.Equal(EclipseStage.PartialEgress, story.StageAt(From.AddSeconds(13 * 3600 + 241)));
    }

    [Fact]
    public void MissingContactsStayMissingAndClippedToursStayInsideTheSearchWindow()
    {
        var story = Story(false, true);
        Assert.Single(story.Moments);
        Assert.Equal(From, story.Start);
        Assert.Equal(From.AddSeconds(86400), story.End);
        Assert.Equal(0, story.SecondsAt(From.AddSeconds(-1)));
        Assert.Equal(120, story.SecondsAt(story.End.AddSeconds(1)));
    }

    [Theory]
    [InlineData(-1)] [InlineData(121)] [InlineData(double.NaN)] [InlineData(double.PositiveInfinity)]
    public void InvalidPresentationTimesAreRejected(double seconds) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Story().EpochAt(seconds));

    [SolarDataFact]
    public void DallasHasThePublishedApril2024TotalPhaseAndTheCameraFacesTheSun()
    {
        var ephemeris = Model();
        var story = SolarEclipseExperience.Find(ephemeris, Date, SolarEclipseExperience.Dallas,
            DeltaTModel.MorrisonStephenson2004)!;
        Assert.NotNull(story);
        Assert.Equal(EclipseClass.Total, story.Eclipse.Class);
        Assert.InRange(story.Eclipse.Obscuration, .99999, 1);
        // NASA city table for Dallas (CDT + 5 h), published to the minute.
        // https://science.nasa.gov/eclipses/future-eclipses/eclipse-2024/where-when/
        var times = new[] { (17, 23), (18, 40), (18, 42), (18, 44), (20, 2) };
        Assert.Equal(times.Length, story.Moments.Count);
        foreach (var (moment, time) in story.Moments.Zip(times))
        {
            var reference = TimeConversion.FromUtc(new(Date, time.Item1, time.Item2), TimeScale.Tdb);
            Assert.InRange(Math.Abs(Seconds(moment.Epoch, reference)), 0, 60);
            var sample = ephemeris.Sample(moment.Epoch);
            var site = EarthSurfaceLighting.Sample(sample, story.Site, DeltaTModel.MorrisonStephenson2004);
            var sun = ApparentSky.BodyOffset(sample.Sun, sample.Earth, site.PositionKilometers);
            var moon = ApparentSky.BodyOffset(sample.Moon, sample.Earth, site.PositionKilometers);
            double solar = Math.Asin(SolarOccultation.SunRadiusKilometers / sun.Length);
            double lunar = Math.Asin(EarthSurfaceLighting.MoonRadiusKilometers / moon.Length);
            Assert.InRange(2 * solar * 180 / Math.PI, .52, .54);
            Assert.InRange(2 * lunar * 180 / Math.PI, .55, .58);
            double separation = Math.Acos(Vector3d.Dot(sun / sun.Length, moon / moon.Length));
            if (moment.Kind == EclipseMomentKind.Maximum)
                Assert.True(separation < lunar - solar);
            else
            {
                double tangent = moment.Kind is EclipseMomentKind.FirstContact or EclipseMomentKind.LastContact
                    ? solar + lunar : lunar - solar;
                Assert.InRange(Math.Abs(separation - tangent), 0, 0.00001);
            }
        }
        var central = story.Eclipse.Central!.Value;
        Assert.InRange(Seconds(central.Last!.Value, central.First!.Value), 200, 260);
        var camera = story.SunCamera(ephemeris, story.Eclipse.Partial.Peak, "Dallas");
        Assert.True(camera.IsValid());
        Assert.True(camera.ApparentPlaces);
        Assert.Equal(1d, camera.MoonScale);
        Assert.Equal(story.Site, camera.Site);
        Assert.InRange(camera.ElevationDegrees, 60, 70);
        var east = story.SunCamera(ephemeris, story.Eclipse.Partial.Peak, SolarEclipseExperience.NewYork, "New York");
        Assert.Equal(SolarEclipseExperience.NewYork, east.Site);
        Assert.NotEqual(east.AzimuthDegrees, camera.AzimuthDegrees);
        var orbit = story.EarthCamera(ephemeris, story.Eclipse.Partial.Peak);
        Assert.True(orbit.IsValid());
        Assert.Equal(SolarSystemSample.EarthId, orbit.Target);
        Assert.Equal(ephemeris.Sample(story.Eclipse.Partial.Peak).Earth.PositionKilometers, orbit.AnchorKilometers);
        Assert.NotEqual(orbit.Placement, story.EarthCamera(ephemeris, story.Start).Placement);
    }

    [SolarDataFact]
    public void NewYorkIsPartialAndAnOrdinaryDayDoesNotBecomeAnEclipse()
    {
        var ephemeris = Model();
        var partial = SolarEclipseExperience.Find(ephemeris, Date, SolarEclipseExperience.NewYork,
            DeltaTModel.MorrisonStephenson2004)!;
        Assert.Equal(EclipseClass.Partial, partial.Eclipse.Class);
        Assert.Null(partial.Eclipse.Central);
        Assert.InRange(partial.Eclipse.Obscuration, .8, .99);
        Assert.Null(SolarEclipseExperience.Find(ephemeris, Date.AddDays(1), SolarEclipseExperience.Dallas,
            DeltaTModel.MorrisonStephenson2004));
        Assert.Throws<OperationCanceledException>(() => SolarEclipseExperience.Find(ephemeris, Date,
            SolarEclipseExperience.Dallas, DeltaTModel.FixedOffset, new CancellationToken(true)));
    }

    [Fact]
    public void InvalidSitesAndDatesOutsideTheModelFailBeforeSearching()
    {
        var ephemeris = new SharedClockTests.StaticEphemeris();
        Assert.Throws<ArgumentOutOfRangeException>(() => SolarEclipseExperience.Find(ephemeris, Date,
            new(100, 0, 0), DeltaTModel.FixedOffset));
        Assert.Throws<ArgumentNullException>(() => SolarEclipseExperience.Find(null!, Date,
            SolarEclipseExperience.Dallas, DeltaTModel.FixedOffset));
        Assert.Throws<ArgumentOutOfRangeException>(() => SolarEclipseExperience.Find(ephemeris, new(1, 1, 1),
            SolarEclipseExperience.Dallas, DeltaTModel.FixedOffset));
        Assert.Throws<OperationUnavailableException>(() => SolarEclipseExperience.Find(new UncoveredEphemeris(), Date,
            SolarEclipseExperience.Dallas, DeltaTModel.FixedOffset));
    }

    private static De440Ephemeris Model() => De440Ephemeris.Load(Environment.GetEnvironmentVariable("SPACETANGENT_DE440")!);
    private static double Seconds(JulianInstant a, JulianInstant b) =>
        (double)a.DifferenceNanoseconds(b) / JulianInstant.NanosecondsPerSecond;
    private sealed class UncoveredEphemeris : ISolarSystemEphemeris
    {
        public JulianInstant Start => From.AddSeconds(86400);
        public JulianInstant End => From.AddSeconds(172800);
        public SolarSystemSample Sample(JulianInstant epoch) => throw new InvalidOperationException("An uncovered date must not be sampled.");
    }
    private sealed class SolarDataFactAttribute : FactAttribute
    {
        public SolarDataFactAttribute()
        { if (!File.Exists(Environment.GetEnvironmentVariable("SPACETANGENT_DE440"))) Skip = "Set the pinned DE440 model for local eclipse acceptance."; }
    }
}
