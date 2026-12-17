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
        _status.Text = Choose("Downloading satellite groups...", "Загрузка групп спутников…");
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
                ? Choose($"Satellite groups updated: {result.Updated}. Failed: {result.Failures.Count}. Waiting to retry: {result.Deferred}.",
                    $"Обновлено групп спутников: {result.Updated}. Ошибок: {result.Failures.Count}. Ожидают повтора: {result.Deferred}.")
                : result.Updated > 0 ? Choose($"Updated satellite groups: {result.Updated}.", $"Обновлено групп спутников: {result.Updated}.")
                : Choose("Satellite groups are current.", "Данные спутников актуальны.");
            _status.TooltipText = string.Join("\n", result.Failures);
            foreach (string failure in result.Failures)
                global::Godot.GD.Print($"Satellite group update: {failure}");
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error) when (IsLoadError(error))
        {
            if (IsInsideTree())
                _status.Text = Choose("Could not update satellite groups. ", "Не удалось обновить группы спутников. ") + error.Message;
        }
        finally
        {
            _satelliteUpdate = null;
        }
    }
}
