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
                    Session.SelectObject(0, id);
                    GD.Print($"Picked {id.Value} at {pixel}");
                    picked = true;
                    break;
                }
                Require(picked, "Cannot pick a visible point in " + name);
                Session.SelectObject(0, original.Selection!.Value);
            }
            var camera = Session[0].Navigation!.Value;
            Require((camera.ResolvePlacement(snapshot, Session.DeltaT).Forward - attitude.Forward).Length < 1e-10 &&
                camera.AnchorKilometers == start.AnchorKilometers && Session[0].Epoch == original.Epoch,
                "Manual travel changed direction, pivot or clock at " + name);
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
