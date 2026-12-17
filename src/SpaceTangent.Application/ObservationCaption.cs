// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Core.Observing;

namespace SpaceTangent.Application;

public enum ObservationKind
{
    NewMoon, FirstQuarter, FullMoon, LastQuarter, Opposition, Elongation, Season, Approach,
    SolarEclipse, LunarEclipse, Shadow, MeteorPeak, Flare, Pass, Conjunction
}

/// <summary>Structured observation labels keep catalogue names independent of the display language.</summary>
public readonly record struct ObservationCaption(ObservationKind Kind, string? Name = null, string? Other = null,
    double Degrees = 0, double Magnitude = 0, EclipseClass? Eclipse = null, bool Local = false)
{
    public override string ToString() => Kind switch
    {
        ObservationKind.NewMoon => "New Moon",
        ObservationKind.FirstQuarter => "First quarter",
        ObservationKind.FullMoon => "Full Moon",
        ObservationKind.LastQuarter => "Last quarter",
        ObservationKind.Opposition => Name + " opposition",
        ObservationKind.Elongation => FormattableString.Invariant($"{Name} greatest elongation · {Degrees:F2}°"),
        ObservationKind.Season => Name ?? "Season",
        ObservationKind.Approach => FormattableString.Invariant($"{Name} / {Other ?? "target"} approach · {Degrees:F3}°"),
        ObservationKind.SolarEclipse => $"{Eclipse} solar eclipse" + (Local ? " · local site" : ""),
        ObservationKind.LunarEclipse => $"{Eclipse} lunar eclipse" + (Local ? " · Moon above local horizon" : ""),
        ObservationKind.Shadow => $"{Name} shadow on Jupiter · global spherical model",
        ObservationKind.MeteorPeak => $"{Name} meteor maximum · date only",
        ObservationKind.Flare => FormattableString.Invariant($"{Name} flare · magnitude {Magnitude:F1} · {Degrees:F1}° altitude"),
        ObservationKind.Pass => FormattableString.Invariant($"{Name} pass · {Degrees:F1}° maximum altitude"),
        ObservationKind.Conjunction => FormattableString.Invariant($"{Name} and {Other} conjunction · {Degrees:F3}° separation"),
        _ => throw new ArgumentOutOfRangeException(nameof(Kind))
    };
}
