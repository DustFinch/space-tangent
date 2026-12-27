// SPDX-License-Identifier: GPL-2.0-or-later
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class JourneyCatalogueTests
{
    [Fact]
    public void TheGalleryCanExplainMissingInputsWithoutMovingAnObserver()
    {
        var session = SharedClockTests.Create();
        var before = session[0];
        var offers = JourneyOffer.Inspect(session.World, surface: true, lens: true);
        Assert.Equal(Enum.GetValues<JourneyId>(), offers.Select(x => x.Id));
        Assert.Equal(new double[] { 120, 120, 900, 240, 180, 120, 150, 720 }, offers.Select(x => x.Seconds));
        Assert.Equal(JourneyInput.Comet, offers.Single(x => x.Id == JourneyId.Halley).Input);
        Assert.Equal(JourneyInput.Mission, offers.Single(x => x.Id == JourneyId.NewHorizons).Input);
        Assert.True(offers.Single(x => x.Id == JourneyId.Eclipse).Available);
        Assert.True(offers.Single(x => x.Id == JourneyId.Evolution).Available);
        Assert.Equal(before, session[0]);
    }

    [Fact]
    public void MissingSurfaceAndLensResourcesAffectOnlyTheirOwnRoutes()
    {
        var world = SharedClockTests.Create().World;
        var offers = JourneyOffer.Inspect(world, surface: false, lens: false);
        Assert.Equal(2, offers.Count(x => x.Input == JourneyInput.Surface));
        Assert.Equal(JourneyInput.Lens, offers.Single(x => x.Id == JourneyId.BlackHole).Input);
        Assert.True(offers.Single(x => x.Id == JourneyId.Nebula).Available);
        Assert.True(offers.Single(x => x.Id == JourneyId.LocalGroup).Available);
    }
}
