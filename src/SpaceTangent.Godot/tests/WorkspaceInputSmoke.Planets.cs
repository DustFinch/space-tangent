// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;

namespace SpaceTangent.Godot.Tests;

public partial class WorkspaceInputSmoke
{
    private async Task ExerciseGlobeProfile(string directory)
    {
        string output = System.Environment.GetEnvironmentVariable("SPACETANGENT_JOURNEY_CAPTURE") ?? directory;
        Directory.CreateDirectory(output);
        var epoch = JulianInstant.FromJulianDate(2451545, TimeScale.Tdb);
        string file = Path.Combine(directory, "globes.stscene");
        Tree.Root.Size = new(1920, 1080);
        foreach (var (left, right) in new[] { ("mars", "saturn"), ("mercury", "venus"), ("earth", "jupiter"), ("uranus", "neptune") })
        {
            var start = new ObserverView(epoch, CameraMode.Solar, new ObjectId("sol/earth"), false);
            ScenarioFile.Save(file, new([start, start], true, 0, 0, Session.DeltaT));
            Require(_scene.LoadScenario(file), "The two planetary views must load.");
            for (int i = 0; i < 2; i++)
            {
                Session.OpenSpaceView(i);
                Session.SelectObject(i, new ObjectId("sol/" + (i == 0 ? left : right)));
                Require(Session[i].Navigation?.Target == Session[i].Selection || Session.ToggleTracking(i), "The body must be trackable.");
                _scene.Seek(i, epoch);
            }
            await MeasureViews(output, left, right);
            for (int i = 0; i < 2; i++)
            {
                var renderer = _scene.Renderer(i);
                var id = Session[i].Selection!.Value;
                var globe = id == new ObjectId("sol/earth") ? renderer.EarthOrbitGlobe : renderer.ActivityGlobe(id);
                Require(globe.Visible && globe.Mesh is SphereMesh { RadialSegments: >= 128 } &&
                    renderer.GetViewport().Msaa3D == Viewport.Msaa.Msaa4X, "Resolve the nearby planet silhouette.");
                foreach (var layer in globe.GetChildren().OfType<MeshInstance3D>().Where(m => m.Mesh is SphereMesh))
                    Require(layer.Mesh == globe.Mesh, "Atmosphere and surface must share the same tessellation.");
            }
            using var frame = GetViewport().GetTexture().GetImage();
            Require(frame.SavePng(Path.Combine(output, left + "-" + right + ".png")) == Error.Ok, "Save the comparison.");
        }
    }

    private async Task MeasureViews(string output, params string[] labels)
    {
        var views = labels.Select((_, i) => _scene.Renderer(i).GetViewport()).ToArray();
        foreach (var view in views) RenderingServer.ViewportSetMeasureRenderTime(view.GetViewportRid(), true);
        var times = labels.Select(_ => new List<double>()).ToArray();
        for (int frame = 0; frame < 110; frame++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (frame < 30) continue;
            for (int i = 0; i < views.Length; i++)
            {
                double ms = RenderingServer.ViewportGetMeasuredRenderTimeGpu(views[i].GetViewportRid());
                if (double.IsFinite(ms) && ms > 0) times[i].Add(ms);
            }
        }
        for (int i = 0; i < views.Length; i++)
        {
            var view = views[i];
            using var image = view.GetTexture().GetImage();
            string stem = Path.Combine(output, labels[i]);
            Require(image.SavePng(stem + ".png") == Error.Ok, "Save the measured view.");
            Require(times[i].Count >= 60, "GPU timing queries unavailable.");
            File.WriteAllText(stem + ".json", System.Text.Json.JsonSerializer.Serialize(times[i]));
            times[i].Sort();
            GD.Print(FormattableString.Invariant($"GPU {labels[i]} {image.GetWidth()}x{image.GetHeight()} p50 {times[i][times[i].Count / 2]:F3} ms"));
            RenderingServer.ViewportSetMeasureRenderTime(view.GetViewportRid(), false);
        }
    }

