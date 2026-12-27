// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;

namespace SpaceTangent.Godot.Tests;

public partial class WorkspaceInputSmoke
{
    private async Task ExerciseUniverse(string directory)
    {
        string output = System.Environment.GetEnvironmentVariable("SPACETANGENT_JOURNEY_CAPTURE") ?? directory;
        Directory.CreateDirectory(output);
        var original = Session.CaptureScenario(0);
        await Click(Find<Button>("ShowJourneys"));
        await Click(Find<Button>("WatchUniverse"));
        var slider = Find<HSlider>("PlayerProgress");
        await Until(() => slider.Value > 0, "Opening the universe journey");
        await Click(Find<Button>("PlayerToggle"));
        using (var external = new InputEventJoypadButton { Device = 0, ButtonIndex = JoyButton.B, Pressed = true })
            Tree.Root.PushInput(external, inLocalCoords: true);
        Require(Find<PanelContainer>("JourneyPlayer").Visible, "A physical controller interrupted the test.");
        var viewport = _scene.Renderer(0).GetViewport();
        var rid = viewport.GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(rid, true);
        foreach (var stop in UniverseJourney.Story.Chapters)
        {
            slider.Value = stop.Seconds;
            await Capture(stop.Id);
            GD.Print($"Flight {stop.Id} t={slider.Value} expected={stop.Seconds} range={Session[0].Navigation?.RangeKilometers:R} target={UniverseJourney.RadiusAt(stop.Seconds):R} clock={Session[0].Epoch == original.Views[0].Epoch}");
            Require(Session[0].Epoch == original.Views[0].Epoch &&
                Math.Abs(Session[0].Navigation!.Value.RangeKilometers / UniverseJourney.RadiusAt(stop.Seconds) - 1) < .001,
                "The route must preserve the clock and distance scale at " + stop.Id);
            if (stop.Id is "universe-group" or "universe-virgo" or "universe-local" or "universe-basin" or "universe-wall" or "universe-web")
            {
                foreach (string style in new[] { "structure", "observed", "cinematic" })
                {
                    await Click(Find<Button>("PlayerAngle"));
                    await Capture(stop.Id + "-" + style);
                }
            }
        }
        slider.Value = 650;
        await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        var previous = Session[0].Navigation;
        await DragEvolution(0, MouseButton.Left);
        Require(Session[0].Navigation != previous, "Orbiting must change the wall angle.");
        await Capture("wall-rotated");
        var canvas = Find<Control>("ViewCanvas0");
        var point = canvas.GetGlobalTransformWithCanvas() * (canvas.Size * .47f);
        void Scroll(MouseButton button, int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                using var scroll = MouseButtonAt(point, true, button);
                scroll.ButtonMask = 0;
                scroll.Factor = 1;
                Tree.Root.PushInput(scroll, inLocalCoords: true);
                using var release = MouseButtonAt(point, false, button);
                Tree.Root.PushInput(release, inLocalCoords: true);
            }
        }
        Scroll(MouseButton.WheelUp, 1);
        await Until(() => slider.Value < 649, "Zooming back from the wall");
        slider.Value = 295;
        await Capture("wheel-stopped");
        Require(slider.Value == 295, "A manual seek must stop wheel inertia.");
        using (var frame = Tree.Root.GetTexture().GetImage()) frame.SavePng(Path.Combine(output, "ui.png"));
        slider.Value = 0;
        var start = Time.GetTicksMsec();
        Scroll(MouseButton.WheelDown, 23);
        await Until(() => slider.Value >= 650, "Reaching the Sloan Great Wall with one wheel burst", 45);
        GD.Print($"Universe wheel Earth to wall: {Time.GetTicksMsec() - start} ms.");
        Scroll(MouseButton.WheelUp, 23);
        await Until(() => slider.Value == 0, "Returning to Earth by wheel", 45);
        Require(Session[0].Epoch == original.Views[0].Epoch, "Wheel flight must keep the original epoch.");
        await Click(Find<Button>("PlayerReturn"));
        await Until(() => !Find<PanelContainer>("JourneyPlayer").Visible, "Returning to the original view", 4);
        await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        RequireScenario(original, Session.CaptureScenario(0), "Leaving universe flight");
        await Click(Find<Button>("ShowJourneys"));
        await Click(Find<Button>("WatchUniverse"));
        await Until(() => slider.Value > 0, "Opening another flight");
        slider.Value = 650;
        await Click(Find<Button>("PlayerStay"));
        await Capture("wall-after-stay");
        using (var retained = viewport.GetTexture().GetImage()) CheckProjection(retained);

        static void CheckProjection(Image image)
        {
            // At the wall stop the observer looks down the equatorial pole with -X up.
            // Compare DESI positions to actual light, including the render-target Y convention.
            int width = image.GetWidth(), height = image.GetHeight();
            double focal = .5 * height / Math.Tan(32 * Math.PI / 180);
            int samples = 0;
            double signal = 0, reflected = 0;
            foreach (var galaxy in UniverseSurvey.Distant)
            {
                var point = galaxy.Megaparsecs;
                if (Math.Abs(point.Z) > 12) continue;
                int x = (int)(.5 * width + (point.Y + 12) * focal / (435 - point.Z));
                int y = (int)(.5 * height + (point.X + 238) * focal / (435 - point.Z));
                if (x < 0 || y < 0 || x >= width || y >= height) continue;
                signal += image.GetPixel(x, y).G;
                reflected += image.GetPixel(x, height - 1 - y).G;
                samples++;
            }
            GD.Print($"Universe projection: {samples} sources, mean {signal / samples:F3}, reflected {reflected / samples:F3}.");
            Require(samples > 5000 && signal > 2 * reflected, "Survey points must align with the celestial overlays.");
        }

        async Task Capture(string name)
        {
            for (int i = 0; i < 7; i++) await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = viewport.GetTexture().GetImage();
            Require(image.SavePng(Path.Combine(output, name + ".png")) == Error.Ok, "Capture failed");
            if (name == "universe-wall") CheckProjection(image);
            if (name == "universe-wall" && image.GetWidth() >= 583 && image.GetHeight() >= 758)
            {
                using var crop = image.GetRegion(new Rect2I((image.GetWidth() - 583) / 2, (image.GetHeight() - 758) / 2, 583, 758));
                crop.SavePng(Path.Combine(output, "preview.png"));
            }
            double gpu = RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid);
            if (name is "universe-disk" or "universe-wall" or "universe-web" or "universe-stars")
            {
                double[] samples = new double[12];
                for (int i = 0; i < samples.Length; i++)
                {
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    samples[i] = RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid);
                }
                Array.Sort(samples);
                GD.Print($"Universe steady {name}: median {samples[6]:F3} max {samples[11]:F3} ms.");
            }
            GD.Print($"Universe GPU {name}: {gpu:F3} ms.");
        }
    }
}
