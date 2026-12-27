// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;
using SpaceTangent.Core.World;

namespace SpaceTangent.Godot.Simulation;

internal partial class SimulationViewport
{
    internal GalacticTextureCache? GalacticCache { get; set; }
    internal bool GalacticSkyVisible => _renderResourcesClosed ? false : (_galacticCanvas is { Visible: true });
    internal Vector3d? GalacticSkyCenter { get; private set; }
    internal bool GroundGalacticSkyVisible => _renderResourcesClosed ? false : (_surface?.GalacticSkyVisible == true);
    internal int GroundStarlinkPoints => _renderResourcesClosed ? 0 : (_surface?.GroundStarlinkPoints ?? 0);
    private ColorRect? _galacticCanvas;
    private ShaderMaterial? _galacticMaterial;
    private Texture2D? _galacticTexture;
    private bool _hasZodiacalMap;
    private int _volumetricNeighbours;
    private static readonly ObjectId MilkyWayId = new("dso/milky-way");
    private static readonly ObjectId[] NearbyGalaxyIds = [new("dso/lmc"), new("dso/smc"), new("dso/m31")];

    internal bool IsVolumetricGalaxy(ObjectId id)
    {
        if (_renderResourcesClosed) return false;
        // Both sky paths supply the home disk. Keep the catalogue fallback while a map is pending.
        if (id == MilkyWayId) return _liveGalacticVolume || _galacticTexture is not null;
        int index = Array.IndexOf(NearbyGalaxyIds, id);
        return index >= 0 && (_volumetricNeighbours & (1 << index)) != 0;
    }

