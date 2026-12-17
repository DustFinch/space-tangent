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
            _status.Text = T("StartupWorkspace.CouldNotRestoreStartupViews") + error.Message;
        }
    }

    internal bool SaveStartupWorkspace()
    {
        try
        {
            string path = StartupWorkspacePath();
            if (!SaveScenario(path))
                return false;
            _status.Text = T("StartupWorkspace.CurrentViewsSavedForStartup");
            return true;
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = T("StartupWorkspace.CouldNotSaveStartupViews") + error.Message;
            return false;
        }
    }

    private void ClearStartupWorkspace()
    {
        try
        {
            File.Delete(StartupWorkspacePath());
            _status.Text = T("StartupWorkspace.SavedStartupViewsCleared");
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = T("StartupWorkspace.CouldNotClearStartupViews") + error.Message;
        }
    }
}
