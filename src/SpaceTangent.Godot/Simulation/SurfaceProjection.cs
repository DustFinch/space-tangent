// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;
using SpaceTangent.Core.World;

namespace SpaceTangent.Godot.Simulation;

internal sealed record SurfaceTextures(Texture2D Clouds, Texture2D Moon);

internal sealed partial class SurfaceProjection
{
    internal static readonly JulianInstant FullMoonEpoch = JulianInstant.FromJulianDate(2460600.5008, TimeScale.Tdb);
    private const double Degrees = Math.PI / 180;
    private readonly ColorRect _surface;
    private readonly ShaderMaterial _material;
    private readonly Label[] _cardinals;
    private BrightSkyOverlay? _sky;
    private Texture2D? _galacticImage;
    private bool _hasZodiacalMap;
    private IReadOnlyDictionary<ObjectId, double> _groundSatelliteMagnitudes = new Dictionary<ObjectId, double>();
    private SubViewport? _starlinkViewport;
    private GroundStarlinkCanvas? _starlink;
    internal int GroundStarlinkPoints => _surface.Visible && _starlinkViewport?.RenderTargetUpdateMode == SubViewport.UpdateMode.Always
        ? _starlink!.PointCount : 0;
    internal bool GalacticSkyVisible => _galacticImage is not null && _surface.Visible;
    private MeteorOverlay? _meteors;

    internal int ActiveMeteorTrailCount => _meteors?.ActiveTrailCount ?? 0;
    internal bool ShowsMeteorRadiant(string code) => _surface.Visible && _meteors?.ShowsRadiant(code) == true;
    private (Vector3 Forward, Vector3 Right, Vector3 Up, Vector3 North, Vector3 East)? _cardinalFrame;
    private bool _cloudsEnabled = true;
    private bool _hideObserverClouds;
    private (SurfaceLighting Light, Vector3 Forward, Vector3 Right, Vector3 Up)? _pointerFrame;
    private float _tanHalfField = .087488664f;
    internal double? PitchDegrees { get; set; }

