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
            _workspace.Status.Text = UI.WorkspaceText.Choose("Could not read bookmarks. ", "Не удалось прочитать закладки. ") + error.Message;
        }
        panel.AddChild(new HSeparator());
        panel.AddChild(UI.SimulatorTheme.Section(WorkspaceText.Choose("Bookmarks", "Закладки")));
        _bookmarkName = new LineEdit { Name = "BookmarkName", PlaceholderText = WorkspaceText.Choose("Bookmark name",
            "Название закладки"), MaxLength = 100 };
        panel.AddChild(_bookmarkName);
        AddButton(panel, WorkspaceText.Choose("Save bookmark", "Сохранить закладку"), StoreBookmark).Name = "StoreBookmark";
        _bookmarkList = new OptionButton { Name = "SavedBookmarks" };
        panel.AddChild(_bookmarkList);
        var buttons = new HBoxContainer();
        panel.AddChild(buttons);
        _openBookmark = AddButton(buttons, WorkspaceText.Choose("Open", "Открыть"), () => OpenSceneLink(_bookmarks[_bookmarkList.Selected].Link));
        _openBookmark.Name = "RestoreBookmark";
        _deleteBookmark = AddButton(buttons, WorkspaceText.Choose("Delete", "Удалить"), DeleteBookmark);
        RefreshBookmarks();
        _missionViewpoints = new MenuButton { Name = "MissionViewpoints", Text = WorkspaceText.Choose("Mission viewpoints",
            "Точки обзора миссии"), Visible = false };
        panel.AddChild(_missionViewpoints);
        _missionViewpoints.GetPopup().IdPressed += OpenMissionViewpoint;

        panel.AddChild(new HSeparator());
        panel.AddChild(UI.SimulatorTheme.Section(WorkspaceText.Choose("Scene link", "Ссылка на сцену")));
        _sceneLink = new LineEdit { Name = "SceneLinkInput", PlaceholderText = WorkspaceText.Choose("Paste a scene link",
            "Вставьте ссылку на сцену"), MaxLength = SceneLink.MaximumLength };
        panel.AddChild(_sceneLink);
        var links = new HBoxContainer();
        panel.AddChild(links);
        AddButton(links, WorkspaceText.Choose("Create link", "Создать ссылку"), () => CreateSceneLink()).Name = "CreateSceneLink";
        AddButton(links, WorkspaceText.Choose("Open link", "Открыть ссылку"), () => OpenSceneLink(_sceneLink.Text)).Name = "OpenSceneLink";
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
            ? WorkspaceText.Choose($"Viewpoint opened. {viewpoint.Name}", $"Точка обзора открыта. {viewpoint.Name}")
            : WorkspaceText.Choose("The viewpoint is unavailable at this epoch.", "Для этой эпохи точка обзора недоступна.");
        Refresh();
    }

    private bool ImportFavorites(string path)
    {
        try
        {
            var (selected, added, skipped) = _bookmarkStore.ImportFavorites(path, Session!.World, Session.DeltaT, _bookmarkList.Selected);
            RefreshBookmarks(selected);
            _status.Text = WorkspaceText.Choose($"Imported {added} favorites ({skipped} skipped).",
                $"Импортировано избранных объектов: {added} (пропущено: {skipped}).");
            return true;
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = WorkspaceText.Choose($"Could not import favorites. {error.Message}",
                $"Не удалось импортировать избранное. {error.Message}");
            return false;
        }
    }

    private void StoreBookmark()
    {
        try
        {
            int selected = _bookmarkStore.Store(_bookmarkName.Text, Session!.CaptureScenario(_active));
            RefreshBookmarks(selected);
            _status.Text = WorkspaceText.Choose("Bookmark saved.", "Закладка сохранена.");
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = WorkspaceText.Choose($"Could not save bookmark. {error.Message}",
                $"Не удалось сохранить закладку. {error.Message}");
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
            _status.Text = WorkspaceText.Choose("Bookmark deleted.", "Закладка удалена.");
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = WorkspaceText.Choose($"Could not delete bookmark. {error.Message}",
                $"Не удалось удалить закладку. {error.Message}");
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
            _status.Text = WorkspaceText.Choose("Scene link ready to copy.", "Ссылка на сцену готова к копированию.");
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = WorkspaceText.Choose($"Could not create scene link. {error.Message}",
                $"Не удалось создать ссылку. {error.Message}");
        }
    }

    private void OpenSceneLink(string text)
    {
        try
        {
            var (scenario, warning) = SceneLink.Read(text, Session!.World, Session.DeltaT);
            ApplyScenario(scenario);
            _status.Text = warning is null ? WorkspaceText.Choose("Scene link opened.", "Сцена открыта по ссылке.") : WorkspaceText.Choose($"Scene link opened. {warning}",
                $"Сцена открыта по ссылке. {warning}");
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = WorkspaceText.Choose($"Could not open scene link. {error.Message}",
                $"Не удалось открыть сцену по ссылке. {error.Message}");
        }
    }
}
