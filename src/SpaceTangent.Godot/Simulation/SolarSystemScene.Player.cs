// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Godot.UI;
using static SpaceTangent.Godot.UI.WorkspaceText;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private sealed record Visit(JourneyOffer Offer, SimulationSession.JourneyOrigin Source, int Owner, string? Page);
    private Visit? _visit;
    private JourneyPlayer? _player;
    private int? _comparisonId;
    private bool _fromOrbit;
    private int? ComparisonIndex => _comparisonId is { } id && Session!.IndexOfView(id) is >= 0 and var index ? index : null;
    private bool Watching => _visit is not null && _player is { Exploring: false };

    private void StartPlayer(Visit visit)
    {
        if (!CanStartSceneWork || Session!.ViewIdentity(_active) != visit.Owner) return;
        bool eclipse = visit.Offer.Id == JourneyId.Eclipse;
        if (eclipse ? !ValidEclipse() : !ValidJourney()) return;
        if (_player is null)
            _translations.Build(this, () => _player = new JourneyPlayer(_workspace.PlayerOverlay, new(TogglePlayer, SeekPlayer, ChangePlayerAngle,
                Explore, ResumeRoute, () => EndVisit(false), () => EndVisit(true), ToggleCleanFrame)));
        DescribePlayer(visit);
        _player!.Start();
        _visit = visit;
        SetPlayerMode(false, false);
        Refresh();
    }

    private void DescribePlayer(Visit visit)
    {
        bool eclipse = visit.Offer.Id == JourneyId.Eclipse;
        var title = visit.Offer.Id == JourneyId.Nebula && _nebulaJourney is { } nebula
            ? T("ObjectName." + nebula.Model.Source.Id.Value)
            : JourneyGallery.Description(visit.Offer.Id).Title;
        var angle = visit.Offer.Id switch
        {
            JourneyId.Eclipse when Session!.ViewCount < ObserverLayout.MaximumViews => T("Player.NewYork"),
            JourneyId.Halley or JourneyId.NewHorizons => T("Player.Overview"),
            JourneyId.Evolution => T("Player.NextScale"),
            JourneyId.Universe => UniverseStyleName(),
            JourneyId.LocalGroup => T("Player.GroupView"),
            JourneyId.Nebula or JourneyId.BlackHole => T("Player.WideView"),
            _ => ""
        };
        var story = _eclipseResult?.Story;
        _player!.Describe(title, visit.Offer.Seconds, eclipse
            ? story!.Moments.Select(m => (story.SecondsAt(m.Epoch), EclipseMomentTitle(m.Kind, story.Eclipse.Class))).ToArray()
            : _journeyPlayback!.Timeline.Chapters.Select(c => (c.Seconds, JourneyTitle(c))).ToArray(), angle);
    }

    private void SetPlayerMode(bool explore, bool clean)
    {
        _player!.SetMode(explore, clean);
        ApplyFrameVisibility(explore, clean);
    }

    private void ApplyFrameVisibility(bool explore, bool clean)
    {
        _display?.WakeCursor();
        _workspace.SetPresentation(!explore || clean);
        _viewHost.CleanFrame = clean;
        foreach (var controls in _views)
        {
            controls.Play.GetParent<Control>().Visible = controls.Epoch.Visible = explore && !clean;
            controls.Measurements.Visible = explore && !clean;
            if (controls.PointerReadout is { } pointer) pointer.Hide();
            controls.Renderer.SetEvolutionLabels(!clean);
            controls.Renderer.SetUniverseClean(clean);
        }
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
        ResetPerspectiveScale();
    }

    private void UpdatePlayer()
    {
        if (_visit is not { } visit) return;
        var session = Session!;
        if (session.IndexOfView(visit.Owner) < 0 ||
            (visit.Offer.Id == JourneyId.Eclipse ? _eclipseResult is null : _journeyPlayback is null))
        {
            EndVisit(false);
            return;
        }
        if (!Watching) return;
        if (session.ViewIdentity(_active) != visit.Owner) { Explore(); return; }
        var view = session[_active];
        string clock = CivilTimeLabel(view.Epoch, session.DeltaT);
        if (visit.Offer.Id == JourneyId.Eclipse)
        {
            _player!.EclipseAngle(ComparisonIndex is null ? 0 : _fromOrbit ? 2 : 1,
                session.ViewCount < ObserverLayout.MaximumViews);
            _player!.ShowFrame(_eclipseWatching, _eclipseSeconds, clock, _eclipsePhase.Text.Split('\n')[0]);
            return;
        }
        var playback = _journeyPlayback!;
        var chapter = WorkspaceText.Chapter(playback.Position.Chapter);
        string subtitle = chapter.Caption;
        if (visit.Offer.Id == JourneyId.NewHorizons)
        {
            bool onboard = _views[_active].Renderer.JourneyOverviewPathCount == 0;
            _player!.AngleLabel(onboard ? T("Player.Overview") : T("Journeys.Onboard"));
            _player.Locate(onboard ? _missionJourney : null, view.Navigation?.AnchorKilometers ?? default);
            clock += " · " + _journeyDistance;
        }
        if (visit.Offer.Id == JourneyId.Halley)
        {
            _player!.AngleLabel(_cometAngle switch { 2 => T("Workspace.Observatory"), 1 => T("Journeys.HalleyTails"), _ => T("Player.Overview") });
            if (_cometAngle != 0) subtitle = T("Journeys.TailKey");
        }
        if (visit.Offer.Id == JourneyId.Universe) _player!.AngleLabel(UniverseStyleName());
        if (visit.Offer.Id is JourneyId.Universe or JourneyId.Evolution) clock = _journeyDistance;
        _player!.ShowFrame(playback.Playing, playback.Seconds, clock, subtitle);
    }

    private void TogglePlayer()
    {
        if (!Watching) return;
        if (!ToggleGuidedPlayback()) ResumeRoute();
        UpdatePlayer();
    }

    private void SeekPlayer(double seconds)
    {
        if (!Watching) return;
        if (_visit!.Offer.Id == JourneyId.Eclipse) OpenEclipseAt(seconds);
        else if (ValidJourney())
        {
            _universeZoom.Stop();
            _journeyPlayback!.Seek(seconds);
            ApplyJourneyPosition();
            Refresh();
        }
    }

    private void ChangePlayerAngle()
    {
        if (!Watching) return;
        if (_visit!.Offer.Id == JourneyId.Eclipse) CycleEclipseComparison();
        else if (_visit.Offer.Id == JourneyId.Universe)
        {
            _universeStyle.Select((_universeStyle.Selected + 1) % _universeStyle.ItemCount);
            ApplyJourneyPosition();
            Refresh();
        }
        else if (_visit.Offer.Id == JourneyId.Evolution)
        {
            _evolutionView.Select((_evolutionView.Selected + 1) % _evolutionView.ItemCount);
            ApplyJourneyPosition();
            Refresh();
        }
        else CompareJourneyInSpace();
    }

    private void CycleEclipseComparison()
    {
        if (!ValidEclipse()) return;
        var session = Session!;
        if (ComparisonIndex is not { } other)
        {
            int next = session.ViewCount;
            if (!session.SplitView(_active, ViewSplit.SideBySide)) return;
            _comparisonId = session.ViewIdentity(next);
            _fromOrbit = false;
            UpdateViewLayout();
            SetPlayerMode(false, false);
        }
        else if (_fromOrbit)
        {
            _comparisonId = null;
            _fromOrbit = false;
            CloseView(other);
            return;
        }
        else _fromOrbit = true;
        UpdateEclipseComparison();
        Refresh();
    }

    private void UpdateEclipseComparison()
    {
        if (ComparisonIndex is not { } view || _eclipseResult is not { } result ||
            _visit?.Offer.Id != JourneyId.Eclipse || view == _active) return;
        var session = Session!;
        var epoch = session[_active].Epoch;
        var ephemeris = session.World.Ephemeris;
        if (_fromOrbit)
        {
            session.OpenJourneyCamera(view, epoch, result.Story.EarthCamera(ephemeris, epoch), 36);
        }
        else
        {
            session.SetPlaying(view, false);
            session.Seek(view, epoch);
            session.SetEarthObserver(view, result.Story.SunCamera(ephemeris, epoch, SolarEclipseExperience.NewYork, WorkspaceText.T("Eclipses.NewYork")));
            session.SetMode(view, CameraMode.Surface);
            session.SetFieldOfView(view, 2);
            session.SelectObject(view, SolarSystemSample.SunId);
        }
        ClearCameraInertia(_views[view]);
    }

    private void ToggleCleanFrame()
    {
        if (_gallery?.Visible == true) CloseGallery();
        bool clean = !_viewHost.CleanFrame;
        if (_visit is null) ApplyFrameVisibility(true, clean);
        else SetPlayerMode(_player!.Exploring, clean);
        Refresh();
    }

    private void Explore()
    {
        if (_visit is null) return;
        _eclipseWatching = false;
        PauseJourney();
        _journeyRenderer?.SetEvolution(null);
        _workspace.Open(null);
        SetPlayerMode(true, false);
        Refresh();
    }

    private void ResumeRoute()
    {
        if (_visit is not { } visit) return;
        int view = Session!.IndexOfView(visit.Owner);
        if (view < 0) { EndVisit(false); return; }
        ActivateView(view);
        bool eclipse = visit.Offer.Id == JourneyId.Eclipse;
        if (eclipse ? !ValidEclipse() : !ValidJourney())
        {
            _status.Text = T("Player.TheObserverChangedStartTheRoute");
            EndVisit(false);
            return;
        }
        SetPlayerMode(false, false);
        if (eclipse) PlayEclipse();
        else PlayJourney();
    }

    private void EndVisit(bool restore)
    {
        if (_visit is not { } visit) return;
        _visit = null;
        _comparisonId = null;
        _fromOrbit = false;
        Session!.ClearGuidedSky(keepDestination: !restore);
        InvalidateJourney();
        InvalidateEclipse();
        SetPlayerMode(true, false);
        _player!.Close();
        _workspace.Open(visit.Page);
        if (restore) ApplyScenario(visit.Source.Scenario, visit.Source);
        else _refreshPending = true;
    }

    private bool HandleController(JoyButton button)
    {
        if (!InitializationFinished || Session is null) return false;
        if (_preparing is not null)
        {
            if (button == JoyButton.B) CancelGalleryPreparation();
            return true;
        }
        if (_gallery?.Visible == true)
        {
            if (button is JoyButton.B or JoyButton.Start) CloseGallery();
            else if (GetViewport().GuiGetFocusOwner() is Button current)
            {
                if (button is JoyButton.DpadUp or JoyButton.DpadDown)
                {
                    var path = button == JoyButton.DpadUp ? current.FocusPrevious : current.FocusNext;
                    current.GetNodeOrNull<Control>(path)?.GrabFocus();
                }
                else if (button == JoyButton.A && current is not OptionButton && !current.Disabled)
                    current.EmitSignal(BaseButton.SignalName.Pressed);
                else return false;
            }
            else return false;
            return true;
        }
        if (_visit is null && button == JoyButton.Start && !_viewHost.CleanFrame)
        {
            OpenGallery();
            return true;
        }
        if (!Watching) return false;
        switch (button)
        {
            case JoyButton.A or JoyButton.Start: TogglePlayer(); break;
            case JoyButton.B: EndVisit(true); break;
            case JoyButton.X: _player!.ToggleSubtitles(); break;
            case JoyButton.Y: ChangePlayerAngle(); break;
            case JoyButton.Back: ToggleCleanFrame(); break;
            case JoyButton.DpadUp: _player!.CycleCaptionSize(); break;
            case JoyButton.DpadLeft or JoyButton.LeftShoulder: SeekPlayer(_player!.StepChapter(-1)); break;
            case JoyButton.DpadRight or JoyButton.RightShoulder: SeekPlayer(_player!.StepChapter(1)); break;
            default: return false;
        }
        return true;
    }

    private bool HandlePlayerKey(InputEvent input)
    {
        if (input is InputEventJoypadButton { Pressed: true } pad && HandleController(pad.ButtonIndex))
        {
            GetViewport().SetInputAsHandled();
            return true;
        }
        if (input is not InputEventKey { Pressed: true, Echo: false } key) return false;
        if (Watching && !key.CtrlPressed && !key.AltPressed && !key.MetaPressed &&
            key.Keycode is Key.Pageup or Key.Pagedown or Key.C)
        {
            if (key.Keycode == Key.C)
            {
                if (key.ShiftPressed) _player!.CycleCaptionSize();
                else _player!.ToggleSubtitles();
            }
            else SeekPlayer(_player!.StepChapter(key.Keycode == Key.Pagedown ? 1 : -1));
            GetViewport().SetInputAsHandled();
            return true;
        }
        if (_preparing is not null && key.Keycode == Key.Escape)
        {
            CancelGalleryPreparation();
            GetViewport().SetInputAsHandled();
            return true;
        }
        if (key is { Keycode: Key.F9, AltPressed: false, CtrlPressed: false, MetaPressed: false, ShiftPressed: false }
            && InitializationFinished && Session is not null && _preparing is null) ToggleCleanFrame();
        else if (key.Keycode == Key.Escape && _viewHost.CleanFrame) ToggleCleanFrame();
        else if (key.Keycode == Key.Escape && Watching && _gallery?.Visible != true) Explore();
        else return false;
        GetViewport().SetInputAsHandled();
        return true;
    }
}
