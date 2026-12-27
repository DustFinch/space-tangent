// SPDX-License-Identifier: GPL-2.0-or-later
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class UniverseSurveyTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 26931)]
    [InlineData(2, 187800)]
    public void SurveyAddressesResolveForSelectionTrackingAndApproach(int shell, int row)
    {
        var session = SharedClockTests.Create();
        var id = UniverseSurvey.Target(shell, row);
        var snapshot = session.World.Graph.Evaluate(session[0].Epoch);
        session.OpenSpaceView(0);
        session.SelectObject(0, id);
        Assert.Equal(CatalogueKind.Galaxy, session.World.Catalogue.Find(id)!.Kind);
        Assert.True(session.World.TryNavigationState(id, snapshot, out var state, session.DeltaT));
        Assert.Equal(UniverseSurvey.Shell(shell)[row].Megaparsecs * UniverseJourney.Megaparsec +
            session.World.StellarOrigin, state.PositionKilometers);
        Assert.True(session.GoToSelection(0));
        Assert.True(session.World.TargetRadiusKilometers(id) > .009 * UniverseJourney.Megaparsec);
    }

    [Theory]
    [InlineData("survey/v1/0/792")]
    [InlineData("survey/v1/1/01")]
    [InlineData("survey/v1/2/9999999")]
    [InlineData("survey/v1/0/b")]
    [InlineData("survey/v2/0/0")]
    public void UnknownAddressesDoNotAliasRealObjects(string id) =>
        Assert.Null(UniverseSurvey.Find(new SpaceTangent.Contracts.ObjectId(id)));

    [Fact]
    public void TheThreeShellsCoverTheIntendedDistanceRanges()
    {
        Check(UniverseSurvey.Nearby, 792, .009, 11.001);
        Check(UniverseSurvey.Regional, 26932, 10.99, 140.01);
        Check(UniverseSurvey.Distant, 187801, 139.98, 565);
        static void Check(IReadOnlyList<SurveyGalaxy> field, int count, double min, double max)
        {
            Assert.Equal(count, field.Count);
            foreach (var galaxy in field)
                Assert.InRange(galaxy.Megaparsecs.Length, min, max);
        }
    }

    [Fact]
    public void NearbyGalaxiesIncludeTriangulumButNotTheFourVolumeCentres()
    {
        Assert.Contains(UniverseSurvey.Nearby, g => (g.Megaparsecs - new SpaceTangent.Contracts.Vector3d(.67, .29, .434)).Length < .01);
        Assert.DoesNotContain(UniverseSurvey.Nearby, g => (g.Megaparsecs - new SpaceTangent.Contracts.Vector3d(.568, .107, .508)).Length < .003);
    }

    [Fact]
    public void EquatorialStripContainsTheWallAndBothSurveyCapsHaveData()
    {
        var galaxies = UniverseSurvey.Distant;
        Assert.True(galaxies.Count(g => g.Megaparsecs.X < -260 && g.Megaparsecs.X > -360 &&
            Math.Abs(g.Megaparsecs.Y) < 160 && Math.Abs(g.Megaparsecs.Z) < 28) > 4000);
        Assert.True(galaxies.Count(g => g.Megaparsecs.X > 120) > 10000);
    }
}
