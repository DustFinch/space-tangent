// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Contracts;

namespace SpaceTangent.Godot.Simulation;

/// <summary>Illustrative weather in body-fixed coordinates. No wall clock or mutable particle state.</summary>
internal sealed class PlanetActivity
{
    internal static readonly Dictionary<ObjectId, int> Bodies = new()
    {
        [new("sol/mars")] = 499, [new("sol/jupiter")] = 599, [new("sol/saturn")] = 699,
        [new("sol/uranus")] = 799, [new("sol/neptune")] = 899,
        [new("sol/io")] = 501, [new("sol/enceladus")] = 602
    };

    private readonly int _body;
    private readonly MeshInstance3D _globe;
    private readonly ShaderMaterial _surface;
    private readonly ShaderMaterial? _plume;
    private readonly List<MeshInstance3D> _vents = [];

    internal PlanetActivity(int body, MeshInstance3D globe, ShaderMaterial surface)
    {
        _globe = globe;
        _body = body;
        _surface = surface;
        surface.SetShaderParameter("activity_body", body);
        if (body is not (501 or 602)) return;
        bool ice = body == 602;
        _plume = new() { Shader = GD.Load<Shader>("res://Shaders/satellite_plume.gdshader") };
        _plume.SetShaderParameter("icy", ice);
        // Share a unit shell. The vertex shader bends it into an expanding
        // gas jet or a ballistic umbrella. Depth testing hides the far side.
        var shell = new CylinderMesh { Height = 1, TopRadius = 1, BottomRadius = 1,
            RadialSegments = 40, Rings = 22, CapTop = false, CapBottom = false };
        Vector3[] axes = ice
            ? [new(-.17f,-1,.05f), new(-.07f,-1,-.04f), new(.02f,-1,.09f), new(.14f,-1,-.02f), new(.20f,-1,.06f)]
            : [new(.95f,.33f,.2f), new(-.31f,-.41f,.84f), new(-.99f,.02f,-.12f), new(.21f,.1f,-.97f)];
        var directions = new Vector3[5];
        for (int i = 0; i < axes.Length; i++) directions[i] = axes[i].Normalized();
        surface.SetShaderParameter("vent_axes", directions);
        for (int i = 0; i < axes.Length; ++i)
        {
            Vector3 axis = axes[i].Normalized();
            float height = ice ? .87f - .11f * (i % 3) : .17f - .024f * i;
            var mesh = new MeshInstance3D
            {
                Mesh = shell, MaterialOverride = _plume, Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Transform = new(new Basis(new Quaternion(Vector3.Up, axis)) * Basis.FromScale(Vector3.One * height), axis * .996f),
                ExtraCullMargin = 1
            };
            globe.AddChild(mesh);
            _vents.Add(mesh);
        }
    }

    internal static float Phase(JulianInstant epoch, double days)
    {
        double cycles = (epoch.ToJulianDate() - 2451545) / days;
        return (float)((cycles - Math.Floor(cycles)) * Math.Tau);
    }

    internal void Update(JulianInstant epoch, float radiusOverDistance, bool clouds, Vector3 light)
    {
        float detail = Mathf.SmoothStep(.008f, .055f, radiusOverDistance);
        float phase = Phase(epoch, _body switch { 501 => .09, 602 => .04, 499 => 19, 599 => 5, 699 => 4, _ => 3 });
        _surface.SetShaderParameter("activity_detail", detail);
        _surface.SetShaderParameter("activity_phase", phase);
        _surface.SetShaderParameter("activity_clouds", clouds);
        if (_plume is null) return;
        _plume.SetShaderParameter("phase", phase);
        _plume.SetShaderParameter("detail", detail);
        _plume.SetShaderParameter("light_in_body", light);
        _plume.SetShaderParameter("body_from_world", _globe.GlobalBasis.Orthonormalized().Inverse());
        foreach (var mesh in _vents) mesh.Visible = clouds && detail > 0;
    }
}
