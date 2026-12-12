// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Addons;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class HalleyExperienceTests
{
    [CometDataFact]
    public void Original1986CometIsVisibleFromBothSouthernSitesAndHasContinuousTime()
    {
        var world = World();
        foreach (var site in new[] { HalleyExperience.SidingSpring, HalleyExperience.LaSilla })
        {
            var story = HalleyExperience.Find(world, HalleyExperience.ApparitionDate, site, DeltaTModel.MorrisonStephenson2004);
            Assert.Contains("halley", story.Comet.Value, StringComparison.OrdinalIgnoreCase);
            Assert.InRange(story.PeakAltitudeDegrees, 15, 90);
            var previous = story.Timeline.At(0).Epoch!.Value;
            for (int second = 0; second <= HalleyExperience.DurationSeconds; second += 10)
            {
                var epoch = story.Timeline.At(second).Epoch!.Value;
                Assert.True(epoch.CompareTo(previous) >= 0);
                var camera = story.CameraAt(world, epoch, "Witness");
                Assert.True(camera.IsValid());
                Assert.InRange(camera.ElevationDegrees, 15, 90);
                Assert.Equal(site, camera.Site);
                Assert.Equal(new ObserverSiteClock("Witness", "Etc/UTC", 0), camera.CivilClock);
                previous = epoch;
            }
            var snapshot = world.Graph.Evaluate(story.Timeline.At(60).Epoch!.Value);
            Assert.True(snapshot.TryState(story.Comet, out var comet));
            double earthDistance = (comet - snapshot.SolarSystem!.Value.Earth).PositionKilometers.Length;
            Assert.InRange(earthDistance / 149_597_870.7, .35, .6);
        }
    }

    [CometDataFact]
    public void MissingDataUnsupportedDatesInvalidSitesAndCancellationAreExplicit()
    {
        var world = World(); var date = HalleyExperience.ApparitionDate;
        Assert.Throws<OperationUnavailableException>(() => HalleyExperience.Find(new(world.Ephemeris, []), date,
            HalleyExperience.SidingSpring, DeltaTModel.FixedOffset));
        Assert.Throws<OperationUnavailableException>(() => HalleyExperience.Find(world, new(2200, 1, 1),
            HalleyExperience.SidingSpring, DeltaTModel.FixedOffset));
        Assert.Throws<ArgumentOutOfRangeException>(() => HalleyExperience.Find(world, date, new(100, 0, 0), DeltaTModel.FixedOffset));
        Assert.Throws<OperationCanceledException>(() => HalleyExperience.Find(world, date,
            HalleyExperience.SidingSpring, DeltaTModel.FixedOffset, new(true)));
        Assert.Throws<OperationUnavailableException>(() => HalleyExperience.Find(world, date, new(89, 0, 0), DeltaTModel.FixedOffset));
        Assert.Throws<OperationUnavailableException>(() => HalleyExperience.Find(world, new(2024, 4, 8),
            HalleyExperience.SidingSpring, DeltaTModel.FixedOffset));
    }

    [Fact]
    public void QualitativeTailPointsAwayFromTheSunAndDustBendsAgainstMotion()
    {
        var comet = new CartesianState(new(149_597_870.7, 0, 0), new(0, 30, 0));
        var shape = CometTailShape.Sample(comet, default, 5)!.Value;
        Assert.Equal(new Vector3d(1, 0, 0), shape.Away);
        Assert.Equal(new Vector3d(0, -1, 0), shape.Trail);
        Assert.InRange(shape.LengthKilometers, 6e6, 7e6);
        Assert.InRange(shape.Brightness, .49, .51);
        Assert.Null(CometTailShape.Sample(default, default, 5));
        Assert.Null(CometTailShape.Sample(new(new(CometTailShape.FadeDistanceKilometers, 0, 0), default), default, 5));
        var stationary = CometTailShape.Sample(comet with { VelocityKilometersPerSecond = default }, default, 5)!.Value;
        Assert.Equal(default, stationary.Trail);
    }

    [Theory]
    [InlineData(0)] [InlineData(-1)] [InlineData(double.NaN)] [InlineData(double.PositiveInfinity)]
    public void InvalidCometRadiiAreRejected(double radius) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => CometTailShape.Sample(default, default, radius));

    private static SimulationWorld World()
    {
        var ephemeris = De440Ephemeris.Load(Environment.GetEnvironmentVariable("SPACETANGENT_DE440")!);
        string source = Path.Combine(Environment.GetEnvironmentVariable("SPACETANGENT_STANDARD_SPACECRAFT")!, "ssc", "comets.ssc");
        string root = Path.Combine(Path.GetTempPath(), "space-tangent-comet-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            File.Copy(source, Path.Combine(root, "comets.ssc"));
            foreach (string model in new[] { "halley.cmod", "asteroid.cms", "borrelly.cms", "roughsphere.cms" })
                File.Copy(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(source)!)!, "models", model), Path.Combine(root, model));
            var comets = SscBodyCatalogue.Load(root).Where(body => body.Class.Equals("comet", StringComparison.OrdinalIgnoreCase));
            return new(ephemeris, [], bodyCatalog: comets);
        }
        finally { Directory.Delete(root, true); }
    }

    private sealed class CometDataFactAttribute : FactAttribute
    {
        public CometDataFactAttribute()
        {
            if (!File.Exists(Environment.GetEnvironmentVariable("SPACETANGENT_DE440")) ||
                !Directory.Exists(Environment.GetEnvironmentVariable("SPACETANGENT_STANDARD_SPACECRAFT")))
                Skip = "Set the pinned planetary ephemeris and original spacecraft/comet source for this acceptance.";
        }
    }
}
