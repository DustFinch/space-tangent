// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;

namespace SpaceTangent.Godot.Tests;

public partial class WorkspaceInputSmoke
{
    private async Task ExerciseManualScales(string scratch)
    {
        string output = System.Environment.GetEnvironmentVariable("SPACETANGENT_JOURNEY_CAPTURE") ?? scratch;
        Directory.CreateDirectory(output);
        var original = Session[0];
        var renderer = _scene.Renderer(0);
        var viewport = renderer.GetViewport();
        var rid = viewport.GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(rid, true);
        var canvas = Find<Control>("ViewCanvas0");
        var point = canvas.GetGlobalTransformWithCanvas() * (canvas.Size * .47f);
        var start = original.Navigation!.Value;
        var snapshot = Session.World.Graph.Evaluate(original.Epoch);
        var attitude = start.ResolvePlacement(snapshot, Session.DeltaT);
        const double ly = SpaceTangent.Core.Observing.StellarEntry.KilometersPerLightYear;
        const double mpc = UniverseJourney.Megaparsec;
        const double au = 149597870.7;
        await Capture("earth");
        Scroll(1);
        await Until(() => Session[0].Navigation!.Value.RangeKilometers > start.RangeKilometers, "Starting wheel travel");
        await KeyPress(Key.Escape);
        foreach (var (name, distance) in new (string, double)[]
        {
            ("moon", 1200000), ("inner", 4.5 * au), ("giants", 25 * au), ("solar", 82 * au),
            ("belt", .01 * ly), ("near", 1 * ly), ("stars", 32 * ly), ("localstars", 200 * ly),
            ("arm", 2000 * ly), ("innerdisk", 24000 * ly), ("disk", .043 * mpc),
            ("group", 1.8 * mpc), ("virgo", 28 * mpc), ("local", 54 * mpc),
            ("basin", 145 * mpc), ("wall", 435 * mpc), ("web", 885 * mpc)
        })
        {
            var current = Session[0].Navigation!.Value;
            Require(Session.DollyManual(0, distance / current.RangeKilometers), "Cannot position " + name);
            _scene.Advance(0, 0);
            await Capture(name);
            if (name is "moon" or "inner" or "giants" or "solar" or "near" or "group" or "virgo" or "local" or "basin" or "wall")
            {
                renderer.SetUniverseClean(true);
                _scene.Advance(0, 0);
                await Capture(name + "-clean");
                renderer.SetUniverseClean(false);
                _scene.Advance(0, 0);
            }
            if (name == "stars")
                Require(renderer.FieldVisible && renderer.LiveGalacticVolumeVisible, "Missing parallax or spiral disk");
            if (name == "disk")
                Require(!renderer.FieldVisible && renderer.LiveGalacticVolumeVisible, "Foreground stars did not fade");
            if (name == "stars" || name == "virgo")
            {
                var size = viewport.GetVisibleRect().Size;
                var basis = viewport.GetCamera3D().GlobalBasis;
                var pose = Session[0].Navigation!.Value;
                var eye = pose.AnchorKilometers - Session.World.StellarOrigin + attitude.OffsetKilometers *
                    (distance / start.RangeKilometers);
                double focal = size.Y / (2 * Math.Tan(Math.PI * Session[0].EffectiveFieldOfView / 360));
                bool picked = false;
                var field = FlightStars.For(Session.World);
                int count = name == "stars" ? field.Stars.Count : UniverseSurvey.Regional.Count;
                for (int i = 0; i < count; i++)
                {
                    if (name == "stars" && field.Stars[i].VisualMagnitude > 6) continue;
                    var d = (name == "stars" ? field.Stars[i].StateAt(snapshot.Epoch).PositionKilometers :
                        UniverseSurvey.Regional[i].Megaparsecs * mpc) - eye;
                    var ray = basis.Inverse() * new Vector3((float)(d.X / distance), (float)(d.Z / distance), (float)(-d.Y / distance));
                    if (ray.Z >= 0) continue;
                    var pixel = size * .5f + new Vector2(ray.X, -ray.Y) * (float)(-focal / ray.Z);
                    if (!viewport.GetVisibleRect().Grow(-8).HasPoint(pixel)) continue;
                    var id = name == "stars" ? FlightStars.Target(field, field.Stars[i].Id) : UniverseSurvey.Target(1, i);
                    if (renderer.PickObject(pixel) != id) continue;
                    if (pixel.Y < 65) continue;
                    var click = canvas.GetGlobalTransformWithCanvas() * pixel;
                    using var motion = new InputEventMouseMotion { Position = click, GlobalPosition = click };
                    Tree.Root.PushInput(motion, true);
                    using var down = MouseButtonAt(click, true);
                    using var up = MouseButtonAt(click, false);
                    Tree.Root.PushInput(down, true);
                    Tree.Root.PushInput(up, true);
                    await Until(() => Session[0].Selection == id, "Selecting projected " + id.Value);
                    GD.Print($"Picked {id.Value} at {pixel}");
                    picked = true;
                    break;
                }
                Require(picked, "Cannot pick a visible point in " + name);
                if (name == "virgo")
                {
                    var previous = Session[0].Selection;
                    await KeyPress(Key.G);
                    await Until(() => !Session.IsFlying(0) && Session[0].Navigation?.Target == previous,
                        "Approaching a survey galaxy", 10);
                    await Capture("target");
                    await KeyPress(Key.F);
                    Require(Session[0].Navigation?.Tracking == true, "F did not track the galaxy");
                    await KeyPress(Key.Home);
                    await Until(() => !Session.IsFlying(0) && Session[0].Navigation?.Target == original.Selection,
                        "Home from another galaxy", 10);
                    Require(Session[0].Selection == original.Selection, "Home did not select Earth");
                    Require(Session.DollyManual(0, distance / Session[0].Navigation!.Value.RangeKilometers),
                        "Returning to the previous distance");
                }
                Session.SelectObject(0, original.Selection!.Value);
            }
            var camera = Session[0].Navigation!.Value;
            Require((camera.ResolvePlacement(snapshot, Session.DeltaT).Forward - attitude.Forward).Length < 1e-10 &&
                camera.AnchorKilometers == start.AnchorKilometers && Session[0].Epoch == original.Epoch,
                "Manual travel changed direction, pivot or clock at " + name);
        }

        var rectangle = viewport.GetVisibleRect();
        var toggle = Find<Button>("FlightScaleToggle");
        await Click(toggle);
        var earth = Find<Button>("Flight_universe-earth");
        await Until(() => earth.IsVisibleInTree(), "Opening the distance scale");
        await ToSignal(Tree.CreateTimer(.3), SceneTreeTimer.SignalName.Timeout);
        Require(!Find<Label>("FlightDistance").Text.Contains("/s"), "Speed persists after stopping");
        await Capture("scale");
        using (var screen = Tree.Root.GetTexture().GetImage())
            screen.SavePng(Path.Combine(output, "space-panel.png"));
        await Click(earth);
        await Traverse(false);
        await Capture("home");
        Require(ReferenceEquals(viewport, renderer.GetViewport()) && rectangle == viewport.GetVisibleRect() &&
            !earth.IsVisibleInTree(), "Scale changed viewport geometry or stayed open");
        await KeyPress(Key.F9);
        await Until(() => !toggle.IsVisibleInTree(), "Hiding the scale in clean frame");
        await KeyPress(Key.F9);
        await Until(() => toggle.IsVisibleInTree(), "Restoring the scale");

        Scroll(90);
        await Traverse(true);
        await Capture("limit");
        var limit = Session[0].Navigation!.Value;
        Scroll(12);
        await Capture("limit-repeat");
        Require(Session[0].Navigation == limit && Session[0].EffectiveFieldOfView == original.EffectiveFieldOfView &&
            Math.Abs(limit.RangeKilometers / mpc - 1389.72) < 1e-8, "Extra wheel input changed the survey framing");
        using (var screen = Tree.Root.GetTexture().GetImage())
            screen.SavePng(Path.Combine(output, "space-limit-ui.png"));
        Scroll(-1);
        await Until(() => Session[0].Navigation!.Value.RangeKilometers < limit.RangeKilometers,
            "Reversing the wheel from the survey overview");
        Scroll(-90);
        await Traverse(false);
        await KeyPress(Key.Escape);
        await Capture("return");
        Require(Session[0].Epoch == original.Epoch && Session[0].Selection == original.Selection,
            "Wheel travel changed selection or epoch");

        async Task Traverse(bool outward)
        {
            int samples = 0, frames = 0;
            double previous = Session[0].Navigation!.Value.RangeKilometers;
            ulong began = Time.GetTicksMsec();
            var gpu = new List<double>();
            for (;;)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                var pose = Session[0].Navigation!.Value;
                double range = pose.RangeKilometers;
                Require(Time.GetTicksMsec() - began < 50000, $"Travel stalled at {range:G4}");
                Require(outward ? range >= previous : range <= previous, "Direction reversed unexpectedly");
                Require(renderer.NavigationCameraCurrent && renderer.GetViewport() == viewport &&
                    (pose.ResolvePlacement(snapshot, Session.DeltaT).Forward - attitude.Forward).Length < 1e-8,
                    "Viewport or attitude changed during travel");
                previous = range;
                double ms = RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid);
                if (ms > 0) gpu.Add(ms);
                if (frames++ % 6 == 0)
                {
                    using var frame = viewport.GetTexture().GetImage();
                    CheckLight(frame, range);
                    samples++;
                }
                if (outward ? range >= FlightZoom.MaxManualRange * (1 - 1e-12) : range <= 21100) break;
            }
            Require(samples >= 5, "Too few flight samples");
            gpu.Sort();
            GD.Print($"Flight outward={outward} frames={frames} samples={samples} ms={Time.GetTicksMsec() - began} " +
                $"GPU p50={gpu.ElementAtOrDefault(gpu.Count / 2):F2} p95={gpu.ElementAtOrDefault(gpu.Count * 95 / 100):F2}");
        }

        static void CheckLight(Image image, double range)
        {
            image.Convert(Image.Format.Rgb8);
            var bytes = image.GetData();
            int lit = 0;
            for (int i = 0; i < bytes.Length; i += 3)
                if (bytes[i] > 45 || bytes[i + 1] > 45 || bytes[i + 2] > 45)
                    if (++lit >= 24) return;
            Require(false, $"Empty frame at {range:G4} km, {lit} lit pixels");
        }

        void Scroll(int ticks, bool fine = false)
        {
            var button = ticks < 0 ? MouseButton.WheelUp : MouseButton.WheelDown;
            for (int i = 0; i < Math.Abs(ticks); i++)
            {
                using var down = MouseButtonAt(point, true, button);
                down.Factor = 1;
                down.ShiftPressed = fine;
                down.ButtonMask = 0;
                Tree.Root.PushInput(down, true);
                using var up = MouseButtonAt(point, false, button);
                Tree.Root.PushInput(up, true);
            }
        }

        async Task Capture(string name)
        {
            for (int i = 0; i < 6; i++)
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Require(viewport == renderer.GetViewport() && renderer.NavigationCameraCurrent, "Changed viewport at " + name);
            using var image = viewport.GetTexture().GetImage();
            Require(image.SavePng(Path.Combine(output, "space-" + name + ".png")) == Error.Ok, "Cannot save " + name);
            GD.Print($"Manual {name} km={Session[0].Navigation!.Value.RangeKilometers:G5} GPU={RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid):F3}");
        }
    }
}
