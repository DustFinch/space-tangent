// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Time;
using SpaceTangent.Godot.Simulation;

namespace SpaceTangent.Godot.Tests;

public partial class EarthOrbitProbe
{
    private async Task ExercisePlanetActivity(SolarSystemScene scene, JulianInstant epoch, string directory)
    {
        if (DisplayServer.GetName() == "headless") throw new InvalidOperationException("This probe needs a GPU.");
        var snapshot = scene.Session!.World.Graph.Evaluate(epoch);
        foreach (var (id, body) in PlanetActivity.Bodies)
        {
            if (!snapshot.TryState(id, out var state) || snapshot.SolarSystem is not { } solar)
                throw new InvalidOperationException($"Missing state for {id}.");
            var sun = (solar.Sun - state).PositionKilometers;
            sun /= sun.Length;
            var pole = snapshot.TryOrientation(id, out var frame) ? frame.ToWorld.Z : new Vector3d(0,0,1);
            var east = Vector3d.Cross(sun, pole);
            east /= east.Length;
            var outward = sun + east * .41 + pole * (body switch { 699 => .63, 602 => -.21, _ => .10 });
            outward /= outward.Length;
            var up = pole - outward * Vector3d.Dot(outward, pole);
            foreach (var (name, range) in new[] { ("near", 2.85), ("middle", 7.5), ("far", 80.0) })
            {
                string key = id.Value[4..] + "-" + name;
                double distance = NavigationCamera.BodyRadiusKilometers(id) * (body == 602 && name == "near" ? 3.85 : range);
                var pose = new NavigationCamera(state.PositionKilometers, distance, 0, 0, id, true)
                    { Placement = new(outward * distance, outward * -1, up / up.Length) };
                var observer = new ObserverView(epoch, CameraMode.Solar, id, false)
                    { Navigation = pose, FieldOfViewDegrees = 54 };
                string path = Path.Combine(directory, key + ".stscene");
                ScenarioFile.Save(path, new([observer], false, 0, 0, DeltaTModel.MorrisonStephenson2004));
                if (!scene.LoadScenario(path)) throw new InvalidOperationException($"Invalid pose for {key}.");
                var renderer = scene.Renderer(0);
                var globe = renderer.ActivityGlobe(id);
                if (!globe.Visible || globe.MaterialOverride is not ShaderMaterial surface ||
                    surface.GetShaderParameter("activity_body").AsInt32() != body)
                    throw new InvalidOperationException($"Missing activity shader for {key}.");
                var viewport = (SubViewport)renderer.GetViewport();
                var container = viewport.GetParent<SubViewportContainer>();
                container.Stretch = false;
                viewport.Size = new(960, 540);
                viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
                for (int i = 0; i < 4; i++) await Frame();
                if (body is 499 or 699)
                {
                    int segments = ((SphereMesh)globe.Mesh).RadialSegments;
                    if (name == "near" && (segments < 256 || viewport.Msaa3D != Viewport.Msaa.Msaa4X) ||
                        name == "far" && (segments > 64 || viewport.Msaa3D != Viewport.Msaa.Disabled))
                        throw new InvalidOperationException($"Unexpected silhouette quality for {key}: {segments}, {viewport.Msaa3D}.");
                }
                using var active = viewport.GetTexture().GetImage();
                if (active.GetSize() != viewport.Size || active.SavePng(Path.ChangeExtension(path, ".png")) != Error.Ok)
                    throw new IOException($"Could not capture {key}.");
                var frames = new double[24];
                var timer = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < frames.Length; i++)
                {
                    await Frame();
                    frames[i] = timer.Elapsed.TotalMilliseconds;
                    timer.Restart();
                }
                Array.Sort(frames);
                using var paused = viewport.GetTexture().GetImage();
                int unstable = CountChanges(active, paused);
                GD.Print(FormattableString.Invariant($"Activity {key}: median={frames[12]:F2} p95={frames[22]:F2} ms paused={unstable}"));
                if (unstable > 4) throw new InvalidOperationException($"Animation leaked into pause at {key}.");
                if (name != "near") continue;
                float initial = surface.GetShaderParameter("activity_phase").AsSingle();
                scene.Seek(0, epoch.AddSeconds(1070));
                if (initial == surface.GetShaderParameter("activity_phase").AsSingle())
                    throw new InvalidOperationException($"Time did not reach {id}.");
                scene.Seek(0, epoch);
                if (initial != surface.GetShaderParameter("activity_phase").AsSingle())
                    throw new InvalidOperationException($"Time did not rewind at {id}.");
                surface.SetShaderParameter("activity_phase", initial + 1.1f);
                var vents = globe.GetChildren().OfType<MeshInstance3D>()
                    .Where(node => node.Mesh is CylinderMesh && node.Visible).ToArray();
                if (body is 501 or 602)
                {
                    if (vents.Length != (body == 501 ? 4 : 5)) throw new InvalidOperationException($"Missing vents on {key}.");
                    ((ShaderMaterial)vents[0].MaterialOverride).SetShaderParameter("phase", initial + 1.1f);
                }
                await Frame();
                using var shifted = viewport.GetTexture().GetImage();
                int moved = CountChanges(active, shifted);
                scene.Session!.SetSkyLayers(0, scene.Session[0].Sky with { HideClouds = true });
                scene.Seek(0, epoch);
                await Frame();
                using var clear = viewport.GetTexture().GetImage();
                if (clear.SavePng(Path.Combine(directory, key + "-clear.png")) != Error.Ok)
                    throw new IOException("Could not save the inactive layer.");
                int changed = CountChanges(active, clear);
                GD.Print($"Activity {id.Value} phase pixels={moved} layer pixels={changed}.");
                if (moved < 4 || changed < 25 || vents.Any(v => v.Visible))
                    throw new InvalidOperationException($"No visible activity on {id}.");
            }
        }
        await ExerciseSaturnRingAtmosphere(scene, epoch, directory);
        var saturn = PlanetCatalogue.SaturnId;
        if (!snapshot.TryState(saturn, out var ringCenter) || !snapshot.TryOrientation(saturn, out var rotation))
            throw new InvalidOperationException("Missing ring frame.");
        var normal = rotation.ToWorld.Z;
        var sunlight = (snapshot.SolarSystem!.Value.Sun - ringCenter).PositionKilometers;
        var radial = Vector3d.Cross(normal, sunlight);
        radial /= radial.Length;
        var eye = radial * 112000 + normal * 5400;
        var camera = new NavigationCamera(ringCenter.PositionKilometers, eye.Length, 0, 0, saturn, true)
            { Placement = new(eye, normal * -1, radial) };
        scene.Session!.OpenJourneyCamera(0, epoch, camera, 60);
        scene.Seek(0, epoch);
        var rings = scene.Renderer(0).GetChildren().OfType<MeshInstance3D>().Single(m => m.Visible &&
            m.Mesh is ImmediateMesh && m.Mesh.SurfaceGetMaterial(0) is ShaderMaterial shader &&
            shader.Shader.ResourcePath.EndsWith("planet_rings.gdshader", StringComparison.Ordinal));
        var ringMaterial = (ShaderMaterial)rings.Mesh.SurfaceGetMaterial(0);
        await Frame();
        using var band = scene.Renderer(0).GetViewport().GetTexture().GetImage();
        if (band.SavePng(Path.Combine(directory, "saturn-resolved-rings.png")) != Error.Ok)
            throw new IOException("Could not save ring detail.");
        ringMaterial.SetShaderParameter("close_detail", 0.0f);
        await Frame();
        using var smooth = scene.Renderer(0).GetViewport().GetTexture().GetImage();
        int resolved = CountChanges(band, smooth);
        GD.Print($"Resolved Saturn ring pixels={resolved}.");
        if (resolved < 200) throw new InvalidOperationException("Close ring detail was not resolved.");

        async Task Frame()
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }

        static int CountChanges(Image a, Image b)
        {
            int changes = 0;
            for (int y = 0; y < a.GetHeight(); y++)
            for (int x = 0; x < a.GetWidth(); x++)
                if (Math.Abs(a.GetPixel(x,y).Luminance - b.GetPixel(x,y).Luminance) > .006f) changes++;
            return changes;
        }
    }
}
