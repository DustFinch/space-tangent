// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class BlackHoleExperienceTests
{
    [Theory]
    [InlineData("black-hole/sgra")] [InlineData("black-hole/m87")] [InlineData("black-hole/cyg-x1")]
    public void EveryTourUsesLocalOffsetsOutsideTheHorizonAndNoPhysicalEpoch(string id)
    {
        var hole=BlackHoleCatalogue.Default.Find(new(id))!; var origin=new Vector3d(1e8,-2e8,3e8);
        var tour=new BlackHoleExperience(hole,origin);
        Assert.All(tour.Timeline.Chapters,chapter=>Assert.Null(chapter.Epoch));
        for(int step=0;step<=1500;step++)
        {
            var camera=tour.CameraAt(step/10d);
            Assert.True(camera.IsValid()); Assert.Equal(hole.Id,camera.Target);
            Assert.Equal(hole.PositionKilometers+origin,camera.AnchorKilometers);
            Assert.InRange(camera.Placement!.Value.OffsetKilometers.Length/hole.SchwarzschildRadiusKilometers,7.999999,90.000001);
        }
        foreach(var chapter in tour.Timeline.Chapters.Skip(1).SkipLast(1))
        {
            var left=tour.CameraAt(chapter.Seconds-.0001).Placement!.Value;
            var right=tour.CameraAt(chapter.Seconds+.0001).Placement!.Value;
            Assert.InRange((left.OffsetKilometers-right.OffsetKilometers).Length/hole.SchwarzschildRadiusKilometers,0,1e-7);
        }
    }

    [Fact]
    public void UnknownAxesAreInventedOnlyForIllustrationAndKnownCatalogueValuesDoNotChange()
    {
        var unknown=BlackHoleCatalogue.Default.Find(new("black-hole/sgra"))!;
        Assert.Null(CompactObjectAppearance.DiskAxis(unknown,false));
        Assert.InRange(CompactObjectAppearance.DiskAxis(unknown,true)!.Value.Length,.999999,1.000001);
        var cygnus=BlackHoleCatalogue.Default.Find(new("black-hole/cyg-x1"))!;
        Assert.Equal(cygnus.DiskAxis(),CompactObjectAppearance.DiskAxis(cygnus,false));
        Assert.Equal(cygnus.DiskAxis(),CompactObjectAppearance.DiskAxis(cygnus,true));
        var pole=unknown with {Direction=new(0,0,1)};
        Assert.True(new BlackHoleExperience(pole,default).CameraAt(0).IsValid());
    }

    [Fact]
    public void QualityAndEmissionPreferencesAreBoundedAndValidateBeforePersistence()
    {
        Assert.Equal(.5,CompactObjectAppearance.RenderScale(CompactRenderQuality.Fast));
        Assert.Equal(.75,CompactObjectAppearance.RenderScale(CompactRenderQuality.Balanced));
        Assert.Equal(1,CompactObjectAppearance.RenderScale(CompactRenderQuality.Detailed));
        Assert.Throws<ArgumentOutOfRangeException>(()=>CompactObjectAppearance.RenderScale((CompactRenderQuality)10));
        Assert.False(new SkyLayerSettings {CompactQuality=(CompactRenderQuality)10}.IsValid());
        Assert.False(new SkyLayerSettings {CompactEmission=(CompactEmissionMode)10}.IsValid());
    }

    [Theory]
    [InlineData(-1)] [InlineData(151)] [InlineData(double.NaN)] [InlineData(double.PositiveInfinity)]
    public void InvalidTimesAreRejected(double seconds) => Assert.Throws<ArgumentOutOfRangeException>(()=>
        new BlackHoleExperience(BlackHoleCatalogue.Default.Entries[0],default).CameraAt(seconds));

    [Fact]
    public void InvalidCatalogueAndOriginCannotPublishACamera()
    {
        var hole=BlackHoleCatalogue.Default.Entries[0];
        Assert.Throws<ArgumentNullException>(()=>new BlackHoleExperience(null!,default));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new BlackHoleExperience(hole with {MassSolar=0},default));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new BlackHoleExperience(hole,new(double.NaN,0,0)));
    }

    [Fact]
    public void TheInstalledHostGalaxyDeterminesTheActualCameraAnchor()
    {
        var directory=Directory.CreateTempSubdirectory("st-compact-host-");
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName,"host.dsc"),"Galaxy \"M 87:Host Witness\" { RA 12.5137 Dec 12.391 Distance 50000000 Radius 50000 }");
            var world=new SimulationWorld(new SharedClockTests.StaticEphemeris(),[],deepSky:DeepSkyIndex.Load(directory.FullName));
            var snapshot=world.Graph.Evaluate(JulianInstant.FromJulianDate(2451545,TimeScale.Tdb),DeltaTModel.MorrisonStephenson2004);
            var tour=BlackHoleExperience.FromSnapshot(world,snapshot,new("black-hole/m87"));
            Assert.Equal(world.DeepSky.Find(new("dso/m87"))!.PositionKilometers+world.StellarOrigin,tour.AnchorKilometers);
            Assert.NotEqual(tour.Hole.PositionKilometers+world.StellarOrigin,tour.AnchorKilometers);
            Assert.Equal(tour.AnchorKilometers,tour.CameraAt(80).AnchorKilometers);
            Assert.Throws<OperationUnavailableException>(()=>BlackHoleExperience.FromSnapshot(world,snapshot,new("missing/hole")));
        }
        finally {directory.Delete(true);}
    }
}
