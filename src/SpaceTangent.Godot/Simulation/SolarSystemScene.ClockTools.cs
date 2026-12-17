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
                    ? WorkspaceText.Choose(FormattableString.Invariant($"Light time {seconds:G6} s · clock moved {(enable ? "back" : "forward")}."),
                        FormattableString.Invariant($"Свет идёт {seconds:G6} с · часы переведены {(enable ? "назад" : "вперёд")}."))
                    : WorkspaceText.Choose("Select a body with a light time inside the ephemeris.",
                        "Выберите тело, для которого время распространения света укладывается в диапазон эфемерид.");
                Refresh();
                return true;
            default:
                if (key.Unicode != '?' && (key.Keycode != Key.Slash || !key.ShiftPressed))
                    return false;
                _status.Text = session.LightTimeSeconds(_active) is { } delay
                    ? WorkspaceText.Choose(FormattableString.Invariant($"Light travel time {delay:G6} s."),
                        FormattableString.Invariant($"Время распространения света {delay:G6} с."))
                    : WorkspaceText.Choose("Select a body to measure its light travel time.",
                        "Выберите тело для измерения времени распространения света.");
                return true;
        }
        _status.Text = WorkspaceText.Choose(FormattableString.Invariant($"Playback {session.CurrentPlaybackRate(_active):G6}×."),
            FormattableString.Invariant($"Скорость воспроизведения {session.CurrentPlaybackRate(_active):G6}×."));
        Refresh();
        return true;
    }
}