    internal SurfaceProjection(Node owner, SurfaceTextures textures, Texture2D? groundRingAtlas)
    {
        var layer = new CanvasLayer();
        owner.AddChild(layer);
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/earth_observer.gdshader") };
        SimulationViewport.ConfigureGalacticAxes(_material);
        _material.SetShaderParameter("cloud_texture", textures.Clouds);
        _material.SetShaderParameter("moon_texture", textures.Moon);
        _hasGroundRings = groundRingAtlas is not null;
        if (groundRingAtlas is not null)
            _material.SetShaderParameter("ground_ring_atlas", groundRingAtlas);
        _surface = new ColorRect { Material = _material, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        layer.AddChild(_surface);
        _surface.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _cardinals = new[] { "N", "E", "S", "W" }.Select(CreateCardinal).ToArray();
        _surface.Resized += PlaceCardinals;
    }

    internal void SetCityLights(Texture2D? night)
    {
        _material.SetShaderParameter("has_night_map", night is not null);
        if (night is not null)
            _material.SetShaderParameter("night_map", night);
    }

    internal void SetSkyData(BrightSkyData data)
    {
        _surveySources = data.Surveys;
        _groundSatelliteMagnitudes = data.SatelliteMagnitudes;
        _hasZodiacalMap = data.ZodiacalMap is not null;
        if (data.ZodiacalMap is { } map)
            _material.SetShaderParameter("zodiacal_map", map);
        _sky = new();
        _sky.Configure(data, fillBackground: false);
        _surface.AddChild(_sky);
        _surface.MoveChild(_sky, 0);
        _sky.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _meteors = new();
        _meteors.Configure(data.Meteors);
        _surface.AddChild(_meteors);
        _surface.MoveChild(_meteors, 1);
        _meteors.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    internal void SetCultureWorld(SimulationWorld world) => _sky?.SetCultureWorld(world);

    internal void SetGalacticSky(Texture2D? image)
    {
        if (ReferenceEquals(_galacticImage, image))
            return;
        _galacticImage = image;
        if (image is not null)
            _material.SetShaderParameter("galactic_image", image);
        _material.SetShaderParameter("show_galactic_sky", image is not null);
    }

    internal ObjectId? PickStar(Vector2 position) => _sky?.Pick(position);

    internal (Vector3d Ray, HorizontalCoordinates? Horizon)? PointerDirection(Vector2 position)
    {
        Vector2 size = _surface.Size;
        if (!_surface.Visible || _pointerFrame is not { } frame || size.X <= 0 || size.Y <= 0)
            return null;
        Vector2 offset = (position - size * .5f) * (2 * _tanHalfField / size.Y);
        Vector3 direction = (frame.Forward + frame.Right * offset.X - frame.Up * offset.Y).Normalized();
        var ray = new Vector3d(direction.X, direction.Y, direction.Z);
        return (ray, EarthObserving.HorizontalDirection(frame.Light, ray));
    }

    internal double LunarScale { get; private set; } = 1;

    // Apply the same near-Sun safeguard to the HUD and to the occulting disc.
    internal static double ApparentMoonScale(double requested, Vector3d sun, Vector3d moon)
    {
        if (requested == 1 || Vector3d.Dot(sun, moon) <= 0) return requested;
        double separation = Vector3d.Cross(moon, sun).Length;
        double t = Math.Clamp((separation - Math.Sin(2 * Degrees)) /
            (Math.Sin(3 * Degrees) - Math.Sin(2 * Degrees)), 0, 1);
        return 1 + (requested - 1) * (t * t * (3 - 2 * t));
    }

    internal bool Draw(bool surface, SolarSystemSample sample, DeltaTModel model, EarthObserverCamera? camera = null,
        SkyLayerSettings sky = default, ObjectId? selection = null, double fieldOfView = 10,
        VisualOptics? optics = null, SimulationWorld? world = null, WorldSnapshot? snapshot = null, bool trueAngularScale = false)
    {
        _surface.Visible = surface;
        if (!surface)
        {
            CancelBodyPath();
            HideSurvey();
            HideStarlink();
            _meteors?.HideFrame();
            return true;
        }

        EarthObserverCamera observer = camera ?? EarthObserverCamera.Default;
        SurfaceLighting lighting;
        try
        {
            lighting = EarthSurfaceLighting.Sample(sample, observer.Site, model);
        }
        catch (ArgumentOutOfRangeException)
        {
            _surface.Hide();
            HideSurvey();
            HideStarlink();
            _meteors?.HideFrame();
            return false;
        }

        Vector3d observerBeta = observer.ApparentPlaces ? ApparentSky.ObserverBeta(sample.Earth) : default;
        Vector3d TargetOffset(CartesianState state) => observer.ApparentPlaces
            ? ApparentSky.BodyOffset(state, sample.Earth, lighting.PositionKilometers)
            : (state - sample.Earth).PositionKilometers - lighting.PositionKilometers;

        if (optics is { HoldSelection: true } && selection is { } target && world is not null)
        {
            var horizontalAtTarget = world.BrightStars.Find(target) is { } star
                ? EarthObserving.HorizontalDirection(lighting, ApparentSky.Aberrate(star.DirectionAt(sample.Epoch), observerBeta))
                : snapshot is not null && world.TryNavigationState(target, snapshot, out var state, model)
                    ? EarthObserving.HorizontalDirection(lighting, TargetOffset(state)) : null;
            if (horizontalAtTarget is { } point)
                observer = observer with
                {
                    AzimuthDegrees = point.AzimuthDegrees ?? observer.AzimuthDegrees,
                    ElevationDegrees = observer.Conditions?.ApparentAltitude(point.AltitudeDegrees, observer.Site) ?? point.AltitudeDegrees
                };
        }
        Vector3 east = Convert(lighting.EastNorthUp.X);
        Vector3 north = Convert(lighting.EastNorthUp.Y);
        Vector3 up = Convert(lighting.EastNorthUp.Z);
        double heading = observer.AzimuthDegrees * Degrees;
        Vector3 horizontal = north * (float)Math.Cos(heading) + east * (float)Math.Sin(heading);
        double pitch = (PitchDegrees ?? observer.ElevationDegrees) * Degrees;
        Vector3 forward = horizontal * (float)Math.Cos(pitch) + up * (float)Math.Sin(pitch);
        Vector3 right = horizontal.Cross(up).Normalized();
        if (observer.EquatorialMount)
        {
            Vector3 pole = Convert(lighting.EastNorthUp.Transform(observer.VisiblePole));
            if (Math.Abs(pole.Dot(forward)) < .9995)
                right = forward.Cross(pole).Normalized();
        }
        Vector3 cameraUp = right.Cross(forward);
        if (optics?.Inverted == true)
        {
            right = -right;
            cameraUp = -cameraUp;
        }
        _pointerFrame = (lighting, forward, right, cameraUp);
        _tanHalfField = (float)Math.Tan(fieldOfView * Degrees / 2);
        _material.SetShaderParameter("tan_half_field", _tanHalfField);
        _material.SetShaderParameter("show_atmosphere", !sky.HideAtmospheres);
        _hideObserverClouds = sky.HideClouds;
        _material.SetShaderParameter("show_clouds", _cloudsEnabled && !_hideObserverClouds);
        _material.SetShaderParameter("observer", Convert(lighting.PositionKilometers));
        // A local spherical atmosphere is tangent to the geodetic site. Physical sky positions remain ellipsoidal.
        Vector3 atmosphereEye = up * (float)(EarthSurfaceLighting.EarthRadiusKilometers + observer.Site.HeightKilometers);
        _material.SetShaderParameter("atmosphere_observer", atmosphereEye);
        _material.SetShaderParameter("air_origin_offset", Convert(lighting.PositionKilometers) - atmosphereEye);
        _material.SetShaderParameter("forward", forward);
        _material.SetShaderParameter("right", right);
        _material.SetShaderParameter("camera_up", cameraUp);
        DrawSurvey(sky, forward, right, cameraUp, sample.Epoch.ToJulianDate(),
            optics?.LimitingMagnitude() ?? observer.Conditions?.LimitingMagnitude() ?? 6.5);
        if (_hasZodiacalMap)
        {
            float solarAltitude = (float)(lighting.SolarAltitudeRadians / Degrees);
            float darkness = sky.HideAtmospheres ? 1 : 1 - Mathf.SmoothStep(-12, -4, solarAltitude);
            float limitingMagnitude = (float)(observer.Conditions?.LimitingMagnitude() ?? 6.5);
            darkness *= Math.Clamp((limitingMagnitude - 5.5f) / 1.5f, 0, 1);
            ZodiacalGlow.Configure(_material, sky.DeepSky && sky.ZodiacalLight && SurveyCanvas?.HasSurvey != true,
                lighting.EarthToSun - lighting.PositionKilometers, darkness);
        }
        DrawSatelliteFlares(world, lighting, observer, sample, model, forward, optics);
        DrawPlanets(snapshot, sample, lighting, observer, trueAngularScale || optics is not null,
            forward, right, cameraUp);
        DrawGroundComets(world, snapshot, sample, lighting, observer, sky, selection);
        _material.SetShaderParameter("earth_to_sun", Convert(lighting.EarthToSun));
        _material.SetShaderParameter("earth_to_moon", Convert(lighting.EarthToMoon));
        var sunOffset = TargetOffset(sample.Sun);
        Vector3d sun = sunOffset / sunOffset.Length;
        var sunSeen = observer.Conditions?.RefractDirection(sun, lighting.EastNorthUp.Z, observer.Site) ?? sun;
        _material.SetShaderParameter("sun_seen", Convert(sunSeen));
        _material.SetShaderParameter("sun_seen_distance", (float)sunOffset.Length);
        var moonOffset = TargetOffset(sample.Moon);
        Vector3d moon = moonOffset / moonOffset.Length;
        var moonSeen = observer.Conditions?.RefractDirection(moon, lighting.EastNorthUp.Z, observer.Site) ?? moon;
        _material.SetShaderParameter("moon_seen", Convert(moonSeen));
        _material.SetShaderParameter("moon_seen_distance", (float)moonOffset.Length);
        _material.SetShaderParameter("sky_glow", (float)(sky.HideAtmospheres ? 0 : observer.Conditions?.ZenithGlow() ?? 0));
        EclipseRendering.SetEarthShadow(_material, lighting, godotAxes: false);
        _material.SetShaderParameter("world_to_earth", new Basis(Convert(lighting.EarthToWorld.X),
            Convert(lighting.EarthToWorld.Y), Convert(lighting.EarthToWorld.Z)).Transposed());
        _material.SetShaderParameter("earth_radius", (float)EarthSurfaceLighting.EarthRadiusKilometers);
        _material.SetShaderParameter("moon_radius", (float)EarthSurfaceLighting.MoonRadiusKilometers);
        LunarScale = ApparentMoonScale(trueAngularScale || optics is not null ? 1 : observer.MoonScale ?? 4, sunSeen, moonSeen);
        _material.SetShaderParameter("moon_disk_scale", (float)LunarScale);
        _material.SetShaderParameter("lunar_strength", (float)Math.Clamp(.12 * lighting.RelativeLunarFlux, 0, 1));
        _material.SetShaderParameter("site_north", north);
        _material.SetShaderParameter("site_east", east);
        _material.SetShaderParameter("show_horizon_grid", observer.HorizonGrid);
        float solarAltitudeForStars = (float)(lighting.SolarAltitudeRadians / Degrees);
        float starDarkness = sky.HideAtmospheres ? 1 : 1 - Mathf.SmoothStep(-12, -4, solarAltitudeForStars);
        float moonRadius = MathF.Asin(MathF.Min((float)LunarScale * (float)(EarthSurfaceLighting.MoonRadiusKilometers / moonOffset.Length), .1f));
        if (sky.Starlink == true && world is not null && starDarkness > 0 && DisplayServer.GetName() != "headless")
        {
            if (_starlinkViewport is null)
            {
                _starlinkViewport = new SubViewport { TransparentBg = true, Disable3D = true };
                _surface.AddChild(_starlinkViewport);
                _starlink = new GroundStarlinkCanvas();
                _starlinkViewport.AddChild(_starlink);
                _starlink.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
                _surface.Resized += ResizeStarlink;
                ResizeStarlink();
                _material.SetShaderParameter("starlink_view", _starlinkViewport.GetTexture());
            }
            _starlink!.UpdatePoints(world, sample, model, lighting, observer, forward, right, cameraUp, _tanHalfField,
                Convert(moonSeen), moonRadius, starDarkness, optics?.LimitingMagnitude() ?? observer.Conditions?.LimitingMagnitude() ?? 6.5,
                _groundSatelliteMagnitudes);
            bool visible = _starlink.PointCount > 0;
            _starlinkViewport.RenderTargetUpdateMode = visible ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
            _material.SetShaderParameter("show_starlink", visible);
        }
        else
            HideStarlink();
        if (_sky is not null && sky.Visible)
        {
            if (!sky.Markings.HasFlag(SkyMarkings.SelectedBodyPath)) CancelBodyPath();
            _sky.ShowFrame(new(sample.Epoch, sky, selection, forward, right, cameraUp, _tanHalfField,
                starDarkness, up, Convert(moonSeen), moonRadius,
                Conditions: observer.Conditions, Site: observer.Site, OpticalLimit: optics?.LimitingMagnitude(), ObserverBeta: observerBeta, SiteAxes: lighting.EastNorthUp,
                BodyPath: sky.Markings.HasFlag(SkyMarkings.SelectedBodyPath) && selection is { } targetBody && world is not null
                    ? BodyPath(world, targetBody, sample.Epoch, model) : null));
        }
        else
        {
            _sky?.Hide();
            CancelBodyPath();
        }
        if (sky.Meteors || sky.ShowMeteorRadiants)
            _meteors?.ShowFrame(sample, lighting, observer.Site, observer.Conditions?.LimitingMagnitude() ?? 6.5,
                forward, right, cameraUp, _tanHalfField, sky.Meteors, sky.ShowMeteorRadiants, sky.MeteorRateMultiplier ?? 1);
        else
            _meteors?.HideFrame();
        DrawLandscape(lighting, forward, right, cameraUp, north, east, up);
        _cardinalFrame = observer.CardinalPoints ? (forward, right, cameraUp, north, east) : null;
        PlaceCardinals();
        return true;
    }

    private void ResizeStarlink()
    {
        Vector2 size = _surface.Size;
        _starlinkViewport!.Size = new(Math.Max(2, (int)size.X), Math.Max(2, (int)size.Y));
    }

    private void HideStarlink()
    {
        if (_starlinkViewport is null)
            return;
        _starlinkViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        _material.SetShaderParameter("show_starlink", false);
    }

    private Label CreateCardinal(string text)
    {
        var label = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        label.AddThemeColorOverride("font_color", new Color(.55f, .78f, .94f));
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 4);
        _surface.AddChild(label);
        return label;
    }

    private void PlaceCardinals()
    {
        Vector2 size = _surface.Size;
        for (int index = 0; index < _cardinals.Length; index++)
        {
            Label label = _cardinals[index];
            label.Hide();
            if (_cardinalFrame is not { } frame || size.X <= 0 || size.Y <= 0)
                continue;
            Vector3 axis = index % 2 == 0 ? frame.North : frame.East;
            if (index >= 2)
                axis = -axis;
            float depth = axis.Dot(frame.Forward);
            if (depth <= 0)
                continue;
            float scale = size.Y / (2 * depth * _tanHalfField);
            Vector2 point = size / 2 + new Vector2(axis.Dot(frame.Right), -axis.Dot(frame.Up)) * scale;
            if (!new Rect2(Vector2.Zero, size).HasPoint(point))
                continue;
            label.Position = point - new Vector2(label.GetCombinedMinimumSize().X / 2, label.GetCombinedMinimumSize().Y + 3);
            label.Show();
        }
    }

    internal void SetControls(bool clouds, bool lunarLight)
    {
        _cloudsEnabled = clouds;
        _material.SetShaderParameter("show_clouds", clouds && !_hideObserverClouds);
        _material.SetShaderParameter("lunar_cloud_light", lunarLight);
    }

    private static string CloudFile(string root) =>
        File.Exists(Path.Combine(root, "earth-clouds.png")) ? "earth-clouds.png" : "earth-clouds.jpg";

    internal static SurfaceTextures? LoadTextures()
    {
        string directory = LocalDataPaths.Find("SPACETANGENT_SURFACE_TEXTURES", "surface", directory: true);
        string clouds = Path.Combine(directory, CloudFile(directory));
        string moon = Path.Combine(directory, "moon.jpg");
        if (!File.Exists(clouds) || !File.Exists(moon))
            return null;
        return new(LoadTexture(clouds), LoadTexture(moon));
    }

    internal static async Task<SurfaceTextures?> LoadTexturesAsync(CancellationToken cancellation, Func<bool> canPublish)
    {
        string root = LocalDataPaths.Find("SPACETANGENT_SURFACE_TEXTURES", "surface", directory: true);
        string cloudFile = CloudFile(root);
        if (!File.Exists(Path.Combine(root, cloudFile)) || !File.Exists(Path.Combine(root, "moon.jpg"))) return null;
        Texture2D? clouds = null, moon = null;
        try
        {
            clouds = await PlanetTextures.ReadAsync(root, cloudFile, cancellation, canPublish);
            moon = await PlanetTextures.ReadAsync(root, "moon.jpg", cancellation, canPublish);
            return new(clouds!, moon!);
        }
        catch { clouds?.Dispose(); moon?.Dispose(); throw; }
    }

    private static Texture2D LoadTexture(string path)
    {
        using Image image = Image.LoadFromFile(path);
        if (image is null || image.IsEmpty())
            throw new InvalidDataException("Could not decode the surface-view texture.");
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static Vector3 Convert(Vector3d value) => new((float)value.X, (float)value.Y, (float)value.Z);
}
