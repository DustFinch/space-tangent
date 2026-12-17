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
        var layers = _workspace.AddPage("Layers", WorkspaceText.Choose("Layers and view", "Слои и вид"), "Search", WorkspaceText.Choose("Layers", "Слои"));
        layers.AddChild(SimulatorTheme.Section(WorkspaceText.Choose("Objects", "Объекты")));
        SimulatorButtons.Add(layers, WorkspaceText.Choose("Inner planets", "Внутренние планеты"), () => _actions.SetMode(CameraMode.Solar));
        SimulatorButtons.Add(layers, WorkspaceText.Choose("Outer planets", "Внешние планеты"), () => _actions.SetMode(CameraMode.SolarOuter));
        _showPlanetOrbits = new CheckButton { Text = WorkspaceText.Choose("Planet orbits", "Орбиты планет"), ButtonPressed = true };
        _showPlanetOrbits.Toggled += visible => _actions.SetOrbits(visible);
        layers.AddChild(_showPlanetOrbits);
        SimulatorButtons.Add(layers, WorkspaceText.Choose("Earth–Moon view", "Земля и Луна"), () => _actions.SetMode(CameraMode.Lunar));
        layers.AddChild(SimulatorTheme.Section(WorkspaceText.Choose("Sky in this view", "Небо в этом виде")));
        _stars = SkyToggle(layers, "StarsLayer", WorkspaceText.Choose("Bright stars", "Яркие звёзды"));
        _starLabels = SkyToggle(layers, "StarLabelsLayer", WorkspaceText.Choose("Star labels", "Подписи звёзд"));
        _equatorialGrid = SkyToggle(layers, "EquatorialGridLayer", WorkspaceText.Choose("Equatorial grid", "Экваториальная сетка"));
        _constellations = SkyToggle(layers, "ConstellationLayer", WorkspaceText.Choose("Constellation figures", "Линии созвездий"));
        _deepSky = SkyToggle(layers, "DeepSkyLayer", WorkspaceText.Choose("Deep-sky objects", "Объекты дальнего космоса"));
        _zodiacalLight = SkyToggle(layers, "ZodiacalLightLayer", WorkspaceText.Choose("Zodiacal light", "Зодиакальный свет"));
        _zodiacalLight.Disabled = !capabilities.Zodiacal;
        _smallBodyMode = new OptionButton { Name = "SmallBodySwarmMode", Disabled = !capabilities.MinorBodies };
        _smallBodyMode.AddItem(WorkspaceText.Choose("Small-body swarm off", "Скрыть малые тела"));
        _smallBodyMode.AddItem(WorkspaceText.Choose("Small-body brightness", "Яркость малых тел"));
        _smallBodyMode.AddItem(WorkspaceText.Choose("Small-body diagram", "Схема малых тел"));
        _smallBodyMode.ItemSelected += index => _actions.SetSmallBodies((MinorBodyDisplay)index);
        layers.AddChild(_smallBodyMode);
        var markings = new MenuButton { Name = "SkyMarkings", Text = WorkspaceText.Choose("Sky markings", "Разметка неба") };
        _skyMarkingsMenu = markings.GetPopup();
        _skyMarkingsMenu.HideOnCheckableItemSelection = false;
        foreach (var (mark, title) in new (SkyMarkings Mark, string Title)[]
        {
            (SkyMarkings.EquatorOfDate, WorkspaceText.Choose("Equator of date", "Экватор даты")), (SkyMarkings.GalacticEquator, WorkspaceText.Choose("Galactic equator",
                "Галактический экватор")),
            (SkyMarkings.Colures, WorkspaceText.Choose("Colures", "Колюры")), (SkyMarkings.Poles, WorkspaceText.Choose("Celestial, ecliptic and galactic poles",
                "Полюса мира, эклиптики и Галактики")),
            (SkyMarkings.EquinoxesAndSolstices, WorkspaceText.Choose("Equinoxes and solstices", "Равноденствия и солнцестояния")), (SkyMarkings.ArchaeoLines, WorkspaceText.Choose("Archaeoastronomy lines",
                "Линии археоастрономии")),
            (SkyMarkings.NavigationalStars, WorkspaceText.Choose("Navigational stars", "Навигационные звёзды")), (SkyMarkings.Pulsars, WorkspaceText.Choose("Pulsars",
                "Пульсары")),
            (SkyMarkings.Quasars, WorkspaceText.Choose("Quasars", "Квазары")), (SkyMarkings.SelectedBodyPath, WorkspaceText.Choose("Selected body path",
                "Путь выбранного тела")),
            (SkyMarkings.Meridian, WorkspaceText.Choose("Local meridian", "Местный меридиан")),
            (SkyMarkings.PrimeVertical, WorkspaceText.Choose("Prime vertical", "Первый вертикал")), (SkyMarkings.PrecessionCircles, WorkspaceText.Choose("Precession circles",
                "Круги прецессии")),
            (SkyMarkings.CircumpolarCircles, WorkspaceText.Choose("Circumpolar circles", "Круги незаходящих светил")), (SkyMarkings.ZenithAndNadir, WorkspaceText.Choose("Zenith and nadir",
                "Зенит и надир"))
        })
            _skyMarkingsMenu.AddCheckItem(title, (int)mark);
        _skyMarkingsMenu.IdPressed += id => _actions.ToggleMark((SkyMarkings)id);
        layers.AddChild(markings);
        layers.AddChild(SimulatorTheme.Section(WorkspaceText.Choose("Earth satellites", "Спутники Земли")));
        _satelliteLayersMode = SimulatorButtons.Add(layers, WorkspaceText.Choose("Earth satellites view", "Обзор спутников Земли"), () => _actions.SetMode(CameraMode.Satellites));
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
