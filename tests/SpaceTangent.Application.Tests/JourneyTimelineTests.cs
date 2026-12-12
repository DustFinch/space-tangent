// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Core.Time;
using SpaceTangent.Contracts;
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class JourneyTimelineTests
{
    private static readonly JulianInstant Start = new(2451545, 0, TimeScale.Tdb);
    private static JourneyChapter[] Chapters(bool physical = true) =>
    [
        new("departure", "Departure", "Leave the starting point.", 0, physical ? Start : null),
        new("encounter", "Encounter", "Slow down at the encounter.", 60, physical ? Start.AddSeconds(86400) : null),
        new("close-up", "Close-up", "Watch the closest passage.", 120, physical ? Start.AddSeconds(86460) : null),
        new("arrival", "Arrival", "The journey has ended.", 180, physical ? Start.AddSeconds(172800) : null)
    ];

    [Fact]
    public void PhysicalTimeSlowsAtAnEncounterAndChapterBoundariesAreExact()
    {
        var timeline = new JourneyTimeline(Chapters());
        Assert.Equal(Start, timeline.At(0).Epoch);
        Assert.Equal(Start.AddSeconds(43200), timeline.At(30).Epoch);
        Assert.Equal("encounter", timeline.At(60).Chapter.Id);
        Assert.Equal(Start.AddSeconds(86430), timeline.At(90).Epoch);
        Assert.Equal(Start.AddSeconds(172800), timeline.At(180).Epoch);
        Assert.Equal("arrival", timeline.At(180).Chapter.Id);
        Assert.Equal(0, timeline.At(180).Fraction);
    }

    [Fact]
    public void IllustrativeChaptersHaveNoEphemerisEpochAndInputsAreCopied()
    {
        var chapters = Chapters(false);
        var timeline = new JourneyTimeline(chapters);
        chapters[0] = chapters[0] with { Title = "Changed" };
        Assert.Equal("Departure", timeline.At(0).Chapter.Title);
        foreach (double second in new[] { 0d, 15, 60, 110, 180 }) Assert.Null(timeline.At(second).Epoch);
        Assert.Throws<NotSupportedException>(() => ((IList<JourneyChapter>)timeline.Chapters).RemoveAt(0));
    }

    [Fact]
    public void HoldAndReversePhysicalTimeRemainExplicitAndReversible()
    {
        var timeline = new JourneyTimeline([
            new("a", "A", "First.", 0, Start), new("b", "B", "Hold.", 10, Start),
            new("c", "C", "Backwards.", 20, Start.AddSeconds(-100))]);
        Assert.Equal(Start, timeline.At(5).Epoch);
        Assert.Equal(Start.AddSeconds(-50), timeline.At(15).Epoch);
        Assert.Equal(Start, timeline.At(0).Epoch);
    }

    [Theory]
    [InlineData(-1)] [InlineData(181)] [InlineData(double.NaN)] [InlineData(double.PositiveInfinity)]
    public void InvalidScrubbingCannotChangeTheTransport(double value)
    {
        var player = new JourneyPlayback(new(Chapters()));
        player.Seek(30); player.Play();
        Assert.Throws<ArgumentOutOfRangeException>(() => player.Seek(value));
        Assert.Equal(30, player.Seconds);
        Assert.True(player.Playing);
    }

    [Theory]
    [InlineData(-1)] [InlineData(double.NaN)] [InlineData(double.PositiveInfinity)]
    public void InvalidFrameDurationsAreRejected(double value) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new JourneyPlayback(new(Chapters())).Advance(value));

    [Fact]
    public void PlaybackPausesScrubsFinishesAndRestartsWithoutOwningSimulationTime()
    {
        var player = new JourneyPlayback(new(Chapters()));
        Assert.False(player.Advance(10));
        player.Play(); Assert.False(player.Advance(0)); Assert.True(player.Advance(40));
        Assert.Equal(40, player.Seconds);
        player.Pause(); Assert.False(player.Advance(20)); Assert.Equal(40, player.Seconds);
        player.Seek(70); Assert.False(player.Playing);
        player.Play(); Assert.True(player.Advance(double.MaxValue));
        Assert.Equal(180, player.Seconds); Assert.False(player.Playing);
        player.Play(); Assert.Equal(0, player.Seconds); Assert.True(player.Playing);
        player.Seek(60); Assert.Equal("encounter", player.Position.Chapter.Id); Assert.False(player.Playing);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    [InlineData(5)] [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)]
    public void InvalidChapterSetsAreRejected(int mutation)
    {
        var items = Chapters();
        switch (mutation)
        {
            case 0: items = []; break;
            case 1: items = [items[0]]; break;
            case 2: items[0] = items[0] with { Seconds = 1 }; break;
            case 3: items[1] = items[1] with { Seconds = double.NaN }; break;
            case 4: items[1] = items[1] with { Seconds = 0 }; break;
            case 5: items[1] = items[1] with { Id = items[0].Id }; break;
            case 6: items[1] = items[1] with { Title = " " }; break;
            case 7: items[1] = items[1] with { Caption = "" }; break;
            case 8: items[1] = items[1] with { Epoch = null }; break;
            case 9: items[1] = items[1] with { Epoch = new(2451545, 0, TimeScale.Tt) }; break;
        }
        Assert.Throws<ArgumentException>(() => new JourneyTimeline(items));
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new JourneyTimeline(null!));
        Assert.Throws<ArgumentNullException>(() => new JourneyPlayback(null!));
        Assert.Throws<ArgumentException>(() => new JourneyTimeline([null!, Chapters()[1]]));
    }
}
