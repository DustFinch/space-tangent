// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using static SpaceTangent.Godot.UI.WorkspaceText;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private static string StartupWorkspacePath()
    {
        string? configured = System.Environment.GetEnvironmentVariable("SPACETANGENT_STARTUP_WORKSPACE");
        return Path.GetFullPath(string.IsNullOrWhiteSpace(configured)
            ? ProjectSettings.GlobalizePath("user://startup-workspace.stscene") : configured);
    }

    private void RestoreStartupWorkspace()
    {
        if (_startupArguments.Contains("--smoke-startup", StringComparer.Ordinal) ||
            _startupArguments.Contains("--startup-scenario", StringComparer.Ordinal) ||
            _startupArguments.Contains("--startup-default-settings", StringComparer.Ordinal))
            return;
        try
        {
            string path = StartupWorkspacePath();
            if (File.Exists(path) && LoadScenario(path))
            {
                _restoredStartupWorkspace = true;
                GD.Print("SpaceTangent restored the saved startup views.");
            }
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = Choose("Could not restore startup views. ", "Не удалось восстановить виды при запуске. ") + error.Message;
        }
    }

    internal bool SaveStartupWorkspace()
    {
        try
        {
            string path = StartupWorkspacePath();
            if (!SaveScenario(path))
                return false;
            _status.Text = Choose("Current views saved for startup.", "Текущие виды сохранены для следующего запуска.");
            return true;
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = Choose("Could not save startup views. ", "Не удалось сохранить виды для запуска. ") + error.Message;
            return false;
        }
    }

    private void ClearStartupWorkspace()
    {
        try
        {
            File.Delete(StartupWorkspacePath());
            _status.Text = Choose("Saved startup views cleared.", "Сохранённые для запуска виды удалены.");
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = Choose("Could not clear startup views. ", "Не удалось удалить сохранённые для запуска виды. ") + error.Message;
        }
    }
}
