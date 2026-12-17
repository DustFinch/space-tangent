// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Application.Localization;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;

namespace SpaceTangent.Application;

public static class CivilCalendarDisplay
{
    private static readonly string[] Tzolkin = ["Imix", "Ik", "Akbal", "Kan", "Chicchan", "Cimi", "Manik", "Lamat", "Muluc", "Oc", "Chuen", "Eb", "Ben", "Ix", "Men", "Cib", "Caban", "Etznab", "Cauac", "Ahau"];
    private static readonly string[] Haab = ["Pop", "Uo", "Zip", "Zotz", "Tzec", "Xul", "Yaxkin", "Mol", "Chen", "Yax", "Zac", "Ceh", "Mac", "Kankin", "Muan", "Pax", "Kayab", "Cumku", "Uayeb"];


    public static HistoricalDate? CivilDay(JulianInstant epoch, DeltaTModel model)
    {
        try { return HistoricalDate.FromGregorian(TimeConversion.ToUtc(epoch).Date); }
        catch (ArgumentOutOfRangeException) { return EarthCivilTime.ModeledHistoricalUt1(epoch, model)?.Date; }
    }

    public static string Format(HistoricalDate date) => Format(date, russian: false);

    public static string Format(HistoricalDate date, bool russian) => Format(date, LanguagePack.Load(russian ? "ru" : "en"));

    public static string Format(HistoricalDate date, LanguagePack pack)
    {
        long day = date.DayNumber;
        var julian = CalendarSystems.Julian(day);
        var iso = CalendarSystems.Iso(day);
        var hebrew = CalendarSystems.Hebrew(day);
        var islamic = CalendarSystems.Islamic(day);
        var maya = CalendarSystems.Maya(day);
        bool firstAdar = hebrew is { Month: 12 } h && (7 * h.Year + 1) % 19 < 7;
        string month = firstAdar ? pack.Text("Calendar.FirstAdar") :
            hebrew is { } known ? pack.Text($"Calendar.HebrewMonths{known.Month}") : "";
        return string.Join('\n',
            pack.Text("Calendar.Civil", ("date", date.ToString())),
            pack.Text("Calendar.Julian", ("date", FormattableString.Invariant($"{julian.Year:D4}-{julian.Month:D2}-{julian.Day:D2}"))),
            iso is { } w ? pack.Text("Calendar.Iso", ("week", FormattableString.Invariant($"{w.Year}-W{w.Week:D2}")),
                ("day", w.DayOfYear.ToString(pack.Culture))) : pack.Text("Calendar.Missing"),
            hebrew is { } d ? pack.Text("Calendar.Hebrew", ("day", d.Day.ToString(pack.Culture)),
                ("month", month), ("year", d.Year.ToString(pack.Culture))) : pack.Text("Calendar.PreEpoch"),
            pack.Text("Calendar.Islamic", ("day", islamic.Day.ToString(pack.Culture)),
                ("month", pack.Text($"Calendar.IslamicMonths{islamic.Month}")), ("year", islamic.Year.ToString(pack.Culture))),
            pack.Text("Calendar.Maya", ("date", maya.LongCount.ToString())),
            pack.Text("Calendar.Tzolkin", ("date", $"{maya.TzolkinNumber} {Tzolkin[maya.TzolkinName]}")),
            pack.Text("Calendar.Haab", ("date", $"{maya.HaabDay} {Haab[maya.HaabMonth]}")));
    }
}
