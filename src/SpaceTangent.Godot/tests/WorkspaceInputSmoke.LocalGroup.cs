// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Time;

namespace SpaceTangent.Godot.Tests;

public partial class WorkspaceInputSmoke
{
    private async Task ExerciseLocalGroupJourney(string directory)
    {
        string output = System.Environment.GetEnvironmentVariable("SPACETANGENT_JOURNEY_CAPTURE") ?? directory;
        Directory.CreateDirectory(output);
        Require(Session.World.Stellar.Stars.Count > 10_000, "The real HYG spatial catalogue must be installed for stellar parallax acceptance.");
        var epoch = JulianInstant.FromJulianDate(2455754.35, TimeScale.Tdb);
        string path = Path.Combine(directory, "local-group.stscene");
        ScenarioFile.Save(path, new([
            new(epoch, CameraMode.Solar, SolarSystemSample.EarthId, false),
            new(epoch.AddSeconds(3600), CameraMode.Satellites, Jason, false)], false, 0, 0, DeltaTModel.MorrisonStephenson2004));
        Require(_scene.LoadScenario(path), "The intergalactic workspace must open.");
        var other = Session[1]; var ground = Session[0].ObserverCamera;
        var story = new LocalGroupExperience(Session.World.StellarOrigin, Session.World.DeepSky);
        await Click(Find<Button>("JourneysTab"));
        var choice = Find<OptionButton>("JourneyChoice"); await Click(choice); await ChooseMenuItem(choice.GetPopup(), 2);
        await Click(Find<Button>("StartJourney"));
        await Until(() => Find<VBoxContainer>("JourneyChapters").GetChildCount() == story.Timeline.Chapters.Count, "Preparing Local Group flight");
        await Click(Find<Button>("PauseJourney"));
        var renderer = _scene.Renderer(0);
        RenderingServer.ViewportSetMeasureRenderTime(renderer.GetViewport().GetViewportRid(), true);
        ObjectId home = new("dso/milky-way"), satellite = new("dso/sagittarius-dsph");
        var frames = new Dictionary<string, Image>();
        try
        {
            foreach (var chapter in story.Timeline.Chapters)
            {
                await Click(Find<Button>("JourneyChapter_" + chapter.Id));
                Require(Session[0].Epoch == epoch && Session[1] == other && Session[0].ObserverCamera == ground &&
                    Session[0].Navigation == story.ViewAt(chapter.Seconds).Camera && renderer.LiveGalacticVolumeVisible,
                    "Each chapter must use the continuous physical coordinate frame while retaining both clocks and the remembered Earth site.");
                var image = await Capture(chapter.Id + ".png"); frames.Add(chapter.Id, image);
                if (chapter.Id == "lg-outside")
                {
                    Require(renderer.IsVolumetricGalaxy(home) && !renderer.DeepSkySpriteVisible(home),
                        "The live Milky Way must replace its catalogue sprite.");
                    if (Session.World.DeepSky.Find(satellite) is not null)
                        Require(renderer.DeepSkySpriteVisible(satellite), "The nearby Sagittarius dwarf must remain visible.");
                    GD.Print($"Milky Way GPU: catalogue={Session.World.DeepSky.Find(home) is not null}, sprite={renderer.DeepSkySpriteVisible(home)}, Sagittarius={renderer.DeepSkySpriteVisible(satellite)}.");
                }
                double mean = MeanLight(image);
                Require(mean > .004, $"The galaxy volume must be visible at {chapter.Id}, mean {mean:F5}.");
                if (chapter.Id == "lg-stars") Require(renderer.SpatialStarFieldVisible, "Nearby stars must use spatial parallax, not fixed Earth directions.");
                if (chapter.Id is "lg-outside" or "lg-group" or "lg-andromeda" or "lg-arrival" or "lg-home")
                {
                    var navigation = Session[0].Navigation;
                    await Click(Find<Button>("LayersTab"));
                    await Click(Find<CheckButton>("DeepSkyLayer"));
                    Require(!Session[0].Sky.DeepSky && Session[0].Sky.LiveGalaxies && Session[0].Navigation == navigation && !renderer.LiveGalacticVolumeVisible,
                        "Disabling deep sky must retain the identical camera and live-volume preference.");
                    Require(!renderer.IsVolumetricGalaxy(home), "A hidden sky must release the Milky Way volume.");
                    using var disabled = await Capture(chapter.Id + "-disabled.png");
                    double structure = StructureDifference(image, disabled);
                    Require(structure > .00001, $"The frame must contain spatial galaxy structure, not only a background: {chapter.Id}, {structure:F6}.");
                    await Click(Find<CheckButton>("DeepSkyLayer"));
                    Require(Session[0].Navigation == navigation && renderer.LiveGalacticVolumeVisible, "Restoring the layer must retain the camera.");
                    Require(renderer.IsVolumetricGalaxy(home) && !renderer.DeepSkySpriteVisible(home),
                        "Restoring deep sky must not reintroduce the Milky Way sprite.");
                    await Click(Find<Button>("JourneysTab"));
                    GD.Print($"Local Group structure: {chapter.Id}, centred image difference {structure:F6}.");
                }
                GD.Print($"Local Group GPU: {chapter.Id}, mean {mean:F5}, distance {story.ViewAt(chapter.Seconds).SolarDistanceLightYears:F1} ly.");
            }
            await Click(Find<Button>("JourneyChapter_lg-solar"));
            Require(Session[0].Navigation == story.ViewAt(0).Camera, "The first chapter must return to the Solar neighbourhood.");
            var scrub = Find<HSlider>("JourneyProgress");
            scrub.Value = 235;
            using var crossing = await Capture("ring-passage.png");
            scrub.Value = 185;
            using (await Capture("scrub-away.png")) { }
            scrub.Value = 235;
            using var replay = await Capture("ring-replay.png");
            double error = Difference(crossing, replay);
            Require(Session[0].Navigation == story.ViewAt(235).Camera && error < .001,
                $"Revisiting the dust ring changed position or brightness ({error}).");
            GD.Print($"M31 repeat mean absolute luminance difference {error:F6}.");
            Require(Difference(frames["lg-outside"], frames["lg-andromeda"]) > .01,
                "Milky Way and Andromeda viewpoints must produce different volume images.");
        }
        finally { foreach (var image in frames.Values) image.Dispose(); }
        await Click(Find<Button>("JourneyChapter_lg-outside"));
        var homeView = Session[0];
        await CheckQuality(milkyWay: true);
        await Click(Find<Button>("JourneyChapter_lg-andromeda"));
        await CheckQuality(milkyWay: false);
        using (var frame = _scene.GetViewport().GetTexture().GetImage()) frame.SavePng(Path.Combine(output, "local-group-workspace.png"));
        var progress = Find<HSlider>("JourneyProgress"); progress.Value = 120;
        await Click(Find<Button>("PlayJourney"));
        double previous = progress.Value; await Until(() => progress.Value > previous + .25, "Flying continuously between galaxy viewpoints");
        Require(renderer.LiveGalacticVolumeVisible && Session[0].Epoch == epoch && Session[1] == other, "A moving camera must not wait for a static sky-map bake or advance scientific time.");
        await Click(Find<Button>("PauseJourney"));
        await Click(Find<Button>("JourneyChapter_lg-arrival"));
        var saved = Session.CaptureScenario(0); ScenarioFile.Save(path, saved);
        await Click(Find<Button>("AddOnsTab")); await Click(Find<Button>("ReloadAddOns"));
        await Until(() => Find<Label>("WorkspaceStatus").Text.StartsWith(UI.WorkspaceText.Choose("Add-ons reloaded.", "Дополнения перечитаны."), StringComparison.Ordinal), "Reloading at Andromeda", 45);
        RequireScenario(saved, Session.CaptureScenario(0), "Reload with independent Andromeda/Jason cameras and Delta-T");
        Require(_scene.LoadScenario(path), "The intergalactic camera must reopen.");
        RequireScenario(saved, Session.CaptureScenario(0), "Intergalactic scene and per-view quality round trip");
        using var restored = await Capture("andromeda-restored.png");
        Require(renderer.LiveGalacticVolumeVisible, "The live volume must survive ordinary scene restore.");
        var cached = homeView with { Sky = homeView.Sky with { LiveGalaxies = false } };
        ScenarioFile.Save(path, new([cached, other], false, 0, 0, Session.DeltaT));
        Require(_scene.LoadScenario(path), "The same outside camera must open without a live journey.");
        await Until(() => renderer.GalacticSkyVisible && !renderer.LiveGalacticVolumeVisible, "Baking the Milky Way sky map", 60);
        using var baked = await Capture("milky-way-cached.png");
        Require(renderer.IsVolumetricGalaxy(home) && !renderer.DeepSkySpriteVisible(home),
            "The cached sky map must also replace the home galaxy sprite.");
        GD.Print("UI: Local Group, real HYG parallax, continuous live volumes, all scales/chapters, per-view quality, fixed epochs and reload/scene cameras/Delta-T passed.");

        async Task CheckQuality(bool milkyWay)
        {
            var quality = Find<OptionButton>("JourneyQuality");
            string prefix = milkyWay ? "milky-way-" : "";
            foreach (int index in new[] { 0, 2, 1 })
            {
                await Click(quality); await ChooseMenuItem(quality.GetPopup(), index);
                using var image = await Capture(prefix + "quality-" + index + ".png");
                var expected = index == 0 ? GalacticVolumeQuality.Fast :
                    index == 2 ? GalacticVolumeQuality.Detailed : GalacticVolumeQuality.Balanced;
                Require(Session[0].Sky.GalaxyQuality == expected && Session[1] == other,
                    "Volume quality belongs to the active observer.");
                if (milkyWay)
                    Require(renderer.LiveGalacticVolumeVisible && !renderer.DeepSkySpriteVisible(home) &&
                        Session[0].Navigation == homeView.Navigation && MeanLight(image) > .05,
                        "The Milky Way must remain resolved at every volume quality with the same camera.");
                double gpu = RenderingServer.ViewportGetMeasuredRenderTimeGpu(renderer.GetViewport().GetViewportRid());
                GD.Print($"Local Group {prefix}quality {index}: GPU {gpu:F3} ms.");
                if (gpu > 0) Require(gpu < 80, "The bounded interactive galaxy volume must fit its GPU budget on the acceptance machine.");
            }
        }

        async Task<Image> Capture(string filename)
        {
            for (int i = 0; i < 6; i++) await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var image = renderer.GetViewport().GetTexture().GetImage();
            Require(image.SavePng(Path.Combine(output, filename)) == Error.Ok, "The galaxy capture must save.");
            return image;
        }
        static double MeanLight(Image image)
        {
            double sum = 0; int count = 0;
            for (int y = 0; y < image.GetHeight(); y += 4) for (int x = 0; x < image.GetWidth(); x += 4)
            { sum += image.GetPixel(x, y).Luminance; count++; }
            return sum / count;
        }
        static double Difference(Image first, Image second)
        {
            double sum = 0; int count = 0;
            for (int y = 0; y < first.GetHeight(); y += 4) for (int x = 0; x < first.GetWidth(); x += 4)
            { sum += Math.Abs(first.GetPixel(x, y).Luminance - second.GetPixel(x, y).Luminance); count++; }
            return sum / count;
        }
        static double StructureDifference(Image first, Image second)
        {
            double offset = MeanLight(first) - MeanLight(second), sum = 0; int count = 0;
            for (int y = 0; y < first.GetHeight(); y += 2) for (int x = 0; x < first.GetWidth(); x += 2)
            { sum += Math.Abs(first.GetPixel(x, y).Luminance - second.GetPixel(x, y).Luminance - offset); count++; }
            return sum / count;
        }
    }
}
