// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Observing;

namespace SpaceTangent.Godot.Simulation;

internal partial class SimulationViewport
{
    private const int MaximumDeepSkyMeshes = 64;
    private readonly List<(MeshInstance3D Mesh, Label3D Label, ShaderMaterial Profile)> _deepSkyPool = [];
    private readonly Dictionary<ObjectId, MeshInstance3D> _deepSkyObjects = new();
    private readonly List<(DeepSkyObject Body, Vector3d Center, double Score)> _deepSkyCandidates = [];
    private (DeepSkyObject Body, Vector3d Center, double Radius)[] _deepSkyPositions = [];
    private Shader? _deepSkyShader;
    private QuadMesh? _deepSkyQuad;

    private void CacheDeepSky(SimulationWorld world) => _deepSkyPositions = world.DeepSky.Objects
        .Select(body => (body, body.PositionKilometers + world.StellarOrigin, body.RadiusKilometers)).ToArray();

    private void DrawDeepSky(SimulationWorld world, NavigationCamera pose, SkyLayerSettings sky, Vector3d eye,
        double units, Func<Vector3d, (Vector3 Position, double Scale)> project)
    {
        var filter = sky.DeepSkyFilter ?? DeepSkyVisibility.All;
        var target = pose.Target is { } id ? world.DeepSky.Find(id) : null;
        if (target is not null && !filter.Allows(target))
            target = null;
        if (!sky.DeepSky && target is null)
            return;
        _deepSkyCandidates.Clear();
        if (target is not null)
            _deepSkyCandidates.Add((target, target.PositionKilometers + world.StellarOrigin, double.PositiveInfinity));
        if (sky.DeepSky)
        {
            Vector3 forward = -_navigationCamera.Basis.Z;
            var direction = new Vector3d(forward.X, -forward.Z, forward.Y);
            Vector2 size = GetViewport().GetVisibleRect().Size;
            double aspect = size.Y > 0 ? size.X / size.Y : 1;
            double halfAngle = Math.Atan(Math.Tan(_navigationCamera.Fov * Math.PI / 360) * Math.Sqrt(1 + aspect * aspect));
            double limit = Math.Cos(halfAngle + .20);
            foreach (var (body, center, radius) in _deepSkyPositions)
            {
                if (body.Id == pose.Target)
                    continue;
                Vector3d offset = center - eye;
                double distance = offset.Length;
                if (radius < distance * .0012 || !filter.Allows(body)) continue;
                // A free camera can look away from the centre and still see nearby gas.
                bool closeVolume = distance < 5 * radius && PlanetaryNebulaModel.For(body) is not null;
                if (!closeVolume && (distance <= radius || Vector3d.Dot(offset, direction) < distance * limit))
                    continue;
                _deepSkyCandidates.Add((body, center, radius / Math.Max(1, distance)));
            }
            _deepSkyCandidates.Sort((left, right) => right.Score.CompareTo(left.Score));
        }

        int shown = 0, considered = 0;
        foreach (var (body, center, _) in _deepSkyCandidates)
        {
            // A galaxy already supplied by the sky needs a mesh slot only for its label.
            bool volumetric = body.Kind == DeepSkyKind.Galaxy && IsVolumetricGalaxy(body.Id);
            if (volumetric && !sky.Labels) continue;
            // Nebula volumes have a separate four-slot pool. Bound their CPU candidates too.
            if (considered++ == MaximumDeepSkyMeshes) break;
            var (position, scale) = project(center);
            float radius = (float)(body.RadiusKilometers * scale / units);
            if (radius < .12f)
                continue;
            if (DrawNebulaVolume(body, eye - center, position, radius, sky))
                continue;
            if (_deepSkyPool.Count == shown)
                _deepSkyPool.Add(CreateDeepSkyMesh());
            var (mesh, label, profile) = _deepSkyPool[shown++];
            Basis facing = _navigationCamera.Basis;
            bool elliptical = body.Morphology is { Length: 2 } form && form[0] == 'E' && char.IsAsciiDigit(form[1]);
            float aspect = elliptical ? 1 - (body.Morphology![1] - '0') * .095f : body.Kind == DeepSkyKind.Galaxy ? .43f : 1;
            if (DeepSkySpriteMesh(body.Id, body.Orientation) is { } sprites)
            {
                mesh.Mesh = sprites;
                mesh.MaterialOverride = sprites.SurfaceGetMaterial(0);
                mesh.Transform = new(Basis.FromScale(Vector3.One * radius), position);
            }
            else
            {
                mesh.Transform = new(facing * Basis.FromScale(new(radius, radius * aspect, 1)), position);
                mesh.Mesh = _deepSkyQuad;
                mesh.MaterialOverride = profile;
                profile.SetShaderParameter("profile", (int)body.Kind);
                profile.SetShaderParameter("elliptical", elliptical);
                profile.SetShaderParameter("concentration", (float)body.KingConcentration);
            }
            if (volumetric)
                mesh.Hide();
            else
                mesh.Show();
            bool labelEnabled = body.Kind switch
            {
                DeepSkyKind.OpenCluster => sky.OpenClusterLabels ?? true,
                DeepSkyKind.Nebula => sky.NebulaLabels ?? true,
                _ => true
            };
            if (sky.Labels && labelEnabled)
            {
                label.Text = body.Designation;
                label.Position = position - facing.Y * radius * (aspect + .18f);
                label.Show();
            }
            _deepSkyObjects.Add(body.Id, mesh);
            if (shown == MaximumDeepSkyMeshes)
                break;
        }
    }

    private (MeshInstance3D Mesh, Label3D Label, ShaderMaterial Profile) CreateDeepSkyMesh()
    {
        _deepSkyShader ??= GD.Load<Shader>("res://Shaders/deep_sky.gdshader");
        _deepSkyQuad ??= new QuadMesh { Size = new(2, 2) };
        var profile = new ShaderMaterial { Shader = _deepSkyShader };
        var mesh = new MeshInstance3D
        {
            Mesh = _deepSkyQuad, MaterialOverride = profile, Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        Label3D label = CreateLabel("", Vector3.Zero);
        label.FixedSize = true;
        label.PixelSize = .0018f;
        label.NoDepthTest = false;
        label.Hide();
        AddChild(mesh);
        AddChild(label);
        return (mesh, label, profile);
    }

    private void HideDeepSky()
    {
        _deepSkyObjects.Clear();
        _nebulae?.BeginFrame();
        foreach (var (mesh, label, _) in _deepSkyPool)
        {
            mesh.Hide();
            label.Hide();
        }
    }
}
