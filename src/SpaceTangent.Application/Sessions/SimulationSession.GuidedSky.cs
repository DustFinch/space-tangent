// SPDX-License-Identifier: GPL-2.0-or-later
namespace SpaceTangent.Application;

public enum GuidedSky { Eclipse, Comet, Mission, MissionOverview, Volume, Compact }

public sealed partial class SimulationSession
{
    // A return point belongs to one live session. Unlike an imported file, its
    // view identities and implicit clock rates are already authoritative.
    public sealed class JourneyOrigin
    {
        private readonly SimulationSession _owner;
        private readonly SimulationWorld _world;
        private readonly int[] _identities;
        public SimulationScenario Scenario { get; }

        internal JourneyOrigin(SimulationSession session, int active)
        {
            _owner = session;
            _world = session.World;
            _identities = session._viewIds.ToArray();
            Scenario = session.CaptureScenario(active);
        }

        public void Restore()
        {
            if (!ReferenceEquals(_owner.World, _world))
                throw new InvalidOperationException("The journey catalogue has been replaced.");
            _owner.RestoreScenario(Scenario, _identities);
        }
    }

    public JourneyOrigin CaptureJourneyOrigin(int active)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(active);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(active, ViewCount);
        return new(this, active);
    }

    // A single transport owns one view. Keep the rendering overrides separate from
    // the observer's actual preferences, including when a view is copied or removed.
    private sealed record SkyPreview(int Identity, GuidedSky Kind, SkyLayerSettings Display);
    private SkyPreview? _preview;

    public void ShowGuidedSky(int view, GuidedSky kind)
    {
        int identity = ViewIdentity(view);
        if (_preview?.Identity == identity && _preview.Kind == kind) return;
        var sky = _views[view].Sky;
        var display = kind switch
        {
            GuidedSky.Eclipse => sky with { HideClouds = true },
            GuidedSky.Comet => sky with { Stars = true, HideClouds = true, HideCometTails = false },
            GuidedSky.Mission => sky with { Stars = true },
            GuidedSky.MissionOverview => sky with { Stars = true, Labels = true, HideOrbits = false },
            GuidedSky.Volume => sky with { Stars = true, DeepSky = true, LiveGalaxies = true },
            GuidedSky.Compact => sky with
            {
                Stars = true, DeepSky = true,
                CompactEmission = sky.CompactEmission ?? CompactEmissionMode.Illustrative,
                CompactQuality = sky.CompactQuality ?? CompactRenderQuality.Balanced
            },
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        _preview = new(identity, kind, display);
    }

    public void ClearGuidedSky(bool keepDestination = false)
    {
        if (_preview is null) return;
        int index = IndexOfView(_preview.Identity);
        if (keepDestination && index >= 0) _views[index] = SceneView(index);
        _preview = null;
    }

    private ObserverView DisplayView(int index) =>
        _preview is { } preview && preview.Identity == ViewIdentity(index)
            ? _views[index] with { Sky = preview.Display } : _views[index];

    // A saved camera inside a volume or next to a lens needs its renderer.
    // Temporary weather, comet tails and overview labels stay out of scene files.
    private ObserverView SceneView(int index) =>
        _preview?.Kind is GuidedSky.Volume or GuidedSky.Compact ? DisplayView(index) : _views[index];

    public void SetSkyLayers(int view, SkyLayerSettings sky)
    {
        var observer = _views[view];
        if (_preview is { } preview && preview.Identity == ViewIdentity(view))
        {
            var display = preview.Display;
            var saved = observer.Sky;
            _preview = preview with { Display = sky };
            // Only edits to the displayed values should change the corresponding
            // preference. This also handles a user flipping a setting off and on.
            sky = sky with
            {
                Stars = sky.Stars == display.Stars ? saved.Stars : sky.Stars,
                Labels = sky.Labels == display.Labels ? saved.Labels : sky.Labels,
                DeepSky = sky.DeepSky == display.DeepSky ? saved.DeepSky : sky.DeepSky,
                LiveGalaxies = sky.LiveGalaxies == display.LiveGalaxies ? saved.LiveGalaxies : sky.LiveGalaxies,
                HideOrbits = sky.HideOrbits == display.HideOrbits ? saved.HideOrbits : sky.HideOrbits,
                HideClouds = sky.HideClouds == display.HideClouds ? saved.HideClouds : sky.HideClouds,
                HideCometTails = sky.HideCometTails == display.HideCometTails ? saved.HideCometTails : sky.HideCometTails,
                CompactEmission = sky.CompactEmission == display.CompactEmission ? saved.CompactEmission : sky.CompactEmission,
                CompactQuality = sky.CompactQuality == display.CompactQuality ? saved.CompactQuality : sky.CompactQuality
            };
        }
        _views[view] = observer with { Sky = sky };
    }
}
