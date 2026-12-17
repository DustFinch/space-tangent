// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;
using SpaceTangent.Core.World;

namespace SpaceTangent.Godot.UI;

internal sealed class EarthObserverPanel
{
    private readonly Control _ephemerides;
    private readonly EarthSiteMap _map;
    private readonly OptionButton _sites;
    private readonly OptionButton _bodies;
    private readonly Control[] _earthOnly;
    private SimulationWorld? _bodyWorld;
    private IReadOnlyList<CatalogueObject> _bodyChoices = [];
    private readonly LineEdit _latitude, _longitude, _height, _azimuth, _elevation;
    private readonly CheckButton _horizon, _cardinals, _apparentPlaces;
    private readonly Label _coordinates, _twilight, _twilightTitle;
    private readonly Action<EarthObserverCamera> _apply;
    private readonly Action<string> _setStatus;
    private EarthObserverCamera _camera;
    private ObserverView _observer;
    private int _view = -1;
    private (DateOnly Date, EarthSite Site, DeltaTModel Model, ObserverSiteClock Clock)? _twilightKey;

    internal EarthObserverPanel(VBoxContainer location, VBoxContainer ephemerides, bool surfaceAvailable,
        Action<EarthObserverCamera> apply, Action fullMoon, Action<string> setStatus, Texture2D? mapTexture, Action<string, EarthSite> saveSite,
        Action<string> removeSite)
    {
        _apply = apply;
        _setStatus = setStatus;
        _ephemerides = ephemerides;
        location.AddChild(SimulatorTheme.Section(WorkspaceText.T("Earth.ObserverBody")));
        _bodies = new OptionButton { Name = "ObserverBody" };
        _bodies.GetPopup().MaxSize = new(0, 420);
        _bodies.ItemSelected += index =>
        {
            if (index < 0 || index >= _bodyChoices.Count) return;
            var body = _bodyChoices[(int)index].Id;
            _apply(_observer.CameraForBody(body));
        };
        location.AddChild(_bodies);
        location.AddChild(SimulatorTheme.Section(WorkspaceText.T("Earth.ObservingSite")));
        _sites = new OptionButton { Name = "ObserverSite", Disabled = !surfaceAvailable };
        _sites.AddItem(WorkspaceText.T("Earth.Custom"));
        _sites.AddItem(WorkspaceText.T("Earth.GreenwichUtc"));
        _sites.AddItem("Tromsø");
        _sites.SetItemDisabled(0, true);
        _sites.ItemSelected += index => _apply(_camera with
        {
            Site = index == 1 ? EarthObserverCamera.Greenwich.Site : EarthObserverCamera.Tromso.Site,
            CivilClock = index == 1 ? EarthObserverCamera.Greenwich.CivilClock : new("Tromsø", "Europe/Oslo", 1)
        });
        location.AddChild(_sites);
        _map = new EarthSiteMap(mapTexture) { Visible = surfaceAvailable };
        location.AddChild(_map);
        var saveRow = new HBoxContainer();
        var siteName = new LineEdit { Name = "SavedSiteName", PlaceholderText = WorkspaceText.T("Earth.SiteName"), MaxLength = 80,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _map.Picked += (place, site) =>
        {
            if (place is { Kind: 'U' })
                siteName.Text = place.Name;
            _apply(_camera with
            {
                Site = site,
                CivilClock = place is null ? null : new(place.Name, place.TimeZone, place.FixedOffsetHours),
                Conditions = place?.Bortle is { } bortle ? new GroundSkyConditions(bortle) : _camera.Conditions
            });
        };
        var saveButton = new Button { Name = "SaveEarthSite", Text = WorkspaceText.T("Earth.SaveSite") };
        saveButton.Pressed += () => saveSite(siteName.Text, _camera.Site);
        siteName.TextSubmitted += name => saveSite(name, _camera.Site);
        saveRow.AddChild(siteName);
        saveRow.AddChild(saveButton);
        var removeButton = new Button { Name = "RemoveEarthSite", Text = WorkspaceText.T("Earth.RemoveSavedSite") };
        removeButton.TooltipText = WorkspaceText.T("Earth.RemoveTheSavedPlaceWithThis");
        removeButton.Pressed += () => removeSite(siteName.Text);
        location.AddChild(saveRow);
        location.AddChild(removeButton);
        _earthOnly = [saveRow, removeButton];
        _latitude = Field(location, "ObserverLatitude", WorkspaceText.T("Earth.Latitude"), true);
        _longitude = Field(location, "ObserverLongitude", WorkspaceText.T("Earth.LongitudeEast"), true);
        _height = Field(location, "ObserverHeight", WorkspaceText.T("Earth.HeightKm"), true);

        location.AddChild(SimulatorTheme.Section(WorkspaceText.T("Earth.CameraDirection")));
        _azimuth = Field(location, "ObserverAzimuth", WorkspaceText.T("Earth.Azimuth"), true);
        _elevation = Field(location, "ObserverElevation", WorkspaceText.T("Earth.Elevation"), true);
        var submit = new Button { Name = "ApplyObserver", Text = WorkspaceText.T("Earth.ApplyToThisView") };
        submit.Pressed += ApplyFields;
        location.AddChild(submit);
        var moon = new Button { Name = "ShowFullMoon", Text = WorkspaceText.T("Earth.FullMoonGreenwich"), Disabled = !surfaceAvailable };
        moon.Pressed += fullMoon;
        location.AddChild(moon);

        location.AddChild(SimulatorTheme.Section(WorkspaceText.T("Earth.Horizon")));
        _horizon = new CheckButton { Name = "HorizonGrid", Text = WorkspaceText.T("Earth.HorizonGrid") };
        _horizon.Toggled += shown => _apply(_camera with { HorizonGrid = shown });
        location.AddChild(_horizon);
        _cardinals = new CheckButton { Name = "CardinalPoints", Text = WorkspaceText.T("Earth.CardinalPoints") };
        _cardinals.Toggled += shown => _apply(_camera with { CardinalPoints = shown });
        location.AddChild(_cardinals);
        _apparentPlaces = new CheckButton { Name = "ApparentPlaces", Text = WorkspaceText.T("Earth.LightTimeAndAnnualAberration"),
            Disabled = !surfaceAvailable };
        _apparentPlaces.Toggled += enabled => _apply(_camera with { ApparentPlaces = enabled });
        location.AddChild(_apparentPlaces);

        ephemerides.AddChild(SimulatorTheme.Section(WorkspaceText.T("Earth.SelectedObject")));
        _coordinates = SimulatorTheme.Detail("");
        _coordinates.Name = "HorizontalCoordinates";
        ephemerides.AddChild(_coordinates);
        _twilightTitle = SimulatorTheme.Section(WorkspaceText.T("Earth.CivilTwilight"));
        ephemerides.AddChild(_twilightTitle);
        _twilight = SimulatorTheme.Detail("");
        _twilight.Name = "CivilTwilight";
        ephemerides.AddChild(_twilight);
    }

    internal void Update(int view, ObserverView observer, WorldSnapshot? snapshot, ISolarSystemEphemeris ephemeris,
        DeltaTModel model, BrightStarCatalogue brightStars, ObserverNight? night, EarthPlaceCatalogue places, SimulationWorld world)
    {
        _observer = observer;
        EarthObserverCamera camera = observer.ObserverCamera;
        _twilightTitle.Text = camera.IsEarth ? WorkspaceText.T("Earth.CivilTwilight") : WorkspaceText.T("Earth.SurfaceGeometry");
        if (!ReferenceEquals(_bodyWorld, world))
        {
            _bodyWorld = world;
            _bodyChoices = SurfaceObserver.Bodies(world);
            _bodies.Clear();
            foreach (var body in _bodyChoices) _bodies.AddItem(body.Name);
        }
        int bodyIndex = _bodyChoices.ToList().FindIndex(body => body.Id == camera.SurfaceBody);
        if (bodyIndex >= 0 && _bodies.Selected != bodyIndex) _bodies.Select(bodyIndex);
        _sites.Disabled = !camera.IsEarth;
        _map.Visible = camera.IsEarth;
        foreach (var control in _earthOnly) control.Visible = camera.IsEarth;
        _apparentPlaces.Disabled = !camera.IsEarth;
        if (_view != view || camera.Site != _camera.Site || camera.AzimuthDegrees != _camera.AzimuthDegrees ||
            camera.ElevationDegrees != _camera.ElevationDegrees || camera.SurfaceBody != _camera.SurfaceBody)
        {
            _view = view;
            _sites.Select(camera.Site == EarthObserverCamera.Greenwich.Site ? 1 :
                camera.Site == EarthObserverCamera.Tromso.Site ? 2 : 0);
            _latitude.Text = Format(camera.Site.LatitudeDegrees);
            _longitude.Text = Format(camera.Site.LongitudeDegrees);
            _height.Text = Format(camera.Site.HeightKilometers);
            _azimuth.Text = Format(camera.AzimuthDegrees);
            _elevation.Text = Format(camera.ElevationDegrees);
        }
        _camera = camera;
        _map.Update(places, camera.Site);
        _horizon.SetPressedNoSignal(camera.HorizonGrid);
        _cardinals.SetPressedNoSignal(camera.CardinalPoints);
        _apparentPlaces.SetPressedNoSignal(camera.ApparentPlaces);
        if (!_ephemerides.IsVisibleInTree())
            return;

        if (!camera.IsEarth)
        {
            _coordinates.Text = WorkspaceText.T("Earth.SelectAnObjectForGeometricSurface");
            if (snapshot is not null && SurfaceObserver.TryFrame(world, camera, snapshot, model, out var frame) &&
                observer.Selection is { } selected)
            {
                HorizontalCoordinates? sky = brightStars.Find(selected) is { } star ? frame.Direction(star.DirectionAt(observer.Epoch)) :
                    selected != camera.SurfaceBody && world.TryNavigationState(selected, snapshot, out var state, model)
                        ? frame.Horizontal(state.PositionKilometers) : null;
                if (sky is { } position)
                    _coordinates.Text = WorkspaceText.T("Earth.AltitudeAltitudedegreesAzimuthAzimuthdegrees",
                        ("altitudeDegrees", FormattableString.Invariant($"{position.AltitudeDegrees:F2}")),
                        ("azimuthDegrees", FormattableString.Invariant($"{position.AzimuthDegrees:F2}")));
            }
            _twilight.Text = (world.Catalogue.Find(camera.SurfaceBody)?.Name ?? camera.SurfaceBody.Value) +
                WorkspaceText.T("Earth.ReferenceEllipsoidGeometricCoordinatesNoEarth");
            _twilightKey = null;
            return;
        }

        _coordinates.Text = WorkspaceText.T("Earth.SelectAnObjectToSeeIts");
        if (observer.Selection is { } target)
        {
            _coordinates.Text = WorkspaceText.T("Earth.TheSelectedObjectHasNoHorizontal");
            if (snapshot?.SolarSystem is { } solar)
            {
                try
                {
                    SurfaceLighting light = EarthSurfaceLighting.Sample(solar, camera.Site, model);
                    Vector3d direction = default;
                    if (brightStars.Find(target) is { } star)
                    {
                        direction = star.DirectionAt(observer.Epoch);
                        if (camera.ApparentPlaces)
                            direction = ApparentSky.Aberrate(direction, ApparentSky.ObserverBeta(solar.Earth));
                    }
                    else if (snapshot.TryState(target, out CartesianState state) && target != SolarSystemSample.EarthId)
                        direction = camera.ApparentPlaces
                            ? ApparentSky.BodyOffset(state, solar.Earth, light.PositionKilometers)
                            : (state - solar.Earth).PositionKilometers - light.PositionKilometers;
                    var coordinates = EarthObserving.HorizontalDirection(light, direction);
                    if (coordinates is { } horizontal)
                    {
                        string azimuth = horizontal.AzimuthDegrees is { } az
                            ? FormattableString.Invariant($"{az:F2}°") : "undefined";
                        _coordinates.Text = WorkspaceText.T("Earth.AltitudeAltitudedegreesAzimuthAzimuth",
                            ("altitudeDegrees", FormattableString.Invariant($"{horizontal.AltitudeDegrees:F2}")),
                            ("azimuth", $"{azimuth}"));
                        if (camera.Conditions is { Refraction: true } air)
                            _coordinates.Text += WorkspaceText.T("Earth.ApparentAltitudeAltitude",
                                ("altitude", FormattableString.Invariant($"{air.ApparentAltitude(horizontal.AltitudeDegrees, camera.Site):F2}")));
                    }
                }
                catch (ArgumentOutOfRangeException)
                {
                    // The surface model can cover fewer epochs than the loaded ephemeris.
                }
            }
        }
        var clock = camera.CivilClock.GetValueOrDefault();
        if (clock.Name is { Length: > 0 } siteName)
            _coordinates.Text += "\n" + siteName;
        if (camera.Conditions is { } conditions)
            _coordinates.Text += WorkspaceText.T("Earth.BortleBortlePressureHpa",
                ("bortle", $"{conditions.Bortle}"),
                ("pressure", FormattableString.Invariant($"{conditions.PressureAt(camera.Site):F0}")));
        if (night is not null)
        {
            _coordinates.Text += WorkspaceText.T("Earth.NightOf") + HistoricalLabel(night.EveningDate);
            if (night.UpperCulmination is { Target: { } peak } culmination)
                _coordinates.Text += WorkspaceText.T("Earth.CulminationAltitudedegreesTime",
                    ("altitudeDegrees", FormattableString.Invariant($"{peak.AltitudeDegrees:F1}")),
                    ("time", $"{Time(culmination.Epoch, model)}"));
            if (night.BestDarkSample is { Target: { } dark } best)
                _coordinates.Text += WorkspaceText.T("Earth.BestDarkSampleAltitudedegreesTime",
                    ("altitudeDegrees", FormattableString.Invariant($"{dark.AltitudeDegrees:F1}")),
                    ("time", $"{Time(best.Epoch, model)}"));
        }
        try
        {
            DateOnly date = clock.DateAt(observer.Epoch, camera.Site, model);
            var key = (date, camera.Site, model, clock);
            if (key == _twilightKey)
                return;
            _twilightKey = key;
            CivilTwilight twilight = EarthObserving.Twilight(ephemeris, date, camera.Site, model, clock);
            string dateKind = clock.HasOffset ? WorkspaceText.T("Earth.LocalCivilDate") : WorkspaceText.T("Earth.LocalMeanSolarDate");
            _twilight.Text = HistoricalLabel(date) + $" · {dateKind}\n" +
                (twilight.Horizon.AlwaysAbove ? WorkspaceText.T("Earth.SunAboveTheHorizonAllDay") :
                 twilight.CivilLimit.AlwaysBelow ? WorkspaceText.T("Earth.SunBelowTheCivilLimitAll") :
                 twilight.Horizon.AlwaysBelow
                     ? Interval(WorkspaceText.T("Earth.SunBelowTheHorizonAllDay"), twilight.CivilLimit.Rising, twilight.CivilLimit.Setting, model)
                     : Interval(WorkspaceText.T("Earth.Morning"), twilight.CivilLimit.Rising, twilight.Horizon.Rising, model) + "\n" +
                       Interval(WorkspaceText.T("Earth.Evening"), twilight.Horizon.Setting, twilight.CivilLimit.Setting, model));
        }
        catch (ArgumentOutOfRangeException)
        {
            _twilight.Text = WorkspaceText.T("Earth.TwilightIsUnavailableForThisDate");
        }
    }

    private void ApplyFields()
    {
        if (Read(_latitude, out double latitude) && Read(_longitude, out double longitude) &&
            Read(_height, out double height) && Read(_azimuth, out double azimuth) && Read(_elevation, out double elevation))
        {
            var site = new EarthSite(latitude, longitude, height);
            var camera = _camera with
            {
                Site = site, AzimuthDegrees = azimuth, ElevationDegrees = elevation,
                CivilClock = site == _camera.Site ? _camera.CivilClock : null
            };
            if (camera.IsValid())
            {
                _apply(camera);
                return;
            }
        }
        _setStatus(WorkspaceText.T("Earth.UseLatitude9090Longitude180"));
    }

    private static LineEdit Field(Container parent, string name, string title, bool enabled)
    {
        var row = new HBoxContainer();
        parent.AddChild(row);
        var label = SimulatorTheme.Detail(title);
        label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(label);
        var field = new LineEdit { Name = name, Editable = enabled, CustomMinimumSize = new(100, 0), MaxLength = 24 };
        row.AddChild(field);
        return field;
    }

    private static string Interval(string label, JulianInstant? start, JulianInstant? end, DeltaTModel model) =>
        start is not null || end is not null
            ? $"{label} · {Time(start, model)} – {Time(end, model)}"
            : WorkspaceText.T("Earth.LabelNoCrossings", ("label", $"{label}"));

    private static string Time(JulianInstant? instant, DeltaTModel model)
    {
        if (instant is not { } time)
            return "—";
        try
        {
            UtcDateTime utc = TimeConversion.ToUtc(time);
            return FormattableString.Invariant($"{utc.Date:MM-dd} {utc.Hour:00}:{utc.Minute:00} UTC");
        }
        catch (ArgumentOutOfRangeException)
        {
            return EarthCivilTime.ModeledHistoricalUt1(time, model) is { } modeled
                ? FormattableString.Invariant($"{modeled.Date.Month:00}-{modeled.Date.Day:00} {modeled.Time:HH:mm} UT1") : "—";
        }
    }

    /// <summary>A calendar label that follows the historical calendar, Julian before 1582 October 15.</summary>
    private static string HistoricalLabel(DateOnly date)
    {
        var historical = HistoricalDate.FromGregorian(date);
        return historical.IsJulian ? historical + WorkspaceText.T("Earth.Julian") : historical.ToString();
    }

    private static bool Read(LineEdit field, out double value) =>
        WorkspaceText.TryNumber(field.Text, out value);

    private static string Format(double value) => value.ToString("G", CultureInfo.InvariantCulture);
}
