// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Observing;

namespace SpaceTangent.Application;

public enum PlanetaryNebulaShape { Ring, Bipolar, Shell, Orion, Horsehead, Eagle, Crab, Helix, Rosette }
public sealed record PlanetaryNebulaModel(DeepSkyObject Source, PlanetaryNebulaShape Shape, Basis3d Axes)
{
    /// <summary>Catalogue placement with an explicitly illustrative internal emission profile.</summary>
    public static PlanetaryNebulaModel? For(DeepSkyObject body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.Kind != DeepSkyKind.Nebula || body.Mesh is not null ||
            !double.IsFinite(body.RadiusLightYears) || body.RadiusLightYears <= 0 || body.RadiusKilometers > 1e21 ||
            !double.IsFinite(body.DistanceLightYears) || body.DistanceLightYears <= 0 || !body.PositionKilometers.IsFinite || body.PositionKilometers.Length > 1e23)
            return null;
        PlanetaryNebulaShape? shape = body.Morphology switch
        {
            "PlanetaryRing" => PlanetaryNebulaShape.Ring,
            "PlanetaryBipolar" => PlanetaryNebulaShape.Bipolar,
            "Planetary" or "PlanetaryShell" => PlanetaryNebulaShape.Shell,
            "OrionCloud" => PlanetaryNebulaShape.Orion,
            "DarkHorsehead" => PlanetaryNebulaShape.Horsehead,
            "EaglePillars" => PlanetaryNebulaShape.Eagle,
            "CrabRemnant" => PlanetaryNebulaShape.Crab,
            "PlanetaryHelix" => PlanetaryNebulaShape.Helix,
            "RosetteCloud" => PlanetaryNebulaShape.Rosette,
            _ => body.Id.Value switch
            {
                "dso/m57" => PlanetaryNebulaShape.Ring, "dso/m27" => PlanetaryNebulaShape.Bipolar,
                "dso/m42" => PlanetaryNebulaShape.Orion, "dso/b33" => PlanetaryNebulaShape.Horsehead,
                "dso/m16" => PlanetaryNebulaShape.Eagle, "dso/m1" => PlanetaryNebulaShape.Crab,
                "dso/ngc-7293" => PlanetaryNebulaShape.Helix, "dso/ngc-2237" => PlanetaryNebulaShape.Rosette,
                _ => null
            }
        };
        if (shape is null) return null;
        var axes = body.Orientation;
        if (axes == Basis3d.Identity)
        {
            var outward = body.PositionKilometers / body.PositionKilometers.Length;
            var east = Vector3d.Cross(new(0, 0, 1), outward);
            if (east.Length < 1e-8) east = Vector3d.Cross(new(0, 1, 0), outward);
            east /= east.Length;
            var north = Vector3d.Cross(outward, east);
            // Representative view geometry, not an observed 3-D reconstruction or fitted inclination.
            if (shape >= PlanetaryNebulaShape.Orion)
                return new(body, shape.Value, new(east * -1, north, outward * -1));
            var axis = shape == PlanetaryNebulaShape.Bipolar ? north : outward * Math.Cos(.25) + north * Math.Sin(.25);
            axes = new(east, Vector3d.Cross(axis, east), axis);
        }
        return new(body, shape.Value, axes);
    }
}
