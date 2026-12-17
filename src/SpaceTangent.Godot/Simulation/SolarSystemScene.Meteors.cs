// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Application;
using SpaceTangent.Core.Observing;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private (ObserverEventContext Context, MeteorPeak Peak)? _nextMeteorPeak;

    private void ToggleMeteors()
    {
        var observer = Session![_active];
        if (_brightSky is null || observer.Mode != CameraMode.Surface || observer.Navigation is not null || observer.EarthObserver?.IsEarth == false)
        {
            _status.Text = WorkspaceText.Choose("Meteor showers are visible from the Earth surface.",
                "Метеорные потоки видны с поверхности Земли.");
            return;
        }
        bool shown = !observer.Sky.Meteors && !observer.Sky.ShowMeteorRadiants;
        Session.SetSkyLayers(_active, observer.Sky with { Meteors = shown, MeteorRadiants = null });
        Refresh();
        _status.Text = shown ? WorkspaceText.Choose("Meteor radiants and trails visible · Ctrl+Shift+H for the next peak",
            "Радианты и следы метеоров показаны · Ctrl+Shift+H для поиска ближайшего максимума") : WorkspaceText.Choose("Meteor layer hidden.",
            "Слой метеоров скрыт.");
    }

    private void FindMeteorPeak()
    {
        var context = CurrentEventContext();
        _nextMeteorPeak = null;
        if (_brightSky?.Meteors.NextPeak(context.World.Ephemeris, Session![_active].Epoch) is not { } found)
        {
            _status.Text = WorkspaceText.Choose("No major shower peak within the covered calendar.",
                "В доступном календаре нет максимумов крупных потоков.");
            return;
        }
        _nextMeteorPeak = (context, found);
        _status.Text = WorkspaceText.Choose($"{found.Shower.Name} peak · {CivilTimeLabel(found.Epoch, context.DeltaT)} · Ctrl+Alt+H to go",
            $"Максимум потока {found.Shower.Name} · {CivilTimeLabel(found.Epoch, context.DeltaT)} · Ctrl+Alt+H для перехода");
    }

    private void GoToMeteorPeak()
    {
        if (_nextMeteorPeak is not { } next || next.Context != CurrentEventContext())
        {
            _status.Text = WorkspaceText.Choose("Find the next major shower peak in this view using Ctrl+Shift+H.",
                "Найдите ближайший максимум потока в этом виде с помощью Ctrl+Shift+H.");
            return;
        }
        Session!.SetPlaying(_active, false);
        Seek(_active, next.Peak.Epoch);
        _status.Text = WorkspaceText.Choose($"{next.Peak.Shower.Name} peak", $"Максимум потока {next.Peak.Shower.Name}");
    }
}
