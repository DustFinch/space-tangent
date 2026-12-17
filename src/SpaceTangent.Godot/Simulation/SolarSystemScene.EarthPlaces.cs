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
                _status.Text = WorkspaceText.Choose($"Saved site · {name.Trim()}", $"Место сохранено · {name.Trim()}");
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = WorkspaceText.Choose($"Could not save site. {error.Message}",
                $"Не удалось сохранить место. {error.Message}");
        }
    }

    private async Task RemoveEarthSite(string name)
    {
        try
        {
            var path = AddonLoader.SavedEarthPlacePath();
            if (!LegacySavedEarthPlaces.Remove(path.Explicit ?? path.User, name))
            {
                _status.Text = WorkspaceText.Choose("No saved site with this name.", "Нет сохранённого места с таким названием.");
                return;
            }
            if (await ReloadAddOns())
                _status.Text = WorkspaceText.Choose($"Removed site \u00b7 {name.Trim()}", $"Место удалено · {name.Trim()}");
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = WorkspaceText.Choose($"Could not remove site. {error.Message}",
                $"Не удалось удалить место. {error.Message}");
        }
    }
}
