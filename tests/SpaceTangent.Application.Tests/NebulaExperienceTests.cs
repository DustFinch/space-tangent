// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Observing;
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class NebulaExperienceTests
{
    [Theory]
    [InlineData("dso/m57", PlanetaryNebulaShape.Ring)] [InlineData("dso/m27", PlanetaryNebulaShape.Bipolar)]
    public void TheVolumeUsesTheActualCatalogueFrameAndContinuousInsideOutsideCameras(string id, PlanetaryNebulaShape shape)
    {
        var source = DeepSkyIndex.Default.Find(new(id))!; var origin = new Vector3d(1e8, -2e8, 3e8);
        var tour = new NebulaExperience(source, origin);
        Assert.Equal(source.PositionKilometers + origin, tour.CentreKilometers);
        Assert.Equal(shape, tour.Model.Shape);
        Assert.All(tour.Timeline.Chapters, chapter => Assert.Null(chapter.Epoch));
        Assert.InRange(tour.CameraAt(0).Placement!.Value.OffsetKilometers.Length / source.RadiusKilometers, 3.99, 4.01);
        Assert.InRange(tour.CameraAt(82).Placement!.Value.OffsetKilometers.Length / source.RadiusKilometers, .1, .2);
        for (int step=0; step<=1200; step++)
        {
            var camera = tour.CameraAt(step/10d);
            Assert.True(camera.IsValid()); Assert.Equal(source.Id,camera.Target);
            Assert.Equal(tour.CentreKilometers,camera.AnchorKilometers);
        }
        foreach (var chapter in tour.Timeline.Chapters.Skip(1).SkipLast(1))
        {
            var left=tour.CameraAt(chapter.Seconds-.0001).Placement!.Value;
            var right=tour.CameraAt(chapter.Seconds+.0001).Placement!.Value;
            Assert.InRange((left.OffsetKilometers-right.OffsetKilometers).Length / source.RadiusKilometers,0,1e-8);
            Assert.InRange(Vector3d.Dot(left.Forward,right.Forward),.999999,1.000001);
        }
    }

    [Fact]
    public void AnImportedOrientationAndArtistMeshRemainAuthoritative()
    {
        var source=DeepSkyIndex.Default.Find(new("dso/m57"))!;
        var axes=new Basis3d(new(0,1,0),new(0,0,1),new(1,0,0));
        Assert.Equal(axes,PlanetaryNebulaModel.For(source with {Orientation=axes})!.Axes);
        Assert.Null(PlanetaryNebulaModel.For(source with {Mesh="authored.cmod"}));
        Assert.Null(PlanetaryNebulaModel.For(source with {Kind=DeepSkyKind.Galaxy}));
        Assert.Null(PlanetaryNebulaModel.For(source with {RadiusLightYears=double.NaN}));
        Assert.Null(PlanetaryNebulaModel.For(source with {DistanceLightYears=0}));
        Assert.Throws<OperationUnavailableException>(()=>new NebulaExperience(source with {Mesh="authored.cmod"},default));
        Assert.Throws<ArgumentNullException>(()=>PlanetaryNebulaModel.For(null!));
    }

    [Fact]
    public void GenericPlanetaryHintsWorkWithoutReplacingOrdinaryNebulae()
    {
        var body=DeepSkyIndex.Default.Find(new("dso/m42"))!;
        Assert.Null(PlanetaryNebulaModel.For(body));
        Assert.Equal(PlanetaryNebulaShape.Shell,PlanetaryNebulaModel.For(body with {Morphology="PlanetaryShell"})!.Shape);
        Assert.Equal(PlanetaryNebulaShape.Shell,PlanetaryNebulaModel.For(body with {Morphology="Planetary"})!.Shape);
        var pole=body with {Morphology="Planetary",DeclinationDegrees=90};
        Assert.True(new NebulaExperience(pole,default).CameraAt(0).IsValid());
        Assert.Throws<ArgumentOutOfRangeException>(()=>new NebulaExperience(body,new(double.NaN,0,0)));
    }

    [Theory]
    [InlineData(-1)] [InlineData(121)] [InlineData(double.NaN)] [InlineData(double.PositiveInfinity)]
    public void InvalidTimesAreRejected(double seconds) => Assert.Throws<ArgumentOutOfRangeException>(() =>
        new NebulaExperience(DeepSkyIndex.Default.Find(new("dso/m57"))!,default).CameraAt(seconds));
}
