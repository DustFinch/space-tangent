// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;

namespace SpaceTangent.Godot.Simulation;

internal sealed class PlanetaryNebulaRendering
{
    private sealed record Volume(MeshInstance3D Mesh, Label3D Label, ShaderMaterial Material);
    private readonly Node _parent;
    private readonly List<Volume> _pool = [];
    private readonly Dictionary<ObjectId, MeshInstance3D> _visible = [];
    private readonly SphereMesh _shell = new() { Radius = 1, Height = 2, RadialSegments = 48, Rings = 24 };
    private ImageTexture3D? _noise;
    private readonly Shader _shader = GD.Load<Shader>("res://Shaders/planetary_nebula.gdshader");
    private bool _closed;
    private readonly List<ShaderMaterial> _pulsars = [];

    // A paused observer can keep the same cached pose across a presentation seek.
    internal void UpdatePulse(double seconds)
    {
        foreach (var material in _pulsars)
            SetPulse(material, seconds);
    }

    private static void SetPulse(ShaderMaterial material, double seconds)
    {
        // Deliberately slowed to a readable beat on the presentation clock.
        float pulse = (float)Math.Pow(0.5 + 0.5 * Math.Cos(seconds * Math.Tau), 6);
        material.SetShaderParameter("pulse", pulse);
    }

    internal PlanetaryNebulaRendering(Node parent) => _parent = parent;
    internal bool Visible(ObjectId id) => !_closed && _visible.ContainsKey(id);
    internal MeshInstance3D? MeshFor(ObjectId id) => !_closed ? _visible.GetValueOrDefault(id) : null;

    internal void BeginFrame()
    {
        if (_closed) return;
        _pulsars.Clear();
        _visible.Clear(); foreach (var volume in _pool) { volume.Mesh.Hide(); volume.Label.Hide(); }
    }

    internal void Draw(PlanetaryNebulaModel model, Vector3d eyeRelativeKilometers, Vector3 centre, float radius,
        Camera3D camera, GalacticVolumeQuality quality, bool labels, bool stars, double seconds)
    {
        if (_closed || _visible.Count >= 4) return;
        if (_pool.Count == _visible.Count)
        {
            var material = new ShaderMaterial { Shader = _shader, RenderPriority = 20 };
            var mesh = new MeshInstance3D { Mesh = _shell, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            material.SetShaderParameter("noise_map", _noise ??= CreateNoise());
            var label = new Label3D { Font = ThemeDB.FallbackFont, FixedSize = true, PixelSize = .0018f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 32 };
            _parent.AddChild(mesh); _parent.AddChild(label); _pool.Add(new(mesh,label,material));
        }
        var item = _pool[_visible.Count]; var axes = model.Axes;
        var transform = new Transform3D(new Basis(V(axes.X)*radius,V(axes.Y)*radius,V(axes.Z)*radius),centre);
        item.Mesh.Transform = transform;
        var eye = axes.Transpose().Transform(eyeRelativeKilometers) / model.Source.RadiusKilometers;
        item.Material.SetShaderParameter("volume_eye", new Vector3((float)eye.X,(float)eye.Y,(float)eye.Z));
        item.Material.SetShaderParameter("show_stars", stars);
        if (model.Shape == PlanetaryNebulaShape.Crab)
        {
            _pulsars.Add(item.Material);
            SetPulse(item.Material, seconds);
        }
        item.Material.SetShaderParameter("shape", (int)model.Shape);
        double halfHeight = Math.Tan(camera.Fov * Math.PI / 360);
        double pixels = camera.GetViewport().GetVisibleRect().Size.Y / (2 * halfHeight * Math.Max(1, eye.Length));
        // Limit undersampled detail in distant fields, but keep narrow-angle telescope views sharp.
        int budget = pixels < 24 ? 32 : pixels < 90 ? 64 : 96;
        item.Material.SetShaderParameter("samples", Math.Min((int)quality, budget));
        item.Material.SetShaderParameter("pixel_angle", (float)(2 * halfHeight / Math.Max(1, camera.GetViewport().GetVisibleRect().Size.Y)));
        item.Material.SetShaderParameter("radius_scene", radius);
        item.Material.SetShaderParameter("clip_near", camera.Near); item.Material.SetShaderParameter("clip_far", camera.Far);
        item.Label.Text = model.Source.Designation; item.Label.Position = centre - camera.GlobalBasis.Y * radius * 1.1f;
        item.Label.Visible = labels;
        item.Mesh.Show(); _visible.Add(model.Source.Id,item.Mesh);
    }

    internal void Close()
    {
        if (_closed) return;
        BeginFrame(); _closed = true;
        foreach (var item in _pool) { item.Mesh.Mesh = null; item.Mesh.MaterialOverride = null; item.Material.Dispose(); }
        _pool.Clear(); _shell.Dispose(); _noise?.Dispose();
    }
    // One repeatable, linearly filtered 1 MiB lattice per active viewport. The four channels
    // decorrelate density and displacement without hashing eight corners at each ray step.
    private static ImageTexture3D CreateNoise()
    {
        const int size = 64;
        var random = new Random(35479);
        var bytes = new byte[size * size * 4];
        var layers = new global::Godot.Collections.Array<Image>();
        var texture = new ImageTexture3D();
        try
        {
            for (int i = 0; i < size; i++)
            {
                random.NextBytes(bytes);
                layers.Add(Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes));
            }
            if (texture.Create(Image.Format.Rgba8, size, size, size, false, layers) != Error.Ok)
                throw new InvalidOperationException("Failed to create nebula noise.");
            return texture;
        }
        catch { texture.Dispose(); throw; }
        finally { foreach (var image in layers) image.Dispose(); }
    }

    private static Vector3 V(Vector3d p) => new((float)p.X,(float)p.Z,(float)-p.Y);
}
