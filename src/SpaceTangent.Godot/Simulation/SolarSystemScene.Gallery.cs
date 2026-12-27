// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private JourneyGallery? _gallery;
    private Visit? _preparing;

    private void CancelGalleryPreparation()
    {
        if (_preparing is not { } pending) return;
        _preparing = null;
        InvalidateJourney();
        InvalidateEclipse();
        _workspace.Open(pending.Page);
    }
    private Button _galleryButton = null!;
    private FileDialog _openSceneDialog = null!;

    private void OpenGallery()
    {
        if (!CanStartSceneWork) return;
        if (_gallery?.Visible == true) { CloseGallery(); return; }
        CancelGalleryPreparation();
        Navigation.ClearKeys();
        _shipKeys.Clear();
        PauseJourney();
        _eclipseWatching = false;
        UpdateEclipseControls();
        if (_gallery is null)
            _translations.Build(this, () => _gallery = new JourneyGallery(this, _workspace, CloseGallery,
            () => { CloseGallery(); OpenSceneDialog(); },
            () => { CloseGallery(); _workspace.Open("Journeys"); },
            offer => _ = WatchFromGallery(offer)));
        _gallery!.Show(JourneyOffer.Inspect(Session!.World, _surfaceTextures is not null,
            _views[_active].Renderer.CompactTables is not null), Session.World, NebulaIndex(_journeyChoice.Selected));
    }

    private void CloseGallery()
    {
        _gallery?.Hide();
        _galleryButton.GrabFocus();
    }

    private void OpenSceneDialog() => _openSceneDialog.PopupCentered(new Vector2I(700, 460));

    private async Task WatchFromGallery(JourneyOffer offer)
    {
        if (!CanStartSceneWork || _gallery?.Visible != true) return;
        CloseGallery();
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
        if (!offer.Available) { _workspace.Open("AddOns"); return; }
        EndVisit(false);
        var visit = new Visit(offer, Session!.CaptureJourneyOrigin(_active), Session.ViewIdentity(_active), _workspace.SelectedPage);
        _preparing = visit;
        try { await PrepareOffer(visit); }
        finally { if (ReferenceEquals(_preparing, visit)) _preparing = null; }
    }

    private async Task PrepareOffer(Visit visit)
    {
        var offer = visit.Offer;
        InvalidateJourney();
        InvalidateEclipse();
        if (offer.Id == JourneyId.Eclipse)
        {
            _eclipseDate.Text = "2024-04-08";
            _eclipseSite.Select(0);
            await FindEclipse();
            if (ReferenceEquals(visit, _preparing) && ValidEclipse())
            {
                PlayEclipse();
                StartPlayer(visit);
            }
            else if (ReferenceEquals(visit, _preparing)) _workspace.Open("Eclipses");
            return;
        }

        _journeyChoice.Select(offer.Id switch
        {
            JourneyId.Halley => 0, JourneyId.NewHorizons => 1,
            JourneyId.Universe => UniverseIndex,
            JourneyId.LocalGroup => 2, JourneyId.Evolution => 3,
            JourneyId.Nebula => JourneyIndex(_gallery!.SelectedNebula),
            JourneyId.BlackHole => 6,
            _ => throw new ArgumentOutOfRangeException(nameof(offer))
        });
        _shortMission.SetPressedNoSignal(offer.Id == JourneyId.NewHorizons && offer.Seconds == NewHorizonsExperience.ShortSeconds);
        if (offer.Id == JourneyId.Halley)
        {
            _journeySite.Select(0);
            _journeyDate.Text = "1986-04-08";
        }
        ChooseJourney();
        await StartJourney();
        if (!ReferenceEquals(visit, _preparing)) return;
        if (ValidJourney()) StartPlayer(visit);
        else _workspace.Open("Journeys");
    }
}
