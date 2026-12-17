// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using System.Text.Json;
using Mode = Godot.Window.ModeEnum;

namespace SpaceTangent.Godot.UI;

// Keep normal bounds even while the window occupies an entire monitor.
internal sealed class DesktopDisplay(Window window, string path)
{
    private sealed record Placement(int Screen, int X, int Y, int Width, int Height, bool Maximized, bool Fullscreen);
    private Placement _last = new(window.CurrentScreen, window.Position.X, window.Position.Y,
        window.Size.X, window.Size.Y, window.Mode == Mode.Maximized, false);
    private bool _hidden;
    private double _idle;

    internal bool Fullscreen => window.Mode is Mode.Fullscreen or Mode.ExclusiveFullscreen;

    // Embedded probes, captures and explicit engine window options own their display.
    internal static bool InteractiveLaunch() =>
        DisplayServer.GetName() != "headless" &&
        UsesWindowPreferences(OS.GetCmdlineUserArgs(), System.Environment.GetCommandLineArgs().Concat(OS.GetCmdlineArgs()));

    internal static bool UsesWindowPreferences(IEnumerable<string> user, IEnumerable<string> engine) =>
        !user.Any(arg => arg.StartsWith("--smoke-", StringComparison.Ordinal) ||
            arg is "--startup-exit" or "--startup-screenshot" or "--startup-movie" or "--inspect-legacy-recording") &&
        !engine.TakeWhile(arg => arg != "--").Any(arg =>
            arg is "--resolution" or "--position" or "--screen" or "--windowed" or "-w" or "--fullscreen"
                or "-f" or "--maximized" or "-m" or "--embedded" or "--headless");

    internal void Restore(bool startFullscreen)
    {
        Placement? saved = null;
        try
        {
            if (File.Exists(path)) saved = JsonSerializer.Deserialize<Placement>(File.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            GD.PushWarning("Ignoring window preferences: " + e.Message);
        }
        if (saved is { Width: > 0, Height: > 0 })
        {
            _last = saved;
            RestoreWindow();
            startFullscreen = saved.Fullscreen;
        }
        if (startFullscreen) window.Mode = Mode.Fullscreen;
        Observe();
    }

    private void RestoreWindow()
    {
        int screen = _last.Screen >= 0 && _last.Screen < DisplayServer.GetScreenCount()
            ? _last.Screen : DisplayServer.GetPrimaryScreen();
        window.Mode = Mode.Windowed;
        window.CurrentScreen = screen;
        var area = DisplayServer.ScreenGetUsableRect(screen);
        var frame = window.GetSizeWithDecorations() - window.Size;
        var inset = window.Position - window.GetPositionWithDecorations();
        if (area.Size.X > frame.X && area.Size.Y > frame.Y)
        {
            var size = new Vector2I(Math.Min(Math.Max(640, _last.Width), area.Size.X - frame.X),
                Math.Min(Math.Max(360, _last.Height), area.Size.Y - frame.Y));
            window.Size = size;
            var minimum = area.Position + inset;
            var maximum = minimum + area.Size - frame - size;
            window.Position = new(Math.Clamp(_last.X, minimum.X, maximum.X), Math.Clamp(_last.Y, minimum.Y, maximum.Y));
        }
        if (_last.Maximized) window.Mode = Mode.Maximized;
    }

    internal void Toggle()
    {
        Observe();
        if (Fullscreen) RestoreWindow();
        else window.Mode = Mode.Fullscreen;
        Observe();
    }

    internal void Observe()
    {
        var mode = window.Mode;
        if (mode == Mode.Minimized) return;
        int screen = window.CurrentScreen;
        if (mode == Mode.Windowed)
        {
            Vector2I pos = window.Position, size = window.Size;
            if (size.X > 0 && size.Y > 0 && (_last.Fullscreen || _last.Maximized || _last.Screen != screen ||
                _last.X != pos.X || _last.Y != pos.Y || _last.Width != size.X || _last.Height != size.Y))
                _last = new(screen, pos.X, pos.Y, size.X, size.Y, false, false);
        }
        else if (_last.Screen != screen || _last.Fullscreen != Fullscreen || mode == Mode.Maximized && !_last.Maximized)
            _last = _last with { Screen = screen, Maximized = mode == Mode.Maximized || _last.Maximized, Fullscreen = Fullscreen };
    }

    internal void Save()
    {
        Observe();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonSerializer.Serialize(_last));
                File.Move(temporary, path, overwrite: true);
            }
            finally { File.Delete(temporary); }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            GD.PushWarning("Cannot save window preferences: " + e.Message);
        }
    }

    internal void AdvanceCursor(double delta, bool clean)
    {
        if (!clean || !window.HasFocus())
        {
            WakeCursor();
            return;
        }
        _idle += delta;
        if (_idle < 3 || _hidden || Input.MouseMode != Input.MouseModeEnum.Visible) return;
        Input.MouseMode = Input.MouseModeEnum.Hidden;
        _hidden = true;
    }

    internal void WakeCursor()
    {
        _idle = 0;
        if (_hidden && Input.MouseMode == Input.MouseModeEnum.Hidden)
            Input.MouseMode = Input.MouseModeEnum.Visible;
        _hidden = false;
    }
}
