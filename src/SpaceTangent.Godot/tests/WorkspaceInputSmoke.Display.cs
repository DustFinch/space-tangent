// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Godot.Simulation;
using SpaceTangent.Godot.UI;
using Mode = Godot.Window.ModeEnum;

namespace SpaceTangent.Godot.Tests;

public partial class WorkspaceInputSmoke
{
    private async Task ExerciseDisplay(string directory)
    {
        string output = System.Environment.GetEnvironmentVariable("SPACETANGENT_JOURNEY_CAPTURE") ?? directory;
        Directory.CreateDirectory(output);
        Window root = Tree.Root;
        var toggle = Find<Button>("ToggleFullscreen");
        root.Size = new(1280, 720);
        root.Position = DisplayServer.ScreenGetUsableRect(root.CurrentScreen).Position + new Vector2I(70, 90);
        await CaptureGallery(output, "window");
        var size = root.Size;
        var position = root.Position;
        var source = Session.CaptureScenario(0);
        var originalField = Session[0].FieldOfViewDegrees;
        root.Size = new(size.X, size.Y - 60);
        await Until(() => Session[0].FieldOfViewDegrees != originalField, "Rescaling the viewport");
        root.Size = size;
        await Until(() => Session[0].FieldOfViewDegrees == originalField, "Recovering the exact original camera field");
        await KeyPress(Key.F11);
        await CaptureGallery(output, "fullscreen");
        Require(toggle.ButtonPressed && root.Mode == Mode.Fullscreen && root.Size == DisplayServer.ScreenGetSize(root.CurrentScreen),
            $"F11 must fill the monitor. Got {root.Mode}, {root.Size}.");
        RequireScenario(source, Session.CaptureScenario(0), "Entering full screen");
        await KeyPress(Key.Enter, alt: true);
        await CaptureGallery(output, "restored");
        Require(root.Mode == Mode.Windowed && !toggle.ButtonPressed && root.Size == size && root.Position == position,
            $"Alt+Enter must restore {size} at {position}. Got {root.Mode}, {root.Size} at {root.Position}.");
        RequireScenario(source, Session.CaptureScenario(0), "Leaving full screen");
        await Click(toggle);
        Require(root.Mode == Mode.Fullscreen, "The toolbar button must enter full screen.");
        await KeyPress(Key.F9);
        await CaptureGallery(output, "clean");
        Require(!toggle.IsVisibleInTree() && !Find<Control>("Navigation").IsVisibleInTree() &&
            Find<Control>("ViewCanvas0").Size == (Vector2)root.Size, "F9 must leave only the viewport.");
        GD.Print($"Display probe focus={root.HasFocus()} monitors={DisplayServer.GetScreenCount()}");
        await Until(() => Input.MouseMode == Input.MouseModeEnum.Hidden, "Hiding the idle cursor");
        using (var move = new InputEventMouseMotion { Position = new(50, 50), Relative = Vector2.One })
            root.PushInput(move, inLocalCoords: true);
        Require(Input.MouseMode == Input.MouseModeEnum.Visible, "Moving the mouse must restore the cursor.");
        await KeyPress(Key.Escape);
        Require(toggle.IsVisibleInTree() && root.Mode == Mode.Fullscreen, "Escape must restore UI independently of the window.");
        RequireScenario(source, Session.CaptureScenario(0), "Restoring controls");
        await Click(Find<Button>("FlyFreely"));
        await KeyPress(Key.U, ctrl: true);
        await Until(() => Session.ViewCount == 2, "Splitting a free flight");
        var split = Session.CaptureScenario(0);
        await KeyPress(Key.F9);
        await CaptureGallery(output, "split-clean");
        Require(!toggle.IsVisibleInTree() && Find<Control>("ViewCanvas1").IsVisibleInTree(), "Keep both views in clean mode.");
        await KeyPress(Key.F11);
        Require(!toggle.IsVisibleInTree() && root.Mode == Mode.Windowed, "Changing window mode must not reveal the UI.");
        await KeyPress(Key.F9);
        await CaptureGallery(output, "split-window");
        RequireScenario(split, Session.CaptureScenario(0), "Switching both display modes in split view");

        Require(DesktopDisplay.UsesWindowPreferences(["--startup-scenario", "demo.stscene", "--allow-addon-lua"], []) &&
            !DesktopDisplay.UsesWindowPreferences(["--startup-exit"], []) &&
            !DesktopDisplay.UsesWindowPreferences(["--startup-screenshot", "test.png"], []) &&
            !DesktopDisplay.UsesWindowPreferences([], ["--resolution", "900x600"]), "Respect interactive launch options.");
        await KeyPress(Key.U, ctrl: true);
        await Until(() => Session.ViewCount == 1, "Closing the second view");
        foreach (var mode in new[] { CameraMode.Timeline, CameraMode.Probe, CameraMode.LunarTerrain })
        {
            if (mode == CameraMode.Timeline && Session.World.TimelineId is null ||
                mode == CameraMode.Probe && Session.World.Probe is null ||
                mode == CameraMode.LunarTerrain && !Session.World.HasLunarTerrain) continue;
            _scene.SetMode(0, mode);
            var tools = Find<Control>(mode == CameraMode.LunarTerrain ? "TerrainTools" : "TimelineEpoch");
            Require(tools.IsVisibleInTree(), $"Missing tools in {mode}");
            await KeyPress(Key.F9);
            Require(!tools.IsVisibleInTree(), $"Tools remained visible in {mode}");
            await KeyPress(Key.Escape);
            Require(tools.IsVisibleInTree(), $"Tools did not return in {mode}");
            GD.Print($"Clean frame restored {mode} controls.");
        }
        _scene.SetMode(0, CameraMode.Solar);
        var measurements = Find<MeasurementOverlay>("Measurements");
        await KeyPress(Key.A, ctrl: true);
        await KeyPress(Key.F9);
        await KeyPress(Key.A, ctrl: true);
        await KeyPress(Key.Enter);
        using (var press = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true })
            Require(measurements.AngleEnabled && !measurements.HandleAngleInput(press) &&
                !Find<Control>("SearchPage").IsVisibleInTree(), "Invisible tools must not consume input.");
        await KeyPress(Key.Escape);
        await KeyPress(Key.A, ctrl: true);
        await Click(Find<Button>("SettingsTab"));
        Require(Find<Button>("ExitApplication").IsVisibleInTree(), "Provide an exit action without window decorations.");

