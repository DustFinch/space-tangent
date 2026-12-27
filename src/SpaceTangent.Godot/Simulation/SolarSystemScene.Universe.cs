// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Observing;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private UniverseJourney? _universeJourney;
    private readonly UniverseZoom _universeZoom = new();
    private double _universeYaw, _universePitch;
    private OptionButton _universeStyle = null!;
    private int UniverseIndex => _journeyChoice.ItemCount - 1;

    private string UniverseStyleName() => _universeStyle.GetItemText(_universeStyle.Selected);

    private void BuildUniverseControls(Control page)
    {
        _journeyChoice.AddItem(WorkspaceText.T("Universe.Title") + " · 12:00");
        _universeStyle = new() { Name = "UniverseStyle", Visible = false, FitToLongestItem = false };
        _universeStyle.AddItem(WorkspaceText.T("Universe.Observed"));
        _universeStyle.AddItem(WorkspaceText.T("Universe.Cinematic"));
        _universeStyle.AddItem(WorkspaceText.T("Universe.Structure"));
        _universeStyle.Select(1);
        _universeStyle.ItemSelected += _ => { if (_universeJourney is not null && ValidJourney()) { ApplyJourneyPosition(); Refresh(); } };
        page.AddChild(_universeStyle);
    }

    private void PositionUniverse(SimulationSession session)
    {
        double seconds = _journeyPlayback!.Seconds;
        var pose = _universeJourney!.CameraAt(seconds, _universeYaw, _universePitch);
        session.OpenJourneyCamera(_active, session[_active].Epoch, pose, 64);
        session.SelectObject(_active, SolarSystemSample.EarthId);
        _views[_active].Renderer.SetUniverse(_universeJourney, seconds, (UniverseDisplay)_universeStyle.Selected);
        _measurement = new(Measure.Universe, pose.RangeKilometers);
        _journeyExpectedMode = CameraMode.Solar;
    }

    private static string ScaleLabel(double km)
    {
        double ly = km / StellarEntry.KilometersPerLightYear;
        if (ly >= 1e6) return WorkspaceText.Quantity($"{km / UniverseJourney.Megaparsec:N2} {WorkspaceText.T("Universe.Mpc")}");
        if (ly >= 100) return WorkspaceText.Quantity($"{ly:N0} {WorkspaceText.T("Journeys.Ly")}");
        if (ly >= .01) return WorkspaceText.Quantity($"{ly:N2} {WorkspaceText.T("Journeys.Ly")}");
        if (km > 1e8) return WorkspaceText.Quantity($"{km / 149597870.7:N2} au");
        return WorkspaceText.Quantity($"{km:N0} {WorkspaceText.T("Journeys.Km")}");
    }

    private void ResetUniverse()
    {
        _universeZoom.Stop();
        _universeYaw = _universePitch = 0;
        _journeyRenderer?.SetUniverse(null);
        _universeJourney = null;
    }

    private bool HandleUniverseInput(int view, InputEvent input)
    {
        if (_universeJourney is null || view != _active || !ValidJourney() || !AtJourneyPose(Session![view])) return false;
        switch (input)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel:
                _journeyPlayback!.Pause();
                _universeZoom.Scroll(_journeyPlayback.Seconds,
                    (wheel.ButtonIndex == MouseButton.WheelUp ? -1 : 1) * wheel.Factor, wheel.ShiftPressed);
                break;
            case InputEventMouseButton { Pressed: true, DoubleClick: true, ButtonIndex: MouseButton.Left }:
                _universeYaw = _universePitch = 0;
                ApplyJourneyPosition();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right }:
                return true;
            case InputEventMouseMotion motion when (motion.ButtonMask & (MouseButtonMask.Left | MouseButtonMask.Right)) != 0:
                PauseJourney();
                double rate = Math.PI / Math.Max(1, _views[view].Renderer.GetViewport().GetVisibleRect().Size.Y);
                _universeYaw = Math.IEEERemainder(_universeYaw - motion.Relative.X * rate, Math.Tau);
                _universePitch = Math.Clamp(_universePitch - motion.Relative.Y * rate, -1.55, 1.55);
                ApplyJourneyPosition();
                break;
            default:
                return false;
        }
        Refresh();
        return true;
    }

    private bool StepUniverseZoom(double delta)
    {
        if (!_universeZoom.Moving) return false;
        if (_universeJourney is null || !ValidJourney() || !AtJourneyPose(Session![_active]) || Session[_active].Playing)
        {
            _universeZoom.Stop();
            return false;
        }
        _journeyPlayback!.Seek(_universeZoom.Advance(_journeyPlayback.Seconds, delta));
        return ApplyJourneyPosition();
    }
}
