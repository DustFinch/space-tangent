// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Time;
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class GuidedSkyTests
{
    private static SimulationSession Create() => new(new(new SharedClockTests.StaticEphemeris(), []),
        JulianInstant.FromJulianDate(2451545, TimeScale.Tdb), DeltaTModel.MorrisonStephenson2004);

    [Theory]
    [InlineData(GuidedSky.Comet)]
    [InlineData(GuidedSky.Eclipse)]
    [InlineData(GuidedSky.MissionOverview)]
    [InlineData(GuidedSky.Mission)]
    public void SceneFilesAndSplitCopiesExcludeTemporaryPresentationLayers(GuidedSky mode)
    {
        var session = Create();
        var original = new SkyLayerSettings { HideCometTails = true, HideOrbits = true };
        session.SetSkyLayers(0, original);
        session.ShowGuidedSky(0, mode);
        var preview = session[0].Sky;
        Assert.Equal(mode is GuidedSky.Eclipse or GuidedSky.Comet, preview.HideClouds);
        Assert.Equal(mode != GuidedSky.Comet, preview.HideCometTails);
        Assert.Equal(mode != GuidedSky.MissionOverview, preview.HideOrbits);
        Assert.Equal(mode == GuidedSky.MissionOverview, preview.Labels);
        Assert.Equal(mode != GuidedSky.Eclipse, preview.Stars);
        Assert.Equal(original, session.CaptureScenario(0).Views[0].Sky);
        session.Split();
        Assert.Equal(original, session[1].Sky);
        session.ClearGuidedSky();
        Assert.Equal(original, session[0].Sky);
    }

    [Fact]
    public void ARepeatedFrameKeepsManualEditsAndSwitchingDestinationsDropsUnrelatedOverrides()
    {
        var session = Create();
        session.Split();
        var other = session[1];
        session.ShowGuidedSky(0, GuidedSky.Volume);
        Assert.True(session[0].Sky.LiveGalaxies);
        session.SetSkyLayers(0, session[0].Sky with { DeepSky = false, GalaxyQuality = GalacticVolumeQuality.Fast });
        session.ShowGuidedSky(0, GuidedSky.Volume);
        Assert.False(session[0].Sky.DeepSky);
        session.SetSkyLayers(0, session[0].Sky with { DeepSky = true });
        session.ShowGuidedSky(0, GuidedSky.Compact);
        Assert.False(session[0].Sky.LiveGalaxies);
        Assert.False(session[0].Sky.HideClouds);
        Assert.Equal(CompactRenderQuality.Balanced, session[0].Sky.CompactQuality);
        session.SetSkyLayers(0, session[0].Sky with { CompactQuality = CompactRenderQuality.Detailed });
        session.ClearGuidedSky();
        Assert.Equal(new SkyLayerSettings
        {
            DeepSky = true, GalaxyQuality = GalacticVolumeQuality.Fast, CompactQuality = CompactRenderQuality.Detailed
        }, session[0].Sky);
        Assert.Equal(other, session[1]);
    }

    [Theory]
    [InlineData(GuidedSky.Compact)]
    [InlineData(GuidedSky.Volume)]
    public void SavedDestinationsAndReloadKeepTheRendererAndReleaseTheOldTransport(GuidedSky mode)
    {
        var session = Create();
        session.ShowGuidedSky(0, mode);
        var display = session[0].Sky;
        var saved = session.CaptureScenario(0);
        Assert.Equal(display, saved.Views[0].Sky);
        Assert.True(session.TryReplaceWorld(Create().World));
        session.ClearGuidedSky();
        Assert.Equal(display, session[0].Sky);
        session.ShowGuidedSky(0, GuidedSky.Eclipse);
        session.RestoreScenario(saved);
        Assert.Equal(display, session[0].Sky);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReturnToTheOriginalObserversAfterExploring(bool linked)
    {
        var session = Create();
        session.OpenSpaceView(0);
        session.Split();
        session.Synchronize(linked, 0);
        if (!linked) session.Seek(1, session[1].Epoch.AddSeconds(3600));
        int right = session.ViewIdentity(1);
        var before = session.CaptureScenario(1);
        var origin = session.CaptureJourneyOrigin(1);
        session.SetDeltaT(DeltaTModel.FixedOffset);
        session.ShowGuidedSky(0, GuidedSky.Comet);
        session.SetPlaying(0, true);
        session.RemoveView(1);
        session.Split();
        int extra = session.ViewIdentity(1);
        origin.Restore();
        Assert.Equal(before.Views.ToArray(), session.CaptureScenario(1).Views.ToArray());
        Assert.Equal(before.DeltaT, session.DeltaT);
        Assert.Equal(linked, session.Synchronized);
        Assert.Equal(1, session.IndexOfView(right));
        Assert.Equal(-1, session.IndexOfView(extra));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.CaptureJourneyOrigin(session.ViewCount));
    }

    [Fact]
    public void PreviewFollowsIdentityUntilRemovalOrClockModelChange()
    {
        var session = Create();
        session.Split();
        session.ShowGuidedSky(1, GuidedSky.Eclipse);
        session.RemoveView(0);
        Assert.True(session[0].Sky.HideClouds);
        session.SetDeltaT(DeltaTModel.FixedOffset);
        Assert.False(session[0].Sky.HideClouds);
        session.Split();
        session.ShowGuidedSky(1, GuidedSky.Eclipse);
        session.RemoveView(1);
        Assert.False(session[0].Sky.HideClouds);
        Assert.Throws<ArgumentOutOfRangeException>(() => session.ShowGuidedSky(0, (GuidedSky)99));
    }
}
