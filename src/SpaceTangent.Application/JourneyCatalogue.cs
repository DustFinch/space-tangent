// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Time;

namespace SpaceTangent.Application;

public enum JourneyId { Eclipse, Halley, NewHorizons, LocalGroup, Evolution, Nebula, BlackHole, Universe }
public enum JourneyInput { Available, Surface, Ephemeris, Comet, Mission, PlanetCentre, Galaxy, Nebula, Lens, BlackHole }

/// <summary>Lightweight inventory. Preparing a route still checks the full trajectory at its actual dates.</summary>
public sealed record JourneyOffer(JourneyId Id, double Seconds, JourneyInput Input, string? Kernel = null)
{
    public bool Available => Input == JourneyInput.Available;

    public static IReadOnlyList<JourneyOffer> Inspect(SimulationWorld world, bool surface, bool lens)
    {
        ArgumentNullException.ThrowIfNull(world);
        var eclipse = Ground(SolarEclipseExperience.April2024);
        var halley = Ground(HalleyExperience.ApparitionDate);
        if (halley == JourneyInput.Available && HalleyExperience.ImportedComet(world) is null)
            halley = JourneyInput.Comet;
        var mission = NewHorizonsExperience.ImportedMission(world);
        string? kernel = mission is null ? null : NewHorizonsExperience.MissingKernel(world);
        return new JourneyOffer[]
        {
            new(JourneyId.Eclipse, SolarEclipseExperience.DurationSeconds, eclipse),
            new(JourneyId.Halley, HalleyExperience.DurationSeconds, halley),
            new(JourneyId.NewHorizons, NewHorizonsExperience.DurationSeconds,
                mission is null ? JourneyInput.Mission : kernel is null ? JourneyInput.Available : JourneyInput.PlanetCentre, kernel),
            new(JourneyId.LocalGroup, LocalGroupExperience.DurationSeconds,
                world.DeepSky.Find(new("dso/m31")) is null ? JourneyInput.Galaxy : JourneyInput.Available),
            new(JourneyId.Evolution, SolarEvolutionExperience.DurationSeconds, JourneyInput.Available),
            new(JourneyId.Nebula, NebulaExperience.DurationSeconds,
                NebulaExperience.Featured.Any(id => NebulaExperience.Available(world, id))
                    ? JourneyInput.Available : JourneyInput.Nebula),
            new(JourneyId.BlackHole, BlackHoleExperience.DurationSeconds, !lens ? JourneyInput.Lens :
                world.BlackHoles.Find(BlackHoleExperience.Featured[0]) is null ? JourneyInput.BlackHole : JourneyInput.Available),
            new(JourneyId.Universe, UniverseJourney.Duration, JourneyInput.Available)
        };

        JourneyInput Ground(DateOnly day)
        {
            if (!surface) return JourneyInput.Surface;
            var first = TimeConversion.FromUtc(new(day), TimeScale.Tdb);
            var last = TimeConversion.FromUtc(new(day.AddDays(1)), TimeScale.Tdb);
            return first.CompareTo(world.Ephemeris.Start) < 0 || last.CompareTo(world.Ephemeris.End) > 0
                ? JourneyInput.Ephemeris : JourneyInput.Available;
        }
    }
}
