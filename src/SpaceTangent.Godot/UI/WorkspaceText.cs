// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application.Localization;
using System.Globalization;
using SpaceTangent.Application;
using SpaceTangent.Core.World;
using SpaceTangent.Core.Observing;

namespace SpaceTangent.Godot.UI;

internal static class WorkspaceText
{
    private static LanguagePack _pack = LanguagePack.Load(TranslationServer.GetLocale());
    internal static bool Russian => _pack.Language.Code == "ru";
    internal static string T(string key, params ReadOnlySpan<(string Name, string Value)> fields) =>
        _pack.Text(key, fields);

    internal static string Choose(string english, string russian) => Russian ? russian : english;

    // Text fields allow either decimal mark. File formats and command-line options remain invariant.
    internal static bool TryNumber(string text, out double value) =>
        double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
        && double.IsFinite(value);

    internal static string Pilot(ShipPilot pilot) => pilot switch
    {
        ShipPilot.Manual => T("Names.Manual"),
        ShipPilot.Approach => T("Names.Approach"),
        ShipPilot.Orbit => T("Names.Orbit"),
        _ => pilot.ToString()
    };

    internal static string Event(ObservationCaption? caption, string fallback)
    {
        if (!Russian || caption is not { } item) return fallback;
        string eclipse = item.Eclipse switch
        {
            EclipseClass.Total => "Полное",
            EclipseClass.Annular => "Кольцеобразное",
            EclipseClass.Penumbral => "Полутеневое",
            _ => "Частное"
        };
        return item.Kind switch
        {
            ObservationKind.NewMoon => "Новолуние",
            ObservationKind.FirstQuarter => "Первая четверть",
            ObservationKind.FullMoon => "Полнолуние",
            ObservationKind.LastQuarter => "Последняя четверть",
            ObservationKind.Opposition => $"Противостояние · {item.Name}",
            ObservationKind.Elongation => $"Наибольшая элонгация · {item.Name} · {item.Degrees:F2}°",
            ObservationKind.Season => item.Degrees switch
            {
                0 => "Мартовское равноденствие", 90 => "Июньское солнцестояние",
                180 => "Сентябрьское равноденствие", _ => "Декабрьское солнцестояние"
            },
            ObservationKind.Approach => $"Сближение · {item.Name} / {item.Other ?? "цель"} · {item.Degrees:F3}°",
            ObservationKind.SolarEclipse => $"{eclipse} солнечное затмение" + (item.Local ? " · в месте наблюдения" : ""),
            ObservationKind.LunarEclipse => $"{eclipse} лунное затмение" + (item.Local ? " · Луна над горизонтом" : ""),
            ObservationKind.Shadow => $"Тень спутника {item.Name} на Юпитере · сферическая модель",
            ObservationKind.MeteorPeak => $"Максимум потока {item.Name} · только дата",
            ObservationKind.Flare => $"{item.Name} вспышка · блеск {item.Magnitude:F1} · высота {item.Degrees:F1}°",
            ObservationKind.Pass => $"Пролёт {item.Name} · максимальная высота {item.Degrees:F1}°",
            ObservationKind.Conjunction => $"Соединение {item.Name} и {item.Other} · расстояние {item.Degrees:F3}°",
            _ => fallback
        };
    }

    internal static string ObjectName(CatalogueObject item) => DemoWorlds.Find(item.Id) is null
        ? item.Name : item.Name + T("Names.Fictional");

    internal static string ObjectKind(CatalogueKind kind) => kind switch
    {
        CatalogueKind.Star => T("Names.Star"),
        CatalogueKind.Planet => T("Names.Planet"),
        CatalogueKind.Moon => T("Names.Moon"),
        CatalogueKind.Spacecraft => T("Names.Spacecraft"),
        CatalogueKind.DwarfPlanet => T("Names.DwarfPlanet"),
        CatalogueKind.Asteroid => T("Names.Asteroid"),
        CatalogueKind.Comet => T("Names.Comet"),
        CatalogueKind.Galaxy => T("Names.Galaxy"),
        CatalogueKind.Nebula => T("Names.Nebula"),
        CatalogueKind.Cluster => T("Names.Cluster"),
        CatalogueKind.SurfaceLocation => T("Names.SurfaceLocation"),
        CatalogueKind.BlackHole => T("Names.BlackHole"),
        _ => kind.ToString().ToUpperInvariant()
    };

    internal static (string Title, string Caption) Chapter(JourneyChapter chapter) =>
        (_pack.Find($"Chapter.{chapter.Id}.title") ?? chapter.Title,
         _pack.Find($"Chapter.{chapter.Id}.caption") ?? chapter.Caption);

    internal static string JourneyError(string message)
    {
        const string suffix = " in the planet data directory for a correctly centred flyby.";
        if (message.StartsWith("Install ", StringComparison.Ordinal) && message.EndsWith(suffix, StringComparison.Ordinal))
            return T("Failure.InstallKernel", ("kernel", message[8..^suffix.Length]));
        return message switch
        {
            "The compact object is absent from the catalogue." => T("Failure.TheCompactObjectIsAbsentFromTheCatalogue"),
            "The compact object's spatial state is unavailable." => T("Failure.TheCompactObjectSSpatialStateIsUnavailable"),
            "This date is outside the installed ephemeris coverage." => T("Failure.ThisDateIsOutsideTheInstalledEphemerisCoverage"),
            "Install an original Halley comet catalogue to start this journey." => T("Failure.InstallAnOriginalHalleyCometCatalogueToStartThis"),
            "The imported comet is not above 15° in a dark sky at this site on this UTC date. Try 8 April 1986 at Siding Spring or La Silla." => T("Failure.TheImportedCometIsNotAbove15InA"),
            "The dark-sky interval is too short for this journey. Try another date or site." => T("Failure.TheDarkSkyIntervalIsTooShortForThisJourney"),
            "The imported comet has no state at this time." => T("Failure.TheImportedCometHasNoStateAtThisTime"),
            "The comet direction is unavailable." => T("Failure.TheCometDirectionIsUnavailable"),
            "The selected catalogue object has no supported planetary-nebula profile." => T("Failure.TheSelectedCatalogueObjectHasNoSupportedPlanetaryNebulaProfile"),
            "Install the New Horizons reconstructed SPICE catalogue to start this journey." => T("Failure.InstallTheNewHorizonsReconstructedSpiceCatalogueToStart"),
            "The installed ephemeris does not cover this mission interval." => T("Failure.TheInstalledEphemerisDoesNotCoverThisMissionInterval"),
            "The imported trajectory or encounter body has no state at this time. Install the complete reconstructed mission data." => T("Failure.TheImportedTrajectoryOrEncounterBodyHasNoState"),
            "The mission camera would be inside the encounter body." => T("Failure.TheMissionCameraWouldBeInsideTheEncounterBody"),
            "An encounter body is unavailable during the camera turn." => T("Failure.AnEncounterBodyIsUnavailableDuringTheCameraTurn"),
            _ => message
        };
    }

    internal static string PlanetName(string name) => Russian ? name switch
    {
        "Mercury" => "Меркурий", "Venus" => "Венера", "Earth" => "Земля", "Mars" => "Марс",
        "Jupiter" => "Юпитер", "Saturn" => "Сатурн", "Uranus" => "Уран", "Neptune" => "Нептун",
        _ => name
    } : name;
}
