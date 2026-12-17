// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Core.Time;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private sealed record AlmanacContext(SimulationWorld World, int View, CalculationSite Site, DeltaTModel DeltaT, int Generation);
    private readonly ObserverCalculationSlot _almanacSearch = new();
    private VBoxContainer _almanacRows = null!;
    private Label _almanacSummary = null!;

    private void BuildAlmanacControls()
    {
        var page = _workspace.AddPage("Events", WorkspaceText.Choose("Nearby events", "Ближайшие события"), "Location");
        page.AddChild(SimulatorTheme.Detail(WorkspaceText.Choose(
            "45 days: geocentric phases, approaches, elongations and seasons; eclipses at this Earth site. The first global Jovian shadow is searched over 3 days. Meteor maxima are dates, not precise times.",
            "45 дней: геоцентрические фазы, сближения, элонгации и сезоны; затмения для земной площадки. Первая глобальная тень на Юпитере — за 3 дня. Максимумы метеоров указаны датой, без точного времени.")));
        AddButton(page, WorkspaceText.Choose("Calculate nearby events", "Найти ближайшие события"), () => _ = FindNearbyEvents()).Name = "CalculateAlmanac";
        _almanacSummary = SimulatorTheme.Detail(WorkspaceText.Choose("Calculate from the active view's epoch and site.",
            "Расчёт с учётом времени и места активного вида."));
        _almanacSummary.Name = "AlmanacSummary";
        page.AddChild(_almanacSummary);
        _almanacRows = new() { Name = "AlmanacRows" };
        page.AddChild(_almanacRows);
    }

    private AlmanacContext CurrentAlmanacContext()
    {
        var session = Session!;
        return new(session.World, session.ViewIdentity(_active), CalculationSiteOf(session[_active]), session.DeltaT, _loadGeneration);
    }

    private async Task FindNearbyEvents()
    {
        if (!CanStartSceneWork) return;
        var session = Session!;
        var observer = session[_active];
        var context = CurrentAlmanacContext();
        _almanacSearch.Cancel();
        using var cancellation = _almanacSearch.Begin();
        using var resourceUse = _addonResources.Borrow(context.World.DistantStars);
        ClearAlmanacRows();
        _almanacSummary.Text = WorkspaceText.Choose("Calculating nearby events…", "Поиск ближайших событий…");
        var meteors = _brightSky?.Meteors;
        try
        {
            var result = await Task.Run(() => NearbyAlmanac.Find(context.World, observer, context.DeltaT, meteors,
                cancellation.Token), cancellation.Token);
            if (cancellation.IsCancellationRequested || !IsInsideTree()) return;
            if (!ReferenceEquals(session, Session) || context != CurrentAlmanacContext())
            { _almanacSummary.Text = WorkspaceText.Choose("Observer conditions changed. Recalculate nearby events.",
                "Условия наблюдения изменились. Повторите поиск событий."); return; }
            _almanacSummary.Text = WorkspaceText.Choose($"{result.Count} events · from {CivilTimeLabel(observer.Epoch, context.DeltaT)}",
                $"Событий: {result.Count} · с {CivilTimeLabel(observer.Epoch, context.DeltaT)}");
            foreach (var entry in result)
            {
                string time = entry.DateOnly ? CivilCalendarDisplay.CivilDay(entry.Epoch, context.DeltaT)?.ToString() ?? "—" :
                    CivilTimeLabel(entry.Epoch, context.DeltaT);
                string description = WorkspaceText.Event(entry.Caption, entry.Description);
                var button = AddButton(_almanacRows, time + "\n" + description, () =>
                {
                    if (context != CurrentAlmanacContext())
                    {
                        _status.Text = WorkspaceText.Choose("Recalculate events for the current view, site, data and ΔT.",
                            "Пересчитайте события для текущего вида, места, данных и ΔT.");
                        return;
                    }
                    session.SetPlaying(_active, false);
                    if (entry.Target is { } target && session.World.Catalogue.Find(target) is not null)
                        session.SelectObject(_active, target);
                    Seek(_active, entry.Epoch);
                    _status.Text = description;
                });
                button.ClipText = true;
                button.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                button.TooltipText = time + "\n" + description;
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error) when (error is OperationUnavailableException or ArgumentOutOfRangeException or ArithmeticException)
        {
            if (!cancellation.IsCancellationRequested && IsInsideTree() && context == CurrentAlmanacContext())
                _almanacSummary.Text = WorkspaceText.Choose("Could not calculate nearby events: ",
                    "Не удалось рассчитать ближайшие события: ") + error.Message;
        }
    }

    private void ClearAlmanacRows()
    {
        foreach (Node child in _almanacRows.GetChildren())
        {
            _almanacRows.RemoveChild(child);
            child.QueueFree();
        }
    }
}