    private void InstallGalacticSky(CanvasLayer layer, Texture2D? zodiacalMap)
    {
        if (DisplayServer.GetName() == "headless")
            return;
        _galacticMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/galactic_background.gdshader") };
        ConfigureGalacticAxes(_galacticMaterial);
        ConfigureLiveGalaxies(_galacticMaterial, DeepSkyIndex.Default);
        _hasZodiacalMap = zodiacalMap is not null;
        if (zodiacalMap is not null)
            _galacticMaterial.SetShaderParameter("zodiacal_map", zodiacalMap);
        _galacticCanvas = new() { Visible = false, Material = _galacticMaterial, MouseFilter = Control.MouseFilterEnum.Ignore };
        layer.AddChild(_galacticCanvas);
        _galacticCanvas.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    private void PrepareGalacticSky(ObserverView observer, WorldSnapshot snapshot, DeltaTModel deltaT)
    {
        int previousMask = _volumetricNeighbours;
        _liveGalacticVolume = false;
        _galacticMaterial?.SetShaderParameter("live_galaxies", false);
        _volumetricNeighbours = 0;
        if (_galacticCanvas is null || GalacticCache is not { } cache || !observer.Sky.DeepSky)
        {
            GalacticSkyCenter = null;
            _galacticTexture = null;
            _surface?.SetGalacticSky(null);
            return;
        }
        Vector3d observerPosition = default;
        if (observer.Navigation is { } pose)
        {
            var eye = pose.AnchorKilometers + pose.ResolvePlacement(snapshot, deltaT).OffsetKilometers;
            observerPosition = eye - (CatalogueWorld?.StellarOrigin ?? default);
        }
        var galactocentric = GalacticLight.Galactocentric(observerPosition / StellarEntry.KilometersPerLightYear);
        var filter = observer.Sky.DeepSkyFilter ?? DeepSkyVisibility.All;
        bool live = observer.Sky.LiveGalaxies && observer.Navigation is { } navigation &&
            (navigation.Target is not { } target || CatalogueWorld?.BlackHoles.Find(target) is null);
        int mask = 0;
        for (int index = 0; index < NearbyGalaxyIds.Length; index++)
        {
            var body = CatalogueWorld?.DeepSky.Find(NearbyGalaxyIds[index]);
            bool allowed = body is not null ? filter.Allows(body) : (filter.Kinds & 1) != 0 && filter.Catalogues is null;
            if (allowed && (live || GalacticLight.IsVolumetric(GalacticLight.Neighbours[index], galactocentric)))
                mask |= 1 << index;
        }
        if (live)
        {
            ConfigureLiveGalaxies(_galacticMaterial!, CatalogueWorld?.DeepSky ?? DeepSkyIndex.Default);
            _liveGalacticVolume = true; _volumetricNeighbours = mask;
            GalacticSkyCenter = galactocentric; _galacticTexture = null;
            _galacticMaterial!.SetShaderParameter("live_galaxies", true);
            _galacticMaterial.SetShaderParameter("live_eye", new Vector3((float)galactocentric.X, (float)galactocentric.Y, (float)galactocentric.Z));
            _galacticMaterial.SetShaderParameter("live_steps", (int)(observer.Sky.GalaxyQuality ?? GalacticVolumeQuality.Balanced));
            _galacticMaterial.SetShaderParameter("live_mask", mask);
            _surface?.SetGalacticSky(null);
            return;
        }
        var (texture, center) = cache.Request(galactocentric, mask);
        if (texture is not null)
        {
            GalacticSkyCenter = center;
            _galacticTexture = texture;
            _volumetricNeighbours = mask;
        }
        else if (previousMask != mask || GalacticSkyCenter is not { } previous || (previous - center).Length > .5)
        {
            GalacticSkyCenter = null;
            _galacticTexture = null;
        }
        else
            _volumetricNeighbours = previousMask;
        _surface?.SetGalacticSky(_galacticTexture);
    }

    private void DrawGalacticSky(bool orbital, Camera3D? camera, float tangent, ObserverView observer,
        WorldSnapshot snapshot, DeltaTModel deltaT, bool survey)
    {
        if (_galacticCanvas is null)
            return;
        var material = _galacticMaterial!;
        bool galactic = _galacticTexture is not null;
        bool zodiacal = false;
        if (_hasZodiacalMap && orbital && camera?.Projection == Camera3D.ProjectionType.Perspective &&
            observer.Navigation is { } pose && snapshot.SolarSystem is { } solar)
        {
            Vector3d sun = (solar.Sun.PositionKilometers - pose.AnchorKilometers) -
                pose.ResolvePlacement(snapshot, deltaT).OffsetKilometers;
            zodiacal = ZodiacalGlow.Configure(material, observer.Sky.DeepSky && observer.Sky.ZodiacalLight && !survey, sun);
        }
        else if (_hasZodiacalMap)
            material.SetShaderParameter("show_zodiacal_light", false);
        _galacticCanvas.Visible = orbital && (galactic || _liveGalacticVolume || zodiacal) && camera is not null;
        if (!_galacticCanvas.Visible)
            return;
        Basis basis = camera!.GlobalBasis;
        material.SetShaderParameter("show_galactic_image", galactic);
        if (_galacticTexture is not null)
            material.SetShaderParameter("galactic_image", _galacticTexture);
        material.SetShaderParameter("camera_forward", Equatorial(-basis.Z));
        material.SetShaderParameter("camera_right", Equatorial(basis.X));
        material.SetShaderParameter("camera_up", Equatorial(basis.Y));
        material.SetShaderParameter("half_field", tangent);

        static Vector3 Equatorial(Vector3 position) => new(position.X, -position.Z, position.Y);
    }

    internal static void ConfigureGalacticAxes(ShaderMaterial material)
    {
        Basis3d axes = GalacticLight.ToEquatorial;
        material.SetShaderParameter("galactic_x", Convert(axes.X));
        material.SetShaderParameter("galactic_y", Convert(axes.Y));
        material.SetShaderParameter("galactic_z", Convert(axes.Z));

        static Vector3 Convert(Vector3d axis) => new((float)axis.X, (float)axis.Y, (float)axis.Z);
    }
}
