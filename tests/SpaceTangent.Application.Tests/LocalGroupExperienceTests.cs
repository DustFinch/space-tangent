// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Observing;
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class LocalGroupExperienceTests
{
    [Fact]
    public void TheContinuousFlightCrossesStellarGalacticAndLocalGroupScalesWithoutPhysicalTime()
    {
        var journey = new LocalGroupExperience(default);
        Assert.All(journey.Timeline.Chapters, chapter => Assert.Null(chapter.Epoch));
        Assert.Equal(240, journey.Timeline.DurationSeconds);
        Assert.InRange(journey.ViewAt(35).SolarDistanceLightYears, 11, 13);
        Assert.InRange(journey.ViewAt(115).SolarDistanceLightYears, 90_000, 110_000);
        Assert.InRange(journey.ViewAt(220).SolarDistanceLightYears, 2.3e6, 2.9e6);
        Assert.InRange(journey.ViewAt(240).AndromedaDistanceLightYears, 20_000, 30_000);
        for (int step = 0; step <= 2400; step++)
        {
            var view = journey.ViewAt(step / 10d);
            Assert.True(view.Camera.IsValid());
            Assert.Null(view.Camera.Target);
            Assert.False(view.Camera.Tracking);
            Assert.InRange(view.FieldOfViewDegrees, 75, 85);
            Assert.True(double.IsFinite(view.AndromedaDistanceLightYears));
        }
        foreach (var chapter in journey.Timeline.Chapters.Skip(1).SkipLast(1))
        {
            var left = journey.ViewAt(chapter.Seconds - .0001); var right = journey.ViewAt(chapter.Seconds + .0001);
            double distance = (left.Camera.AnchorKilometers - right.Camera.AnchorKilometers).Length / StellarEntry.KilometersPerLightYear;
            Assert.InRange(distance, 0, .0001);
            Assert.InRange(Vector3d.Dot(left.Camera.Placement!.Value.Forward, right.Camera.Placement!.Value.Forward), .99999999, 1.00000001);
        }
    }

    [Fact]
    public void CatalogueOriginAndAndromedaRenderingCentreShareOneCoordinateFrame()
    {
        var shift = new Vector3d(1e8, -2e8, 3e8);
        var local = new LocalGroupExperience(default); var translated = new LocalGroupExperience(shift);
        Assert.InRange((translated.AndromedaCentreKilometers - local.AndromedaCentreKilometers - shift).Length, 0, 1e4);
        var expected = LiveGalaxyGeometry.FromCatalogue(DeepSkyIndex.Default)[2].CentreKiloparsecs;
        var centre = GalacticLight.Galactocentric(local.AndromedaCentreKilometers / StellarEntry.KilometersPerLightYear);
        Assert.InRange((centre - expected).Length, 0, .0001);
        Assert.InRange((local.AndromedaCentreKilometers - DeepSkyIndex.Default.Find(new("dso/m31"))!.PositionKilometers).Length, 0, 1e4);
        var first = local.ViewAt(0); var last = local.ViewAt(240);
        Assert.True(last.SolarDistanceLightYears > first.SolarDistanceLightYears * 1e9);
    }

    [Theory]
    [InlineData(-1)] [InlineData(241)] [InlineData(double.NaN)] [InlineData(double.PositiveInfinity)]
    public void InvalidPresentationTimesAreRejected(double seconds) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new LocalGroupExperience(default).ViewAt(seconds));

    [Fact]
    public void InvalidCatalogueOriginsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LocalGroupExperience(new(double.NaN, 0, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LocalGroupExperience(new(1e24, 0, 0)));
    }

    [Fact]
    public void ImportedCatalogueCoordinatesDriveBothJourneyAndLiveVolume()
    {
        var directory = Directory.CreateTempSubdirectory("st-live-galaxy-");
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, "galaxy.dsc"),
                "Galaxy \"M 31:Andromeda\" { Type \"Sb\" RA 0.72 Dec 41.3 Distance 2573000 Radius 70760 }");
            var catalogue = DeepSkyIndex.Load(directory.FullName);
            var shapes = LiveGalaxyGeometry.FromCatalogue(catalogue);
            var target = catalogue.Find(new("dso/m31"))!.PositionKilometers;
            var journey = new LocalGroupExperience(default, catalogue);
            Assert.InRange((journey.AndromedaCentreKilometers - target).Length, 0, 1e4);
            Assert.InRange((shapes[2].CentreKiloparsecs - GalacticLight.Galactocentric(target / StellarEntry.KilometersPerLightYear)).Length, 0, 1e-10);
            Assert.Equal(GalacticLight.Neighbours[0], shapes[0]);
            Assert.Equal(GalacticLight.Neighbours[2].Normal, shapes[2].Normal);
            Assert.NotEqual(new LocalGroupExperience(default).AndromedaCentreKilometers, journey.AndromedaCentreKilometers);
            Assert.Throws<ArgumentNullException>(() => LiveGalaxyGeometry.FromCatalogue(null!));
        }
        finally { directory.Delete(true); }
    }

    [Fact]
    public void LiveVolumeQualityUsesBoundedValidatedPerObserverSettings()
    {
        foreach (var quality in Enum.GetValues<GalacticVolumeQuality>())
        {
            Assert.InRange((int)quality, 32, 96);
            Assert.True(new SkyLayerSettings { DeepSky = true, LiveGalaxies = true, GalaxyQuality = quality }.IsValid());
        }
        Assert.False(new SkyLayerSettings { GalaxyQuality = (GalacticVolumeQuality)200 }.IsValid());
    }
}
