// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Core.Observing;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private readonly ObserverCalculationSlot _chartSearch = new();
    private (ObserverEventContext Context, ObserverCalculationResult Result)? _charts;
    private ObserverChart _dayChart = null!, _yearChart = null!, _moonChart = null!;
    private Label _chartSummary = null!, _yearSummary = null!;
    private VBoxContainer _chartTable = null!;

    private void BuildObserverCharts()
    {
        var page = _workspace.AddPage("Charts", WorkspaceText.T("Charts.ObservingCharts"), "Location");
        page.AddChild(SimulatorTheme.Detail(WorkspaceText.T("Charts.CalculateForTheSelectedObjectSite")));
        AddButton(page, WorkspaceText.T("Charts.CalculateChartsAnd30Days"), () => _ = CalculateObserverCharts()).Name = "CalculateCharts";
        _chartSummary = SimulatorTheme.Detail(WorkspaceText.T("Charts.SelectAnObjectBeforeCalculating"));
        _chartSummary.Name = "ChartSummary";
        page.AddChild(_chartSummary);
        Heading(WorkspaceText.T("Charts.AltitudeLocalCivilDay"));
        _dayChart = new() { Name = "DayAltitudeChart" };
        _dayChart.SampleChosen += index => { if (CurrentCharts() is { } result && result.Days[0].Day.Samples[index].AltitudeDegrees is not null) SeekChart(result.Days[0].Day.Samples[index].Epoch); };
        page.AddChild(_dayChart);
        Heading(WorkspaceText.T("Charts.MidnightAltitudeCivilYear"));
        _yearSummary = SimulatorTheme.Detail("");
        page.AddChild(_yearSummary);
        _yearChart = new() { Name = "YearAltitudeChart" };
        _yearChart.SampleChosen += index => { if (CurrentCharts() is { } result && result.Year[index].Midnight.AltitudeDegrees is not null) SeekChart(result.Year[index].Midnight.Epoch); };
        page.AddChild(_yearChart);
        Heading(WorkspaceText.T("Charts.AngleToMoon30Days"));
        _moonChart = new() { Name = "MoonAngleChart" };
        _moonChart.SampleChosen += index => { if (CurrentCharts() is { } result && result.MoonAngles[index].MoonSeparationDegrees is not null) SeekChart(result.MoonAngles[index].Epoch); };
        page.AddChild(_moonChart);
        AddButton(page, WorkspaceText.T("Charts.Export30DayCsv"), ExportObserverCharts).Name = "ExportCharts";
        page.AddChild(SimulatorTheme.Detail(WorkspaceText.T("Charts.RiseHighestAltitudeSetAtA")));
        _chartTable = new() { Name = "ObserverChartTable" };
        page.AddChild(_chartTable);
        void Heading(string title)
        {
            var label = SimulatorTheme.Section(title);
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            page.AddChild(label);
        }
    }

    private ObserverCalculationResult? CurrentCharts() => _charts is { } charts && charts.Context == CurrentEventContext() ? charts.Result : null;

    private async Task CalculateObserverCharts()
    {
        if (!CanStartSceneWork) return;
        var session = Session!;
        var observer = session[_active];
        var context = CurrentEventContext();
        _chartSearch.Cancel();
        using var cancellation = _chartSearch.Begin();
        using var resourceUse = _addonResources.Borrow(context.World.DistantStars);
        _charts = null;
        foreach (Node row in _chartTable.GetChildren()) { _chartTable.RemoveChild(row); row.QueueFree(); }
        _dayChart.SetData(-90, 90, []); _yearChart.SetData(-90, 90, []); _moonChart.SetData(0, 180, []);
        _yearSummary.Text = "";
        _chartSummary.Text = WorkspaceText.T("Charts.CalculatingObservingCharts");
        try
        {
            var result = await Task.Run(() => ObserverCalculations.Calculate(context.World, observer, context.DeltaT,
                cancellation.Token), cancellation.Token);
            if (cancellation.IsCancellationRequested || !IsInsideTree()) return;
            if (!ReferenceEquals(session, Session) || CurrentEventContext() != context)
            { _chartSummary.Text = WorkspaceText.T("Charts.ObserverConditionsChangedRecalculateCharts"); return; }
            _charts = (context, result);
            _chartSummary.Text = WorkspaceText.T("Charts.NameFromFirstdateDayscountDays",
                ("name", $"{result.Name}"),
                ("firstDate", $"{result.FirstDate}"),
                ("daysCount", $"{result.Days.Count}"));
            var samples = result.Days[0].Day.Samples;
            _dayChart.SetData(-90, 90, [samples.Select(row => row.AltitudeDegrees).ToArray(),
                samples.Select(row => row.SunAltitudeDegrees).ToArray(), samples.Select(row => row.MoonAltitudeDegrees).ToArray()]);
            _yearChart.SetData(-90, 90, [result.Year.Select(row => row.Midnight.AltitudeDegrees).ToArray()],
                result.Year.Select(row => row.Midnight.SunAltitudeDegrees).ToArray(), result.Year.Select(row => row.VisibleAtNight).ToArray());
            _yearSummary.Text = WorkspaceText.T("Charts.YearcountCivilDatesYearcountnextNightsAbove",
                ("yearCount", $"{result.Year.Count}"),
                ("yearCountNext", $"{result.Year.Count(row => row.VisibleAtNight is true)}")) +
                (result.BestNight is { } best ? WorkspaceText.T("Charts.BestMidnightBestBestnightaltitude",
                    ("best", $"{best}"),
                    ("bestNightAltitude", FormattableString.Invariant($"{result.BestNightAltitude:F1}"))) : WorkspaceText.T("Charts.NoQualifyingMidnightSample")) +
                WorkspaceText.T("Charts.BottomStripGreenVisibleGreyNot");
            _moonChart.SetData(0, 180, [result.MoonAngles.Select(row => row.MoonSeparationDegrees).ToArray()]);
            foreach (var row in result.Days)
            {
                var maximum = row.Day.Maximum;
                string text = row.Date + " · " + Clock(row.Day.Rise) + " / " + Clock(maximum?.Epoch) + " / " + Clock(row.Day.Set) + "\n" +
                    WorkspaceText.T("Charts.AltitudeAltitudedegreesEstMagMagnitudeElongation",
                        ("altitudeDegrees", FormattableString.Invariant($"{maximum?.AltitudeDegrees:F1}")),
                        ("magnitude", FormattableString.Invariant($"{maximum?.Magnitude:F1}")),
                        ("elongationDegrees", FormattableString.Invariant($"{maximum?.ElongationDegrees:F1}"))) +
                    (row.Day.CompleteCoverage ? "" : WorkspaceText.T("Charts.PartialNoData"));
                var button = AddButton(_chartTable, text, () => { if (maximum is { } at) SeekChart(at.Epoch); });
                button.Disabled = maximum is null;
                button.ClipText = true;
                button.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                button.TooltipText = text;
            }
            string Clock(SpaceTangent.Contracts.JulianInstant? at) => at is { } epoch ? CivilTimeLabel(epoch, context.DeltaT) : "—";
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error) when (error is OperationUnavailableException or ArgumentOutOfRangeException or ArithmeticException)
        {
            if (!cancellation.IsCancellationRequested && IsInsideTree() && CurrentEventContext() == context)
                _chartSummary.Text = WorkspaceText.T("Charts.CouldNotCalculateCharts") + error.Message;
        }
    }

    private void SeekChart(SpaceTangent.Contracts.JulianInstant epoch)
    {
        if (CurrentCharts() is null) { _status.Text = WorkspaceText.T("Charts.RecalculateChartsForTheCurrentObserver"); return; }
        if (epoch.CompareTo(Session!.World.Ephemeris.Start) < 0 || epoch.CompareTo(Session.World.Ephemeris.End) > 0)
        { _status.Text = WorkspaceText.T("Charts.NoEphemerisAtThisChartSample"); return; }
        Session!.SetPlaying(_active, false);
        Seek(_active, epoch);
    }

    private void ExportObserverCharts()
    {
        if (CurrentCharts() is not { } result) { _status.Text = WorkspaceText.T("Charts.CalculateChartsInThisViewBefore"); return; }
        string directory = ObservationsDirectory();
        try
        {
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, $"ephemerides-{result.FirstDate}-{Guid.NewGuid():N}.csv");
            using (var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew))) ObserverCalculations.WriteCsv(writer, result);
            _status.Text = WorkspaceText.T("Charts.30DayCsvSavedToPath", ("path", $"{path}"));
        }
        catch (Exception error) when (IsLoadError(error)) { _status.Text = WorkspaceText.T("Charts.CouldNotWriteEphemerides") + error.Message; }
    }
}
