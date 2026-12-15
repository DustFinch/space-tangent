// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private JourneyGallery? _gallery;
    private Button _galleryButton = null!;
    private FileDialog _openSceneDialog = null!;

    private void OpenGallery()
    {
        if (!CanStartSceneWork) return;
        Navigation.ClearKeys();
        _shipKeys.Clear();
        PauseJourney();
        _eclipseWatching = false;
        UpdateEclipseControls();
        _gallery ??= new JourneyGallery(this, CloseGallery,
            () => { CloseGallery(); OpenSceneDialog(); },
            () => { CloseGallery(); _workspace.Open("Journeys"); },
            offer => _ = WatchFromGallery(offer));
        _gallery.Show(JourneyOffer.Inspect(Session!.World, _surfaceTextures is not null,
            _views[_active].Renderer.CompactTables is not null));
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
        InvalidateJourney();
        InvalidateEclipse();
        if (offer.Id == JourneyId.Eclipse)
        {
            _workspace.Open("Eclipses");
            _eclipseDate.Text = "2024-04-08";
            _eclipseSite.Select(0);
            await FindEclipse();
            if (ValidEclipse()) PlayEclipse();
            return;
        }

        _workspace.Open("Journeys");
        _journeyChoice.Select(offer.Id switch
        {
            JourneyId.Halley => 0, JourneyId.NewHorizons => 1,
            JourneyId.LocalGroup => 2, JourneyId.Evolution => 3,
            JourneyId.Nebula => _journeyChoice.Selected == 5 ? 5 : 4,
            JourneyId.BlackHole => 6,
            _ => throw new ArgumentOutOfRangeException(nameof(offer))
        });
        if (offer.Id == JourneyId.Halley)
        {
            _journeySite.Select(0);
            _journeyDate.Text = "1986-04-08";
        }
        ChooseJourney();
        await StartJourney();
    }
}
