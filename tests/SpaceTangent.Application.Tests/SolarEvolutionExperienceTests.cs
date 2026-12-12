// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class SolarEvolutionExperienceTests
{
    [Fact]
    public void TheAgeScaleIsSeparateFromPhysicalEpochsAndReversible()
    {
        var model = new SolarEvolutionExperience();
        Assert.All(model.Timeline.Chapters, chapter => Assert.Null(chapter.Epoch));
        Assert.Equal(0, model.At(0).FutureGigayears);
        Assert.Equal(8, model.At(180).FutureGigayears);
        var first = model.At(50); _ = model.At(160); var again = model.At(50);
        Assert.Equal(first.FutureGigayears, again.FutureGigayears);
        Assert.Equal(first.Planets.ToArray(), again.Planets.ToArray());
        Assert.InRange(model.At(0).SunRadiusAu, .0046, .0047);
        Assert.InRange(model.At(140).SunRadiusAu, 1.39, 1.40);
        Assert.InRange(model.At(160).SunRadiusAu, .00005, .00006);
    }

    [Fact]
    public void PlanetaryOrbitsAndMoonChangeWithoutResurrectingEngulfedWorlds()
    {
        var model = new SolarEvolutionExperience();
        var present = model.At(0); var giant = model.At(140); var dwarf = model.At(160);
        Assert.True(present.EarthSurvives);
        Assert.False(giant.EarthSurvives); Assert.False(dwarf.EarthSurvives);
        Assert.All(giant.Planets.Take(3), body => Assert.True(body.Engulfed));
        Assert.All(dwarf.Planets.Skip(3), body => Assert.False(body.Engulfed));
        Assert.InRange(present.MoonDistanceKilometers, 384_398, 384_400);
        Assert.True(model.At(50).MoonDistanceKilometers > present.MoonDistanceKilometers + 100_000);
        Assert.True(dwarf.Planets[7].OrbitAu > present.Planets[7].OrbitAu * 1.8);
    }

    [Fact]
    public void DenseStatesAndChapterBoundariesRemainFiniteAndContinuous()
    {
        var model = new SolarEvolutionExperience(); double previous = -1;
        for (int step = 0; step <= 1800; step++)
        {
            var frame = model.At(step / 10d);
            Assert.InRange(frame.FutureGigayears, previous, 8); previous = frame.FutureGigayears;
            Assert.InRange(frame.SunMassRatio, .53, 1.01);
            Assert.InRange(frame.SunTemperatureKelvin, 2900, 40_001);
            Assert.All(frame.Planets, body => { Assert.True(body.PositionAu.IsFinite); Assert.InRange(body.OrbitAu, .3, 60); });
        }
        foreach (var chapter in model.Timeline.Chapters.Skip(1).SkipLast(1))
        {
            var left = model.At(chapter.Seconds - .0001); var right = model.At(chapter.Seconds + .0001);
            Assert.InRange(Math.Abs(left.SunRadiusAu - right.SunRadiusAu), 0, .00001);
        }
    }

    [Theory]
    [InlineData(-1)] [InlineData(181)] [InlineData(double.NaN)] [InlineData(double.PositiveInfinity)]
    public void InvalidTimesAreRejected(double seconds) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new SolarEvolutionExperience().At(seconds));
}