        string path = Path.Combine(directory, "window.json");
        var display = new DesktopDisplay(root, path);
        display.Save();
        root.Size = new(900, 600);
        new DesktopDisplay(root, path).Restore(startFullscreen: true);
        Require(root.Mode == Mode.Windowed && root.Position == position && root.Size == size, "Restore the last window on launch.");
        display.Toggle();
        display.Save();
        display.Toggle();
        var next = new DesktopDisplay(root, path);
        next.Restore(startFullscreen: false);
        Require(next.Fullscreen, "Restore the last fullscreen preference.");
        next.Toggle();
        Require(root.Size == size && root.Position == position, "Keep normal bounds across a fullscreen restart.");
        root.Mode = Mode.Maximized;
        next.Toggle();
        next.Toggle();
        Require(root.Mode == Mode.Maximized, "Return to a maximized window.");
        File.WriteAllText(path, """{"Screen":999,"X":-30000,"Y":30000,"Width":1200,"Height":650}""");
        next.Restore(startFullscreen: false);
        Require(root.CurrentScreen == DisplayServer.GetPrimaryScreen() &&
            DisplayServer.ScreenGetUsableRect(root.CurrentScreen).Encloses(new Rect2I(root.GetPositionWithDecorations(),
                root.GetSizeWithDecorations())), "A missing screen must fall back to a visible window.");
        File.WriteAllText(path, "{");
        next.Restore(startFullscreen: true);
        Require(next.Fullscreen, "Malformed preferences must fall back to the launch default.");
        next.Toggle();
    }
}
