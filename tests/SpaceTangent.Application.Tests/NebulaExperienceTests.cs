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

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(120)]
    public void GuidedSpaceCamerasKeepTheirRollAcrossFramesAndSeeks(int framesPerSecond)
    {
        foreach (ObjectId id in NebulaExperience.Featured)
        {
            var tour = new NebulaExperience(DeepSkyIndex.Default.Find(id)!, default);
            Check(tour.Timeline, tour.CameraAt);
        }
        var galaxies = new LocalGroupExperience(default);
        Check(galaxies.Timeline, time => galaxies.ViewAt(time).Camera);
        foreach (var id in BlackHoleExperience.Featured)
        {
            var tour = new BlackHoleExperience(BlackHoleCatalogue.Default.Find(id)!, default);
            Check(tour.Timeline, tour.CameraAt);
        }

        void Check(JourneyTimeline timeline, Func<double, NavigationCamera> pose)
        {
            // A two-degree limit at 30 Hz leaves room for the fastest part of the galaxy fly-by.
            double minimumDot = Math.Cos(2 * Math.PI / 180 * 30 / framesPerSecond);
            var previous = pose(0).Placement!.Value;
            for (int step = 1; step <= timeline.DurationSeconds * framesPerSecond; step++)
            {
                var current = pose((double)step / framesPerSecond).Placement!.Value;
                Assert.InRange(Vector3d.Dot(previous.Up, current.Up), minimumDot, 1.000001);
                Assert.InRange(Vector3d.Dot(previous.Forward, current.Forward), minimumDot, 1.000001);
                previous = current;
            }
            foreach (var chapter in timeline.Chapters.Reverse())
            {
                var at = pose(chapter.Seconds);
                var before = pose(Math.Max(0, chapter.Seconds - .0001)).Placement!.Value;
                var after = pose(Math.Min(timeline.DurationSeconds, chapter.Seconds + .0001)).Placement!.Value;
                Assert.InRange(Vector3d.Dot(before.Up, after.Up), .999999, 1.000001);
                Assert.Equal(at, pose(chapter.Seconds));
            }
        }
    }

    [Theory]
    [InlineData("dso/m42", PlanetaryNebulaShape.Orion)]
    [InlineData("dso/b33", PlanetaryNebulaShape.Horsehead)]
    [InlineData("dso/m16", PlanetaryNebulaShape.Eagle)]
    [InlineData("dso/m1", PlanetaryNebulaShape.Crab)]
    [InlineData("dso/ngc-7293", PlanetaryNebulaShape.Helix)]
    [InlineData("dso/ngc-2237", PlanetaryNebulaShape.Rosette)]
    public void EachFieldHasAContinuousPassageAndAnInteriorView(string key, PlanetaryNebulaShape shape)
    {
        var source = DeepSkyIndex.Default.Find(new(key))!;
        var tour = new NebulaExperience(source, default);
        Assert.Equal(shape, tour.Model.Shape);
        Assert.Contains(source.Id, NebulaExperience.Featured);
        Assert.Equal(shape, PlanetaryNebulaModel.For(source with { Morphology = null })!.Shape);
        Assert.Null(PlanetaryNebulaModel.For(source with { Mesh = "custom.cmod" }));
        Assert.InRange(tour.CameraAt(82).Placement!.Value.OffsetKilometers.Length / source.RadiusKilometers, 0.01, 0.6);
        for (int step=0; step<=1200; step++)
        {
            double seconds = step / 10d;
            Assert.True(tour.CameraAt(seconds).IsValid());
            Assert.InRange(tour.FieldOfViewAt(seconds), 32, 65);
            if (step > 0) Assert.InRange(Math.Abs(tour.FieldOfViewAt(seconds)-tour.FieldOfViewAt(seconds-0.1)),0,0.2);
        }
        var start = tour.CameraAt(0).Placement!.Value;
        if (shape == PlanetaryNebulaShape.Orion)
            Assert.True((start.OffsetKilometers + tour.CentreKilometers).Length < source.RadiusKilometers * 1e-8);
        Assert.InRange(Vector3d.Dot(start.Forward, tour.CameraAt(120).Placement!.Value.Forward),-1.00001,-0.99999);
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
        Assert.Equal(PlanetaryNebulaShape.Orion, PlanetaryNebulaModel.For(body)!.Shape);
        Assert.Null(PlanetaryNebulaModel.For(body with { Id = new("dso/ordinary"), Morphology = null }));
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
