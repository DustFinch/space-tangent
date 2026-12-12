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
    private sealed record JourneyContext(SimulationWorld World, int View, int Generation, DeltaTModel DeltaT,
        DateOnly Date, EarthSite Site, string SiteName);
    private readonly ObserverCalculationSlot _journeySearch = new();
    private JourneyContext? _journeyContext;
    private HalleyExperience? _halleyJourney;
    private JourneyPlayback? _journeyPlayback;
    private JulianInstant _journeyExpectedEpoch;
    private LineEdit _journeyDate = null!;
    private OptionButton _journeySite = null!;
    private Label _journeySummary = null!, _journeyCaption = null!;
    private VBoxContainer _journeyChapters = null!;
    private HSlider _journeyProgress = null!;
    private Button _journeyPlay = null!, _journeyPause = null!, _journeySpace = null!;

    private void BuildJourneyControls()
    {
        var page = _workspace.AddPage("Journeys", WorkspaceText.Choose("Journeys", "Путешествия"), "Bookmarks");
        page.AddChild(SimulatorTheme.Section(WorkspaceText.Choose("Halley from Earth", "Комета Галлея с Земли")));
        page.AddChild(SimulatorTheme.Detail(WorkspaceText.Choose(
            "Watch the 1986 apparition from a southern observing site. The original comet catalogue is required. A two-minute presentation follows a visible night interval.",
            "Наблюдайте возвращение 1986 года с южной площадки. Нужен оригинальный каталог кометы. Двухминутный просмотр охватывает видимый ночной интервал.")));
        _journeyDate = new() { Name = "JourneyDate", Text = "1986-04-08", PlaceholderText = "YYYY-MM-DD" };
        _journeyDate.TextChanged += _ => InvalidateJourney(); page.AddChild(_journeyDate);
        _journeySite = new() { Name = "JourneySite" };
        _journeySite.AddItem("Siding Spring"); _journeySite.AddItem("La Silla");
        _journeySite.AddItem(WorkspaceText.Choose("This view's Earth site", "Земная площадка этого вида"));
        _journeySite.ItemSelected += _ => InvalidateJourney(); page.AddChild(_journeySite);
        AddButton(page, WorkspaceText.Choose("Start Halley journey", "Начать наблюдение кометы"), () => _ = StartHalleyJourney()).Name = "StartHalleyJourney";
        _journeySummary = SimulatorTheme.Detail(WorkspaceText.Choose("Choose a date and site, then start.", "Выберите дату и площадку и начните просмотр."));
        _journeySummary.Name = "JourneySummary"; page.AddChild(_journeySummary);
        var transport = new HBoxContainer(); page.AddChild(transport);
        _journeyPlay = AddButton(transport, WorkspaceText.Choose("Play", "Смотреть"), PlayJourney); _journeyPlay.Name = "PlayJourney";
        _journeyPause = AddButton(transport, WorkspaceText.Choose("Pause", "Пауза"), PauseJourney); _journeyPause.Name = "PauseJourney";
        AddButton(transport, WorkspaceText.Choose("Restart", "Сначала"), () => { if (ValidJourney()) { _journeyPlayback!.Seek(0); PlayJourney(); } }).Name = "RestartJourney";
        AddButton(transport, WorkspaceText.Choose("Stop", "Стоп"), PauseJourney).Name = "StopJourney";
        _journeyProgress = new() { Name = "JourneyProgress", MinValue = 0, MaxValue = HalleyExperience.DurationSeconds, Step = .01 };
        _journeyProgress.ValueChanged += seconds => { if (ValidJourney()) { _journeyPlayback!.Seek(seconds); ApplyJourneyPosition(); Refresh(); } };
        page.AddChild(_journeyProgress);
        _journeyCaption = SimulatorTheme.Detail(""); _journeyCaption.Name = "JourneyCaption"; page.AddChild(_journeyCaption);
        _journeyChapters = new() { Name = "JourneyChapters" }; page.AddChild(_journeyChapters);
        _journeySpace = AddButton(page, WorkspaceText.Choose("Compare in space · this view", "Сравнить из космоса · этот вид"), CompareHalleyInSpace);
        _journeySpace.Name = "JourneySpace";
        page.AddChild(SimulatorTheme.Detail(WorkspaceText.Choose(
            "Positions follow the imported orbit. Tail shape and brightness are illustrative. Clouds are hidden for a clear view. Escape stops playback. Independent views are preserved; the toolbar controls clock synchronization.",
            "Положение — по импортированной орбите. Форма и яркость хвоста иллюстративные. Облака скрыты для ясного вида. Escape останавливает просмотр. Независимые виды сохраняются; синхронизация часов — вверху.")));
        UpdateJourneyControls();
    }

    private JourneyContext? CurrentJourneyContext()
    {
        if (Session is not { } session || !DateOnly.TryParseExact(_journeyDate.Text, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date)) return null;
        var observer = session[_active].ObserverCamera;
        if (_journeySite.Selected == 2 && !observer.IsEarth) return null;
        var site = _journeySite.Selected switch { 0 => HalleyExperience.SidingSpring, 1 => HalleyExperience.LaSilla, _ => observer.Site };
        string name = _journeySite.Selected switch { 0 => "Siding Spring", 1 => "La Silla", _ => observer.CivilClock?.Name ?? "Observer" };
        return new(session.World, session.ViewIdentity(_active), _loadGeneration, session.DeltaT, date, site, name);
    }

    private bool ValidJourney() => CanStartSceneWork && _journeyContext is not null &&
        _journeyPlayback is not null && _journeyContext == CurrentJourneyContext();

    private void PauseJourney() { _journeyPlayback?.Pause(); UpdateJourneyControls(); }

    private void InvalidateJourney()
    {
        _journeySearch.Cancel(); _journeyPlayback?.Pause();
        _journeyPlayback = null; _halleyJourney = null; _journeyContext = null;
        foreach (Node child in _journeyChapters.GetChildren()) { _journeyChapters.RemoveChild(child); child.QueueFree(); }
        _journeySummary.Text = WorkspaceText.Choose("Start again for the selected date and site.", "Начните заново для выбранной даты и площадки.");
        UpdateJourneyControls();
    }

    private async Task StartHalleyJourney()
    {
        if (!CanStartSceneWork) return;
        InvalidateJourney();
        if (_surfaceTextures is null) { _journeySummary.Text = "Install the surface sky textures to watch from Earth."; return; }
        if (CurrentJourneyContext() is not { } context) { _journeySummary.Text = "Enter YYYY-MM-DD and choose an Earth site."; return; }
        using var cancellation = _journeySearch.Begin();
        using var resourceUse = _addonResources.Borrow(context.World.DistantStars);
        _journeySummary.Text = WorkspaceText.Choose("Finding a dark-sky interval…", "Выбирается ночной интервал…");
        try
        {
            var story = await Task.Run(() => HalleyExperience.Find(context.World, context.Date, context.Site, context.DeltaT, cancellation.Token), cancellation.Token);
            if (cancellation.IsCancellationRequested || !CanStartSceneWork || context != CurrentJourneyContext()) return;
            _journeyContext = context; _halleyJourney = story; _journeyPlayback = new(story.Timeline);
            _journeySummary.Text = WorkspaceText.Choose("Halley · ", "Галлея · ") + context.SiteName + "\n" +
                FormattableString.Invariant($"{context.Date:yyyy-MM-dd} · UTC · {story.PeakAltitudeDegrees:F1}°");
            foreach (var chapter in story.Timeline.Chapters)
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

    private void ApplyJourneyPosition()
    {
        var session = Session!; var epoch = _journeyPlayback!.Position.Epoch!.Value;
        session.SetPlaying(_active, false); session.Seek(_active, epoch);
        session.SetEarthObserver(_active, _halleyJourney!.CameraAt(session.World, epoch, _journeyContext!.SiteName));
        session.SetMode(_active, CameraMode.Surface); session.SetFieldOfView(_active, 25);
        session.SelectObject(_active, _halleyJourney.Comet);
        session.SetSkyLayers(_active, session[_active].Sky with { Stars = true, DeepSky = true, HideCometTails = false, HideClouds = true });
        ClearCameraInertia(_views[_active]);
        _journeyExpectedEpoch = session[_active].Epoch;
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
        if (!ValidJourney() || Session![_active].Playing || Session[_active].Epoch != _journeyExpectedEpoch || Session[_active].Mode != CameraMode.Surface)
        { _journeyPlayback.Pause(); return true; }
        if (!_journeyPlayback.Advance(delta)) return false;
        ApplyJourneyPosition(); return true;
    }

    private void CompareHalleyInSpace()
    {
        if (!ValidJourney()) return;
        PauseJourney();
        var session = Session!;
        if (!session.OpenMissionViewpoint(_active, new("Halley tails", _halleyJourney!.Comet, SolarSystemSample.SunId, 20_000_000, 110, 30, false)))
        { _journeySummary.Text = "The comet's spatial state is unavailable."; return; }
        session.ToggleTracking(_active);
        session.SetFieldOfView(_active, 45); Refresh();
    }

    private void UpdateJourneyControls()
    {
        if (_journeyPlay is null || !CanStartSceneWork) return;
        bool valid = ValidJourney();
        if (!valid) _journeyPlayback?.Pause();
        _journeyPlay.Disabled = !valid || _journeyPlayback!.Playing;
        _journeyPause.Disabled = _journeyPlayback?.Playing != true;
        _journeySpace.Disabled = !valid; _journeyProgress.Editable = valid;
        _journeyProgress.SetValueNoSignal(_journeyPlayback?.Seconds ?? 0);
        foreach (var button in _journeyChapters.GetChildren().OfType<Button>()) button.Disabled = !valid;
        _journeyCaption.Text = valid ? JourneyTitle(_journeyPlayback!.Position.Chapter) + "\n" + JourneyCaption(_journeyPlayback.Position.Chapter) + "\n" +
            CivilTimeLabel(Session![_active].Epoch, Session.DeltaT) : "";
    }

    private static string JourneyTitle(JourneyChapter chapter) => WorkspaceText.Choose(chapter.Title, chapter.Id switch
    {
        "dark-sky" => "Комета в южном небе", "tracking" => "Слежение за кометой",
        "best-view" => "Лучший вид этой ночью", "departure" => "Меняющееся небо", _ => chapter.Title
    });

    private static string JourneyCaption(JourneyChapter chapter) => WorkspaceText.Choose(chapter.Caption, chapter.Id switch
    {
        "dark-sky" => "Ясное небо возвращения 1986 года. Положение ядра определяется импортированной орбитой; форма и яркость хвоста иллюстративные.",
        "tracking" => "Земля вращается под кометой. Слежение удерживает ядро в центре, а окружающие звёзды перемещаются.",
        "best-view" => "Пылевой и ионный хвосты направлены от Солнца. Они не просто тянутся позади кометы вдоль её орбиты.",
        "departure" => "Поставьте просмотр на паузу, переместите ползунок времени или сравните вид из космоса. Escape останавливает просмотр, сохраняя другую камеру.",
        _ => chapter.Caption
    });
}
