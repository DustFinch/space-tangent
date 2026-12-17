// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private readonly record struct EclipseContext(SimulationWorld World, int View, EarthSite Site,
        DateOnly Date, string Name, DeltaTModel DeltaT, int Generation);
    private readonly ObserverCalculationSlot _eclipseSearch = new();
    private (EclipseContext Context, SolarEclipseExperience Story)? _eclipseResult;
    private LineEdit _eclipseDate = null!;
    private OptionButton _eclipseSite = null!;
    private Label _eclipseSummary = null!, _eclipsePhase = null!;
    private VBoxContainer _eclipseContacts = null!;
    private Button _eclipsePlay = null!, _eclipsePause = null!;
    private HSlider _eclipseProgress = null!;
    private bool _eclipseWatching;
    private EarthObserverCamera? _eclipseExpectedSurface;

    private bool AtEclipsePose(ObserverView view) =>
        view.Epoch == _eclipseExpectedEpoch && view.Mode == CameraMode.Surface &&
        view.Navigation is null && view.Selection == SolarSystemSample.SunId &&
        view.ObserverCamera == _eclipseExpectedSurface;
    private double _eclipseSeconds;
    private JulianInstant _eclipseExpectedEpoch;

    private void BuildEclipseControls()
    {
        var page = _workspace.AddPage("Eclipses", WorkspaceText.Choose("Eclipses", "Затмения"), "Location");
        page.AddChild(SimulatorTheme.Section(WorkspaceText.Choose("A solar eclipse from the ground", "Солнечное затмение с Земли")));
        page.AddChild(SimulatorTheme.Detail(WorkspaceText.Choose(
            "Try 8 April 2024 in Dallas. Watch the Moon cross the Sun, then slow down for totality. All contact times below are UTC.",
            "Начните с 8 апреля 2024 года в Далласе. Луна закрывает Солнце, а полная фаза показана медленнее. Времена контактов ниже — UTC.")));
        _eclipseDate = new() { Name = "EclipseDate", Text = "2024-04-08", PlaceholderText = WorkspaceText.Choose("YYYY-MM-DD", "ГГГГ-ММ-ДД") };
        _eclipseDate.TextChanged += _ => InvalidateEclipse();
        page.AddChild(_eclipseDate);
        _eclipseSite = new() { Name = "EclipseSite" };
        _eclipseSite.AddItem(WorkspaceText.Choose("Dallas", "Даллас"));
        _eclipseSite.AddItem(WorkspaceText.Choose("New York", "Нью-Йорк"));
        _eclipseSite.AddItem(WorkspaceText.Choose("This view's Earth site", "Земная площадка этого вида"));
        _eclipseSite.ItemSelected += _ => InvalidateEclipse();
        page.AddChild(_eclipseSite);
        AddButton(page, WorkspaceText.Choose("Find eclipse", "Найти затмение"), () => _ = FindEclipse()).Name = "FindEclipse";
        _eclipseSummary = SimulatorTheme.Detail(WorkspaceText.Choose("Choose a date and observing place.", "Выберите дату и место наблюдения."));
        _eclipseSummary.Name = "EclipseSummary";
        page.AddChild(_eclipseSummary);
        var transport = new HBoxContainer(); page.AddChild(transport);
        _eclipsePlay = AddButton(transport, WorkspaceText.Choose("Watch · 2 min", "Смотреть · 2 мин"), PlayEclipse);
        _eclipsePlay.Name = "PlayEclipse";
        _eclipsePause = AddButton(transport, WorkspaceText.Choose("Pause", "Пауза"), () => { _eclipseWatching = false; UpdateEclipseControls(); });
        _eclipsePause.Name = "PauseEclipse";
        _eclipseProgress = new() { Name = "EclipseProgress", MinValue = 0, MaxValue = SolarEclipseExperience.DurationSeconds, Step = .01 };
        _eclipseProgress.ValueChanged += seconds => { if (ValidEclipse()) OpenEclipseAt(seconds); };
        page.AddChild(_eclipseProgress);
        _eclipsePhase = SimulatorTheme.Detail(""); _eclipsePhase.Name = "EclipsePhase"; page.AddChild(_eclipsePhase);
        _eclipseContacts = new() { Name = "EclipseContacts" }; page.AddChild(_eclipseContacts);
        page.AddChild(SimulatorTheme.Detail(WorkspaceText.Choose(
            "A clear-sky close-up uses physical Sun/Moon sizes. The corona is illustrative. Clock synchronization follows the toolbar switch.",
            "Крупный план в ясном небе: размеры Солнца и Луны физические. Корона — иллюстрация. Синхронизация часов следует переключателю вверху.")));
        UpdateEclipseControls();
    }

    private EclipseContext? CurrentEclipseContext()
    {
        if (Session is not { } session || !DateOnly.TryParseExact(_eclipseDate.Text, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return null;
        var camera = session[_active].ObserverCamera;
        if (_eclipseSite.Selected == 2 && !camera.IsEarth) return null;
        var site = _eclipseSite.Selected switch { 0 => SolarEclipseExperience.Dallas, 1 => SolarEclipseExperience.NewYork, _ => camera.Site };
        string name = _eclipseSite.Selected switch { 0 => WorkspaceText.Choose("Dallas", "Даллас"), 1 => WorkspaceText.Choose("New York", "Нью-Йорк"), _ => camera.CivilClock?.Name ?? WorkspaceText.Choose("Observer",
            "Наблюдатель") };
        return new(session.World, session.ViewIdentity(_active), site, date, name, session.DeltaT, _loadGeneration);
    }

    private bool ValidEclipse() => CanStartSceneWork && _eclipseResult is { } result && result.Context == CurrentEclipseContext();

    private void InvalidateEclipse()
    {
        if (!CanStartSceneWork) return;
        _eclipseSearch.Cancel(); _eclipseWatching = false; _eclipseResult = null;
        if (_guidedPlayback == GuidedPlayback.Eclipse)
        {
            Session?.ClearGuidedSky();
            _guidedPlayback = GuidedPlayback.None;
            _refreshPending = true;
        }
        foreach (Node child in _eclipseContacts.GetChildren()) { _eclipseContacts.RemoveChild(child); child.QueueFree(); }
        _eclipseSummary.Text = WorkspaceText.Choose("Calculate for the selected date and site.", "Выполните расчёт для выбранной даты и площадки.");
        UpdateEclipseControls();
    }

    private async Task FindEclipse()
    {
        if (!CanStartSceneWork) return;
        InvalidateEclipse();
        if (CurrentEclipseContext() is not { } context)
        {
            _eclipseSummary.Text = WorkspaceText.Choose("Enter YYYY-MM-DD and choose an Earth site.", "Введите дату ГГГГ-ММ-ДД и выберите земную площадку.");
            return;
        }
        using var cancellation = _eclipseSearch.Begin();
        using var resourceUse = _addonResources.Borrow(context.World.DistantStars);
        _eclipseSummary.Text = WorkspaceText.Choose("Calculating eclipse contacts…", "Рассчитываются контакты затмения…");
        try
        {
            var story = await Task.Run(() => SolarEclipseExperience.Find(context.World.Ephemeris, context.Date,
                context.Site, context.DeltaT, cancellation.Token), cancellation.Token);
            if (cancellation.IsCancellationRequested || !CanStartSceneWork) return;
            if (context != CurrentEclipseContext())
            {
                _eclipseSummary.Text = WorkspaceText.Choose("View or observing conditions changed. Recalculate.", "Вид или условия наблюдения изменились. Повторите расчёт.");
                return;
            }
            if (story is null)
            {
                _eclipseSummary.Text = WorkspaceText.Choose("No visible solar eclipse here on this UTC date.", "В эту дату UTC с данной площадки солнечное затмение не видно.");
                return;
            }
            _eclipseResult = (context, story);
            _eclipseSeconds = 0;
            string kind = story.Eclipse.Class switch
            {
                EclipseClass.Total => WorkspaceText.Choose("Total solar eclipse", "Полное солнечное затмение"),
                EclipseClass.Annular => WorkspaceText.Choose("Annular solar eclipse", "Кольцеобразное солнечное затмение"),
                _ => WorkspaceText.Choose("Partial solar eclipse", "Частное солнечное затмение")
            };
            _calculatedSummary = kind + " · " + (_eclipseSite.Selected < 2 ? _eclipseSite.GetItemText(_eclipseSite.Selected) : context.Name) + "\n" + WorkspaceText.Choose("Maximum covered: ", "Максимальное покрытие: ") +
                FormattableString.Invariant($"{story.Eclipse.Obscuration * 100:F1}%");
            foreach (var moment in story.Moments)
            {
                var button = AddButton(_eclipseContacts, EclipseMomentTitle(moment.Kind, story.Eclipse.Class) + "\n" + CivilTimeLabel(moment.Epoch, context.DeltaT), () =>
                { if (ValidEclipse()) OpenEclipseAt(story.SecondsAt(moment.Epoch)); });
                button.Name = "Eclipse" + moment.Kind;
            }
            UpdateEclipseControls();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error) when (IsLoadError(error))
        {
            if (CanStartSceneWork && context == CurrentEclipseContext())
                _eclipseSummary.Text = WorkspaceText.Choose("Could not calculate eclipse: ", "Не удалось рассчитать затмение: ") + WorkspaceText.JourneyError(error.Message);
        }
    }

    private static string EclipseMomentTitle(EclipseMomentKind kind, EclipseClass eclipse) => kind switch
    {
        EclipseMomentKind.FirstContact => WorkspaceText.Choose("First contact", "Начало затмения"),
        EclipseMomentKind.CentralBegin => eclipse == EclipseClass.Total
            ? WorkspaceText.Choose("Totality begins", "Начало полной фазы")
            : WorkspaceText.Choose("Annularity begins", "Начало кольцеобразной фазы"),
        EclipseMomentKind.Maximum => WorkspaceText.Choose("Maximum", "Максимум"),
        EclipseMomentKind.CentralEnd => eclipse == EclipseClass.Total
            ? WorkspaceText.Choose("Totality ends", "Конец полной фазы")
            : WorkspaceText.Choose("Annularity ends", "Конец кольцеобразной фазы"),
        _ => WorkspaceText.Choose("Last contact", "Конец затмения")
    };

    private void OpenEclipseAt(double seconds)
    {
        _eclipseWatching = false;
        if (!ValidEclipse() || _surfaceTextures is null) return;
        _eclipseSeconds = seconds;
        ApplyEclipseEpoch(_eclipseResult!.Value.Story.EpochAt(seconds));
        Refresh();
    }

    private void ApplyEclipseEpoch(JulianInstant epoch)
    {
        var (context, story) = _eclipseResult!.Value;
        _journeyPlayback?.Pause();
        var session = Session!;
        var clock = session[_active].ObserverCamera.CivilClock;
        session.SetPlaying(_active, false);
        session.Seek(_active, epoch);
        var camera = story.SunCamera(session.World.Ephemeris, epoch, context.Name);
        if (_eclipseSite.Selected == 2) camera = camera with { CivilClock = clock };
        session.SetEarthObserver(_active, camera);
        session.SetMode(_active, CameraMode.Surface);
        session.SetFieldOfView(_active, 2);
        session.SelectObject(_active, SolarSystemSample.SunId);
        session.ShowGuidedSky(_active, GuidedSky.Eclipse);
        ClearCameraInertia(_views[_active]);
        _eclipseExpectedEpoch = session[_active].Epoch;
        _eclipseExpectedSurface = session[_active].ObserverCamera;
        _guidedPlayback = GuidedPlayback.Eclipse;
        UpdateEclipseComparison();
    }

    private void PlayEclipse()
    {
        if (!ValidEclipse() || _surfaceTextures is null) return;
        if (_eclipseSeconds >= SolarEclipseExperience.DurationSeconds) _eclipseSeconds = 0;
        ApplyEclipseEpoch(_eclipseResult!.Value.Story.EpochAt(_eclipseSeconds));
        _eclipseWatching = true;
        Refresh();
    }

    private bool AdvanceEclipse(double delta)
    {
        if (!_eclipseWatching) return false;
        if (!ValidEclipse() || Session![_active].Playing || !AtEclipsePose(Session[_active]))
        { _eclipseWatching = false; return true; }
        _eclipseSeconds = Math.Min(SolarEclipseExperience.DurationSeconds, _eclipseSeconds + Math.Max(0, delta));
        ApplyEclipseEpoch(_eclipseResult!.Value.Story.EpochAt(_eclipseSeconds));
        if (_eclipseSeconds >= SolarEclipseExperience.DurationSeconds) _eclipseWatching = false;
        return true;
    }

    private readonly record struct EclipseControls(SolarEclipseExperience? Story, bool Valid, bool Watching, bool Surface);
    private EclipseControls? _lastEclipseControls;
    private JulianInstant? _shownEclipseEpoch;
    private string _calculatedSummary = "";

    private void UpdateEclipseControls()
    {
        if (_eclipsePlay is null || !CanStartSceneWork) return;
        bool valid = ValidEclipse();
        if (!valid) _eclipseWatching = false;
        _eclipseProgress.SetValueNoSignal(_eclipseSeconds);
        var controls = new EclipseControls(_eclipseResult?.Story, valid, _eclipseWatching, _surfaceTextures is not null);
        if (_lastEclipseControls != controls)
        {
            _lastEclipseControls = controls;
            _shownEclipseEpoch = null;
            _eclipsePlay.Disabled = !valid || !controls.Surface || _eclipseWatching;
            _eclipsePause.Disabled = !_eclipseWatching;
            _eclipseProgress.Editable = valid;
            foreach (var button in _eclipseContacts.GetChildren().OfType<Button>()) button.Disabled = !valid || !controls.Surface;
            if (!valid) _eclipsePhase.Text = "";
            if (_eclipseResult is not null)
                _eclipseSummary.Text = valid ? _calculatedSummary :
                    WorkspaceText.Choose("View or observing conditions changed. Recalculate.", "Вид или условия наблюдения изменились. Повторите расчёт.");
        }
        if (!valid || _shownEclipseEpoch == Session![_active].Epoch) return;
        _shownEclipseEpoch = Session![_active].Epoch;
        var story = _eclipseResult!.Value.Story;
        if (Session![_active].Epoch.CompareTo(story.Start) < 0 || Session[_active].Epoch.CompareTo(story.End) > 0)
        {
            _eclipsePhase.Text = WorkspaceText.Choose("Choose a contact or watch from the beginning.", "Выберите фазу или запустите просмотр с начала.");
            return;
        }
        string phase = story.StageAt(Session![_active].Epoch) switch
        {
            EclipseStage.Before => WorkspaceText.Choose("Before first contact", "До начала затмения"),
            EclipseStage.PartialIngress => WorkspaceText.Choose("The Moon covers the Sun", "Луна закрывает Солнце"),
            EclipseStage.Central => story.Eclipse.Class == EclipseClass.Total
                ? WorkspaceText.Choose("Totality · the solar corona", "Полная фаза · солнечная корона")
                : WorkspaceText.Choose("Central phase · a ring of sunlight", "Центральная фаза · солнечное кольцо"),
            EclipseStage.PartialEgress => WorkspaceText.Choose("The Sun emerges", "Солнце вновь открывается"),
            _ => WorkspaceText.Choose("The eclipse has ended", "Затмение завершилось")
        };
        _eclipsePhase.Text = phase + "\n" + CivilTimeLabel(Session[_active].Epoch, Session.DeltaT);
    }
}
