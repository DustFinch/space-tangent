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
        var page = _workspace.AddPage("Charts", WorkspaceText.Choose("Observing charts", "Графики наблюдений"), "Location");
        page.AddChild(SimulatorTheme.Detail(WorkspaceText.Choose("Calculate for the selected object, site, local civil clock and ΔT. Blue: target; gold: Sun; grey: Moon. Click a chart or table row to seek. Gaps mean unavailable data; scripted add-on callbacks are not run by this background calculation.",
            "Расчёт для выбранного объекта, места и местного времени с учётом ΔT. Синий — цель, золотой — Солнце, серый — Луна. Нажмите на график или строку таблицы для перехода. Пробелы означают отсутствие данных. Фоновый расчёт не вызывает сценарии дополнений.")));
        AddButton(page, WorkspaceText.Choose("Calculate charts and 30 days", "Графики и прогноз на 30 дней"), () => _ = CalculateObserverCharts()).Name = "CalculateCharts";
        _chartSummary = SimulatorTheme.Detail(WorkspaceText.Choose("Select an object before calculating.",
            "Сначала выберите объект."));
        _chartSummary.Name = "ChartSummary";
        page.AddChild(_chartSummary);
        Heading(WorkspaceText.Choose("Altitude · local civil day (°)", "Высота · местные сутки (°)"));
        _dayChart = new() { Name = "DayAltitudeChart" };
        _dayChart.SampleChosen += index => { if (CurrentCharts() is { } result && result.Days[0].Day.Samples[index].AltitudeDegrees is not null) SeekChart(result.Days[0].Day.Samples[index].Epoch); };
        page.AddChild(_dayChart);
        Heading(WorkspaceText.Choose("Midnight altitude · civil year (°)", "Высота в полночь · год (°)"));
        _yearSummary = SimulatorTheme.Detail("");
        page.AddChild(_yearSummary);
        _yearChart = new() { Name = "YearAltitudeChart" };
        _yearChart.SampleChosen += index => { if (CurrentCharts() is { } result && result.Year[index].Midnight.AltitudeDegrees is not null) SeekChart(result.Year[index].Midnight.Epoch); };
        page.AddChild(_yearChart);
        Heading(WorkspaceText.Choose("Angle to Moon · 30 days (°)", "Угол до Луны · 30 дней (°)"));
        _moonChart = new() { Name = "MoonAngleChart" };
        _moonChart.SampleChosen += index => { if (CurrentCharts() is { } result && result.MoonAngles[index].MoonSeparationDegrees is not null) SeekChart(result.MoonAngles[index].Epoch); };
        page.AddChild(_moonChart);
        AddButton(page, WorkspaceText.Choose("Export 30-day CSV", "Экспорт 30 дней в CSV"), ExportObserverCharts).Name = "ExportCharts";
        page.AddChild(SimulatorTheme.Detail(WorkspaceText.Choose("Rise / highest altitude / set at a level horizon. Standard Earth refraction and Sun/Moon disc estimates; magnitudes use an approximate Lambert model. A dash is unavailable or has no crossing. Times below use UTC, or modeled UT1 before UTC coverage.",
            "Восход, кульминация и заход для ровного горизонта. Учтены стандартная земная рефракция и примерные размеры дисков Солнца и Луны. Оценка блеска по модели Ламберта. Прочерк означает отсутствие данных или пересечения. Время в UTC, до введения UTC — модельное UT1.")));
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
        _chartSummary.Text = WorkspaceText.Choose("Calculating observing charts…", "Расчёт графиков наблюдения…");
        try
        {
            var result = await Task.Run(() => ObserverCalculations.Calculate(context.World, observer, context.DeltaT,
                cancellation.Token), cancellation.Token);
            if (cancellation.IsCancellationRequested || !IsInsideTree()) return;
            if (!ReferenceEquals(session, Session) || CurrentEventContext() != context)
            { _chartSummary.Text = WorkspaceText.Choose("Observer conditions changed. Recalculate charts.",
                "Условия наблюдения изменились. Пересчитайте графики."); return; }
            _charts = (context, result);
            _chartSummary.Text = WorkspaceText.Choose($"{result.Name} · from {result.FirstDate} · {result.Days.Count} days",
                $"{result.Name} · с {result.FirstDate} · дней: {result.Days.Count}");
            var samples = result.Days[0].Day.Samples;
            _dayChart.SetData(-90, 90, [samples.Select(row => row.AltitudeDegrees).ToArray(),
                samples.Select(row => row.SunAltitudeDegrees).ToArray(), samples.Select(row => row.MoonAltitudeDegrees).ToArray()]);
            _yearChart.SetData(-90, 90, [result.Year.Select(row => row.Midnight.AltitudeDegrees).ToArray()],
                result.Year.Select(row => row.Midnight.SunAltitudeDegrees).ToArray(), result.Year.Select(row => row.VisibleAtNight).ToArray());
            _yearSummary.Text = WorkspaceText.Choose($"{result.Year.Count} civil dates · {result.Year.Count(row => row.VisibleAtNight is true)} nights above 10° while Sun below −12°\n",
                $"Дней: {result.Year.Count} · ночей с целью выше 10° и Солнцем ниже −12°: {result.Year.Count(row => row.VisibleAtNight is true)}\n") +
                (result.BestNight is { } best ? WorkspaceText.Choose(FormattableString.Invariant($"Best midnight: {best} · {result.BestNightAltitude:F1}°"),
                    FormattableString.Invariant($"Лучшее время в полночь: {best} · {result.BestNightAltitude:F1}°")) : WorkspaceText.Choose("No qualifying midnight sample.",
                    "Нет подходящих данных на полночь.")) +
                WorkspaceText.Choose("\nBottom strip: green visible / grey not visible / muted red no data. Gold shade: midnight sunlight.",
                    "\nНижняя полоса: зелёный — видно, серый — не видно, тёмно-красный — нет данных. Золотой фон означает солнечный свет в полночь.");
            _moonChart.SetData(0, 180, [result.MoonAngles.Select(row => row.MoonSeparationDegrees).ToArray()]);
            foreach (var row in result.Days)
            {
                var maximum = row.Day.Maximum;
                string text = row.Date + " · " + Clock(row.Day.Rise) + " / " + Clock(maximum?.Epoch) + " / " + Clock(row.Day.Set) + "\n" +
                    WorkspaceText.Choose(FormattableString.Invariant($"Altitude {maximum?.AltitudeDegrees:F1}° · est. mag {maximum?.Magnitude:F1} · elongation {maximum?.ElongationDegrees:F1}°"),
                        FormattableString.Invariant($"Высота {maximum?.AltitudeDegrees:F1}° · оценка блеска {maximum?.Magnitude:F1} · элонгация {maximum?.ElongationDegrees:F1}°")) +
                    (row.Day.CompleteCoverage ? "" : WorkspaceText.Choose(" · partial/no data",
                        " · данные неполны или отсутствуют"));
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
                _chartSummary.Text = WorkspaceText.Choose("Could not calculate charts: ", "Не удалось рассчитать графики: ") + error.Message;
        }
    }

    private void SeekChart(SpaceTangent.Contracts.JulianInstant epoch)
    {
        if (CurrentCharts() is null) { _status.Text = WorkspaceText.Choose("Recalculate charts for the current observer and data.",
            "Пересчитайте графики для текущего наблюдателя и данных."); return; }
        if (epoch.CompareTo(Session!.World.Ephemeris.Start) < 0 || epoch.CompareTo(Session.World.Ephemeris.End) > 0)
        { _status.Text = WorkspaceText.Choose("No ephemeris at this chart sample.", "Для этой точки графика нет эфемерид."); return; }
        Session!.SetPlaying(_active, false);
        Seek(_active, epoch);
    }

    private void ExportObserverCharts()
    {
        if (CurrentCharts() is not { } result) { _status.Text = WorkspaceText.Choose("Calculate charts in this view before exporting.",
            "Перед экспортом рассчитайте графики в этом виде."); return; }
        string directory = ObservationsDirectory();
        try
        {
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, $"ephemerides-{result.FirstDate}-{Guid.NewGuid():N}.csv");
            using (var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew))) ObserverCalculations.WriteCsv(writer, result);
            _status.Text = WorkspaceText.Choose($"30-day CSV saved to {path}", $"CSV за 30 дней сохранён в {path}");
        }
        catch (Exception error) when (IsLoadError(error)) { _status.Text = WorkspaceText.Choose("Could not write ephemerides: ",
            "Не удалось записать эфемериды: ") + error.Message; }
    }
}
