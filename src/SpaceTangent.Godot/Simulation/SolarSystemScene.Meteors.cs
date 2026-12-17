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
            _status.Text = WorkspaceText.T("Meteors.MeteorShowersAreVisibleFromThe");
            return;
        }
        bool shown = !observer.Sky.Meteors && !observer.Sky.ShowMeteorRadiants;
        Session.SetSkyLayers(_active, observer.Sky with { Meteors = shown, MeteorRadiants = null });
        Refresh();
        _status.Text = shown ? WorkspaceText.T("Meteors.MeteorRadiantsAndTrailsVisibleCtrl") : WorkspaceText.T("Meteors.MeteorLayerHidden");
    }

    private void FindMeteorPeak()
    {
        var context = CurrentEventContext();
        _nextMeteorPeak = null;
        if (_brightSky?.Meteors.NextPeak(context.World.Ephemeris, Session![_active].Epoch) is not { } found)
        {
            _status.Text = WorkspaceText.T("Meteors.NoMajorShowerPeakWithinThe");
            return;
        }
        _nextMeteorPeak = (context, found);
        _status.Text = WorkspaceText.T("Meteors.FoundshowerPeakTimeCtrlAltH",
            ("foundShower", $"{found.Shower.Name}"),
            ("time", $"{CivilTimeLabel(found.Epoch, context.DeltaT)}"));
    }

    private void GoToMeteorPeak()
    {
        if (_nextMeteorPeak is not { } next || next.Context != CurrentEventContext())
        {
            _status.Text = WorkspaceText.T("Meteors.FindTheNextMajorShowerPeak");
            return;
        }
        Session!.SetPlaying(_active, false);
        Seek(_active, next.Peak.Epoch);
        _status.Text = WorkspaceText.T("Meteors.NextpeakPeak", ("nextPeak", $"{next.Peak.Shower.Name}"));
    }
}
