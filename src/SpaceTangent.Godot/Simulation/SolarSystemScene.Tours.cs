// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private FileDialog AddTourDialogs()
    {
        var source = new FileDialog { Name = "ConvertTourSource", Access = FileDialog.AccessEnum.Filesystem,
            FileMode = FileDialog.FileModeEnum.OpenFile, DeletingEnabled = false };
        source.AddFilter("*.cel,*.celx", WorkspaceText.Choose("Tour sources", "Исходные файлы тура"));
        AddChild(source);
        var destination = new FileDialog { Name = "ConvertedTourTarget", Access = FileDialog.AccessEnum.Filesystem,
            FileMode = FileDialog.FileModeEnum.SaveFile, DeletingEnabled = false };
        destination.AddFilter("*.lua", "SpaceTangent Lua");
        AddChild(destination);
        (TourConversion Conversion, string Source)? pending = null;
        source.FileSelected += path =>
        {
            try
            {
                pending = (ConvertTourFile(path), path);
                destination.CurrentFile = Path.GetFileNameWithoutExtension(path) + ".lua";
                destination.PopupCentered(new(700, 460));
            }
            catch (Exception error) when (IsLoadError(error))
            {
                _status.Text = WorkspaceText.Choose($"Could not convert tour. {error.Message}",
                    $"Не удалось преобразовать тур. {error.Message}");
            }
        };
        destination.FileSelected += path =>
        {
            if (pending is not { } selected)
                return;
            try
            {
                var conversion = selected.Conversion;
                ScriptMediaPlayer.CopyAssets(selected.Source, path, conversion.MediaFiles);
                File.WriteAllText(path, conversion.Lua);
                _status.Text = conversion.Unapplied.Count == 0 ? WorkspaceText.Choose("Tour saved as Lua.",
                    "Тур сохранён как сценарий Lua.")
                    : WorkspaceText.Choose($"Tour saved as Lua with {conversion.Unapplied.Count} conversion notes in the file.",
                        $"Тур сохранён как сценарий Lua. Примечаний о преобразовании в файле: {conversion.Unapplied.Count}.");
            }
            catch (Exception error) when (IsLoadError(error))
            {
                _status.Text = WorkspaceText.Choose($"Could not save tour. {error.Message}",
                    $"Не удалось сохранить тур. {error.Message}");
            }
            finally
            {
                pending = null;
            }
        };
        destination.Canceled += () => pending = null;
        return source;
    }
}
