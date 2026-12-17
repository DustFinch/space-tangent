// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;
using System.Text.Json;
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Core.Observing;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private string[] _startupArguments = [];

    private bool InspectStartupArchive()
    {
        _startupArguments = OS.GetCmdlineUserArgs();
        if (!_startupArguments.Contains("--inspect-legacy-recording", StringComparer.Ordinal))
            return false;
        try
        {
            string path = RequiredArgument("--inspect-legacy-recording");
            using var file = File.OpenRead(path);
            GD.Print(JsonSerializer.Serialize(LegacyFrameInspection.Inspect(file)));
            GetTree().Quit(0);
        }
        catch (Exception error) when (IsLoadError(error))
        {
            GD.Print("Could not inspect legacy frame recording: " + error.Message);
            GetTree().Quit(1);
        }
        return true;
    }

    private async Task RunStartupRecording()
    {
        try
        {
            if (_startupArguments.Contains("--startup-scenario", StringComparer.Ordinal) &&
                !LoadScenario(RequiredArgument("--startup-scenario")))
                throw new InvalidDataException(_status.Text);
            if (_startupArguments.Contains("--startup-legacy-settings", StringComparer.Ordinal))
                await ImportStartupSettings(RequiredArgument("--startup-legacy-settings"));
            ApplyStartupSkyLayers();
            ApplyStartupFinders();
            if (_startupArguments.Contains("--startup-save-default-views", StringComparer.Ordinal) && !SaveStartupWorkspace())
                throw new InvalidDataException(_status.Text);
            if (_startupArguments.Contains("--startup-save-scenario", StringComparer.Ordinal) &&
                !SaveScenario(RequiredArgument("--startup-save-scenario")))
                throw new InvalidDataException(_status.Text);
            if (_startupArguments.Contains("--startup-replay", StringComparer.Ordinal) &&
                !StartReplay(RequiredArgument("--startup-replay")))
                throw new InvalidDataException(_status.Text);
            if (_startupArguments.Contains("--startup-screenshot", StringComparer.Ordinal))
            {
                string screenshot = RequiredArgument("--startup-screenshot");
                if (Replaying)
                {
                    if (!_captureConnected)
                        throw new InvalidDataException("A rendered viewport is needed for a screenshot.");
                    _replay!.FinalCapture = CaptureNames.ResolvePath(screenshot);
                    while (Replaying)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }
                else if (!QueueScreenshot(screenshot))
                    throw new InvalidDataException(_status.Text);
            }
            if (_startupArguments.Contains("--startup-movie", StringComparer.Ordinal))
            {
                if (!double.TryParse(RequiredArgument("--startup-movie"), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out double duration) || !double.IsFinite(duration) || duration is < .1 or > 600)
                    throw new InvalidDataException("Movie duration must be .1–600 seconds.");
                if (!StartRecording((int)Math.Round(WindowRecording.FramesPerSecond * duration)))
                    throw new InvalidDataException(_status.Text);
            }
            if (!_startupArguments.Contains("--startup-exit", StringComparer.Ordinal))
                return;
            if (MovieActive || Replaying || _screenshotPath is not null)
            {
                // Movie finalization and replay are driven by the normal frame callbacks.
                while (MovieActive || _encoding is not null || Replaying || _screenshotPath is not null)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            GetTree().Quit(_captureFailed ? 1 : 0);
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = error.Message;
            GD.Print("Startup recording: " + error.Message);
            GetTree().Quit(1);
        }
    }

    internal async Task ImportStartupSettings(string path)
    {
        var session = Session!;
        var profile = LegacyObserverProfiles.Read(path, session[_active], session.DeltaT);
        if (profile.DisabledPacks is { } disabledPacks && !_localAddons.DisabledPacks.SequenceEqual(disabledPacks) &&
            !await ReloadAddOns(_localAddons with { DisabledPacks = disabledPacks.ToArray() }))
            throw new InvalidDataException("The archived pack preferences could not be applied.");
        var saved = AddonLoader.SavedEarthPlacePath();
        int sites = LegacySavedEarthPlaces.Merge(saved.Explicit ?? saved.User, profile.SavedSites);
        if (profile.DisabledPlugins is { } disabled && !_localAddons.DisabledPlugins.SequenceEqual(disabled))
        {
            var settings = _localAddons with { DisabledPlugins = disabled.ToArray() };
            _localAddonFile.Save(settings);
            _localAddons = settings;
            foreach (string id in disabled)
                if (_plugins.Remove(id, out var plugin))
                    plugin.Disable();
            UpdatePluginMenu();
        }
        var current = session.CaptureScenario(_active);
        ObserverView[] views = current.Views.ToArray();
        views[_active] = LegacyObserverProfiles.RestoreSurfaceBody(profile, session.World);
        ApplyScenario(current with
        {
            Views = Array.AsReadOnly(views), DeltaT = profile.DeltaT,
            NightMode = profile.NightMode ?? current.NightMode
        });
        if (sites > 0 && !await ReloadAddOns())
            throw new InvalidDataException("The archived sites were saved, but the add-ons could not be reloaded.");
        GD.Print($"Legacy observer profile applied to the active view. Added {sites} observing sites.");
    }

    private void ApplyStartupFinders()
    {
        bool telrad = _startupArguments.Contains("--startup-telrad", StringComparer.Ordinal);
        bool camera = _startupArguments.Contains("--startup-camera", StringComparer.Ordinal);
        if (!telrad && !camera)
            return;
        var session = Session!;
        var optics = session[_active].Optics ?? new(ObserverOpticsLibrary.Default, false);
        var finders = optics.Finders.GetValueOrDefault();
        if (camera)
        {
            if (!int.TryParse(RequiredArgument("--startup-camera"), NumberStyles.None, CultureInfo.InvariantCulture, out int index) ||
                !Enum.IsDefined((CameraSensorPreset)index))
                throw new InvalidDataException("Camera sensor index must be from 0 to 4.");
            finders = finders with { Sensor = (CameraSensorPreset)index };
        }
        if (telrad)
            finders = finders with { Telrad = true };
        session.SetOptics(_active, optics with { Finders = finders.Visible ? finders : null });
        Refresh();
    }

    private void ApplyStartupSkyLayers()
    {
        var session = Session!;
        var previous = session[_active].Sky;
        var sky = previous;
        if (_startupArguments.Contains("--startup-sky-culture", StringComparer.Ordinal))
        {
            string id = RequiredArgument("--startup-sky-culture");
            var culture = _brightSky?.Cultures.Find(id);
            if (culture is null && id != "default")
                throw new InvalidDataException($"Unknown local sky culture {id}.");
            sky = sky with { CultureId = culture?.Id, Constellations = true };
        }
        if (_startupArguments.Contains("--startup-sky-names", StringComparer.Ordinal))
        {
            if (!Enum.TryParse(RequiredArgument("--startup-sky-names"), ignoreCase: true, out SkyCultureNames names) || !Enum.IsDefined(names))
                throw new InvalidDataException("Sky names require International, Native or Russian.");
            sky = sky with { CultureNames = names, Labels = true };
        }
        if (_startupArguments.Contains("--startup-constellation-art", StringComparer.Ordinal))
            sky = sky with { ConstellationArt = true };
        if (_startupArguments.Contains("--startup-sky-survey", StringComparer.Ordinal))
        {
            string id = RequiredArgument("--startup-sky-survey");
            if (id != "none" && _brightSky?.Surveys.HasSurvey(id) != true)
                throw new InvalidDataException($"Unknown local sky survey {id}.");
            sky = sky with { SurveyId = id == "none" ? null : id };
        }
        if (_startupArguments.Contains("--startup-sky-survey-brightness", StringComparer.Ordinal))
        {
            if (!double.TryParse(RequiredArgument("--startup-sky-survey-brightness"), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out double brightness) || brightness is not (>= 0 and <= 2))
                throw new InvalidDataException("Sky survey brightness requires a value from 0 to 2.");
            sky = sky with { SurveyBrightness = brightness };
        }
        if (sky != previous)
        {
            session.SetSkyLayers(_active, sky);
            Refresh();
        }
    }

    private string RequiredArgument(string name)
    {
        int at = Array.IndexOf(_startupArguments, name);
        if (at < 0 || at + 1 >= _startupArguments.Length || _startupArguments[at + 1].StartsWith("--", StringComparison.Ordinal))
            throw new FormatException($"{name} needs a value.");
        return _startupArguments[at + 1];
    }
}
