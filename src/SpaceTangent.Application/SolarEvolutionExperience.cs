// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;

namespace SpaceTangent.Application;

public enum EvolutionView { InnerSystem, WholeSystem, EarthMoon }
public sealed record EvolutionPlanet(PlanetDefinition Body, Vector3d PositionAu, double OrbitAu, bool Engulfed);
public sealed record SolarEvolutionFrame(double FutureGigayears, double SunRadiusAu, double SunTemperatureKelvin,
    double SunMassRatio, double MoonDistanceKilometers, bool EarthSurvives, IReadOnlyList<EvolutionPlanet> Planets);

/// <summary>Deliberately simplified visual evolution, entirely independent of physical ephemeris evaluation.</summary>
public sealed class SolarEvolutionExperience
{
    public const double DurationSeconds = 180;
    public const double AstronomicalUnitKilometers = 149_597_870.7;
    private static readonly double[] Ages = [0, 1, 3, 5, 6, 6.7, 7, 8];
    private static readonly double[] Times = [0, 25, 50, 80, 110, 140, 160, DurationSeconds];
    private static readonly double[] Radii = [1, 1.1, 1.4, 3, 50, 300, .012, .012];
    private static readonly double[] Temperatures = [5772, 5700, 5500, 4800, 3600, 3000, 40_000, 15_000];
    private static readonly double[] Masses = [1, 1, 1, .99, .95, .85, .54, .54];
    private static readonly double[] Orbits = [.387, .723, 1, 1.524, 5.203, 9.537, 19.191, 30.069];
    public JourneyTimeline Timeline { get; } = new([
        new("ev-present", "The present Solar System", "ILLUSTRATIVE evolution. The scientific date and saved camera remain unchanged. Planet sizes and orbital motion are enlarged for visibility; this is not a long-term numerical forecast.", 0),
        new("ev-one", "One billion years from now", "The Sun gradually changes. This separate age scale is unrelated to the ordinary time-rate control. Choose Earth–Moon to compare the illustrative lunar recession.", 25),
        new("ev-three", "A changing Earth–Moon system", "The Moon's illustrative distance grows but does not extrapolate today's recession rate indefinitely. Tides, climate and detailed dynamics are not solved here.", 50),
        new("ev-subgiant", "Leaving the main sequence", "A simplified Sun swells and cools. The broad sequence follows stellar evolution; the exact ages, radii and orbital phases here are illustrative assumptions.", 80),
        new("ev-giant", "The red giant grows", "The expanding photosphere becomes visible on the orbital scale. Slow stellar mass loss expands the surviving model orbits. This is a prescribed illustration, not an N-body integration.", 110),
        new("ev-peak", "One possible fate of the inner planets", "At this illustrative giant maximum the inner planets, including Earth, are engulfed. Their disappearance is retained when the star later contracts; the real fate of Earth depends on tides and stellar mass loss.", 140),
        new("ev-dwarf", "A white-dwarf remnant", "After shedding its envelope the Sun leaves a small hot remnant. Surviving outer orbits are wider in this simplified mass-loss picture; engulfed planets do not reappear.", 160),
        new("ev-end", "A cooling remnant", "The white dwarf cools. Stop closes this illustration and immediately returns to the original scientific camera and date. No planetary ephemeris was sampled at these future ages.", DurationSeconds)
    ]);

    public double AgeAt(double seconds)
    {
        var (index, fraction) = Segment(seconds);
        return Ages[index] + (Ages[Math.Min(index + 1, Ages.Length - 1)] - Ages[index]) * fraction;
    }

    public SolarEvolutionFrame At(double seconds)
    {
        var (index, t) = Segment(seconds);
        double radius = LogValue(Radii), temperature = LogValue(Temperatures), mass = Linear(Masses), age = AgeAt(seconds);
        double sunAu = radius * 695_700 / AstronomicalUnitKilometers;
        double maximumAu = 300 * 695_700 / AstronomicalUnitKilometers;
        var planets = PlanetCatalogue.Planets.Select((body, i) =>
        {
            double orbit = Orbits[i] / mass;
            // Presentation motion makes orbits readable and is explicitly not a future orbital phase.
            double angle = .7 * i + seconds * Math.Tau / (12 * Math.Sqrt(Math.Pow(Orbits[i], 3)));
            bool engulfed = index >= 5 ? Orbits[i] / .85 <= maximumAu : orbit <= sunAu;
            return new EvolutionPlanet(body, new(orbit * Math.Cos(angle), orbit * Math.Sin(angle), orbit * .015 * Math.Sin(angle * .3)), orbit, engulfed);
        }).ToArray();
        return new(age, sunAu, temperature, mass, 384_399 + 218_000 * (1 - Math.Exp(-age / 3)),
            !planets[2].Engulfed, Array.AsReadOnly(planets));

        double Linear(double[] values) => values[index] + (values[Math.Min(index + 1, values.Length - 1)] - values[index]) * t;
        double LogValue(double[] values) => Math.Exp(Math.Log(values[index]) +
            (Math.Log(values[Math.Min(index + 1, values.Length - 1)]) - Math.Log(values[index])) * t);
    }

    private (int Index, double Fraction) Segment(double seconds)
    {
        _ = Timeline.At(seconds);
        int index = 0;
        while (index + 1 < Times.Length && Times[index + 1] <= seconds) index++;
        double t = index == Times.Length - 1 ? 0 : (seconds - Times[index]) / (Times[index + 1] - Times[index]);
        return (index, t * t * (3 - 2 * t));
    }
}
