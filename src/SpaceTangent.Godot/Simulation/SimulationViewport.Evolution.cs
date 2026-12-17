// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;

namespace SpaceTangent.Godot.Simulation;

internal partial class SimulationViewport
{
    private SolarEvolutionPresentation? _evolution;
    internal void SetEvolutionLabels(bool visible) => _evolution?.ShowLabels(visible);
    internal bool EvolutionVisible => !_renderResourcesClosed && _evolution?.Visible == true;
    internal void HandleEvolutionInput(InputEvent input) => _evolution?.HandleInput(input);

    internal void SetEvolution(SolarEvolutionFrame? frame, EvolutionView view = EvolutionView.InnerSystem, double seconds = 0)
    {
        if (_renderResourcesClosed) return;
        if (frame is null) { _evolution?.Close(); _evolution = null; return; }
        _evolution ??= new(this, _archivedPlanetTextures, _archivedEarthMaps);
        _evolution.Show(frame, view, seconds);
    }
}
