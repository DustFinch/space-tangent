// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Core.Time;
using SpaceTangent.Contracts;

namespace SpaceTangent.Application;

/// <summary>A chapter on a presentation clock. Epoch is absent for purely illustrative journeys.</summary>
public sealed record JourneyChapter(string Id, string Title, string Caption, double Seconds, JulianInstant? Epoch = null);

public readonly record struct JourneyPosition(JourneyChapter Chapter, JourneyChapter Next, double Fraction, JulianInstant? Epoch);

/// <summary>Maps a bounded presentation clock to chapters and, optionally, ephemeris time.</summary>
public sealed class JourneyTimeline
{
    public IReadOnlyList<JourneyChapter> Chapters { get; }
    public double DurationSeconds => Chapters[^1].Seconds;

    public JourneyTimeline(IEnumerable<JourneyChapter> chapters)
    {
        ArgumentNullException.ThrowIfNull(chapters);
        var items = chapters.ToArray();
        if (items.Length < 2) throw new ArgumentException("A journey needs at least two chapters.", nameof(chapters));
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < items.Length; i++)
        {
            var chapter = items[i];
            if (chapter is null || string.IsNullOrWhiteSpace(chapter.Id) || !ids.Add(chapter.Id) ||
                string.IsNullOrWhiteSpace(chapter.Title) || string.IsNullOrWhiteSpace(chapter.Caption) ||
                !double.IsFinite(chapter.Seconds) || (i == 0 ? chapter.Seconds != 0 : chapter.Seconds <= items[i - 1].Seconds))
                throw new ArgumentException("Journey chapters need unique identifiers, text and strictly increasing finite seconds starting at zero.", nameof(chapters));
            if (chapter.Epoch.HasValue != items[0].Epoch.HasValue ||
                chapter.Epoch is { } epoch && epoch.Scale != items[0].Epoch!.Value.Scale)
                throw new ArgumentException("Physical epochs must use one time scale throughout a journey, or all be absent.", nameof(chapters));
        }
        Chapters = Array.AsReadOnly(items);
    }

    public JourneyPosition At(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0 || seconds > DurationSeconds)
            throw new ArgumentOutOfRangeException(nameof(seconds));
        int index = 0;
        while (index + 1 < Chapters.Count && seconds >= Chapters[index + 1].Seconds) index++;
        var chapter = Chapters[index];
        var next = Chapters[Math.Min(index + 1, Chapters.Count - 1)];
        double fraction = index == Chapters.Count - 1 ? 0 : (seconds - chapter.Seconds) / (next.Seconds - chapter.Seconds);
        JulianInstant? epoch = chapter.Epoch;
        if (epoch is { } start && next.Epoch is { } end)
            epoch = start.AddSeconds((double)end.DifferenceNanoseconds(start) / JulianInstant.NanosecondsPerSecond * fraction);
        return new(chapter, next, fraction, epoch);
    }
}

/// <summary>A presentation transport; it never advances a simulation clock itself.</summary>
public sealed class JourneyPlayback
{
    public JourneyTimeline Timeline { get; }
    public double Seconds { get; private set; }
    public bool Playing { get; private set; }
    public JourneyPosition Position => Timeline.At(Seconds);

    public JourneyPlayback(JourneyTimeline timeline) => Timeline = timeline ?? throw new ArgumentNullException(nameof(timeline));

    public void Play()
    {
        if (Seconds >= Timeline.DurationSeconds) Seconds = 0;
        Playing = true;
    }

    public void Pause() => Playing = false;

    public void Seek(double seconds)
    {
        _ = Timeline.At(seconds);
        Seconds = seconds;
        Playing = false;
    }

    public bool Advance(double elapsedSeconds)
    {
        if (!double.IsFinite(elapsedSeconds) || elapsedSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
        if (!Playing || elapsedSeconds == 0) return false;
        Seconds = Math.Min(Timeline.DurationSeconds, Seconds + elapsedSeconds);
        if (Seconds >= Timeline.DurationSeconds) Playing = false;
        return true;
    }
}
