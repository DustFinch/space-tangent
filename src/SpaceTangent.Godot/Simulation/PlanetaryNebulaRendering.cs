// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;

namespace SpaceTangent.Godot.Simulation;

internal sealed class PlanetaryNebulaRendering
{
    private sealed record Volume(MeshInstance3D Mesh, MeshInstance3D Star, Label3D Label, ShaderMaterial Material);
    private readonly Node _parent;
    private readonly List<Volume> _pool = [];
    private readonly Dictionary<ObjectId, MeshInstance3D> _visible = [];
    private readonly SphereMesh _shell = new() { Radius = 1, Height = 2, RadialSegments = 48, Rings = 24 };
    private readonly SphereMesh _star = new() { Radius = .006f, Height = .012f, RadialSegments = 16, Rings = 8 };
    private readonly StandardMaterial3D _starMaterial = new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new(.8f,.9f,1) };
    private readonly Shader _shader = GD.Load<Shader>("res://Shaders/planetary_nebula.gdshader");
    private bool _closed;
    internal PlanetaryNebulaRendering(Node parent) => _parent = parent;
    internal bool Visible(ObjectId id) => !_closed && _visible.ContainsKey(id);
    internal MeshInstance3D? MeshFor(ObjectId id) => !_closed ? _visible.GetValueOrDefault(id) : null;

    internal void BeginFrame()
    {
        if (_closed) return;
        _visible.Clear(); foreach (var volume in _pool) { volume.Mesh.Hide(); volume.Star.Hide(); volume.Label.Hide(); }
    }

    internal void Draw(PlanetaryNebulaModel model, Vector3d eyeRelativeKilometers, Vector3 centre, float radius,
        Camera3D camera, GalacticVolumeQuality quality, bool labels)
    {
        if (_closed || _visible.Count >= 4) return;
        if (_pool.Count == _visible.Count)
        {
            var material = new ShaderMaterial { Shader = _shader, RenderPriority = 20 };
            var mesh = new MeshInstance3D { Mesh = _shell, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            var star = new MeshInstance3D { Mesh = _star, MaterialOverride = _starMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            var label = new Label3D { Font = ThemeDB.FallbackFont, FixedSize = true, PixelSize = .0018f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 32 };
            _parent.AddChild(mesh); _parent.AddChild(star); _parent.AddChild(label); _pool.Add(new(mesh,star,label,material));
        }
        var item = _pool[_visible.Count]; var axes = model.Axes;
        var transform = new Transform3D(new Basis(V(axes.X)*radius,V(axes.Y)*radius,V(axes.Z)*radius),centre);
        item.Mesh.Transform = transform; item.Star.Transform = transform;
        var eye = axes.Transpose().Transform(eyeRelativeKilometers) / model.Source.RadiusKilometers;
        item.Material.SetShaderParameter("volume_eye", new Vector3((float)eye.X,(float)eye.Y,(float)eye.Z));
        item.Material.SetShaderParameter("shape", (int)model.Shape);
        item.Material.SetShaderParameter("samples", eye.Length > 100 ? 32 : (int)quality);
        item.Material.SetShaderParameter("radius_scene", radius);
        item.Material.SetShaderParameter("clip_near", camera.Near); item.Material.SetShaderParameter("clip_far", camera.Far);
        item.Label.Text = model.Source.Designation; item.Label.Position = centre - camera.GlobalBasis.Y * radius * 1.1f;
        item.Label.Visible = labels;
        item.Mesh.Show(); item.Star.Show(); _visible.Add(model.Source.Id,item.Mesh);
    }

    internal void Close()
    {
        if (_closed) return;
        BeginFrame(); _closed = true;
        foreach (var item in _pool) { item.Mesh.Mesh = null; item.Star.Mesh = null; item.Mesh.MaterialOverride = null; item.Star.MaterialOverride = null; item.Material.Dispose(); }
        _pool.Clear(); _shell.Dispose(); _star.Dispose(); _starMaterial.Dispose();
    }
    private static Vector3 V(Vector3d p) => new((float)p.X,(float)p.Z,(float)-p.Y);
}
