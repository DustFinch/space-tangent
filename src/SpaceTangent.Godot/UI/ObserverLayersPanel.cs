// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Core.Observing;

namespace SpaceTangent.Godot.UI;

internal readonly record struct ObserverSkyVisibility(bool Stars, bool Labels, bool EquatorialGrid,
    bool Constellations, bool DeepSky, bool ZodiacalLight);
internal readonly record struct ObserverLayerCapabilities(bool Sky, bool Zodiacal, bool MinorBodies);
internal sealed record ObserverLayerPanelActions(Action<CameraMode> SetMode, Action<bool> SetOrbits,
    Action<MinorBodyDisplay> SetSmallBodies, Action<SkyMarkings> ToggleMark, Action<bool> SetStarlink,
    Action<ObserverSkyVisibility> SetVisibility);

internal sealed class ObserverLayersPanel
{
    private readonly ObserverLayerPanelActions _actions;
    private readonly ObserverLayerCapabilities _capabilities;
    private readonly CheckButton _showPlanetOrbits, _stars, _starLabels, _equatorialGrid, _constellations,
        _deepSky, _zodiacalLight, _starlink;
    private readonly OptionButton _smallBodyMode;
    private readonly PopupMenu _skyMarkingsMenu;
    private readonly Button _satelliteLayersMode;

    internal ObserverLayersPanel(SimulatorWorkspace workspace, ObserverLayerCapabilities capabilities,
        ObserverLayerPanelActions actions)
    {
        _actions = actions; _capabilities = capabilities;
        var _workspace = workspace;
        var layers = _workspace.AddPage("Layers", WorkspaceText.T("Layers.LayersAndView"), "Search", WorkspaceText.T("Layers.Layers"));
        layers.AddChild(SimulatorTheme.Section(WorkspaceText.T("Layers.Objects")));
        SimulatorButtons.Add(layers, WorkspaceText.T("ViewHost.InnerPlanets"), () => _actions.SetMode(CameraMode.Solar));
        SimulatorButtons.Add(layers, WorkspaceText.T("ViewHost.OuterPlanets"), () => _actions.SetMode(CameraMode.SolarOuter));
        _showPlanetOrbits = new CheckButton { Text = WorkspaceText.T("Layers.PlanetOrbits"), ButtonPressed = true };
        _showPlanetOrbits.Toggled += visible => _actions.SetOrbits(visible);
        layers.AddChild(_showPlanetOrbits);
        SimulatorButtons.Add(layers, WorkspaceText.T("ViewHost.EarthMoonView"), () => _actions.SetMode(CameraMode.Lunar));
        layers.AddChild(SimulatorTheme.Section(WorkspaceText.T("Layers.SkyInThisView")));
        _stars = SkyToggle(layers, "StarsLayer", WorkspaceText.T("Layers.BrightStars"));
        _starLabels = SkyToggle(layers, "StarLabelsLayer", WorkspaceText.T("Layers.StarLabels"));
        _equatorialGrid = SkyToggle(layers, "EquatorialGridLayer", WorkspaceText.T("Layers.EquatorialGrid"));
        _constellations = SkyToggle(layers, "ConstellationLayer", WorkspaceText.T("Layers.ConstellationFigures"));
        _deepSky = SkyToggle(layers, "DeepSkyLayer", WorkspaceText.T("Layers.DeepSkyObjects"));
        _zodiacalLight = SkyToggle(layers, "ZodiacalLightLayer", WorkspaceText.T("Layers.ZodiacalLight"));
        _zodiacalLight.Disabled = !capabilities.Zodiacal;
        _smallBodyMode = new OptionButton { Name = "SmallBodySwarmMode", Disabled = !capabilities.MinorBodies };
        _smallBodyMode.AddItem(WorkspaceText.T("Layers.SmallBodySwarmOff"));
        _smallBodyMode.AddItem(WorkspaceText.T("Layers.SmallBodyBrightness"));
        _smallBodyMode.AddItem(WorkspaceText.T("Layers.SmallBodyDiagram"));
        _smallBodyMode.ItemSelected += index => _actions.SetSmallBodies((MinorBodyDisplay)index);
        layers.AddChild(_smallBodyMode);
        var markings = new MenuButton { Name = "SkyMarkings", Text = WorkspaceText.T("Layers.SkyMarkings") };
        _skyMarkingsMenu = markings.GetPopup();
        _skyMarkingsMenu.HideOnCheckableItemSelection = false;
        foreach (var (mark, title) in new (SkyMarkings Mark, string Title)[]
        {
            (SkyMarkings.EquatorOfDate, WorkspaceText.T("Layers.EquatorOfDate")), (SkyMarkings.GalacticEquator, WorkspaceText.T("Layers.GalacticEquator")),
            (SkyMarkings.Colures, WorkspaceText.T("Layers.Colures")), (SkyMarkings.Poles, WorkspaceText.T("Layers.CelestialEclipticAndGalacticPoles")),
            (SkyMarkings.EquinoxesAndSolstices, WorkspaceText.T("Layers.EquinoxesAndSolstices")), (SkyMarkings.ArchaeoLines, WorkspaceText.T("Layers.ArchaeoastronomyLines")),
            (SkyMarkings.NavigationalStars, WorkspaceText.T("Layers.NavigationalStars")), (SkyMarkings.Pulsars, WorkspaceText.T("Layers.Pulsars")),
            (SkyMarkings.Quasars, WorkspaceText.T("Layers.Quasars")), (SkyMarkings.SelectedBodyPath, WorkspaceText.T("Layers.SelectedBodyPath")),
            (SkyMarkings.Meridian, WorkspaceText.T("Layers.LocalMeridian")),
            (SkyMarkings.PrimeVertical, WorkspaceText.T("Layers.PrimeVertical")), (SkyMarkings.PrecessionCircles, WorkspaceText.T("Layers.PrecessionCircles")),
            (SkyMarkings.CircumpolarCircles, WorkspaceText.T("Layers.CircumpolarCircles")), (SkyMarkings.ZenithAndNadir, WorkspaceText.T("Layers.ZenithAndNadir"))
        })
            _skyMarkingsMenu.AddCheckItem(title, (int)mark);
        _skyMarkingsMenu.IdPressed += id => _actions.ToggleMark((SkyMarkings)id);
        layers.AddChild(markings);
        layers.AddChild(SimulatorTheme.Section(WorkspaceText.T("ViewHost.EarthSatellites")));
        _satelliteLayersMode = SimulatorButtons.Add(layers, WorkspaceText.T("Layers.EarthSatellitesView"), () => _actions.SetMode(CameraMode.Satellites));
        _starlink = new CheckButton { Name = "StarlinkLayer", Text = "Starlink" };
        _starlink.Toggled += enabled => _actions.SetStarlink(enabled);
        layers.AddChild(_starlink);
    }

