// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Application;
using SpaceTangent.Core.Observing;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private void ChangeGroundSky(bool toggle)
    {
        var observer = Session![_active];
        if (observer.Mode != CameraMode.Surface || observer.Navigation is not null || observer.EarthObserver?.IsEarth == false)
        {
            _status.Text = WorkspaceText.Choose("Ground sky conditions apply in the Earth surface view.",
                "Условия наблюдения настраиваются в виде с поверхности Земли.");
            return;
        }
        var camera = observer.ObserverCamera;
        GroundSkyConditions? conditions = camera.Conditions is { } current
            ? toggle ? null : current with { Bortle = current.Bortle % 9 + 1 }
            : new GroundSkyConditions(4);
        Session.SetEarthObserver(_active, camera with { Conditions = conditions });
        Refresh();
        _status.Text = conditions is { } chosen ? WorkspaceText.Choose($"Ground sky · Bortle {chosen.Bortle}",
            $"Небо с Земли · класс {chosen.Bortle} по шкале Бортля") : WorkspaceText.Choose("Ground sky · geometric view",
            "Небо с Земли · геометрический вид");
    }
}
