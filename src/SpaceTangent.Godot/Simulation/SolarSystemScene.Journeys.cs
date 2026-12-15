// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Core.Addons;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;
using SpaceTangent.Contracts;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    // Calculating contacts or preparing a route does not take over the keyboard.
    // Only the presentation that last positioned this view can resume with Space.
    private enum GuidedPlayback { None, Journey, Eclipse }
    private GuidedPlayback _guidedPlayback;

    private bool ToggleGuidedPlayback()
    {
        var view = Session![_active];
        if (view.Playing) return false;
        switch (_guidedPlayback)
        {
            case GuidedPlayback.Journey when ValidJourney() && AtJourneyPose(view):
                if (_journeyPlayback!.Playing) PauseJourney();
                else PlayJourney();
                return true;
            case GuidedPlayback.Eclipse when ValidEclipse() && AtEclipsePose(view):
                if (_eclipseWatching)
                {
                    _eclipseWatching = false;
                    UpdateEclipseControls();
                }
                else PlayEclipse();
                return true;
            default:
                return false;
        }
    }

    private bool AtJourneyPose(ObserverView view) =>
        view.Epoch == _journeyExpectedEpoch && view.Mode == _journeyExpectedMode &&
        view.Navigation == _journeyExpectedNavigation && view.Selection == _journeyExpectedSelection &&
        (view.Mode != CameraMode.Surface || view.ObserverCamera == _journeyExpectedSurface);

    private EarthObserverCamera? _journeyExpectedSurface;
    private sealed record JourneyContext(SimulationWorld World, int View, int Generation, DeltaTModel DeltaT, int Kind,
        DateOnly Date, EarthSite Site, string SiteName, ObjectId? Object = null);
    private readonly ObserverCalculationSlot _journeySearch = new();
    private JourneyContext? _journeyContext;
    private HalleyExperience? _halleyJourney;
    private NewHorizonsExperience? _missionJourney;
    private LocalGroupExperience? _galacticJourney;
    private SolarEvolutionExperience? _evolutionJourney;
    private NebulaExperience? _nebulaJourney;
    private OptionButton _evolutionView = null!;
    private SimulationViewport? _journeyRenderer;
    private JourneyPlayback? _journeyPlayback;
    private JulianInstant _journeyExpectedEpoch;
    private CameraMode _journeyExpectedMode;
    private NavigationCamera? _journeyExpectedNavigation;
    private ObjectId? _journeyExpectedSelection;
    private string _journeyDistance = "";
    private LineEdit _journeyDate = null!;
    private OptionButton _journeySite = null!, _journeyChoice = null!, _journeyQuality = null!;
    private Label _journeySummary = null!, _journeyCaption = null!, _journeyDescription = null!, _journeyNotes = null!;
    private VBoxContainer _journeyChapters = null!;
    private HSlider _journeyProgress = null!;
    private Button _journeyPlay = null!, _journeyPause = null!, _journeySpace = null!, _journeyStart = null!;

    private void BuildJourneyControls()
    {
        var page = _workspace.AddPage("Journeys", WorkspaceText.Choose("Journeys", "Путешествия"), "Bookmarks");
        _journeyChoice = new() { Name = "JourneyChoice" };
        _journeyChoice.AddItem(WorkspaceText.Choose("Halley from Earth · 2 min", "Галлея с Земли · 2 мин"));
        _journeyChoice.AddItem(WorkspaceText.Choose("New Horizons · 15 min", "New Horizons · 15 мин"));
        _journeyChoice.AddItem(WorkspaceText.Choose("The Local Group · 4 min", "Местная группа · 4 мин"));
        _journeyChoice.AddItem(WorkspaceText.Choose("Solar evolution · illustrative · 3 min", "Эволюция Солнца · иллюстрация · 3 мин"));
        _journeyChoice.AddItem(WorkspaceText.Choose("Ring Nebula · 2 min", "Туманность Кольцо · 2 мин"));
        _journeyChoice.AddItem(WorkspaceText.Choose("Dumbbell Nebula · 2 min", "Туманность Гантель · 2 мин"));
        _journeyChoice.AddItem(WorkspaceText.Choose("Black holes · 2½ min", "Чёрные дыры · 2½ мин"));
        page.AddChild(_journeyChoice);
        BuildCompactJourneyControls(page);
        _evolutionView = new() { Name = "EvolutionView", Visible = false };
        _evolutionView.AddItem(WorkspaceText.Choose("Inner Solar System", "Внутренняя Солнечная система"));
        _evolutionView.AddItem(WorkspaceText.Choose("All eight orbits", "Все восемь орбит"));
        _evolutionView.AddItem(WorkspaceText.Choose("Earth–Moon comparison", "Сравнение Земли и Луны"));
        _evolutionView.ItemSelected += _ => { if (ValidJourney() && _evolutionJourney is not null) { ApplyJourneyPosition(); Refresh(); } };
        page.AddChild(_evolutionView);
        _journeyDescription = SimulatorTheme.Detail(""); page.AddChild(_journeyDescription);
        _journeyDate = new() { Name = "JourneyDate", Text = "1986-04-08", PlaceholderText = "YYYY-MM-DD" };
        _journeyDate.TextChanged += _ => InvalidateJourney(); page.AddChild(_journeyDate);
        _journeySite = new() { Name = "JourneySite" };
        _journeySite.AddItem("Siding Spring"); _journeySite.AddItem("La Silla");
        _journeySite.AddItem(WorkspaceText.Choose("This view's Earth site", "Земная площадка этого вида"));
        _journeySite.ItemSelected += _ => InvalidateJourney(); page.AddChild(_journeySite);
        _journeyQuality = new() { Name = "JourneyQuality" };
        foreach (string quality in new[] { WorkspaceText.Choose("Fast volumes", "Быстрые объёмы"), WorkspaceText.Choose("Balanced volumes", "Сбалансированные объёмы"), WorkspaceText.Choose("Detailed volumes", "Подробные объёмы") })
            _journeyQuality.AddItem(quality);
        _journeyQuality.Select(1);
        _journeyQuality.ItemSelected += index =>
        {
            if (!CanStartSceneWork) return;
            Session!.SetSkyLayers(_active, Session[_active].Sky with { GalaxyQuality = index == 0 ? GalacticVolumeQuality.Fast : index == 2 ? GalacticVolumeQuality.Detailed : GalacticVolumeQuality.Balanced });
            Refresh();
        };
        page.AddChild(_journeyQuality);
        _journeyStart = AddButton(page, "", () => _ = StartJourney()); _journeyStart.Name = "StartJourney";
        _journeySummary = SimulatorTheme.Detail(WorkspaceText.Choose("Choose a date and site, then start.", "Выберите дату и площадку и начните просмотр."));
        _journeySummary.Name = "JourneySummary"; page.AddChild(_journeySummary);
        var transport = new HBoxContainer(); page.AddChild(transport);
        _journeyPlay = AddButton(transport, WorkspaceText.Choose("Play", "Смотреть"), PlayJourney); _journeyPlay.Name = "PlayJourney";
        _journeyPause = AddButton(transport, WorkspaceText.Choose("Pause", "Пауза"), PauseJourney); _journeyPause.Name = "PauseJourney";
        AddButton(transport, WorkspaceText.Choose("Restart", "Сначала"), () => { if (ValidJourney()) { _journeyPlayback!.Seek(0); PlayJourney(); } }).Name = "RestartJourney";
        AddButton(transport, WorkspaceText.Choose("Stop", "Стоп"), InvalidateJourney).Name = "StopJourney";
        _journeyProgress = new() { Name = "JourneyProgress", MinValue = 0, MaxValue = HalleyExperience.DurationSeconds, Step = .01 };
        _journeyProgress.ValueChanged += seconds => { if (ValidJourney()) { _journeyPlayback!.Seek(seconds); ApplyJourneyPosition(); Refresh(); } };
        page.AddChild(_journeyProgress);
        _journeyCaption = SimulatorTheme.Detail(""); _journeyCaption.Name = "JourneyCaption"; page.AddChild(_journeyCaption);
        _journeyChapters = new() { Name = "JourneyChapters" }; page.AddChild(_journeyChapters);
        _journeySpace = AddButton(page, "", CompareJourneyInSpace);
        _journeySpace.Name = "JourneySpace";
        _journeyNotes = SimulatorTheme.Detail(""); page.AddChild(_journeyNotes);
        _journeyChoice.ItemSelected += _ => ChooseJourney();
        ChooseJourney();
        UpdateJourneyControls();
    }

    private void ChooseJourney()
    {
        InvalidateJourney();
        bool mission = _journeyChoice.Selected == 1;
        bool galactic = _journeyChoice.Selected == 2;
        bool evolution = _journeyChoice.Selected == 3;
        bool nebula = _journeyChoice.Selected is 4 or 5;
        UpdateCompactJourneyControls();
        _evolutionView.Visible = evolution;
        _journeyQuality.Visible = galactic || nebula;
        _journeyDate.Visible = _journeySite.Visible = _journeyChoice.Selected == 0;
        if(_journeyChoice.Selected==6)
        {
            _journeyStart.Text=WorkspaceText.Choose("Start the black-hole tour","Начать облёт чёрной дыры");
            _journeySpace.Text=WorkspaceText.Choose("Wide view · this view","Общий вид · этот вид");
            _journeyDescription.Text=WorkspaceText.Choose("Approach the disk, inspect the lensed ring, pass safely above the inner region and orbit to the opposite side. The scientific date stays fixed.",
                "Подлетите к диску, рассмотрите линзированное кольцо, пройдите над внутренней областью и облетите её. Научная дата не меняется.");
            _journeyNotes.Text=WorkspaceText.Choose("Mass, distance and supplied spin/orientation follow the catalogue. Both camera paths and emission models are approximations. Illustrative mode supplies unknown disk axes and visible plasma; physical mode does not invent an unknown disk. Quality changes 3D resolution, not the lens equations. Plasma motion pauses with the tour.",
                "Масса, расстояние и заданные вращение/наклон — из каталога. Камерный маршрут и модели излучения приближённые. Иллюстрация добавляет неизвестные оси диска и видимую плазму; физический режим не выдумывает неизвестный диск. Качество меняет разрешение 3D, а не уравнения линзирования. Плазма замирает на паузе.");
            return;
        }
        if (nebula)
        {
            _journeyStart.Text = WorkspaceText.Choose("Enter the nebula", "Отправиться в туманность");
            _journeySpace.Text = WorkspaceText.Choose("Outside view · this view", "Вид снаружи · этот вид");
            _journeyDescription.Text = WorkspaceText.Choose("Circle the cloud, cross its outer envelope and look out from inside it. Two minutes, with a fixed scientific date and a real three-dimensional volume.",
                "Облетите облако, пересеките внешнюю оболочку и посмотрите изнутри. Две минуты с фиксированной научной датой и настоящим трёхмерным объёмом.");
            _journeyNotes.Text = WorkspaceText.Choose("The catalogue supplies placement and size. Internal shape, emission colours, dust and visible remnant marker are illustrative. No photograph is used. Quality is saved per view; pause to navigate freely, or choose another chapter.",
                "Положение и размер — из каталога. Внутренняя форма, цвета излучения, пыль и видимая отметка остатка звезды иллюстративные. Фотографии не используются. Качество сохраняется для каждого вида. На паузе можно осмотреться или выбрать другую главу.");
            return;
        }
        if (evolution)
        {
            _journeyStart.Text = WorkspaceText.Choose("Start illustrative evolution", "Начать иллюстрацию эволюции");
            _journeySpace.Text = WorkspaceText.Choose("Return to scientific view", "Вернуться к научному виду");
            _journeyDescription.Text = WorkspaceText.Choose("An explicitly illustrative age scale: a changing Earth–Moon system, red giant and white dwarf. Three minutes; scientific date and camera held.",
                "Отдельная иллюстративная шкала возраста: изменение системы Земля–Луна, красный гигант и белый карлик. Три минуты; научная дата и камера сохранены.");
            _journeyNotes.Text = WorkspaceText.Choose("No far-future DE440 evaluation. Ages, stellar properties and orbital changes are prescribed assumptions, not a forecast. Planet sizes and motion are exaggerated and labelled. Stop or reload returns to the ordinary view; saving retains the scientific camera, not an active illustration.",
                "DE440 в далёком будущем не вычисляется. Возрасты, свойства звезды и изменение орбит заданы упрощённо: это не прогноз. Размеры планет и движение увеличены и подписаны. Stop и reload возвращают обычный вид; сохраняется научная камера, а не активная иллюстрация.");
            return;
        }
        if (galactic)
        {
            _journeyStart.Text = WorkspaceText.Choose("Start the Local Group flight", "Начать полёт по Местной группе");
            _journeySpace.Text = WorkspaceText.Choose("Local Group overview · this view", "Общий вид Местной группы · этот вид");
            _journeyDescription.Text = WorkspaceText.Choose(
                "Leave the Solar neighbourhood, look back at the Milky Way and fly to Andromeda. Four minutes, with a continuous change of scale and an unchanged physical date.",
                "Покиньте окрестности Солнца, посмотрите на Млечный Путь снаружи и перелетите к Андромеде. Четыре минуты с непрерывной сменой масштаба. Физическая дата не меняется.");
            _journeyNotes.Text = WorkspaceText.Choose(
                "Distances and galaxy axes follow the catalogue model. The faster-than-light camera, stellar structure and interactive dust are illustrative. The normal measured-dust sky remains available outside this live mode.",
                "Расстояния и оси галактик — из каталожной модели. Сверхсветовой полёт камеры, структура звёзд и интерактивная пыль иллюстративные. Обычное небо с картой пыли остаётся отдельным режимом.");
            return;
        }
        _journeyStart.Text = mission ? WorkspaceText.Choose("Start New Horizons", "Начать полёт New Horizons")
            : WorkspaceText.Choose("Start Halley journey", "Начать наблюдение кометы");
        _journeySpace.Text = mission ? WorkspaceText.Choose("Solar System overview · this view", "Общий вид системы · этот вид")
            : WorkspaceText.Choose("Compare in space · this view", "Сравнить из космоса · этот вид");
        _journeyDescription.Text = mission ? WorkspaceText.Choose(
            "Ride beside New Horizons from Earth to Jupiter and Pluto. Fifteen minutes, with slow encounter chapters. Install the reconstructed SPICE catalogue and planet centre data first.",
            "Пролетите рядом с New Horizons от Земли к Юпитеру и Плутону. Пятнадцать минут с замедлением у планет. Нужны реконструированный каталог SPICE и данные центров планет.") : WorkspaceText.Choose(
            "Watch the 1986 apparition from a southern site. An original comet catalogue is required. Two minutes cover a calculated visible night interval.",
            "Наблюдайте возвращение 1986 года с южной площадки. Нужен оригинальный каталог кометы. Две минуты охватывают рассчитанный ночной интервал.");
        _journeyNotes.Text = mission ? WorkspaceText.Choose(
            "The installed trajectory supplies positions. Camera pointing is illustrative, not reconstructed spacecraft attitude. Escape stops. Independent cameras and Delta-T are retained; clock synchronization follows the toolbar.",
            "Положения — из установленной траектории. Направление камеры иллюстративное, а не восстановленная ориентация аппарата. Escape останавливает просмотр. Независимые камеры и ΔT сохраняются; синхронизация часов — вверху.") : WorkspaceText.Choose(
            "Positions follow the imported orbit. Tail shape and brightness are illustrative. Clouds are hidden. Escape stops. Independent views are preserved; the toolbar controls clock synchronization.",
            "Положение — по импортированной орбите. Форма и яркость хвоста иллюстративные. Облака скрыты. Escape останавливает просмотр. Независимые виды сохраняются; синхронизация часов — вверху.");
    }

    private JourneyContext? CurrentJourneyContext()
    {
        if (Session is not { } session) return null;
        if (_journeyChoice.Selected > 0)
            return new(session.World, session.ViewIdentity(_active), _loadGeneration, session.DeltaT, _journeyChoice.Selected, new(2006, 1, 20), default, "Space journey",
                _journeyChoice.Selected==6 ? BlackHoleExperience.Featured[_compactObject.Selected] : null);
        if (!DateOnly.TryParseExact(_journeyDate.Text, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date)) return null;
        var observer = session[_active].ObserverCamera;
        if (_journeySite.Selected == 2 && !observer.IsEarth) return null;
        var site = _journeySite.Selected switch { 0 => HalleyExperience.SidingSpring, 1 => HalleyExperience.LaSilla, _ => observer.Site };
        string name = _journeySite.Selected switch { 0 => "Siding Spring", 1 => "La Silla", _ => observer.CivilClock?.Name ?? "Observer" };
        return new(session.World, session.ViewIdentity(_active), _loadGeneration, session.DeltaT, 0, date, site, name);
    }

    private bool ValidJourney() => CanStartSceneWork && _journeyContext is not null &&
        _journeyPlayback is not null && _journeyContext == CurrentJourneyContext();

    private void PauseJourney() { _journeyPlayback?.Pause(); UpdateJourneyControls(); }

    private void InvalidateJourney()
    {
        if (_guidedPlayback == GuidedPlayback.Journey) _guidedPlayback = GuidedPlayback.None;
        _journeyRenderer?.SetJourneyOverview(null); _journeyRenderer?.SetEvolution(null); _journeyRenderer?.SetCompactJourneyTime(null); _journeyRenderer = null;
        _journeySearch.Cancel(); _journeyPlayback?.Pause();
        _journeyPlayback = null; _halleyJourney = null; _missionJourney = null; _galacticJourney = null; _evolutionJourney = null; _nebulaJourney = null; _compactJourney = null; _journeyContext = null; _journeyDistance = "";
        foreach (Node child in _journeyChapters.GetChildren()) { _journeyChapters.RemoveChild(child); child.QueueFree(); }
        _journeySummary.Text = WorkspaceText.Choose("Start again for the selected date and site.", "Начните заново для выбранной даты и площадки.");
        UpdateJourneyControls();
    }

    private async Task StartJourney()
    {
        if (!CanStartSceneWork) return;
        InvalidateJourney();
        if (_journeyChoice.Selected == 0 && _surfaceTextures is null) { _journeySummary.Text = "Install the surface sky textures to watch from Earth."; return; }
        if (CurrentJourneyContext() is not { } context) { _journeySummary.Text = "Enter YYYY-MM-DD and choose an Earth site."; return; }
        using var cancellation = _journeySearch.Begin();
        using var resourceUse = _addonResources.Borrow(context.World.DistantStars);
        _journeySummary.Text = WorkspaceText.Choose("Preparing journey…", "Готовится путешествие…");
        try
        {
            HalleyExperience? halley = null; NewHorizonsExperience? mission = null; LocalGroupExperience? galactic = null;
            if (context.Kind == 0)
                halley = await Task.Run(() => HalleyExperience.Find(context.World, context.Date, context.Site, context.DeltaT, cancellation.Token), cancellation.Token);
            else if (context.Kind == 1)
                mission = await Task.Run(() => NewHorizonsExperience.Create(context.World, cancellation.Token), cancellation.Token);
            else if (context.Kind == 2)
                galactic = new(context.World.StellarOrigin, context.World.DeepSky);
            else if (context.Kind == 3)
                _evolutionJourney = new();
            else if(context.Kind is 4 or 5)
                _nebulaJourney = new(context.World.DeepSky.Find(new(context.Kind == 4 ? "dso/m57" : "dso/m27")) ??
                    throw new OperationUnavailableException("The selected planetary nebula is absent from the catalogue."), context.World.StellarOrigin);
            else
            {
                if(_views[_active].Renderer.CompactTables is null) throw new OperationUnavailableException("The compact-object renderer is unavailable in this build.");
                if(_views[_active].Snapshot is not { } snapshot || !ReferenceEquals(_views[_active].SnapshotWorld,context.World))
                    throw new OperationUnavailableException("The observer snapshot is not ready. Start the tour again after the view updates.");
                _compactJourney=BlackHoleExperience.FromSnapshot(context.World,snapshot,context.Object!.Value);
            }
            if (cancellation.IsCancellationRequested || !CanStartSceneWork || context != CurrentJourneyContext()) return;
            var timeline = halley?.Timeline ?? mission?.Timeline ?? galactic?.Timeline ?? _evolutionJourney?.Timeline ?? _nebulaJourney?.Timeline ?? _compactJourney!.Timeline;
            _journeyContext = context; _halleyJourney = halley; _missionJourney = mission; _galacticJourney = galactic; _journeyPlayback = new(timeline);
            _journeyRenderer = _views[_active].Renderer;
            _journeyProgress.MaxValue = timeline.DurationSeconds;
            _journeySummary.Text = halley is not null ? WorkspaceText.Choose("Halley · ", "Галлея · ") + context.SiteName + "\n" +
                FormattableString.Invariant($"{context.Date:yyyy-MM-dd} · UTC · {halley.PeakAltitudeDegrees:F1}°") : mission is not null ?
                WorkspaceText.Choose("New Horizons · 2006–2015\nImported trajectory · 15 minutes", "New Horizons · 2006–2015\nИмпортированная траектория · 15 минут") :
                galactic is not null ? WorkspaceText.Choose("Milky Way → Andromeda\nIllustrative flight · physical date held", "Млечный Путь → Андромеда\nИллюстративный полёт · дата сохранена") :
                _evolutionJourney is not null ? WorkspaceText.Choose("Solar evolution · ILLUSTRATIVE\nScientific date and camera held", "Эволюция Солнца · ИЛЛЮСТРАЦИЯ\nНаучная дата и камера сохранены") :
                _nebulaJourney is not null ? _nebulaJourney.Model.Source.Name + WorkspaceText.Choose("\nIllustrative volume · physical date held", "\nИллюстративный объём · дата сохранена") :
                _compactJourney!.Hole.Name+WorkspaceText.Choose("\nSupported camera tour · physical date held","\nИллюстративный облёт · дата сохранена");
            foreach (var chapter in timeline.Chapters)
            {
                var button = AddButton(_journeyChapters, JourneyTitle(chapter), () =>
                { if (ValidJourney()) { _journeyPlayback!.Seek(chapter.Seconds); ApplyJourneyPosition(); Refresh(); } });
                button.Name = "JourneyChapter_" + chapter.Id;
            }
            PlayJourney();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error) when (IsLoadError(error))
        {
            if (!cancellation.IsCancellationRequested && CanStartSceneWork && context == CurrentJourneyContext())
                _journeySummary.Text = WorkspaceText.Choose("Journey unavailable: ", "Путешествие недоступно: ") + error.Message;
        }
    }

    private bool ApplyJourneyPosition()
    {
        try
        {
            var session = Session!; var epoch = _journeyPlayback!.Position.Epoch ?? session[_active].Epoch;
            _eclipseWatching = false;
            _views[_active].Renderer.SetJourneyOverview(null);
            if (_evolutionJourney is not null)
            {
                session.SetPlaying(_active, false);
                var frame = _evolutionJourney.At(_journeyPlayback.Seconds);
                _views[_active].Renderer.SetEvolution(frame, (EvolutionView)_evolutionView.Selected, _journeyPlayback.Seconds);
                _journeyDistance = WorkspaceText.Choose("Illustrative future age: +", "Иллюстративный возраст: +") +
                    FormattableString.Invariant($"{frame.FutureGigayears:F2} Gyr");
                _journeyExpectedMode = session[_active].Mode;
            }
            else if(_compactJourney is not null)
            {
                var camera=_compactJourney.CameraAt(_journeyPlayback.Seconds);
                session.OpenJourneyCamera(_active,epoch,camera,55);
                session.SetSkyLayers(_active,session[_active].Sky with {CompactEmission=session[_active].Sky.CompactEmission??CompactEmissionMode.Illustrative,
                    CompactQuality=session[_active].Sky.CompactQuality??CompactRenderQuality.Balanced});
                _views[_active].Renderer.SetCompactJourneyTime(_journeyPlayback.Seconds);
                _journeyDistance=FormattableString.Invariant($"{camera.RangeKilometers/_compactJourney.Hole.SchwarzschildRadiusKilometers:F1} r_s · r_s = {_compactJourney.Hole.SchwarzschildRadiusKilometers:N0} km\n")+
                    WorkspaceText.Choose("Catalogue mass: ","Масса по каталогу: ")+FormattableString.Invariant($"{_compactJourney.Hole.MassSolar:G4} M☉");
                _journeyExpectedMode=CameraMode.Solar;
            }
            else if (_nebulaJourney is not null)
            {
                var camera = _nebulaJourney.CameraAt(_journeyPlayback.Seconds);
                session.OpenJourneyCamera(_active, epoch, camera, 65);
                _journeyDistance = WorkspaceText.Choose("From the nebula centre: ", "От центра туманности: ") +
                    FormattableString.Invariant($"{camera.Placement!.Value.OffsetKilometers.Length / StellarEntry.KilometersPerLightYear:F2} ly");
                _journeyExpectedMode = CameraMode.Solar;
            }
            else if (_galacticJourney is not null)
            {
                var view = _galacticJourney.ViewAt(_journeyPlayback.Seconds);
                session.OpenJourneyCamera(_active, epoch, view.Camera, view.FieldOfViewDegrees);
                session.SelectObject(_active, _journeyPlayback.Seconds >= 185 ? new ObjectId("dso/m31") : SolarSystemSample.SunId);
                _journeyDistance = WorkspaceText.Choose("From the Sun: ", "От Солнца: ") + FormattableString.Invariant($"{view.SolarDistanceLightYears:N1} ly\n") +
                    WorkspaceText.Choose("To Andromeda: ", "До Андромеды: ") + FormattableString.Invariant($"{view.AndromedaDistanceLightYears:N0} ly");
                _journeyExpectedMode = CameraMode.Solar;
            }
            else if (_missionJourney is not null)
            {
                var view = _missionJourney.ViewAt(session.World, _journeyPlayback.Seconds);
                session.OpenJourneyCamera(_active, epoch, view.Camera, view.FieldOfViewDegrees);
                _journeyDistance = (view.LookingAt == NewHorizonsExperience.Jupiter ? WorkspaceText.Choose("Jupiter", "Юпитер") :
                    view.LookingAt == SolarSystemSample.EarthId ? WorkspaceText.Choose("Earth", "Земля") : WorkspaceText.Choose("Pluto", "Плутон")) +
                    FormattableString.Invariant($" · {view.DistanceKilometers:N0} km");
                if (view.Turning) _journeyDistance = WorkspaceText.Choose("Turning towards ", "Поворот к цели · ") + _journeyDistance;
                _journeyExpectedMode = CameraMode.Solar;
            }
            else
            {
                var camera = _halleyJourney!.CameraAt(session.World, epoch, _journeyContext!.SiteName);
                session.SetPlaying(_active, false); session.Seek(_active, epoch);
                session.SetEarthObserver(_active, camera);
                session.SetMode(_active, CameraMode.Surface); session.SetFieldOfView(_active, 25);
                session.SelectObject(_active, _halleyJourney.Comet);
                _journeyExpectedMode = CameraMode.Surface;
            }
            if (_evolutionJourney is null)
                session.SetSkyLayers(_active, session[_active].Sky with { Stars = true, DeepSky = true, LiveGalaxies = _galacticJourney is not null || _nebulaJourney is not null, HideCometTails = false, HideClouds = true });
            ClearCameraInertia(_views[_active]);
            _journeyExpectedEpoch = session[_active].Epoch;
            _journeyExpectedNavigation = session[_active].Navigation;
            _journeyExpectedSelection = session[_active].Selection;
            _journeyExpectedSurface = session[_active].ObserverCamera;
            _guidedPlayback = GuidedPlayback.Journey;
            return true;
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _journeyPlayback?.Pause(); _journeyContext = null;
            _journeySummary.Text = WorkspaceText.Choose("Journey stopped: ", "Путешествие остановлено: ") + error.Message;
            UpdateJourneyControls(); return false;
        }
    }

    private void PlayJourney()
    {
        if (!ValidJourney()) return;
        _eclipseWatching = false;
        _journeyPlayback!.Play(); ApplyJourneyPosition(); Refresh();
    }

    private bool AdvanceJourney(double delta)
    {
        if (_journeyPlayback?.Playing != true) return false;
        if (!ValidJourney() || Session![_active].Playing || !AtJourneyPose(Session[_active]))
        { _journeyPlayback.Pause(); if (_evolutionJourney is not null) _journeyRenderer?.SetEvolution(null); return true; }
        if (!_journeyPlayback.Advance(delta)) return false;
        ApplyJourneyPosition(); return true;
    }

    private void CompareJourneyInSpace()
    {
        if (!ValidJourney()) return;
        PauseJourney();
        if (_evolutionJourney is not null) { InvalidateJourney(); Refresh(); return; }
        if (_nebulaJourney is not null) { _journeyPlayback!.Seek(0); ApplyJourneyPosition(); Refresh(); return; }
        if (_compactJourney is not null) { _journeyPlayback!.Seek(0); ApplyJourneyPosition(); Refresh(); return; }
        var session = Session!;
        if (_galacticJourney is not null)
        { _journeyPlayback!.Seek(185); ApplyJourneyPosition(); Refresh(); return; }
        if (_missionJourney is not null)
        {
            var sun = session.World.Ephemeris.Sample(session[_active].Epoch).Sun.PositionKilometers;
            double radius = _missionJourney.OverviewPaths.SelectMany(path => path.PointsKilometers).Max(point => (point - sun).Length);
            var size = _views[_active].Renderer.GetViewport().GetVisibleRect().Size;
            double halfField = Math.Atan(Math.Tan(55 * Math.PI / 360) * Math.Min(1, size.X / Math.Max(1, size.Y)));
            double range = radius / Math.Sin(halfField) * 1.12;
            session.OpenMissionViewpoint(_active, new("Mission overview", SolarSystemSample.SunId, null, range, 15, 55, false));
            session.SelectObject(_active, _missionJourney.Spacecraft);
            session.SetSkyLayers(_active, session[_active].Sky with { Labels = true, HideOrbits = false });
            _views[_active].Renderer.SetJourneyOverview(_missionJourney.OverviewPaths);
            session.SetFieldOfView(_active, 55); Refresh(); return;
        }
        if (!session.OpenMissionViewpoint(_active, new("Halley tails", _halleyJourney!.Comet, SolarSystemSample.SunId, 20_000_000, 110, 30, false)))
        { _journeySummary.Text = "The comet's spatial state is unavailable."; return; }
        session.ToggleTracking(_active);
        session.SetFieldOfView(_active, 45); Refresh();
    }

    private void UpdateJourneyControls()
    {
        if (_journeyPlay is null || !CanStartSceneWork) return;
        bool valid = ValidJourney();
        if (valid && _evolutionJourney is not null &&
            (Session![_active].Epoch != _journeyExpectedEpoch || Session[_active].Mode != _journeyExpectedMode ||
             Session[_active].Navigation != _journeyExpectedNavigation || Session[_active].Selection != _journeyExpectedSelection))
            _journeyRenderer?.SetEvolution(null);
        if (!valid)
        {
            _journeyPlayback?.Pause();
            if (_journeyContext is { } context && (context.World != Session!.World || context.DeltaT != Session.DeltaT || context.Generation != _loadGeneration ||
                    !Enumerable.Range(0, Session.ViewCount).Any(i => Session.ViewIdentity(i) == context.View)))
            { _journeyRenderer?.SetJourneyOverview(null); _journeyRenderer?.SetEvolution(null); _journeyRenderer?.SetCompactJourneyTime(null); _journeyRenderer = null; }
        }
        _journeyPlay.Disabled = !valid || _journeyPlayback!.Playing;
        _journeyPause.Disabled = _journeyPlayback?.Playing != true;
        _journeySpace.Disabled = !valid; _journeyProgress.Editable = valid;
        _journeyQuality.Select(Session![_active].Sky.GalaxyQuality switch { GalacticVolumeQuality.Fast => 0, GalacticVolumeQuality.Detailed => 2, _ => 1 });
        UpdateCompactJourneyControls();
        _journeyProgress.SetValueNoSignal(_journeyPlayback?.Seconds ?? 0);
        foreach (var button in _journeyChapters.GetChildren().OfType<Button>()) button.Disabled = !valid;
        _journeyCaption.Text = valid ? JourneyTitle(_journeyPlayback!.Position.Chapter) + "\n" + JourneyCaption(_journeyPlayback.Position.Chapter) + "\n" +
            (_journeyDistance.Length > 0 ? _journeyDistance + "\n" : "") + CivilTimeLabel(Session![_active].Epoch, Session.DeltaT) : "";
        if (valid && Session![_active].Epoch != _journeyExpectedEpoch)
            _journeyCaption.Text = WorkspaceText.Choose("View time changed. Choose a chapter or play to return to the journey.",
                "Время вида изменилось. Выберите главу или продолжите просмотр, чтобы вернуться к путешествию.");
    }

    private static string JourneyTitle(JourneyChapter chapter) => WorkspaceText.Choose(chapter.Title, chapter.Id switch
    {
        "dark-sky" => "Комета в южном небе", "tracking" => "Слежение за кометой",
        "best-view" => "Лучший вид этой ночью", "departure" => "Меняющееся небо",
        "nh-departure" => "Покидая Землю", "nh-cruise" => "Через внутреннюю систему",
        "nh-jupiter-approach" => "Приближение к Юпитеру", "nh-jupiter" => "Гравитационный манёвр у Юпитера",
        "nh-jupiter-departure" => "Юпитер остаётся позади", "nh-outer-cruise" => "Восемь лет к Плутону",
        "nh-pluto-approach" => "Приближение к Плутону", "nh-pluto-inbound" => "Последние часы",
        "nh-pluto" => "Пролёт Плутона", "nh-pluto-outbound" => "За Плутоном", "nh-end" => "В пояс Койпера",
        "lg-solar" => "Окрестности Солнца", "lg-stars" => "Ближайшие звёзды", "lg-disk" => "Внутри Млечного Пути",
        "lg-outside" => "За пределами Млечного Пути", "lg-halo" => "Галактическое гало", "lg-group" => "Местная группа",
        "lg-andromeda" => "Приближение к Андромеде", "lg-arrival" => "В диске Андромеды", _ => chapter.Title
    });

    private static string JourneyCaption(JourneyChapter chapter) => WorkspaceText.Choose(chapter.Caption, chapter.Id switch
    {
        "dark-sky" => "Ясное небо возвращения 1986 года. Положение ядра определяется импортированной орбитой; форма и яркость хвоста иллюстративные.",
        "tracking" => "Земля вращается под кометой. Слежение удерживает ядро в центре, а окружающие звёзды перемещаются.",
        "best-view" => "Пылевой и ионный хвосты направлены от Солнца. Они не просто тянутся позади кометы вдоль её орбиты.",
        "departure" => "Поставьте просмотр на паузу, переместите ползунок времени или сравните вид из космоса. Escape останавливает просмотр, сохраняя другую камеру.",
        "nh-departure" => "Камера рядом с аппаратом после старта. Положение — из установленной траектории. Направление камеры иллюстративное, а не восстановленная ориентация аппарата.",
        "nh-cruise" => "До Юпитера проходит больше года. Секунды просмотра и физическое время UTC — разные часы.",
        "nh-jupiter-approach" => "Просмотр замедляется перед гравитационным манёвром. Настоящий пролёт проходит более чем в двух миллионах километров от Юпитера.",
        "nh-jupiter" => "28 февраля 2007 года: Юпитер изгибает траекторию и увеличивает скорость удаления аппарата от Солнца. Размер планеты физический.",
        "nh-jupiter-departure" => "Посмотрите назад на удаляющийся Юпитер. Аппарат следует реконструированной траектории.",
        "nh-outer-cruise" => "Долгий перелёт сжат во времени. Это настоящая траектория, а не прямая линия между планетами.",
        "nh-pluto-approach" => "Камера поворачивается к Плутону, просмотр замедляется. Отдельные данные центра Плутона позволяют не спутать его с барицентром системы.",
        "nh-pluto-inbound" => "Плутон превращается из далёкой точки в целый мир. Поле зрения меняется, сохраняя физический размер планеты.",
        "nh-pluto" => "14 июля 2015 года: около 12 500 километров над поверхностью Плутона. Поставьте на паузу или перемотайте назад.",
        "nh-pluto-outbound" => "Вид назад с удаляющегося аппарата. Направление камеры иллюстративное, траектория — из данных.",
        "nh-end" => "Первый пролёт Плутона завершён. Остановитесь здесь, начните заново или сравните общий вид Солнечной системы.",
        "lg-solar" => "Начните иллюстративный полёт из Солнечной системы. Физические часы остановлены; расстояния следуют установленной системе пространственных координат.",
        "lg-stars" => "На расстоянии нескольких световых лет звёздное поле меняется из-за параллакса. Камера летит быстрее света: это не моделирование космического аппарата.",
        "lg-disk" => "Сотни парсеков открывают новый вид на диск и пылевые полосы. Крупномасштабная структура звёзд и пыли иллюстративная.",
        "lg-outside" => "Посмотрите назад на диск, спиральную структуру и центральную перемычку Галактики. Ближайшие звёзды остались позади.",
        "lg-halo" => "Млечный Путь целиком помещается в поле зрения. Соседние облака и далёкие галактики сохраняют каталожный масштаб.",
        "lg-group" => "Широкая дуга полёта позволяет увидеть Млечный Путь и Андромеду вместе. Их разделяют миллионы световых лет. Это полёт камеры, а не космологическая эволюция.",
        "lg-andromeda" => "Подлёт к тому же трёхмерному объёму Андромеды, что используется каталогом неба. Наклонный диск, яркое ядро и пылевое кольцо приобретают глубину при смене ракурса.",
        "lg-arrival" => "Камера внутри внешнего объёма галактики, рядом со звёздным диском. Поставьте на паузу, осмотритесь или вернитесь к предыдущей главе. Дата симуляции не изменилась.",
        _ => chapter.Caption
    });
}