    internal void SetSatelliteAvailability(bool available) => _satelliteLayersMode.Disabled = !available;

    internal void Update(SkyLayerSettings sky)
    {
        _showPlanetOrbits.SetPressedNoSignal(!sky.HideOrbits);
        _stars.SetPressedNoSignal(sky.Stars);
        _starLabels.SetPressedNoSignal(sky.Labels);
        _equatorialGrid.SetPressedNoSignal(sky.EquatorialGrid);
        _constellations.SetPressedNoSignal(sky.Constellations);
        _deepSky.SetPressedNoSignal(sky.DeepSky);
        _zodiacalLight.SetPressedNoSignal(sky.ZodiacalLight);
        _starlink.SetPressedNoSignal(sky.Starlink ?? !sky.HideSatellites);
        _smallBodyMode.Select((int)(sky.SmallBodies ?? MinorBodyDisplay.Photometric));
        for (int index = 0; index < _skyMarkingsMenu.ItemCount; index++)
            _skyMarkingsMenu.SetItemChecked(index, sky.Markings.HasFlag((SkyMarkings)_skyMarkingsMenu.GetItemId(index)));
    }

    private CheckButton SkyToggle(Container panel, string name, string title)
    {
        var button = new CheckButton { Name = name, Text = title, Disabled = !_capabilities.Sky };
        button.Toggled += _ => _actions.SetVisibility(new(_stars.ButtonPressed, _starLabels.ButtonPressed,
            _equatorialGrid.ButtonPressed, _constellations.ButtonPressed, _deepSky.ButtonPressed, _zodiacalLight.ButtonPressed));
        panel.AddChild(button);
        return button;
    }
}
