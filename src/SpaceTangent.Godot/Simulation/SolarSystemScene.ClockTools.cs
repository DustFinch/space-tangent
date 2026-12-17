// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private bool TryClockKey(InputEventKey key)
    {
        var session = Session!;
        switch (key.Keycode)
        {
            case Key.J:
                session.ReversePlayback(_active);
                break;
            case Key.K:
                session.AdjustPlaybackRate(_active, faster: false);
                break;
            case Key.L:
                session.AdjustPlaybackRate(_active, faster: true);
                break;
            case Key.Minus when !key.ShiftPressed:
                bool enable = !session[_active].LightTimeDelayed;
                _status.Text = session.TrySetLightTimeDelay(_active, enable, out double seconds)
                    ? WorkspaceText.T("ClockTools.LightTimeSecondsSClockMoved",
                        ("seconds", FormattableString.Invariant($"{seconds:G6}")),
                        ("direction", WorkspaceText.T(enable ? "Direction.Back" : "Direction.Forward")))
                    : WorkspaceText.T("ClockTools.SelectABodyWithALight");
                Refresh();
                return true;
            default:
                if (key.Unicode != '?' && (key.Keycode != Key.Slash || !key.ShiftPressed))
                    return false;
                _status.Text = session.LightTimeSeconds(_active) is { } delay
                    ? WorkspaceText.T("ClockTools.LightTravelTimeDelayS",
                        ("delay", FormattableString.Invariant($"{delay:G6}")))
                    : WorkspaceText.T("ClockTools.SelectABodyToMeasureIts");
                return true;
        }
        _status.Text = WorkspaceText.T("ClockTools.PlaybackSpeed",
            ("speed", FormattableString.Invariant($"{session.CurrentPlaybackRate(_active):G6}")));
        Refresh();
        return true;
    }
}
