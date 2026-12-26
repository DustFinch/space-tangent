// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Addons;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Time;
using System.Globalization;
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class NewHorizonsExperienceTests
{
    [MissionDataFact]
    public void ShortRouteKeepsTheSameEpochsPointingAndFlybyTelemetry()
    {
        var world = World();
        var full = NewHorizonsExperience.Create(world);
        var brief = NewHorizonsExperience.Create(world, condensed: true);
        Assert.Equal(90, brief.Timeline.DurationSeconds);
        foreach (var seconds in new[] { 0, 10, 28, 43, 45, 72, 78, 84, 90 })
        {
            var sample = brief.ViewAt(world, seconds);
            Assert.Equal(full.ViewAt(world, seconds * 10), sample);
            var snapshot = world.Graph.Evaluate(sample.Epoch);
            Assert.True(snapshot.TryState(brief.Spacecraft, out var craft));
            Assert.True(snapshot.TryState(sample.LookingAt, out var body));
            Assert.Equal((craft - body).VelocityKilometersPerSecond.Length, sample.RelativeSpeedKilometersPerSecond, 8);
        }
        Assert.Equal(0, brief.ViewAt(world, 28).SecondsToEncounter);
        Assert.Equal(0, brief.ViewAt(world, 78).SecondsToEncounter);
        Assert.True(brief.ViewAt(world, 45).SecondsToEncounter > 0);
        Assert.True(brief.ViewAt(world, 84).SecondsToEncounter < 0);
    }

    [MissionDataFact]
    public void ImportedMissionMatchesIndependentNativeSpiceReferenceStates()
    {
        var world = World(); var journey = NewHorizonsExperience.Create(world);
        string path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "new-horizons-reference.csv");
        int count = 0;
        foreach (string line in File.ReadLines(path).Where(line => !line.StartsWith('#')))
        {
            double[] values = line.Split(',').Select(value => double.Parse(value, CultureInfo.InvariantCulture)).ToArray();
            var snapshot = world.Graph.Evaluate(JulianInstant.FromJulianDate(values[0], TimeScale.Tdb));
            Assert.True(snapshot.TryState(journey.Spacecraft, out var state));
            Assert.InRange((state.PositionKilometers - new Vector3d(values[1], values[2], values[3])).Length, 0, .001);
            Assert.InRange((state.VelocityKilometersPerSecond - new Vector3d(values[4], values[5], values[6])).Length, 0, 1e-8);
            count++;
        }
        Assert.Equal(4, count);
    }

    [MissionDataFact]
    public void ReconstructedTransferHasFiniteOnboardCamerasAndRealEncounterDistances()
    {
        var world = World(); var journey = NewHorizonsExperience.Create(world);
        Assert.Equal(900, journey.Timeline.DurationSeconds);
        Assert.Equal(NewHorizonsExperience.JupiterEncounter, journey.Timeline.At(280).Epoch);
        Assert.Equal(NewHorizonsExperience.PlutoEncounter, journey.Timeline.At(780).Epoch);
        Assert.True(Difference(journey.Timeline.At(500).Epoch!.Value, journey.Timeline.At(499).Epoch!.Value) >
            Difference(journey.Timeline.At(780).Epoch!.Value, journey.Timeline.At(779).Epoch!.Value) * 100);
        for (int seconds = 0; seconds <= 900; seconds += 5)
        {
            var view = journey.ViewAt(world, seconds);
            Assert.True(view.Camera.IsValid());
            Assert.Equal(journey.Spacecraft, view.Camera.Target);
            Assert.True(view.Camera.Tracking);
            Assert.InRange(view.FieldOfViewDegrees, 5, 55);
            var snapshot = world.Graph.Evaluate(view.Epoch);
            Assert.True(snapshot.TryState(journey.Spacecraft, out var craft));
            Assert.True(snapshot.TryState(view.LookingAt, out var planet));
            var pose = view.Camera.Placement!.Value;
            var eye = view.Camera.AnchorKilometers + pose.OffsetKilometers;
            Assert.InRange((eye - craft.PositionKilometers).Length, .02499, .02501);
            var targetRay = planet.PositionKilometers - eye;
            if (!view.Turning) Assert.InRange(Vector3d.Dot(targetRay / targetRay.Length, pose.Forward), .999999999, 1.000000001);
        }
        Assert.InRange(journey.ViewAt(world, 280).DistanceKilometers, 2.2e6, 2.4e6);
        var pluto = journey.ViewAt(world, 780);
        Assert.InRange(pluto.DistanceKilometers - world.TargetRadiusKilometers(NaturalBodyCatalogue.PlutoId), 12_000, 13_000);
        Assert.Equal(9, journey.OverviewPaths.Count);
        var trajectory = journey.OverviewPaths[0].PointsKilometers;
        Assert.Equal(257, trajectory.Count);
        Assert.Equal(journey.ViewAt(world, 0).Camera.AnchorKilometers, trajectory[0]);
        Assert.Equal(journey.ViewAt(world, 900).Camera.AnchorKilometers, trajectory[^1]);
        Assert.All(journey.OverviewPaths, path => Assert.All(path.PointsKilometers, point => Assert.True(point.IsFinite)));
        foreach (double boundary in new[] { 90d, 100, 110, 420, 430, 440 })
        {
            var before = journey.ViewAt(world, boundary - .001); var after = journey.ViewAt(world, boundary + .001);
            Assert.InRange(Vector3d.Dot(before.Camera.Placement!.Value.Forward, after.Camera.Placement!.Value.Forward), .999999, 1.000000001);
            Assert.InRange(Math.Abs(before.FieldOfViewDegrees - after.FieldOfViewDegrees), 0, .01);
        }
    }

    [MissionDataFact]
    public void JourneyCameraPreservesIndependentViewsAndHonoursSynchronizedClocks()
    {
        var world = World(); var journey = NewHorizonsExperience.Create(world);
        var session = new SimulationSession(world, journey.Timeline.At(0).Epoch!.Value, DeltaTModel.MorrisonStephenson2004);
        session.Split(); session.Synchronize(false, 0); session.Step(1, 86400);
        var other = session[1]; var before = session.CaptureScenario(0);
        var view = journey.ViewAt(world, 780);
        session.OpenJourneyCamera(0, view.Epoch, view.Camera, view.FieldOfViewDegrees);
        Assert.Equal(other, session[1]);
        Assert.Equal(view.Camera, session[0].Navigation);
        Assert.Equal(view.Epoch, session[0].Epoch);
        Assert.Equal(DeltaTModel.MorrisonStephenson2004, session.DeltaT);
        Assert.False(session[0].Playing);
        session.Synchronize(true, 0);
        view = journey.ViewAt(world, 280);
        session.OpenJourneyCamera(0, view.Epoch, view.Camera, view.FieldOfViewDegrees);
        Assert.Equal(session[0].Epoch, session[1].Epoch);
        Assert.Equal(other.ObserverCamera, session[1].ObserverCamera);
        Assert.Equal(other.Navigation, session[1].Navigation);
        Assert.Equal(other.Selection, session[1].Selection);
        var valid = session.CaptureScenario(0);
        Assert.Throws<ArgumentOutOfRangeException>(() => session.OpenJourneyCamera(0, view.Epoch, view.Camera, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.OpenJourneyCamera(0, view.Epoch, view.Camera with { RangeKilometers = -1 }, 30));
        Assert.Throws<OperationUnavailableException>(() => session.OpenJourneyCamera(0, view.Epoch, view.Camera with { Target = new("missing") }, 30));
        Assert.Equal(valid.Views.ToArray(), session.CaptureScenario(0).Views.ToArray());
        Assert.NotEqual(before.Views[0].Epoch, session[0].Epoch);
    }

    [MissionDataFact]
    public void MissingMissionMissingPlutoCentreCancellationAndBadTimesCannotStart()
    {
        var world = World();
        Assert.Throws<OperationUnavailableException>(() => NewHorizonsExperience.Create(new(world.Ephemeris, [], planets: world.Planets)));
        Assert.Throws<OperationUnavailableException>(() => NewHorizonsExperience.Create(new(world.Ephemeris, [], bodyCatalog: world.SscBodies.Select(body => body.Definition))));
        Assert.Throws<OperationCanceledException>(() => NewHorizonsExperience.Create(world, new(true)));
        Assert.Throws<ArgumentNullException>(() => NewHorizonsExperience.Create(null!));
        var journey = NewHorizonsExperience.Create(world);
        foreach (double seconds in new[] { -1d, 901, double.NaN, double.PositiveInfinity })
            Assert.Throws<ArgumentOutOfRangeException>(() => journey.ViewAt(world, seconds));
    }

    [MissionDataFact]
    public void ADisconnectedTrajectoryCannotMoveEitherObserverOrPlaceTheCameraInsideAPlanet()
    {
        var source = World(); var definition = Assert.Single(source.SscBodies).Definition;
        bool available = true;
        var world = new SimulationWorld(source.Ephemeris, [], planets: source.Planets,
            bodyCatalog: [definition with { Sample = epoch => available ? definition.Sample(epoch) : null }]);
        var journey = NewHorizonsExperience.Create(world);
        var pose = journey.ViewAt(world, 780);
        var session = new SimulationSession(world, pose.Epoch, DeltaTModel.MorrisonStephenson2004);
        session.Split(); session.Synchronize(true, 0);
        var before = session.CaptureScenario(0);
        available = false;
        var missingEpoch = journey.Timeline.At(781).Epoch!.Value;
        Assert.Throws<OperationUnavailableException>(() => journey.ViewAt(world, 781));
        Assert.Throws<OperationUnavailableException>(() => session.OpenJourneyCamera(0, missingEpoch, pose.Camera, 35));
        Assert.Equal(before.Views.ToArray(), session.CaptureScenario(0).Views.ToArray());
        Assert.True(source.Graph.Evaluate(NewHorizonsExperience.PlutoEncounter).TryState(NaturalBodyCatalogue.PlutoId, out var pluto));
        var inside = new SimulationWorld(source.Ephemeris, [], planets: source.Planets,
            bodyCatalog: [definition with { Sample = _ => pluto }]);
        Assert.Throws<OperationUnavailableException>(() => journey.ViewAt(inside, 780));
    }

    private static double Difference(JulianInstant a, JulianInstant b) => (double)a.DifferenceNanoseconds(b) / JulianInstant.NanosecondsPerSecond;
    private static SimulationWorld World() => new(
        De440Ephemeris.Load(Environment.GetEnvironmentVariable("SPACETANGENT_DE440")!), [],
        planets: new(Environment.GetEnvironmentVariable("SPACETANGENT_NEW_HORIZONS_PLANETS")!),
        bodyCatalog: SscBodyCatalogue.Load(Environment.GetEnvironmentVariable("SPACETANGENT_NEW_HORIZONS")!));

    private sealed class MissionDataFactAttribute : FactAttribute
    {
        public MissionDataFactAttribute()
        {
            if (!File.Exists(Environment.GetEnvironmentVariable("SPACETANGENT_DE440")) ||
                !Directory.Exists(Environment.GetEnvironmentVariable("SPACETANGENT_NEW_HORIZONS")) ||
                !Directory.Exists(Environment.GetEnvironmentVariable("SPACETANGENT_NEW_HORIZONS_PLANETS")))
                Skip = "Set the pinned reconstructed mission kernels, planetary ephemeris and encounter centre data.";
        }
    }
}
