// SPDX-License-Identifier: GPL-2.0-or-later

namespace SpaceTangent.Godot.Simulation;

internal partial class SimulationViewport
{
    private double? _compactJourneySeconds;
    internal void SetCompactJourneyTime(double? seconds)
    {
        if (_renderResourcesClosed) return;
        if (seconds is { } time && (!double.IsFinite(time) || time<0)) throw new ArgumentOutOfRangeException(nameof(seconds));
        _compactJourneySeconds=seconds;
    }

}
