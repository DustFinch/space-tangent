// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application.Localization;
using SpaceTangent.Application;
using SpaceTangent.Core.World;
using SpaceTangent.Core.Observing;

namespace SpaceTangent.Godot.UI;

internal static class WorkspaceText
{
    private static LanguagePack _pack = LanguagePack.Load(TranslationServer.GetLocale());
    internal static LanguagePack Pack => _pack;
    internal static bool Russian => _pack.Language.Code == "ru";
    internal static string T(string key, params ReadOnlySpan<(string Name, string Value)> fields) =>
        fields.IsEmpty ? ControlTranslations.Caption(key) : _pack.Text(key, fields);

    internal static void Select(InterfaceLanguage language) => _pack = LanguagePack.Load(language.Code);

    internal static string Choose(string english, string russian) => Russian ? russian : english;

    // Text fields allow either decimal mark. File formats and command-line options remain invariant.
    internal static bool TryNumber(string text, out double value) =>
        LanguagePack.TryNumber(text, out value);

    internal static string Digits(string text) => LanguagePack.NumericInput(text);
    internal static string Format(FormattableString value) => value.ToString(Pack.Culture);

    // Keep signs, decimal marks and unit symbols in physical order inside a right-to-left line.
    internal static string Quantity(FormattableString value) =>
        Pack.Language.RightToLeft ? "\u2066" + Format(value) + "\u2069" : Format(value);

    // Chinese and Japanese readers use units of a hundred million years.
    internal static string Age(double gigayears) => Pack.Language.Code is "zh-Hans" or "zh-Hant" or "ja"
        ? Format($"{gigayears * 10:F1}") : Format($"{gigayears:F2}");

    internal static string Pilot(ShipPilot pilot) => pilot switch
    {
        ShipPilot.Manual => T("Names.Manual"),
        ShipPilot.Approach => T("Names.Approach"),
        ShipPilot.Orbit => T("Names.Orbit"),
        _ => pilot.ToString()
    };

    internal static string Event(ObservationCaption? caption, string fallback)
    {
        if (caption is not { } item) return fallback;
        string angle(int digits) => item.Degrees.ToString($"F{digits}", _pack.Culture);
        string name = PlanetName(item.Name ?? "");
        string other = PlanetName(item.Other ?? T("Event.Target"));
        if (item.Kind is ObservationKind.SolarEclipse or ObservationKind.LunarEclipse)
        {
            bool lunar = item.Kind == ObservationKind.LunarEclipse;
            string description = (lunar, item.Eclipse) switch
            {
                (true, EclipseClass.Total) => T("Event.LunarTotal"),
                (true, EclipseClass.Penumbral) => T("Event.LunarPenumbral"),
                (true, _) => T("Event.LunarPartial"),
                (false, EclipseClass.Total) => T("Event.SolarTotal"),
                (false, EclipseClass.Annular) => T("Event.SolarAnnular"),
                _ => T("Event.SolarPartial")
            };
            return !item.Local ? description : T(lunar ? "Event.LocalMoon" : "Event.Local", ("event", description));
        }
        return item.Kind switch
        {
            ObservationKind.NewMoon => T("Event.NewMoon"),
            ObservationKind.FirstQuarter => T("Event.FirstQuarter"),
            ObservationKind.FullMoon => T("Event.FullMoon"),
            ObservationKind.LastQuarter => T("Event.LastQuarter"),
            ObservationKind.Opposition => T("Event.Opposition", ("name", name)),
            ObservationKind.Elongation => T("Event.Elongation", ("name", name), ("angle", angle(2))),
            ObservationKind.Season => item.Degrees switch
            {
                0 => T("Event.March"), 90 => T("Event.June"),
                180 => T("Event.September"), _ => T("Event.December")
            },
            ObservationKind.Approach => T("Event.Approach", ("name", name), ("other", other), ("angle", angle(3))),
            ObservationKind.Shadow => T("Event.Shadow", ("name", name)),
            ObservationKind.MeteorPeak => T("Event.MeteorPeak", ("name", name)),
            ObservationKind.Flare => T("Event.Flare", ("name", name),
                ("magnitude", item.Magnitude.ToString("F1", _pack.Culture)), ("angle", angle(1))),
            ObservationKind.Pass => T("Event.Pass", ("name", name), ("angle", angle(1))),
            ObservationKind.Conjunction => T("Event.Conjunction", ("name", name), ("other", other), ("angle", angle(3))),
            _ => fallback
        };
    }

    internal static string ObjectName(CatalogueObject item) => DemoWorlds.Find(item.Id) is null
        ? Pack.DisplayName(item) : item.Name + T("Names.Fictional");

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

    internal static string PlanetName(string name) => Pack.SolarName(name);
}
