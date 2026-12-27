// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Core.Observing;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Time;
using SpaceTangent.Core.World;
using SkyEnvironment = Godot.Environment;

namespace SpaceTangent.Godot.Simulation;

internal partial class SimulationViewport
{
    private SkyPresentation? _skyPresentation;
    private BrightSkyOverlay? _spaceSky => _skyPresentation?.Overlay;
    internal SkySurveyCanvas? SpaceSurveyCanvas => _skyPresentation?.Survey;
    internal SkySurveyCanvas? SurfaceSurveyCanvas => _surface?.SurveyCanvas;

    internal void SetSkyData(BrightSkyData data)
    {
        if (_renderResourcesClosed) return;
        _compactSky = data;
        SetMinorBodySwarm(data.MinorBodies);
        _satelliteMagnitudes = data.SatelliteMagnitudes;
        _skyPresentation = new(this, data, layer => InstallGalacticSky(layer, data.ZodiacalMap));
        _surface?.SetSkyData(data);
    }

    // The observer's ΔT model for the frame being drawn, for helpers that place Earth surface targets.
    private DeltaTModel _frameDeltaT = DeltaTModel.MorrisonStephenson2004;

    internal bool Draw(ObserverView observer, WorldSnapshot snapshot, DeltaTModel deltaT)
    {
        if (_renderResourcesClosed) return false;
        _frameDeltaT = deltaT;
        _flightStars?.Hide();
        _starGain = 0;
        float volumeGain = 1;
        double ly = 0;
        bool spatialFlight = ManualFlight && _universe?.Guided != true;
        Vector3d flightEye = default;
        if (spatialFlight && observer.Navigation is { } manual && CatalogueWorld is { } worldData)
        {
            flightEye = manual.AnchorKilometers - worldData.StellarOrigin + manual.ResolvePlacement(snapshot, deltaT).OffsetKilometers;
            ly = flightEye.Length / StellarEntry.KilometersPerLightYear;
            _starGain = (float)UniverseJourney.Blend(ly, .008, .08);
            if (!SuppressAutomaticSky && !observer.Sky.LiveGalaxies && (observer.Sky.Stars || observer.Sky.DeepSky) && ly > .001)
            {
                volumeGain = observer.Sky.DeepSky ? 1 : (float)UniverseJourney.Blend(ly, .001, .15);
                observer = observer with { Sky = observer.Sky with { DeepSky = true, LiveGalaxies = true } };
            }
        }
        if (!PrepareBodyObserver(ref observer, snapshot, deltaT))
        {
            HideNavigation();
            _surface?.Draw(false, snapshot.SolarSystem.GetValueOrDefault(), deltaT);
            _spaceSky?.Hide();
            return false;
        }
        if (ArchivedGeometry is not null)
            observer = observer with
            {
                Sky = observer.Sky with { Labels = false, Stars = ArchivedGeometry is { StellarView: null, StarPoints.Count: 0 } && observer.Sky.Stars }
            };
        PrepareGalacticSky(observer, snapshot, deltaT);
        if (_liveGalacticVolume)
        {
            // Keep the dusty arm legible after the measured foreground stars fade.
            float arm = spatialFlight ? (float)(UniverseJourney.Blend(ly, 350, 3800) *
                (1 - UniverseJourney.Blend(ly, 28000, 115000))) : 0;
            _galacticMaterial!.SetShaderParameter("volume_gain", volumeGain * (1 + 2.8f * arm));
            _galacticMaterial.SetShaderParameter("arm_detail", arm);
        }
        _largestGlobe = 0;
        bool available = DrawScene(observer, snapshot, deltaT);
        FitGlobeSampling();
        DrawBodyHorizon(snapshot, !observer.Sky.HideTerrain);
        DrawArchivedStars(ArchivedGeometry?.StellarView, observer.Epoch.ToJulianDate());
        DrawArchivedStarPoints(ArchivedGeometry?.StarPoints);
        DrawArchivedGroundGlow(ArchivedGeometry);
        if (_spaceSky is not null)
        {
            var frame = new ObserverRenderFrame(observer, snapshot, deltaT);
            bool spatialSky = spatialFlight ? _starGain >= 1 : SpatialStarFieldVisible || observer.Sky.CompactEmission.HasValue && observer.Navigation?.Target is { } compactId && CatalogueWorld?.BlackHoles.Find(compactId) is not null ||
                observer.Sky.LiveGalaxies && observer.Navigation is { } volumePose && CatalogueWorld is { } volumeWorld &&
                (volumePose.AnchorKilometers + volumePose.ResolvePlacement(snapshot, deltaT).OffsetKilometers - volumeWorld.StellarOrigin).Length > .025 * StellarEntry.KilometersPerLightYear;
            var display = _skyPresentation!.PrepareSurveys(frame, spatialSky, CompactLensVisible, _galacticTexture is not null || _liveGalacticVolume);
            var camera = display.Camera;
            float tangent = display.Tangent;
            bool catalogue = display.Catalogue;
            if (spatialFlight && _starGain > 0 && ly < 4500 && observer.Sky.Stars && camera is not null &&
                display.Orbital && CatalogueWorld is { } fieldWorld)
                (_flightStars ??= new FlightField(this)).Draw(fieldWorld, flightEye, observer.Epoch, observer.Navigation?.Target,
                    camera, tangent, _starGain * (float)(1 - UniverseJourney.Blend(ly, 1700, 4500)));
            DrawGalacticSky(display.Orbital, camera, tangent, observer, snapshot, deltaT, SpaceSurveyCanvas!.HasSurvey);
            if (camera is not null && display.Orbital && observer.Navigation is { } flight && CatalogueWorld is { } catalogueWorld &&
                (ManualFlight || _universe is not null || observer.Sky.LiveGalaxies && flight.RangeKilometers > .04 * UniverseJourney.Megaparsec))
            {
                var origin = flight.AnchorKilometers - catalogueWorld.StellarOrigin;
                (_universe ??= new UniverseField(this)).Draw(observer, (origin + flight.ResolvePlacement(snapshot, deltaT).OffsetKilometers) /
                    UniverseJourney.Megaparsec, camera, tangent, snapshot);
            }
            else _universe?.ClearFrame();
            bool render = _skyPresentation.UpdateVisibility(frame, display, GalacticSkyVisible);
            if (render && camera is not null)
            {
                Basis basis = camera.GlobalBasis;
                Vector3d observerFromSun = observer.Navigation is { } pose && CatalogueWorld is { } world
                    ? pose.AnchorKilometers + pose.ResolvePlacement(snapshot, deltaT).OffsetKilometers - world.StellarOrigin : default;
                Vector3d? localPole = _bodyObserver is { } bodySite && snapshot.TryOrientation(bodySite.Camera.SurfaceBody, out var bodyRotation)
                    ? bodyRotation.ToWorld.Z : null;
                _spaceSky.ShowFrame(new(observer.Epoch, observer.Sky, observer.Selection,
                    Icrs(-basis.Z), Icrs(basis.X), Icrs(basis.Y), tangent, StarVisibility: 1 - _starGain, ShowCatalogue: catalogue, ObserverFromSun: observerFromSun,
                    SiteAxes: _bodyObserver?.Frame.EastNorthUp,
                    BodyPath: _bodyObserver is { } site && observer.Sky.Markings.HasFlag(SkyMarkings.SelectedBodyPath) &&
                        observer.Selection is { } selected && CatalogueWorld is { } data
                        ? _bodySkyPath.Sample(data, site.Camera.SurfaceBody, selected, observer.Epoch, deltaT, IncrementalPaths) : null,
                    LocalPole: localPole));
            }
        }
        DrawEyepiece(observer);
        DrawFinders(observer);
        Optics.Remember(new(observer, snapshot, deltaT));
        return available;

        static Vector3 Icrs(Vector3 value) => new(value.X, -value.Z, value.Y);
    }

    internal BrightSkyOverlay? SpaceCultureOverlay => _spaceSky is { Visible: true } ? _spaceSky : null;

    internal ObjectId? PickObject(Vector2 position) =>
        !_renderResourcesClosed && InsideEyepiece(position) ? PickNavigationBody(position) ?? _universe?.Pick(position) ?? _flightStars?.Pick(position) ?? _surface?.PickStar(position) ?? _spaceSky?.Pick(position) : null;
}
