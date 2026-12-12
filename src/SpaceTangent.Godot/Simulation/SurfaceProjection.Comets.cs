// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.World;

namespace SpaceTangent.Godot.Simulation;

internal sealed partial class SurfaceProjection
{
    private const int MaximumGroundComets = 4;
    private readonly Vector4[] _cometHeads = new Vector4[MaximumGroundComets];
    private readonly Vector4[] _cometIonTips = new Vector4[MaximumGroundComets];
    private readonly Vector4[] _cometDustTips = new Vector4[MaximumGroundComets];
    internal int GroundCometCount { get; private set; }

    private void DrawGroundComets(SimulationWorld? world, WorldSnapshot? snapshot, SolarSystemSample sample,
        SurfaceLighting light, EarthObserverCamera observer, SkyLayerSettings sky, ObjectId? selected)
    {
        GroundCometCount = 0;
        if (!sky.HideCometTails && world is not null && snapshot is not null)
        {
            // The selected comet always gets a slot, even in a large imported catalogue.
            if (selected is { } id && world.Catalogue.Find(id) is { Kind: CatalogueKind.Comet } comet)
                Add(id, world.TargetRadiusKilometers(comet.Id));
            if (selected != NaturalBodyCatalogue.CometId)
                Add(NaturalBodyCatalogue.CometId, NaturalBodyCatalogue.Find(NaturalBodyCatalogue.CometId)!.RadiusKilometers);
            foreach (var body in world.SscBodies)
            {
                if (GroundCometCount >= MaximumGroundComets) break;
                if (body.Kind == CatalogueKind.Comet && body.Id != selected) Add(body.Id, body.Definition.RadiusKilometers);
            }
        }
        _material.SetShaderParameter("ground_comet_count", GroundCometCount);
        if (GroundCometCount == 0) return;
        _material.SetShaderParameter("ground_comet_heads", _cometHeads);
        _material.SetShaderParameter("ground_comet_ion", _cometIonTips);
        _material.SetShaderParameter("ground_comet_dust", _cometDustTips);

        void Add(ObjectId id, double radius)
        {
            if (GroundCometCount >= MaximumGroundComets || !snapshot!.TryState(id, out var state) ||
                CometTailShape.Sample(state, sample.Sun, radius) is not { } shape) return;
            Vector3d offset = ApparentSky.BodyOffset(state, sample.Earth, light.PositionKilometers);
            double distance = offset.Length;
            if (distance <= 0) return;
            var head = Direction(state);
            if (Vector3d.Dot(head, light.EastNorthUp.Z) < -.1) return;
            double width = Math.Clamp(shape.LengthKilometers / distance, 1e-7, 1) * .1;
            var ion = Direction(state with { PositionKilometers = state.PositionKilometers + shape.Away * (shape.LengthKilometers * 1.5) });
            var dust = Direction(state with { PositionKilometers = state.PositionKilometers + (shape.Away + shape.Trail * .35) * shape.LengthKilometers });
            int index = GroundCometCount++;
            _cometHeads[index] = new((float)head.X, (float)head.Y, (float)head.Z, (float)shape.Brightness);
            _cometIonTips[index] = new((float)ion.X, (float)ion.Y, (float)ion.Z, (float)(width * .3));
            _cometDustTips[index] = new((float)dust.X, (float)dust.Y, (float)dust.Z, (float)width);
        }

        Vector3d Direction(CartesianState state)
        {
            var offset = ApparentSky.BodyOffset(state, sample.Earth, light.PositionKilometers);
            var direction = offset / offset.Length;
            return observer.Conditions?.RefractDirection(direction, light.EastNorthUp.Z, observer.Site) ?? direction;
        }
    }
}
