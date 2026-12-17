// SPDX-License-Identifier: GPL-2.0-or-later
using System.Net.Http;
using SpaceTangent.Application;
using static SpaceTangent.Godot.UI.WorkspaceText;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private CancellationTokenSource? _satelliteUpdate;

    private async Task UpdateSatelliteGroups()
    {
        if (_satelliteUpdate is not null || Session is null)
            return;

        using var cancellation = new CancellationTokenSource();
        _satelliteUpdate = cancellation;
        _status.Text = T("SatelliteUpdates.DownloadingSatelliteGroups");
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            string version = global::Godot.ProjectSettings.GetSetting("application/config/version", "dev").AsString();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("SpaceTangent/" + version);
            string directory = AddonLoader.SatelliteUpdatesPath();
            var result = await Task.Run(() => SatelliteGroupUpdater.UpdateAsync(client, directory,
                TimeProvider.System, cancellation.Token), cancellation.Token);
            if (cancellation.IsCancellationRequested || !IsInsideTree())
                return;
            if (result.Updated > 0 && !await ReloadAddOns())
                return;

            _status.Text = result.Failures.Count > 0 || result.Deferred > 0
                ? T("SatelliteUpdates.SatelliteGroupsUpdatedUpdatedFailedFailurescount",
                    ("updated", $"{result.Updated}"),
                    ("failuresCount", $"{result.Failures.Count}"),
                    ("deferred", $"{result.Deferred}"))
                : result.Updated > 0 ? T("SatelliteUpdates.UpdatedSatelliteGroupsUpdated", ("updated", $"{result.Updated}"))
                : T("SatelliteUpdates.SatelliteGroupsAreCurrent");
            _status.TooltipText = string.Join("\n", result.Failures);
            foreach (string failure in result.Failures)
                global::Godot.GD.Print($"Satellite group update: {failure}");
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error) when (IsLoadError(error))
        {
            if (IsInsideTree())
                _status.Text = T("SatelliteUpdates.CouldNotUpdateSatelliteGroups") + error.Message;
        }
        finally
        {
            _satelliteUpdate = null;
        }
    }
}
