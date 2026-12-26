// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Godot.UI;
using SkyEnvironment = Godot.Environment;

namespace SpaceTangent.Godot.Simulation;

/// <summary>Owned illustrative render world. It never writes to the scientific scene or its cameras.</summary>
internal sealed class SolarEvolutionPresentation
{
    private readonly CanvasLayer _layer;
    private readonly SubViewport _viewport;
    private readonly Camera3D _camera;
    private readonly Label _legend;
    private readonly MeshInstance3D _sun, _moon;
    private readonly ShaderMaterial _photosphere, _ejecta;
    private readonly MeshInstance3D _envelope;
    private readonly OmniLight3D _light;
    private readonly MeshInstance3D[] _planets;
    private readonly Label3D[] _names;
    private string _labelLanguage = WorkspaceText.Pack.Language.Code;
    private readonly ImmediateMesh _paths;
    private readonly StandardMaterial3D _pathMaterial;
    private readonly List<Resource> _owned = [];
    private bool _closed;
    private const float InitialYaw = .4f;
    private static readonly float InitialPitch = MathF.Atan(.7f);
    private float _yaw = InitialYaw, _pitch = InitialPitch, _zoom = 1, _range;

    internal void HandleInput(InputEvent input)
    {
        switch (input)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left, DoubleClick: true }:
                _yaw = InitialYaw;
                _pitch = InitialPitch;
                _zoom = 1;
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel:
                float step = wheel.ButtonIndex == MouseButton.WheelUp ? -.12f : .12f;
                _zoom = Mathf.Clamp(_zoom * MathF.Exp(step * wheel.Factor), .25f, 2);
                break;
            case InputEventMouseMotion motion when (motion.ButtonMask & (MouseButtonMask.Left | MouseButtonMask.Right)) != 0:
                float radians = Mathf.Pi / Math.Max(1, _viewport.Size.Y);
                _yaw = Mathf.Wrap(_yaw - radians * motion.Relative.X, -Mathf.Pi, Mathf.Pi);
                _pitch = Mathf.Clamp(_pitch + radians * motion.Relative.Y, -1.55f, 1.55f);
                break;
            default:
                return;
        }
        PositionCamera();
    }

    private void PositionCamera()
    {
        float distance = _range * _zoom;
        float horizontal = distance * MathF.Cos(_pitch);
        _camera.Position = new(horizontal * MathF.Sin(_yaw), distance * MathF.Sin(_pitch), horizontal * MathF.Cos(_yaw));
        _camera.LookAt(Vector3.Zero, Vector3.Up);
    }
    internal bool Visible => !_closed && _layer.Visible;
    internal void ShowLabels(bool enabled)
    {
        _legend.Visible = enabled;
        foreach (var name in _names) name.Modulate = enabled ? Colors.White : Colors.Transparent;
    }

    internal SolarEvolutionPresentation(Node parent, PlanetTextures? textures, EarthOrbitTextures? earth)
    {
        _layer = new() { Layer = 8, Visible = false }; parent.AddChild(_layer);
        var host = new SubViewportContainer { Stretch = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        _layer.AddChild(host); host.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _viewport = new() { OwnWorld3D = true, GuiDisableInput = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
        host.AddChild(_viewport);
        var environment = Own(new SkyEnvironment { BackgroundMode = SkyEnvironment.BGMode.Color,
            BackgroundColor = new("080b13"), AmbientLightSource = SkyEnvironment.AmbientSource.Color,
            AmbientLightColor = new("a2b3d2"), AmbientLightEnergy = .35f });
        _viewport.AddChild(new WorldEnvironment { Environment = environment });
        _camera = new() { Fov = 52, Near = .01f, Far = 10000, Current = true };
        _viewport.AddChild(_camera);
        _light = new() { OmniRange = 8000, LightEnergy = 3, OmniAttenuation = .01f };
        _viewport.AddChild(_light);
        _photosphere = Own(new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/evolution_photosphere.gdshader") });
        _ejecta = Own(new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/evolution_ejecta.gdshader") });
        _envelope = Sphere(Colors.White);
        ((SphereMesh)_envelope.Mesh).RadialSegments = 192;
        ((SphereMesh)_envelope.Mesh).Rings = 112;
        _envelope.MaterialOverride = _ejecta;
        _envelope.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        _sun = Sphere(Colors.White); _sun.MaterialOverride = _photosphere;
        _planets = PlanetCatalogue.Planets.Select(body => Sphere(new Color(body.Color),
            body.Id == SolarSystemSample.EarthId ? earth?.Day : textures?.Surfaces.GetValueOrDefault(body.Id))).ToArray();
        _names = PlanetCatalogue.Planets.Select(body =>
        {
            var label = new Label3D { Font = ThemeDB.FallbackFont, Text = WorkspaceText.PlanetName(body.Name), FontSize = 32, PixelSize = .015f,
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Modulate = new("ced8ef"), NoDepthTest = true };
            _viewport.AddChild(label); return label;
        }).ToArray();
        _moon = Sphere(new("c2c5cf"));
        _paths = Own(new ImmediateMesh());
        _pathMaterial = Own(new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new("394862") });
        _viewport.AddChild(new MeshInstance3D { Mesh = _paths, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _legend = new Label { Position = new(18, 18), MouseFilter = Control.MouseFilterEnum.Ignore };
        _legend.AddThemeColorOverride("font_color", new("f3d9b2"));
        _legend.AddThemeColorOverride("font_shadow_color", Colors.Black);
        _legend.AddThemeConstantOverride("shadow_offset_x", 2); _legend.AddThemeConstantOverride("shadow_offset_y", 2);
        _layer.AddChild(_legend);
    }

    internal void Show(SolarEvolutionFrame frame, EvolutionView view, double seconds)
    {
        if (_closed) return;
        bool lunar = view == EvolutionView.EarthMoon;
        if (_labelLanguage != WorkspaceText.Pack.Language.Code)
        {
            _labelLanguage = WorkspaceText.Pack.Language.Code;
            for (int i = 0; i < _names.Length; i++)
                _names[i].Text = WorkspaceText.PlanetName(PlanetCatalogue.Planets[i].Name);
        }
        _layer.Show(); _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        double units = lunar ? 1d / 10_000 : 20;
        _range = (lunar ? 170 : view == EvolutionView.WholeSystem ? 2900 : 125) * MathF.Sqrt(1.49f);
        PositionCamera();
        _paths.ClearSurfaces();
        _sun.Visible = !lunar;
        _sun.Position = Vector3.Zero;
        _sun.Scale = Vector3.One * (float)Math.Max(view == EvolutionView.WholeSystem ? 1.8 : .3, frame.SunRadiusAu * 20);
        var tint = DisplayColor((float)frame.SunTemperatureKelvin);
        // Keep ejecta and remnant deterministic under chapter changes and reverse seeks.
        float phase = Mathf.Clamp(((float)seconds - 140) / 40, 0, 1);
        _envelope.Visible = !lunar && phase > 0 && phase < 1;
        if (_envelope.Visible)
        {
            _envelope.Scale = Vector3.One * (28 + phase * 41);
            _ejecta.SetShaderParameter("phase", phase);
            _ejecta.SetShaderParameter("strength", Mathf.SmoothStep(0,.15f,phase) * (1-Mathf.SmoothStep(.53f,1,phase)));
        }
        if (!lunar) _sun.Scale = Vector3.One * Math.Max(_sun.Scale.X, Mathf.SmoothStep(6500,18000,(float)frame.SunTemperatureKelvin)*1.35f);
        _photosphere.SetShaderParameter("photosphere", tint); _light.LightColor = tint;
        _light.Position = lunar ? new(-70, 50, 80) : Vector3.Zero;
        for (int i = 0; i < _planets.Length; i++)
        {
            var body = frame.Planets[i]; var node = _planets[i]; var label = _names[i];
            node.Visible = !body.Engulfed && (lunar ? i == 2 : view == EvolutionView.WholeSystem || i < 4);
            label.Visible = node.Visible && (view != EvolutionView.WholeSystem || i >= 4);
            if (!node.Visible) continue;
            node.Position = lunar ? Vector3.Zero : V(body.PositionAu) * (float)units;
            double enlarged = lunar ? 12 : 220;
            float radius = (float)(body.Body.RadiusKilometers * enlarged * (lunar ? units : units / SolarEvolutionExperience.AstronomicalUnitKilometers));
            node.Scale = Vector3.One * Math.Max(lunar ? .05f : view == EvolutionView.WholeSystem ? 20 : .9f, radius);
            node.Rotation = new(0, (float)(seconds * .07), .08f);
            label.Position = node.Position + Vector3.Up * (node.Scale.X + (lunar ? 2 : 1));
            label.PixelSize = lunar ? .045f : view == EvolutionView.WholeSystem ? 1 : .07f;
            if (!lunar) Orbit((float)(body.OrbitAu * units));
        }
        _moon.Visible = lunar && frame.EarthSurvives;
        if (_moon.Visible)
        {
            double angle = .4 + seconds * Math.Tau / 20;
            _moon.Position = new((float)(Math.Cos(angle) * frame.MoonDistanceKilometers * units), 0,
                (float)(Math.Sin(angle) * frame.MoonDistanceKilometers * units));
            _moon.Scale = Vector3.One * (float)(1737.4 * units * 12);
            Orbit((float)(frame.MoonDistanceKilometers * units));
        }
        string stage = frame.FutureGigayears >= 7 ? WorkspaceText.T("SolarEvolutionPresentation.WhiteDwarf") :
            frame.SunRadiusAu > .1 ? WorkspaceText.T("SolarEvolutionPresentation.RedGiant") : WorkspaceText.T("SolarEvolutionPresentation.ChangingSun");
        _legend.Text = WorkspaceText.T("SolarEvolutionPresentation.IllustrativeFuturegigayearsBillionYearsStageScientific",
            ("futureGigayears", WorkspaceText.Age(frame.FutureGigayears)),
            ("stage", $"{stage}")) +
            (lunar ? frame.EarthSurvives ? WorkspaceText.T("SolarEvolutionPresentation.EarthMoonMoondistancekilometersKmBodyRadii",
                ("moonDistanceKilometers", WorkspaceText.Format($"{frame.MoonDistanceKilometers:N0}"))) :
                WorkspaceText.T("SolarEvolutionPresentation.EarthAndMoonNoLongerSurvive") :
                WorkspaceText.T("SolarEvolutionPresentation.SunSunradiusauAuMassSunmassratioSolar",
                    ("sunRadiusAu", WorkspaceText.Format($"{frame.SunRadiusAu:F4}")),
                    ("sunMassRatio", WorkspaceText.Format($"{frame.SunMassRatio:F2}"))));
        if (!lunar) _legend.Text += "\n" + WorkspaceText.Quantity($"{frame.SunTemperatureKelvin:N0} K");
        _legend.Text += WorkspaceText.T("SolarEvolutionPresentation.DragOrbitWheelZoomDoubleClick");
    }

    // Display anchors, not a spectral fit. Blend in log temperature for the hot remnant.
    internal static Color DisplayColor(float kelvin)
    {
        float t = MathF.Log(Math.Clamp(kelvin, 3000, 40000));
        var giant = new Color("ff4815").Lerp(new Color("ffdaa1"), Mathf.SmoothStep(MathF.Log(3000), MathF.Log(5772), t));
        return giant.Lerp(new Color("97c2ff"), Mathf.SmoothStep(MathF.Log(5772), MathF.Log(33000), t));
    }

    internal void Hide()
    {
        if (_closed) return;
        _layer.Hide(); _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
    }

    internal void Close()
    {
        if (_closed) return;
        Hide(); _closed = true;
        _layer.GetParent()?.RemoveChild(_layer); _layer.QueueFree();
        foreach (var resource in _owned) resource.Dispose();
        _owned.Clear();
    }

    private MeshInstance3D Sphere(Color tint, Texture2D? texture = null)
    {
        var material = Own(new StandardMaterial3D { AlbedoColor = texture is null ? tint : Colors.White,
            AlbedoTexture = texture, Roughness = 1, Uv1Offset = new(.25f, 0, 0) });
        var mesh = Own(new SphereMesh { Radius = 1, Height = 2, RadialSegments = 48, Rings = 24 });
        var node = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Visible = false };
        _viewport.AddChild(node); return node;
    }

    private void Orbit(float radius)
    {
        _paths.SurfaceBegin(Mesh.PrimitiveType.LineStrip, _pathMaterial);
        for (int i = 0; i <= 192; i++)
        { double angle = i * Math.Tau / 192; _paths.SurfaceAddVertex(new((float)Math.Cos(angle) * radius, 0, (float)Math.Sin(angle) * radius)); }
        _paths.SurfaceEnd();
    }

    private T Own<T>(T resource) where T : Resource { _owned.Add(resource); return resource; }
    private static Vector3 V(SpaceTangent.Contracts.Vector3d p) => new((float)p.X, (float)p.Z, (float)-p.Y);
}
