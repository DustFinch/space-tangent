// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class FreeFlightScaleTests
{
    [Fact]
    public void StandaloneFlightHasSelectableStarsWithMeasuredParallax()
    {
        var session = SharedClockTests.Create();
        var field = FlightStars.For(session.World);
        Assert.Equal(17525, field.Stars.Count);
        foreach (var prefix in new[] { "hip/", "hyg/" })
        {
            var row = field.Stars.First(item => item.Id.Value.StartsWith(prefix, StringComparison.Ordinal));
            Assert.Equal(row.Name, session.World.Catalogue.Find(FlightStars.Target(field, row.Id))?.Name);
        }
        var star = field.Stars.MinBy(row => row.DistanceParsecs)!;
        var id = FlightStars.Target(field, star.Id);
        Assert.StartsWith("flight/", id.Value);
        session.SelectObject(0, id);
        var snapshot = session.World.Graph.Evaluate(session[0].Epoch);
        Assert.True(session.World.TryNavigationState(id, snapshot, out var state, session.DeltaT));
        Assert.Equal(star.StateAt(snapshot.Epoch).PositionKilometers + session.World.StellarOrigin, state.PositionKilometers);
        Assert.Equal(star.RadiusKilometers, session.World.TargetRadiusKilometers(id));
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void CrossingTheSurveyAndReturningKeepsThePivotAndOrientation(int hz)
    {
        var session = SharedClockTests.Create();
        session.OpenSpaceView(0);
        session.StartFreeFlight(0);
        var original = session[0];
        var start = original.Navigation!.Value;
        var zoom = new FlightZoom();
        Fly(435 * UniverseJourney.Megaparsec);
        var far = session[0].Navigation!.Value;
        Assert.True(far.Placement!.Value.OffsetKilometers.Length > 1e22);
        Fly(start.RangeKilometers);
        var end = session[0].Navigation!.Value;
        Assert.InRange((end.AnchorKilometers + end.Placement!.Value.OffsetKilometers - start.AnchorKilometers).Length, 0, .001);
        Assert.Equal(start.Placement!.Value.Forward, end.Placement.Value.Forward);
        Assert.Equal(original, session[0] with { Navigation = start });

        void Fly(double to)
        {
            zoom.Seek(session[0].Navigation!.Value.RangeKilometers, to);
            int steps = 0;
            while (zoom.Moving)
            {
                Assert.True(++steps < 10 * hz);
                double factor = zoom.Step(1.0 / hz);
                Assert.InRange(Math.Abs(Math.Log(factor)), 0, 7.01 / hz);
                session.DollyManual(0, factor);
                Assert.True(session[0].Navigation!.Value.IsValid());
            }
            Assert.InRange(Math.Abs(session[0].Navigation!.Value.RangeKilometers / to - 1), 0, 1e-10);
        }
    }

    [Theory]
    [InlineData(1, false, .388)]
    [InlineData(-1, false, -.388)]
    [InlineData(1, true, .045)]
    [InlineData(-.5, true, -.0225)]
    [InlineData(6, false, 7.2)]
    public void WheelTravelAndPeakRateAreOneThirdOfTheOriginal(double ticks, bool fine, double original)
    {
        var zoom = new FlightZoom();
        zoom.Scroll(ticks, fine);
        double total = 0;
        for (int i = 0; i < 180 && zoom.Moving; i++)
        {
            double step = Math.Log(zoom.Step(1d / 60));
            Assert.InRange(Math.Abs(step), 0, 7.01 / 180);
            total += step;
        }
        Assert.False(zoom.Moving);
        Assert.Equal(original / 3, total, 10);
    }

    [Fact]
    public void WheelTakesOverFromAFullSpeedScaleButtonEvenInTheSameDirection()
    {
        var zoom = new FlightZoom();
        zoom.Seek(21000, 435 * UniverseJourney.Megaparsec);
        Assert.Equal(.35, Math.Log(zoom.Step(.05)), 10);
        zoom.Scroll(1, false);
        double total = 0;
        for (int i = 0; i < 120 && zoom.Moving; i++)
            total += Math.Log(zoom.Step(1d / 60));
        Assert.False(zoom.Moving);
        Assert.Equal(.388 / 3, total, 10);
    }

    [Fact]
    public void WheelBurstsAreBoundedAndReverseWithoutCoastingTheWrongWay()
    {
        var zoom = new FlightZoom();
        zoom.Scroll(27, false);
        Assert.True(zoom.Step(.05) > 1);
        zoom.Scroll(-1, false);
        Assert.True(zoom.Step(.05) < 1);
        zoom.Scroll(1, true);
        Assert.InRange(zoom.Step(.1), 1.001, 1.05);
        zoom.Stop();
        zoom.Scroll(double.NaN, false);
        Assert.False(zoom.Moving);
        Assert.Equal(1, zoom.Step(.05));
    }

    [Fact]
    public void TranslationUsesTheEyeAfterZoomAndSlowsDownAtEarth()
    {
        var session = SharedClockTests.Create();
        session.OpenSpaceView(0);
        session.StartFreeFlight(0);
        var snapshot = session.World.Graph.Evaluate(session[0].Epoch);
        double near = session.SelectionDistance(0, snapshot);
        session.DollyManual(0, 1e16);
        double far = session.SelectionDistance(0, snapshot);
        Assert.InRange(far / near, .999e16, 1.001e16);
        session.MoveFreeFlight(0, 0, 0, 1, .05, true);
        Assert.InRange(session.SelectionDistance(0, snapshot) / far, .6, .9);
        // The shared stub places every unspecified planet at the origin. Separate
        // Earth from those placeholders for the surface-clearance measurement.
        var other = new SimulationSession(new(new IsolatedEarth(), []), session[0].Epoch, session.DeltaT);
        other.OpenSpaceView(0);
        other.StartFreeFlight(0);
        for (int i = 0; i < 10; i++) Assert.True(other.MoveFreeFlight(0, 0, 0, 1, .25, true));
        Assert.InRange(other.SelectionDistance(0, other.World.Graph.Evaluate(other[0].Epoch)), 6378, 6380);
    }

    private sealed class IsolatedEarth : ISolarSystemEphemeris
    {
        private readonly SharedClockTests.StaticEphemeris _source = new();
        public JulianInstant Start => _source.Start;
        public JulianInstant End => _source.End;
        public SolarSystemSample Sample(JulianInstant epoch) =>
            _source.Sample(epoch) with { Earth = new(new(1e7, 0, 0), default) };
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ManualZoomStopsAtTheSurveyOverviewAndImmediatelyReturns(bool detached)
    {
        var session = SharedClockTests.Create();
        session.OpenSpaceView(0);
        if (detached) session.StartFreeFlight(0);
        var original = session[0];
        var snapshot = session.World.Graph.Evaluate(original.Epoch);
        var forward = original.Navigation!.Value.ResolvePlacement(snapshot, session.DeltaT).Forward;
        Assert.True(session.DollyManual(0, 1e22));
        var far = session[0].Navigation!.Value;
        Assert.Equal(1389.72, far.RangeKilometers / UniverseJourney.Megaparsec, 8);
        Assert.Equal(forward, far.ResolvePlacement(snapshot, session.DeltaT).Forward);
        Assert.Equal(original.EffectiveFieldOfView, session[0].EffectiveFieldOfView);
        Assert.False(session.DollyManual(0, 1.5));
        Assert.Equal(far, session[0].Navigation);
        Assert.True(session.DollyManual(0, .98));
        Assert.Equal(far.RangeKilometers * .98, session[0].Navigation!.Value.RangeKilometers);
    }

    [Fact]
    public void OlderViewsOutsideTheWheelLimitKeepTheirRangeUntilZoomingIn()
    {
        var session = SharedClockTests.Create();
        session.OpenSpaceView(0);
        var view = session[0];
        var far = view.Navigation!.Value with { RangeKilometers = 2100 * UniverseJourney.Megaparsec };
        session.RestoreScenario(new([view with { Navigation = far }], false, 0, 0, session.DeltaT));
        Assert.False(session.DollyManual(0, 1.05));
        Assert.Equal(far, session[0].Navigation);
        Assert.True(session.DollyManual(0, .99));
        Assert.Equal(far.RangeKilometers * .99, session[0].Navigation!.Value.RangeKilometers);
    }

    [Fact]
    public void ManualDollyCannotEnterTheEarthOrAffectAnotherView()
    {
        var session = SharedClockTests.Create();
        session.OpenSpaceView(0);
        var view = session[0];
        session.RestoreScenario(new([view, view with { Places = view.Places.ForkIdentity() }], false, 0, 0, session.DeltaT));
        var other = session[1];
        session.StartFreeFlight(0);
        Assert.True(session.DollyManual(0, 1e-14));
        Assert.InRange(session[0].Navigation!.Value.RangeKilometers, 6398, 6399);
        Assert.Equal(other, session[1]);
        Assert.False(session.DollyManual(0, double.PositiveInfinity));
        Assert.False(session.DollyManual(0, -1));
    }
}
