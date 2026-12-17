// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Application;
using SpaceTangent.Core.Observing;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private async Task SaveEarthSite(string name, EarthSite site)
    {
        try
        {
            var path = AddonLoader.SavedEarthPlacePath();
            LegacySavedEarthPlaces.Save(path.Explicit ?? path.User, name, site);
            if (await ReloadAddOns())
                _status.Text = WorkspaceText.T("EarthPlaces.SavedSiteName", ("name", $"{name.Trim()}"));
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = WorkspaceText.T("EarthPlaces.CouldNotSaveSiteError", ("error", $"{error.Message}"));
        }
    }

    private async Task RemoveEarthSite(string name)
    {
        try
        {
            var path = AddonLoader.SavedEarthPlacePath();
            if (!LegacySavedEarthPlaces.Remove(path.Explicit ?? path.User, name))
            {
                _status.Text = WorkspaceText.T("EarthPlaces.NoSavedSiteWithThisName");
                return;
            }
            if (await ReloadAddOns())
                _status.Text = WorkspaceText.T("EarthPlaces.RemovedSiteName", ("name", $"{name.Trim()}"));
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = WorkspaceText.T("EarthPlaces.CouldNotRemoveSiteError", ("error", $"{error.Message}"));
        }
    }
}
