// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Observing;

namespace SpaceTangent.Godot.Simulation;

internal partial class SimulationViewport
{
    internal double NebulaSeconds
    {
        get;
        set
        {
            field = value;
            _nebulae?.UpdatePulse(value);
        }
    }
    private PlanetaryNebulaRendering? _nebulae;
    internal bool NebulaVolumeVisible(ObjectId id) => !_renderResourcesClosed && _nebulae?.Visible(id) == true;

    private bool DrawNebulaVolume(DeepSkyObject body, Vector3d eyeRelative, Vector3 centre, float radius, SkyLayerSettings sky)
    {
        if (PlanetaryNebulaModel.For(body) is not { } model) return false;
        _nebulae ??= new(this);
        if (!sky.DeepSky) return true;
        _nebulae.Draw(model,eyeRelative,centre,radius,_navigationCamera,sky.GalaxyQuality ?? GalacticVolumeQuality.Balanced, sky.Labels && (sky.NebulaLabels ?? true), sky.Stars, NebulaSeconds);
        if (_nebulae.MeshFor(body.Id) is { } mesh) _deepSkyObjects.Add(body.Id,mesh);
        return true;
    }
}
