// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Core.Ephemerides;

namespace SpaceTangent.Godot.Tests;

public partial class WorkspaceInputSmoke
{
    private async Task ExerciseGallery(string directory)
    {
        string output = System.Environment.GetEnvironmentVariable("SPACETANGENT_JOURNEY_CAPTURE") ?? directory;
        Directory.CreateDirectory(output);
        Require(Session[0].Selection == SolarSystemSample.EarthId && _scene.Renderer(0).NavigationCameraCurrent,
            "The gallery must not replace the first perspective view of Earth.");
        foreach (var (w, h, scale) in new[] { (1280, 720, 1f), (1920, 1080, 1f), (1920, 1080, 1.5f) })
        {
            Tree.Root.Size = new(w, h);
            Tree.Root.ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
            Tree.Root.ContentScaleSize = new((int)(w / scale), (int)(h / scale));
            string label = $"{w}-{(int)(scale * 100)}";
            await CaptureGallery(output, "start-" + label);
            // Resizing changes perspective scale. Compare at the same viewport size.
            var original = Session.CaptureScenario(0);
            foreach (string id in new[] { "ShowJourneys", "FlyFreely", "ObservatoryMode", "OpenSceneFile" })
                Require(Find<Button>(id).IsVisibleInTree(), "Missing workspace entry point " + id);
            await Click(Find<Button>("ShowJourneys"));
            await CaptureGallery(output, "gallery-" + label);
            var active = Find<PanelContainer>("JourneyGallery");
            Require(active.IsVisibleInTree() && Find<Button>("WatchEclipse").HasFocus(),
                $"The first gallery choice must be keyboard accessible at {label}. Visible={active.Visible}, focus={GetViewport().GuiGetFocusOwner()?.Name}");
            var bounds = active.GetGlobalRect();
            foreach (JourneyId id in Enum.GetValues<JourneyId>())
            {
                var card = Find<Button>("Watch" + id);
                Require(card.IsVisibleInTree() && bounds.Encloses(card.GetGlobalRect()) &&
                    Find<TextureRect>("Preview" + id).Texture is not null && Find<Label>("Availability" + id).Text.Length > 0,
                    $"Missing or clipped {id} preview at {label}.");
            }
            await KeyPress(Key.Tab);
            Require(Find<Button>("WatchHalley").HasFocus(), "Tab must move between cards.");
            await KeyPress(Key.Escape);
            Require(!active.Visible && Find<Button>("ShowJourneys").HasFocus(), "Escape must return to the opener.");
            RequireScenario(original, Session.CaptureScenario(0), "Browsing the gallery");
        }
        await Click(Find<Button>("ShowJourneys"));
        await KeyPress(Key.Enter);
        await Until(() => Session[0].Mode == CameraMode.Surface && Find<HSlider>("EclipseProgress").Value > 0,
            "Starting the featured eclipse directly from the gallery", 45);
        Require(Session[0].ObserverCamera.Site == SolarEclipseExperience.Dallas && Session[0].Selection == SolarSystemSample.SunId,
            "The featured eclipse must start in Dallas.");
        await KeyPress(Key.Space);
        Require(!Session[0].Playing && Find<Button>("PauseEclipse").Disabled, "The gallery must hand keyboard control to playback.");
        await CaptureGallery(output, "eclipse");
    }

    private async Task CaptureGallery(string output, string name)
    {
        for (int i = 0; i < 4; i++) await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var image = GetViewport().GetTexture().GetImage();
        Require(image.SavePng(Path.Combine(output, name + ".png")) == Error.Ok, "Saving gallery evidence.");
    }
}