    private async Task ExercisePlanetNavigation(string directory)
    {
        if (Session.ViewCount == 1)
            await KeyPress(Key.U, ctrl: true);
        Require(Session.ViewCount == 2, "The planetary regression needs two views.");
        if (Session.Synchronized)
        {
            var time = Find<Button>("TimeTab");
            if (!time.ButtonPressed)
                await Click(time);
            await Click(Find<CheckButton>("SyncViewTime"));
        }
        await Click(Find<SubViewportContainer>("ViewCanvas0"));
        var search = Find<Button>("SearchTab");
        if (!Find<VBoxContainer>("SearchPage").IsVisibleInTree())
            await Click(search);
        await FillField("ObjectQuery", "Earth");
        await Click(Result(new("sol/earth")));
        await FillField("ObjectQuery", "Saturn");
        await Click(Result(new("sol/saturn")), MouseButton.Right);
        var menu = Find<PopupMenu>("ObjectActions");
        await ChooseMenuItem(menu, 0);
        Require(Session[0].Selection == new ObjectId("sol/saturn") && Session.IsFlying(0) &&
            Session[0].Navigation?.Target == new ObjectId("sol/saturn"),
            "Right-click flight must replace the old Earth selection with Saturn.");
        await Until(() => !Session.IsFlying(0), "Flying to Saturn from search");
        await FlyTo(0, "Venus", new("sol/venus"));
        await FlyTo(1, "Neptune", new("sol/neptune"));
        var before = Session[1].Navigation;
        ObserverView left = Session[0];
        await Click(Find<Button>("AdvanceHour1"));
        Require(Session[0] == left && Session[1].Navigation is { Tracking: true } after &&
            after.AnchorKilometers != before!.Value.AnchorKilometers,
            "Tracking the outer planet must update its inertial position while preserving the inner view.");

        const string file = "venus-neptune.stscene";
        var expected = Session.CaptureScenario(1);
        await UseScenarioDialog("SaveScenario", 1, directory, file);
        RequireScenario(expected, ScenarioFile.Load(Path.Combine(directory, file)), "Saving both planetary cameras");
        await Click(Find<Button>("SplitViews"));
        await UseScenarioDialog("OpenScenario", 0, directory, file);
        RequireScenario(expected, Session.CaptureScenario(1), "Reopening both planetary cameras");
        Require(_scene.Renderer(0).PlanetGlobeTextured(new("sol/venus")) &&
            _scene.Renderer(1).PlanetGlobeTextured(new("sol/neptune")),
            "Both textured targets must be visible when reopening the scenario.");
        GD.Print("UI: flew to Venus and Neptune, tracked them at different epochs, and restored both cameras from disk");

        const string environment = "SPACETANGENT_PLANET_TEXTURES";
        string? previous = System.Environment.GetEnvironmentVariable(environment);
        _scene.SetMode(0, CameraMode.MarsTerrain);
        Require(_scene.Renderer(0).MarsTerrain is { Visible: true }, "The Olympus Mons preset must show relief.");
        try
        {
            string emptyPack = Path.Combine(directory, "empty-planet-pack");
            Directory.CreateDirectory(emptyPack);
            System.Environment.SetEnvironmentVariable(environment, emptyPack);
            Require(await _scene.ReloadAddOns() && !Session.World.HasMarsTerrain && Session[0].Mode == CameraMode.Solar &&
                _scene.Renderer(0).MarsTerrain is { Visible: false },
                "Losing the optional Mars grid must disable the preset and leave a usable overview.");
        }
        finally
        {
            System.Environment.SetEnvironmentVariable(environment, previous);
        }
        Require(await _scene.ReloadAddOns() && Session.World.HasMarsTerrain, "Restoring the Mars pack must republish the preset.");
        _scene.SetMode(0, CameraMode.MarsTerrain);
        Require(_scene.Renderer(0).MarsTerrain is { Visible: true }, "Reloaded relief must be visible on reentering Olympus Mons.");
        GD.Print("UI: missing local Mars relief fell back to the overview and was restored by reloading the pack");

        if (System.Environment.GetEnvironmentVariable("SPACETANGENT_NATURAL_BODIES_SMOKE") == "1")
        {
            await FlyTo(0, "Titan", new("sol/titan"));
            _scene.Seek(1, JulianInstant.FromJulianDate(2460600.5008, TimeScale.Tdb));
            await FlyTo(1, "Vesta", new("sol/vesta"));
            var beforeStep = Session[1].Navigation;
            await Click(Find<Button>("AdvanceHour1"));
            Require(Session[1].Navigation is { Tracking: true } moved && moved.AnchorKilometers != beforeStep!.Value.AnchorKilometers,
                "Tracking a sampled minor body must advance its interpolated state.");
            var natural = Session.CaptureScenario(1);
            const string naturalScene = "titan-vesta.stscene";
            await UseScenarioDialog("SaveScenario", 1, directory, naturalScene);
            RequireScenario(natural, ScenarioFile.Load(Path.Combine(directory, naturalScene)), "Saving a moon and a sampled minor body");
            await UseScenarioDialog("OpenScenario", 0, directory, naturalScene);
            RequireScenario(natural, Session.CaptureScenario(1), "Reopening a moon and a sampled minor body");
            GD.Print("UI: tracked Titan and Vesta in independent views and restored both from disk");
        }

        async Task FlyTo(int index, string name, ObjectId id)
        {
            await Click(Find<SubViewportContainer>($"ViewCanvas{index}"));
            var search = Find<Button>("SearchTab");
            if (!search.ButtonPressed)
                await Click(search);
            await FillField("ObjectQuery", name);
            await Click(Result(id));
            await Click(Find<Button>("GoToObject"));
            Require(Session.IsFlying(index), $"The search result for {name} must start a flight.");
            await Until(() => !Session.IsFlying(index), $"Flying to {name}");
            Require(Session[index].Navigation?.Target == id && _scene.Renderer(index).PlanetGlobeTextured(id),
                $"The flight must reach the textured body for {name}.");
            await Click(Find<Button>("TrackObject"));
            Require(Session[index].Navigation is { Tracking: true, Target: { } target } && target == id,
                $"The camera must track {name}.");
        }
    }
}
