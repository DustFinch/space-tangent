// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;

namespace SpaceTangent.Godot.Simulation;

// Probe-only observations of a renderer. Excluded from ExportRelease together with the probes.
// A closed renderer reports neutral values; production entry points guard themselves.
internal partial class SimulationViewport
{
    private T Observe<T>(T closed, Func<T> read) => _renderResourcesClosed ? closed : read();

    // SimulationViewport.ArchivedComets.cs
    internal int ArchivedCometCount => Observe(0, () => _archivedComets.Count(comet => comet.Visible));

    // SimulationViewport.ArchivedOverlays.cs
    internal int ArchivedOrbitSurfaces => Observe(0, () => _archivedOverlayRoot is { Visible: true } ? _archivedOrbitMesh.GetSurfaceCount() : 0);

    // SimulationViewport.CompactObjects.cs
    internal int CompactSkyCaptures => Observe(0, () => _compactLens?.Captures ?? 0);
    internal bool CompactCompanionVisible => Observe(false, () => _compactCompanion?.Visible == true);

    // SimulationViewport.cs
    internal Vector3 EarthPosition => Observe(default(Vector3), () => _earth.Position);
    internal Vector3 MoonPosition => Observe(default(Vector3), () => _moon.Position);
    internal bool MoonVisible => Observe(false, () => _moon.Visible);
    internal bool MissionUsesSun => Observe(false, () => _sun.Visible);

    // SimulationViewport.DeepSky.cs
    internal bool DeepSkyVisible(ObjectId id) => Observe(false, () => IsVolumetricGalaxy(id) || DeepSkySpriteVisible(id));
    internal bool DeepSkySpriteVisible(ObjectId id) => Observe(false, () => _deepSkyObjects.GetValueOrDefault(id)?.Visible == true);
    internal bool DeepSkyLabelVisible(ObjectId id) => Observe(false, () => _deepSkyObjects.TryGetValue(id, out var mesh) &&
            _deepSkyPool.Any(item => item.Mesh == mesh && item.Label.Visible));

    // SimulationViewport.DemoWorlds.cs
    internal bool DemoWorldVisible(ObjectId id) => Observe(false, () => _demoGlobes.TryGetValue(id, out var visual) &&
            (visual.Globe.Visible || visual.Terrain?.Visible == true));
    internal int DemoTerrainLevel(ObjectId id) => Observe(-1, () => _demoGlobes.GetValueOrDefault(id)?.Terrain?.Level ?? -1);
    internal bool DemoWorldTextured(ObjectId id) => Observe(false, () => _demoGlobes.GetValueOrDefault(id)?.Maps is not null);
    internal bool DemoAirVisible(ObjectId id) => Observe(false, () => _demoGlobes.GetValueOrDefault(id)?.Atmosphere?.Visible == true);
    internal bool DemoRingsVisible(ObjectId id) => Observe(false, () => _demoGlobes.GetValueOrDefault(id)?.Rings?.Visible == true);

    // SimulationViewport.Exoplanets.cs
    internal bool ExoplanetVisible(ObjectId id) => Observe(false, () => _visibleExoplanets.ContainsKey(id));
    internal bool ExoplanetTextured(ObjectId id) => Observe(false, () => _visibleExoplanets.GetValueOrDefault(id)?.MaterialOverride is ShaderMaterial material &&
            material.GetShaderParameter("has_globe_map").AsBool());

    // SimulationViewport.ExtrasolarOrbits.cs
    internal int VisibleExtrasolarOrbits => Observe(0, () => _extrasolarOrbitNodes.Count(node => node.Visible));

    // SimulationViewport.Finders.cs
    internal bool FindersVisible => Observe(false, () => _finderOverlay?.Visible == true);

    // SimulationViewport.Navigation.cs
    internal bool EarthOrbitAtmosphereActive => Observe(false, () => _earthOrbit?.Active == true);
    internal bool NavigationCameraCurrent => Observe(false, () => _navigationCamera.Current);

    // SimulationViewport.Planets.cs
    internal int PlanetOrbitCount => Observe(0, () => _planetOverview?.OrbitCount ?? 0);
    internal MeshInstance3D ActivityGlobe(ObjectId id) => _planetGlobes[id];
    internal bool PlanetRingsVisible(ObjectId id) => Observe(false, () => _planetRings.GetValueOrDefault(id)?.Visible == true);
    internal bool PlanetGlobeTextured(ObjectId id) => Observe(false, () => _planetGlobes.TryGetValue(id, out var mesh) && mesh.Visible &&
            (mesh.MaterialOverride is StandardMaterial3D { AlbedoTexture: not null } ||
                mesh.Mesh is ArrayMesh model && model.GetSurfaceCount() > 0 &&
                    model.SurfaceGetMaterial(0) is ShaderMaterial material && material.GetShaderParameter("has_diffuse").AsBool() ||
                _planetRings.GetValueOrDefault(id)?.Textured == true ||
                _worldAtmospheres.GetValueOrDefault(id)?.Textured == true));
    internal bool WorldAtmosphereActive(ObjectId id, bool lookup) => Observe(false, () => id == SolarSystemSample.EarthId
            ? _earthOrbit is { Active: true } air && air.UsesLookup == lookup
            : _worldAtmospheres.TryGetValue(id, out var atmosphere) && atmosphere.Active && atmosphere.UsesLookup == lookup);

    // SimulationViewport.ReferenceMarks.cs
    internal bool ReferenceMarksVisible => Observe(false, () => _referenceMarkRendering?.Visible == true);

    // SimulationViewport.Ship.cs
    internal bool ShipHullVisible => Observe(false, () => _shipModel?.Visible == true);
    internal bool ShipTrailVisible => Observe(false, () => _shipTrail?.Visible == true);

    // SimulationViewport.Sky.cs
    internal bool TransientStarVisible(ObjectId id) => Observe(false, () => _spaceSky?.TransientVisible(id) == true);

    // SimulationViewport.SscBodies.cs
    internal int ObservationFootprintCount(ObjectId id) => Observe(0, () => _missionObservations.GetValueOrDefault(id)?.Count ?? 0);
    internal bool LocalSatelliteVisible(ObjectId id) => Observe(false, () => _localSatelliteMarkers.GetValueOrDefault(id)?.Visible == true);

    // SimulationViewport.SurfaceObserver.cs
    internal bool BodyHorizonVisible => Observe(false, () => _bodyHorizon?.Visible == true);
    internal bool BodyGroundVisible => Observe(false, () => _bodyGround?.Visible == true);

    // SimulationViewport.SurfaceSites.cs
    internal bool SiteLabelVisible(ObjectId id) => Observe(false, () => _visibleSites.Contains(id));
}
