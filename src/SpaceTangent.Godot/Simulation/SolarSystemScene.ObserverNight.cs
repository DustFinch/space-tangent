// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Core.Observing;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private (ObserverEventContext Context, ObserverNight Night)? _observerNight;

    private async Task FindObserverNight()
    {
        if (!CanStartSceneWork) return;
        var session = Session!;
        var observer = session[_active];
        var context = CurrentEventContext();
        if (context.Selection is null)
        {
            _status.Text = WorkspaceText.Choose("Select a target before calculating night ephemerides.",
                "Перед расчётом ночных эфемерид выберите цель.");
            return;
        }
        _eventSearch.Cancel();
        _observerNight = null;
        using var cancellation = _eventSearch.Begin();
        using var resourceUse = _addonResources.Borrow(context.World.DistantStars);
        _status.Text = WorkspaceText.Choose("Calculating night ephemerides…", "Расчёт ночных эфемерид…");
        try
        {
            var night = await Task.Run(() => ObserverNightFinder.ForSelection(context.World, observer,
                context.DeltaT, cancellation.Token), cancellation.Token);
            if (cancellation.IsCancellationRequested || !IsInsideTree() || !ReferenceEquals(session, Session) ||
                CurrentEventContext() != context)
                return;
            _observerNight = (context, night);
            _workspace.Open("Ephemerides");
            UpdateActiveFrame();
            _status.Text = night.Visibility switch
            {
                NightVisibility.Visible => WorkspaceText.Choose("Night ephemerides ready · Ctrl+Shift+N to go · Ctrl+Alt+N for CSV",
                    "Ночные эфемериды готовы · Ctrl+Shift+N для перехода · Ctrl+Alt+N для CSV"),
                NightVisibility.NoDarkness => WorkspaceText.Choose("No covered nautical darkness · Ctrl+Alt+N for CSV",
                    "Нет данных для периода темнее навигационных сумерек · Ctrl+Alt+N для CSV"),
                NightVisibility.BelowAltitude => WorkspaceText.Choose("Target stays below 10° during darkness · Ctrl+Alt+N for CSV",
                    "В тёмное время цель ниже 10° · Ctrl+Alt+N для CSV"),
                _ => WorkspaceText.Choose("Target has no covered night ephemeris · Ctrl+Alt+N for CSV",
                    "Нет ночных эфемерид цели · Ctrl+Alt+N для CSV")
            };
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error) when (error is OperationUnavailableException or ArgumentOutOfRangeException or ArithmeticException)
        {
            if (!cancellation.IsCancellationRequested && IsInsideTree() && CurrentEventContext() == context)
                _status.Text = WorkspaceText.Choose("Could not calculate night ephemerides. ",
                    "Не удалось рассчитать ночные эфемериды. ") + error.Message;
        }
    }

    private ObserverNight? CurrentObserverNight() =>
        _observerNight is { } entry && entry.Context == CurrentEventContext() ? entry.Night : null;

    private void GoToDarkSample()
    {
        if (CurrentObserverNight()?.BestDarkSample is not { } sample)
        {
            _status.Text = WorkspaceText.Choose("Calculate a night with a visible dark sample in this view using Ctrl+N.",
                "Нажмите Ctrl+N, чтобы рассчитать ночь с видимой целью в этом виде.");
            return;
        }
        Session!.SetPlaying(_active, false);
        Seek(_active, sample.Epoch);
        _status.Text = WorkspaceText.Choose("Best dark sample · ", "Лучший момент в темноте · ") + CivilTimeLabel(sample.Epoch, Session.DeltaT);
    }

    internal static string ObservationsDirectory()
    {
        string? configured = System.Environment.GetEnvironmentVariable("SPACETANGENT_OBSERVATIONS_OUTPUT");
        return string.IsNullOrWhiteSpace(configured)
            ? ProjectSettings.GlobalizePath("user://observations") : configured;
    }

    private void ExportObserverNight()
    {
        if (CurrentObserverNight() is not { } night)
        {
            _status.Text = WorkspaceText.Choose("Calculate night ephemerides in this view with Ctrl+N.",
                "Для расчёта ночных эфемерид в этом виде нажмите Ctrl+N.");
            return;
        }
        string directory = ObservationsDirectory();
        string name = FormattableString.Invariant($"night-{night.EveningDate:yyyy-MM-dd}-{Guid.NewGuid():N}.csv");
        try
        {
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, name);
            using (var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew)))
                ObserverEphemerides.WriteCsv(writer, night);
            _status.Text = WorkspaceText.Choose($"Night CSV saved to {path}", $"Ночной CSV сохранён в {path}");
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = WorkspaceText.Choose("Could not write night ephemerides. ", "Не удалось записать ночные эфемериды. ") + error.Message;
        }
    }
}
