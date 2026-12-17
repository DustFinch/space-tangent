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
            _status.Text = WorkspaceText.T("Night.SelectATargetBeforeCalculatingNight");
            return;
        }
        _eventSearch.Cancel();
        _observerNight = null;
        using var cancellation = _eventSearch.Begin();
        using var resourceUse = _addonResources.Borrow(context.World.DistantStars);
        _status.Text = WorkspaceText.T("Night.CalculatingNightEphemerides");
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
                NightVisibility.Visible => WorkspaceText.T("Night.NightEphemeridesReadyCtrlShiftN"),
                NightVisibility.NoDarkness => WorkspaceText.T("Night.NoCoveredNauticalDarknessCtrlAlt"),
                NightVisibility.BelowAltitude => WorkspaceText.T("Night.TargetStaysBelow10DuringDarkness"),
                _ => WorkspaceText.T("Night.TargetHasNoCoveredNightEphemeris")
            };
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error) when (error is OperationUnavailableException or ArgumentOutOfRangeException or ArithmeticException)
        {
            if (!cancellation.IsCancellationRequested && IsInsideTree() && CurrentEventContext() == context)
                _status.Text = WorkspaceText.T("Night.CouldNotCalculateNightEphemerides") + error.Message;
        }
    }

    private ObserverNight? CurrentObserverNight() =>
        _observerNight is { } entry && entry.Context == CurrentEventContext() ? entry.Night : null;

    private void GoToDarkSample()
    {
        if (CurrentObserverNight()?.BestDarkSample is not { } sample)
        {
            _status.Text = WorkspaceText.T("Night.CalculateANightWithAVisible");
            return;
        }
        Session!.SetPlaying(_active, false);
        Seek(_active, sample.Epoch);
        _status.Text = WorkspaceText.T("Night.BestDarkSample") + CivilTimeLabel(sample.Epoch, Session.DeltaT);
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
            _status.Text = WorkspaceText.T("Night.CalculateNightEphemeridesInThisView");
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
            _status.Text = WorkspaceText.T("Night.NightCsvSavedToPath", ("path", $"{path}"));
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = WorkspaceText.T("Night.CouldNotWriteNightEphemerides") + error.Message;
        }
    }
}
