// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class UniverseJourneyTests
{
    private static readonly Vector3d Earth = new(0, 149_597_870, 0);

    [Fact]
    public void CameraCrossesEveryScaleContinuouslyAndSeeksBackToTheSamePose()
    {
        var route = new UniverseJourney(Earth, default);
        var previous = route.CameraAt(0);
        Assert.Equal(Earth, previous.AnchorKilometers);
        Assert.Equal(UniverseJourney.InitialRadius, previous.RangeKilometers);
        Assert.Equal(UniverseJourney.Duration, UniverseJourney.Story.DurationSeconds);
        for (int step = 1; step <= UniverseJourney.Duration * 10; step++)
        {
            double seconds = step * .1;
            var camera = route.CameraAt(seconds);
            Assert.True(camera.IsValid());
            Assert.InRange(camera.RangeKilometers / previous.RangeKilometers, 1.00001, 1.022);
            Assert.True(Vector3d.Dot(camera.Placement!.Value.Forward, previous.Placement!.Value.Forward) > .9999);
            Assert.InRange(Math.Abs(UniverseJourney.TimeAtRadius(camera.RangeKilometers) - seconds), 0, 1e-7);
            previous = camera;
        }
        Assert.InRange(previous.RangeKilometers / UniverseJourney.Megaparsec, 884, 886);
        foreach (var chapter in UniverseJourney.Story.Chapters.Reverse())
        {
            var pose = route.CameraAt(chapter.Seconds, 1, -.4);
            Assert.True(pose.IsValid());
            Assert.Equal(pose, route.CameraAt(chapter.Seconds, 1, -.4));
            Assert.Equal(pose.RangeKilometers, route.CameraAt(chapter.Seconds).RangeKilometers);
        }
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void WheelTravelReachesTheWebAndReversesWithoutOvershoot(int fps)
    {
        var zoom = new UniverseZoom();
        double time = 0;
        foreach (int direction in new[] { 1, -1 })
        {
            for (int i = 0; i < 72; i++) zoom.Scroll(time, direction, false);
            for (int step = 0; step < 22 * fps && zoom.Moving; step++)
            {
                double next = zoom.Advance(time, 1d / fps);
                Assert.True(direction * (next - time) >= -1e-8);
                double ratio = UniverseJourney.RadiusAt(next) / UniverseJourney.RadiusAt(time);
                Assert.InRange(Math.Abs(Math.Log(ratio)), 0, 7.01 / (3 * fps));
                time = next;
            }
            Assert.False(zoom.Moving);
            Assert.Equal(direction > 0 ? UniverseJourney.Duration : 0, time, 6);
        }
    }

    [Fact]
    public void ReversingTheWheelBrakesImmediatelyAndFineControlKeepsItsScale()
    {
        var zoom = new UniverseZoom();
        zoom.Scroll(360, 12, false);
        double current = zoom.Advance(360, .01);
        zoom.Scroll(current, -1, true);
        double next = zoom.Advance(current, .01);
        Assert.True(next < current);
        while (zoom.Moving) next = zoom.Advance(next, .016);
        Assert.Equal(Math.Exp(-.14 / 3), UniverseJourney.RadiusAt(next) / UniverseJourney.RadiusAt(current), 7);
        Assert.Throws<ArgumentOutOfRangeException>(() => UniverseJourney.RadiusAt(double.NaN));
        Assert.Throws<ArgumentException>(() => new UniverseJourney(default, default));
    }
}
