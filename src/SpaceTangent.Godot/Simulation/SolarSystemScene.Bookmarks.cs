// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Core.Addons;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private ObserverBookmarkStore _bookmarkStore = null!;
    private IReadOnlyList<ObserverBookmark> _bookmarks => _bookmarkStore.Items;
    private LineEdit _bookmarkName = null!, _sceneLink = null!;
    private OptionButton _bookmarkList = null!;
    private Button _openBookmark = null!, _deleteBookmark = null!;
    private MenuButton _missionViewpoints = null!;
    private IReadOnlyList<MissionViewpoint>? _viewpointItems;

    private void AddObserverBookmarks(VBoxContainer panel)
    {
        string? configured = System.Environment.GetEnvironmentVariable("SPACETANGENT_BOOKMARKS_PATH");
        _bookmarkStore = new(string.IsNullOrWhiteSpace(configured)
            ? ProjectSettings.GlobalizePath("user://bookmarks.json") : configured);
        try
        {
            _bookmarkStore.Load();
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _workspace.Status.Text = UI.WorkspaceText.T("Bookmarks.CouldNotReadBookmarks") + error.Message;
        }
        panel.AddChild(new HSeparator());
        panel.AddChild(UI.SimulatorTheme.Section(WorkspaceText.T("Bookmarks.Bookmarks")));
        _bookmarkName = new LineEdit { Name = "BookmarkName", PlaceholderText = WorkspaceText.T("Bookmarks.BookmarkName"), MaxLength = 100 };
        panel.AddChild(_bookmarkName);
        AddButton(panel, WorkspaceText.T("Bookmarks.SaveBookmark"), StoreBookmark).Name = "StoreBookmark";
        _bookmarkList = new OptionButton { Name = "SavedBookmarks" };
        panel.AddChild(_bookmarkList);
        var buttons = new HBoxContainer();
        panel.AddChild(buttons);
        _openBookmark = AddButton(buttons, WorkspaceText.T("Bookmarks.Open"), () => OpenSceneLink(_bookmarks[_bookmarkList.Selected].Link));
        _openBookmark.Name = "RestoreBookmark";
        _deleteBookmark = AddButton(buttons, WorkspaceText.T("Bookmarks.Delete"), DeleteBookmark);
        RefreshBookmarks();
        _missionViewpoints = new MenuButton { Name = "MissionViewpoints", Text = WorkspaceText.T("Bookmarks.MissionViewpoints"), Visible = false };
        panel.AddChild(_missionViewpoints);
        _missionViewpoints.GetPopup().IdPressed += OpenMissionViewpoint;

        panel.AddChild(new HSeparator());
        panel.AddChild(UI.SimulatorTheme.Section(WorkspaceText.T("Bookmarks.SceneLink")));
        _sceneLink = new LineEdit { Name = "SceneLinkInput", PlaceholderText = WorkspaceText.T("Bookmarks.PasteASceneLink"), MaxLength = SceneLink.MaximumLength };
        panel.AddChild(_sceneLink);
        var links = new HBoxContainer();
        panel.AddChild(links);
        AddButton(links, WorkspaceText.T("Bookmarks.CreateLink"), () => CreateSceneLink()).Name = "CreateSceneLink";
        AddButton(links, WorkspaceText.T("Bookmarks.OpenLink"), () => OpenSceneLink(_sceneLink.Text)).Name = "OpenSceneLink";
    }

    private void RefreshMissionViewpoints()
    {
        IReadOnlyList<MissionViewpoint> items = _addOns?.Decoded.SampledMissions.Viewpoints ?? [];
        if (ReferenceEquals(items, _viewpointItems))
            return;
        _viewpointItems = items;
        var popup = _missionViewpoints.GetPopup();
        popup.Clear();
        for (int index = 0; index < items.Count; index++)
            popup.AddItem(items[index].Name, index);
        _missionViewpoints.Visible = items.Count != 0;
    }

    private void OpenMissionViewpoint(long id)
    {
        if (Session is not { } session || _viewpointItems is not { } items || id < 0 || id >= items.Count)
            return;
        var viewpoint = items[(int)id];
        _status.Text = session.OpenMissionViewpoint(_active, viewpoint)
            ? WorkspaceText.T("Bookmarks.ViewpointOpenedViewpointname", ("viewpointName", $"{viewpoint.Name}"))
            : WorkspaceText.T("Bookmarks.TheViewpointIsUnavailableAtThis");
        Refresh();
    }

    private bool ImportFavorites(string path)
    {
        try
        {
            var (selected, added, skipped) = _bookmarkStore.ImportFavorites(path, Session!.World, Session.DeltaT, _bookmarkList.Selected);
            RefreshBookmarks(selected);
            _status.Text = WorkspaceText.T("Bookmarks.ImportedAddedFavoritesSkippedSkipped",
                ("added", $"{added}"),
                ("skipped", $"{skipped}"));
            return true;
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = WorkspaceText.T("Bookmarks.CouldNotImportFavoritesError", ("error", $"{error.Message}"));
            return false;
        }
    }

    private void StoreBookmark()
    {
        try
        {
            int selected = _bookmarkStore.Store(_bookmarkName.Text, Session!.CaptureScenario(_active));
            RefreshBookmarks(selected);
            _status.Text = WorkspaceText.T("Bookmarks.BookmarkSaved");
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = WorkspaceText.T("Bookmarks.CouldNotSaveBookmarkError", ("error", $"{error.Message}"));
        }
    }

    private void DeleteBookmark()
    {
        int selected = _bookmarkList.Selected;
        if (selected < 0)
            return;
        try
        {
            RefreshBookmarks(_bookmarkStore.Delete(selected));
            _status.Text = WorkspaceText.T("Bookmarks.BookmarkDeleted");
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = WorkspaceText.T("Bookmarks.CouldNotDeleteBookmarkError", ("error", $"{error.Message}"));
        }
    }

    private void RefreshBookmarks(int selected = 0)
    {
        _bookmarkList.Clear();
        foreach (ObserverBookmark bookmark in _bookmarks)
            _bookmarkList.AddItem(bookmark.Name);
        bool empty = _bookmarks.Count == 0;
        if (!empty)
            _bookmarkList.Select(selected);
        _bookmarkList.Disabled = _openBookmark.Disabled = _deleteBookmark.Disabled = empty;
    }

    private void CreateSceneLink(bool legacy = false)
    {
        try
        {
            var session = Session!;
            _sceneLink.Text = legacy
                ? SceneLink.WriteLegacy(session[_active], session.World, session.DeltaT)
                : SceneLink.Write(session.CaptureScenario(_active));
            _sceneLink.GrabFocus();
            _sceneLink.SelectAll();
            _status.Text = WorkspaceText.T("Bookmarks.SceneLinkReadyToCopy");
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = WorkspaceText.T("Bookmarks.CouldNotCreateSceneLinkError", ("error", $"{error.Message}"));
        }
    }

    private void OpenSceneLink(string text)
    {
        try
        {
            var (scenario, warning) = SceneLink.Read(text, Session!.World, Session.DeltaT);
            ApplyScenario(scenario);
            _status.Text = warning is null ? WorkspaceText.T("Bookmarks.SceneLinkOpened") : WorkspaceText.T("Bookmarks.SceneLinkOpenedWarning", ("warning", $"{warning}"));
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = WorkspaceText.T("Bookmarks.CouldNotOpenSceneLinkError", ("error", $"{error.Message}"));
        }
    }
}
