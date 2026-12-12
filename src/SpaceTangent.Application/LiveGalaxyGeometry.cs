// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Observing;

namespace SpaceTangent.Application;

/// <summary>Illustrative galaxy shapes placed at the installed catalogue's actual coordinates.</summary>
public static class LiveGalaxyGeometry
{
    private static readonly ObjectId[] Ids = [new("dso/lmc"), new("dso/smc"), new("dso/m31")];

    public static IReadOnlyList<GalacticLight.Neighbour> FromCatalogue(DeepSkyIndex catalogue)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        return Array.AsReadOnly(GalacticLight.Neighbours.Select((galaxy, index) =>
            catalogue.Find(Ids[index]) is { Kind: DeepSkyKind.Galaxy, DistanceLightYears: > 0 } body ?
                galaxy with { CentreKiloparsecs = GalacticLight.Galactocentric(body.PositionKilometers / StellarEntry.KilometersPerLightYear) } :
                galaxy).ToArray());
    }
}
