// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Time;
using SpaceTangent.Core.Observing;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private sealed record CalculationSite(ObjectId Body, EarthSite Site, ObserverSiteClock? Clock, GroundSkyConditions? Conditions);
    private static CalculationSite CalculationSiteOf(ObserverView observer)
    {
        var camera = observer.ObserverCamera;
        return new(camera.SurfaceBody, camera.Site, camera.CivilClock, camera.Conditions);
    }
    private sealed record ObserverEventContext(SimulationWorld World, int View, ObjectId? Selection,
        CalculationSite Site, DeltaTModel DeltaT, int Generation);

    private readonly ObserverCalculationSlot _eventSearch = new();
    private (ObserverEventContext Context, ObserverEvent Event)? _nextObserverEvent;

    private async Task FindNextObserverEvent()
    {
        if (!CanStartSceneWork) return;
        var session = Session!;
        var observer = session[_active];
        var context = CurrentEventContext();
        _eventSearch.Cancel();
        _nextObserverEvent = null;
        if (observer.EarthObserver is { IsEarth: false })
        {
            _status.Text = WorkspaceText.Choose("Local events need an Earth site. Use nearby events or charts.",
                "Для местных событий выберите место на Земле. Доступны также ближайшие события и графики.");
            return;
        }
        using var cancellation = _eventSearch.Begin();
        using var resourceUse = _addonResources.Borrow(context.World.DistantStars);
        _status.Text = WorkspaceText.Choose("Searching observation events…", "Поиск событий для наблюдения…");
        try
        {
            var found = await Task.Run(() => ObserverEventFinder.Next(context.World, observer, context.DeltaT, cancellation.Token),
                cancellation.Token);
            if (cancellation.IsCancellationRequested || !IsInsideTree() || !ReferenceEquals(session, Session) ||
                CurrentEventContext() != context)
                return;
            if (found is null)
            {
                _status.Text = WorkspaceText.Choose("No covered observation event in the search interval.",
                    "В заданном интервале нет доступных событий.");
                return;
            }
            _nextObserverEvent = (context, found);
            _status.Text = WorkspaceText.Choose($"{found.Description} · {CivilTimeLabel(found.Epoch, context.DeltaT)} · Ctrl+Shift+E to go",
                $"{WorkspaceText.Event(found.Caption, found.Description)} · {CivilTimeLabel(found.Epoch, context.DeltaT)} · Ctrl+Shift+E для перехода");
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error) when (error is OperationUnavailableException or ArgumentOutOfRangeException or ArithmeticException)
        {
            if (!cancellation.IsCancellationRequested && IsInsideTree())
                _status.Text = WorkspaceText.Choose("Could not search observation events: ", "Не удалось найти события: ") + error.Message;
        }
    }

    private void GoToObserverEvent()
    {
        if (_nextObserverEvent is not { } next || next.Context != CurrentEventContext())
        {
            _status.Text = WorkspaceText.Choose("Search for an observation event in this view with Ctrl+E.",
                "Для поиска события в этом виде нажмите Ctrl+E.");
            return;
        }
        var session = Session!;
        session.SetPlaying(_active, false);
        session.SelectObject(_active, next.Event.Target);
        if (session[_active] is { Mode: CameraMode.Surface, Navigation: null } &&
            next.Event.FlareDirection is { } direction)
        {
            var site = session[_active].ObserverCamera;
            session.SetEarthObserver(_active, site with
            {
                AzimuthDegrees = direction.AzimuthDegrees ?? site.AzimuthDegrees,
                ElevationDegrees = Math.Clamp(site.Conditions?.ApparentAltitude(direction.AltitudeDegrees, site.Site) ??
                    direction.AltitudeDegrees, -90, 90)
            });
        }
        Seek(_active, next.Event.Epoch);
        _status.Text = WorkspaceText.Event(next.Event.Caption, next.Event.Description);
    }

    private ObserverEventContext CurrentEventContext()
    {
        var session = Session!;
        var observer = session[_active];
        return new(session.World, session.ViewIdentity(_active), observer.Selection, CalculationSiteOf(observer), session.DeltaT, _loadGeneration);
    }
}
