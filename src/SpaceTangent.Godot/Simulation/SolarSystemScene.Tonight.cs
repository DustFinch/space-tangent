// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private sealed record TonightContext(SimulationWorld World, int View, ObjectId Body, EarthSite Site,
        ObserverSiteClock? Clock, GroundSkyConditions? Conditions, DeltaTModel Model, int Generation);
    private readonly ObserverCalculationSlot _tonightSearch = new();
    private Label _tonightSummary = null!;
    private VBoxContainer _tonightRows = null!;

    private TonightContext CurrentTonightContext()
    {
        var session = Session!;
        var camera = session[_active].ObserverCamera;
        return new(session.World, session.ViewIdentity(_active), camera.SurfaceBody, camera.Site, camera.CivilClock,
            camera.Conditions, session.DeltaT, _loadGeneration);
    }

    private void BuildTonightControls(VBoxContainer page)
    {
        page.AddChild(SimulatorTheme.Section(WorkspaceText.T("Tonight.VisibleTonight")));
        page.AddChild(SimulatorTheme.Detail(WorkspaceText.T("Tonight.PlanetsAndMoonInstalledNamedStars")));
        AddButton(page, WorkspaceText.T("Tonight.CalculateVisibleTonight"), () => _ = CalculateTonight()).Name = "CalculateTonight";
        _tonightSummary = SimulatorTheme.Detail(WorkspaceText.T("Tonight.CalculateForThisObserverSSite"));
        _tonightSummary.Name = "TonightSummary";
        page.AddChild(_tonightSummary);
        _tonightRows = new() { Name = "TonightRows" };
        page.AddChild(_tonightRows);
    }

    private async Task CalculateTonight()
    {
        if (!CanStartSceneWork) return;
        var session = Session!;
        var observer = session[_active];
        var context = CurrentTonightContext();
        _tonightSearch.Cancel();
        using var cancellation = _tonightSearch.Begin();
        using var resourceUse = _addonResources.Borrow(context.World.DistantStars);
        foreach (Node row in _tonightRows.GetChildren()) { _tonightRows.RemoveChild(row); row.QueueFree(); }
        _tonightSummary.Text = WorkspaceText.T("Tonight.CalculatingTonightSVisibility");
        try
        {
            var result = await Task.Run(() => VisibleTonight.Calculate(context.World, observer, context.Model, cancellation.Token), cancellation.Token);
            if (cancellation.IsCancellationRequested || !IsInsideTree()) return;
            if (!ReferenceEquals(session, Session) || context != CurrentTonightContext())
            { _tonightSummary.Text = WorkspaceText.T("Tonight.ObserverConditionsChangedRecalculateTonightS"); return; }
            _tonightSummary.Text = result.Visibility switch
            {
                NightVisibility.NoEphemeris => WorkspaceText.T("Tonight.NoCompleteEphemerisForThisCivil"),
                NightVisibility.NoDarkness => WorkspaceText.T("Tonight.TheSunDoesNotSetIn"),
                NightVisibility.BelowAltitude => WorkspaceText.T("Tonight.NoListedTargetRisesAbove10"),
                _ => WorkspaceText.T("Tonight.NightOfDateTargetscountObjects",
                    ("date", $"{result.Date}"),
                    ("targetsCount", $"{result.Targets.Count}")) +
                    WorkspaceText.T("Tonight.SunBelowSunlimitdegrees",
                        ("sunLimitDegrees", FormattableString.Invariant($"{result.SunLimitDegrees:F2}"))) +
                    CivilTimeLabel(result.From!.Value, context.Model) + " → " + CivilTimeLabel(result.To!.Value, context.Model)
            };
            foreach (var target in result.Targets)
            {
                string text = target.Name + " · " + target.Kind + "\n" + CivilTimeLabel(target.Best, context.Model) +
                    WorkspaceText.T("Tonight.AltitudeAltitudedegreesEstMagMagnitude",
                        ("altitudeDegrees", FormattableString.Invariant($"{target.BestDirection.AltitudeDegrees:F1}")),
                        ("magnitude", FormattableString.Invariant($"{target.Magnitude:F1}")));
                var button = AddButton(_tonightRows, text, () =>
                {
                    if (context != CurrentTonightContext()) { _status.Text = WorkspaceText.T("Tonight.RecalculateTonightSVisibilityForThis"); return; }
                    session.SetPlaying(_active, false);
                    session.SelectObject(_active, target.Id);
                    if (session[_active] is { Mode: CameraMode.Surface, Navigation: null })
                    {
                        var camera = session[_active].ObserverCamera;
                        session.SetEarthObserver(_active, camera with
                        {
                            AzimuthDegrees = target.BestDirection.AzimuthDegrees ?? camera.AzimuthDegrees,
                            ElevationDegrees = target.BestDirection.AltitudeDegrees
                        });
                    }
                    Seek(_active, target.Best);
                    _status.Text = target.Name + WorkspaceText.T("Tonight.BestTenMinuteNightSample");
                });
                button.ClipText = true;
                button.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                button.TooltipText = text + WorkspaceText.T("Tonight.Above10") + CivilTimeLabel(target.Above, context.Model) + " → " + CivilTimeLabel(target.Below, context.Model);
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error) when (IsLoadError(error) || error is ArithmeticException)
        {
            if (!cancellation.IsCancellationRequested && IsInsideTree() && context == CurrentTonightContext())
                _tonightSummary.Text = WorkspaceText.T("Tonight.CouldNotCalculateTonightSVisibility") + error.Message;
        }
    }
}
