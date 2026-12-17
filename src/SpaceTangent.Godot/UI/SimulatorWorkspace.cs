// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;

namespace SpaceTangent.Godot.UI;

internal sealed class SimulatorWorkspace
{
    private readonly record struct Page(Button Button, VBoxContainer Content, string Group, Button? Overview);

    private readonly Dictionary<string, Page> _pages = new(StringComparer.Ordinal);
    private readonly VBoxContainer _rail;
    private readonly PanelContainer _sidebar;
    private PanelContainer? _galleryPanel;
    private readonly VBoxContainer _sidebarContent;
    private readonly Label _title, _shortcut;
    private readonly HFlowContainer _sectionTabs;
    private string? _selectedPage;
    private readonly PanelContainer _card;
    private readonly Label _objectName, _objectKind;
    private readonly Label _objectDetails;
    private CatalogueObject? _shownObject;
    private readonly Button _goTo, _track, _detailsToggle;
    private bool _detailsExpanded;
    private readonly Control _navigation, _header;
    private readonly PanelContainer _stage;
    private readonly StyleBox _stageStyle = SimulatorTheme.Box(SimulatorTheme.Ground, SimulatorTheme.Ground, 8, 8);
    private readonly StyleBoxEmpty _edgeToEdge = new();
    private bool _presentation;
    internal string? SelectedPage => _selectedPage;

    internal HFlowContainer Toolbar { get; }
    internal BoxContainer Views { get; }
    internal Control PlayerOverlay { get; } = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    internal Label Status { get; }
    internal Label Observation { get; }
    internal Button Fullscreen { get; } = new()
    {
        Name = "ToggleFullscreen", CustomMinimumSize = new(34, 30), FocusMode = Control.FocusModeEnum.None,
        ToggleMode = true, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
    };

    internal void ShowDisplayMode(bool fullscreen)
    {
        Fullscreen.SetPressedNoSignal(fullscreen);
        Fullscreen.TooltipText = (fullscreen
            ? WorkspaceText.T("SimulatorWorkspace.ReturnToWindow")
            : WorkspaceText.T("SimulatorWorkspace.FullScreen")) + " · F11 / Alt+Enter\n" +
            WorkspaceText.T("SimulatorWorkspace.HideOrShowControlsF9");
        Fullscreen.GetChild<WorkspaceGlyph>(0).QueueRedraw();
    }

    internal SimulatorWorkspace(Control root, Action goTo, Action track)
    {
        root.Theme = SimulatorTheme.Create();
        var layout = new HBoxContainer { Name = "Workspace" };
        layout.AddThemeConstantOverride("separation", 0);
        root.AddChild(layout);
        layout.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var rail = new PanelContainer { Name = "Navigation", CustomMinimumSize = new(44, 0) };
        layout.AddChild(rail);
        _navigation = rail;
        _rail = new VBoxContainer();
        _rail.AddThemeConstantOverride("separation", 2);
        rail.AddChild(_rail);
        var logo = new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://UI/space-tangent.png"),
            CustomMinimumSize = new(34, 38),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TooltipText = "SpaceTangent"
        };
        _rail.AddChild(logo);
        _rail.AddChild(new Control { CustomMinimumSize = new(0, 5), MouseFilter = Control.MouseFilterEnum.Ignore });

        _sidebar = new PanelContainer { Name = "Sidebar", CustomMinimumSize = new(300, 0), Visible = false };
        _sidebar.AddThemeStyleboxOverride("panel", SimulatorTheme.Box(SimulatorTheme.Rail, SimulatorTheme.Border, 14, 12));
        layout.AddChild(_sidebar);
        _sidebarContent = new VBoxContainer();
        _sidebarContent.AddThemeConstantOverride("separation", 10);
        _sidebar.AddChild(_sidebarContent);
        var heading = new HBoxContainer();
        _sidebarContent.AddChild(heading);
        _title = new Label { ThemeTypeVariation = "WorkspaceTitle", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        heading.AddChild(_title);
        _shortcut = SimulatorTheme.Detail("");
        _shortcut.AutowrapMode = TextServer.AutowrapMode.Off;
        _shortcut.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        heading.AddChild(_shortcut);
        var close = new Button { Text = "×", TooltipText = WorkspaceText.T("SimulatorWorkspace.ClosePanel"), FocusMode = Control.FocusModeEnum.None };
        close.Pressed += () => Open(null);
        heading.AddChild(close);
        _sectionTabs = new HFlowContainer { Name = "SidebarSections" };
        _sidebarContent.AddChild(_sectionTabs);
        _sidebarContent.AddChild(new HSeparator());

        var stage = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _stage = stage;
        stage.AddThemeStyleboxOverride("panel", _stageStyle);
        layout.AddChild(stage);
        var stageContent = new VBoxContainer();
        stage.AddChild(stageContent);
        // Keep playback controls over the stage, clear of the language picker and rail.
        stage.AddChild(PlayerOverlay);
        var header = new HBoxContainer();
        _header = header;
        stageContent.AddChild(header);
        var modePanel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        modePanel.AddThemeStyleboxOverride("panel", SimulatorTheme.Box(SimulatorTheme.Rail, SimulatorTheme.Border, 5, 4));
        header.AddChild(modePanel);
        Toolbar = new HFlowContainer { Name = "Toolbar" };
        Toolbar.AddThemeConstantOverride("h_separation", 2);
        modePanel.AddChild(Toolbar);
        var readout = new PanelContainer();
        readout.AddThemeStyleboxOverride("panel", SimulatorTheme.Box(SimulatorTheme.Rail, SimulatorTheme.Border, 9, 4));
        header.AddChild(readout);
        Observation = SimulatorTheme.Detail("");
        Observation.AutowrapMode = TextServer.AutowrapMode.Off;
        Observation.VerticalAlignment = VerticalAlignment.Center;
        readout.AddChild(Observation);
        _detailsToggle = new Button
        {
            Name = "ObjectDetailsToggle", ToggleMode = true, Visible = false,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, CustomMinimumSize = new(90, 0)
        };
        _detailsToggle.Toggled += expanded =>
        {
            _detailsExpanded = expanded;
            UpdateObjectCard();
        };
        header.AddChild(_detailsToggle);
        header.AddChild(Fullscreen);
        var displayIcon = new WorkspaceGlyph { Page = "Fullscreen", MouseFilter = Control.MouseFilterEnum.Ignore };
        Fullscreen.AddChild(displayIcon);
        displayIcon.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Views = new BoxContainer { Name = "Views", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        stageContent.AddChild(Views);
        Status = SimulatorTheme.Detail("");
        Status.Name = "WorkspaceStatus";
        stageContent.AddChild(Status);

        _card = new PanelContainer { Name = "ObjectCard", CustomMinimumSize = new(300, 0), Visible = false };
        _card.AddThemeStyleboxOverride("panel", SimulatorTheme.Box(SimulatorTheme.Rail, SimulatorTheme.Border, 14, 12));
        layout.AddChild(_card);
        var facts = new VBoxContainer();
        _card.AddChild(facts);
        var cardHeader = new HBoxContainer();
        facts.AddChild(cardHeader);
        _objectKind = SimulatorTheme.Section("");
        _objectKind.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        cardHeader.AddChild(_objectKind);
        var closeCard = new Button { Name = "CloseObjectCard", Text = "×", TooltipText = WorkspaceText.T("SimulatorWorkspace.CollapseObjectDetails"),
            FocusMode = Control.FocusModeEnum.None };
        closeCard.Pressed += () =>
        {
            _detailsExpanded = false;
            UpdateObjectCard();
        };
        cardHeader.AddChild(closeCard);
        _objectName = new Label { Name = "ObjectCardName", ThemeTypeVariation = "WorkspaceTitle", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        facts.AddChild(_objectName);
        var actions = new HBoxContainer();
        facts.AddChild(actions);
        _goTo = CameraButton(actions, "GoToObject", WorkspaceText.T("SimulatorWorkspace.GoTo"), WorkspaceText.T("SimulatorWorkspace.FlyToTheSelectedObjectEsc"), goTo);
        _track = CameraButton(actions, "TrackObject", WorkspaceText.T("ObjectSearch.Track"), WorkspaceText.T("SimulatorWorkspace.KeepTheSelectedObjectCenteredAs"), track);
        facts.AddChild(new HSeparator());
        facts.AddChild(SimulatorTheme.Section(WorkspaceText.T("SimulatorWorkspace.CurrentState")));
        _objectDetails = SimulatorTheme.Detail("");
        facts.AddChild(_objectDetails);
    }

    private static Button CameraButton(Container parent, string name, string title, string tooltip, Action pressed)
    {
        var button = new Button { Name = name, Text = title, Disabled = true, TooltipText = tooltip,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        button.Pressed += pressed;
        parent.AddChild(button);
        return button;
    }

    internal void ShowObject(CatalogueObject? target, string details, bool tracking, bool flying, bool star, bool surfaceAvailable)
    {
        if (_shownObject != target)
        {
            _shownObject = target;
            _detailsToggle.Text = target is null ? "" : WorkspaceText.ObjectName(target);
            _objectName.Text = _detailsToggle.Text;
            _objectKind.Text = target is null ? "" : WorkspaceText.ObjectKind(target.Kind);
            UpdateObjectCard();
        }
        _goTo.Disabled = star ? !surfaceAvailable : target is null && !flying;
        _track.Visible = !star;
        _track.Disabled = target is null || star;
        _goTo.Text = star ? WorkspaceText.T("Workspace.PointAt")
            : flying ? WorkspaceText.T("SimulatorWorkspace.StopFlight") : WorkspaceText.T("SimulatorWorkspace.GoTo");
        _goTo.TooltipText = star ? WorkspaceText.T("SimulatorWorkspace.PointTheSurfaceObserverAtThis")
            : WorkspaceText.T("SimulatorWorkspace.FlyToTheSelectedObjectEsc2");
        _track.Text = tracking ? WorkspaceText.T("SimulatorWorkspace.StopTracking") : WorkspaceText.T("ObjectSearch.Track");
        if (target is null)
            return;
        _objectDetails.Text = details;
    }

    private void UpdateObjectCard()
    {
        _detailsToggle.Visible = _shownObject is not null;
        _detailsToggle.SetPressedNoSignal(_detailsExpanded);
        _detailsToggle.TooltipText = _detailsExpanded
            ? WorkspaceText.T("SimulatorWorkspace.CollapseObjectDetails")
            : WorkspaceText.T("SimulatorWorkspace.ShowObjectDetails");
        _card.Visible = !_presentation && _shownObject is not null && _detailsExpanded;
    }

    internal void SetPresentation(bool enabled)
    {
        _presentation = enabled;
        _stage.AddThemeStyleboxOverride("panel", enabled ? _edgeToEdge : _stageStyle);
        _header.Visible = _navigation.Visible = Status.Visible = !enabled;
        _sidebar.Visible = !enabled && _selectedPage is not null;
        UpdateObjectCard();
    }

    internal VBoxContainer AddPage(string id, string title, string? group = null, string? tabTitle = null)
    {
        var button = new Button
        {
            Name = id + "Tab", TooltipText = tabTitle ?? title, ToggleMode = true,
            ThemeTypeVariation = "RailButton",
            CustomMinimumSize = new(30, 30), FocusMode = Control.FocusModeEnum.None,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter
        };
        Button? overview = null;
        if (group is null)
        {
            var icon = new WorkspaceGlyph { Page = id, MouseFilter = Control.MouseFilterEnum.Ignore };
            button.AddChild(icon);
            icon.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            _rail.AddChild(button);
            overview = new Button { Text = tabTitle ?? title, ToggleMode = true };
            overview.Name = id + "Overview";
            overview.Pressed += () => Open(id);
            _sectionTabs.AddChild(overview);
        }
        else
        {
            button.Text = tabTitle ?? title;
            _sectionTabs.AddChild(button);
        }
        button.Pressed += () => Open(group is null && _selectedPage == id && _galleryPanel?.Visible != true ? null : id);
        var content = new VBoxContainer { Name = id + "Page" };
        content.AddThemeConstantOverride("separation", 10);
        var scroll = new ScrollContainer
        {
            Visible = false, SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        content.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        scroll.AddChild(content);
        _sidebarContent.AddChild(scroll);
        _pages.Add(id, new(button, content, group ?? id, overview));
        return content;
    }

    internal void AddRailSeparator() => _rail.AddChild(new HSeparator());

    internal void AddGalleryButton(Action toggle)
    {
        var button = new Button
        {
            Name = "JourneysRail", TooltipText = WorkspaceText.T("Workspace.Journeys"),
            ThemeTypeVariation = "RailButton", CustomMinimumSize = new(30, 30),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, FocusMode = Control.FocusModeEnum.None
        };
        var glyph = new WorkspaceGlyph { Page = "Journeys", MouseFilter = Control.MouseFilterEnum.Ignore };
        button.AddChild(glyph);
        glyph.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        button.Pressed += toggle;
        _rail.AddChild(button);
    }

    // Cover the current sidebar without adding another column to the stage.
    // With the sidebar collapsed, keep the toolbar reachable above the drawer.
    internal void PlaceGallery(PanelContainer gallery)
    {
        _galleryPanel = gallery;
        gallery.OffsetLeft = _navigation.Size.X;
        gallery.OffsetRight = gallery.OffsetLeft + (_sidebar.Visible ? _sidebar.Size.X : _sidebar.CustomMinimumSize.X);
        gallery.OffsetTop = _sidebar.Visible ? 0 : Views.GlobalPosition.Y;
    }

    internal void AddRailSpacer() =>
        _rail.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });

    internal void LanguageChanged()
    {
        _shownObject = null;
        if (_galleryPanel?.Visible != true) Open(_selectedPage);
        ShowDisplayMode(Fullscreen.ButtonPressed);
    }

    internal void Open(string? id)
    {
        _galleryPanel?.Hide();
        _selectedPage = id;
        string? group = id is null ? null : _pages[id].Group;
        foreach (var (key, page) in _pages)
        {
            bool selected = key == id;
            ((Control)page.Content.GetParent()).Visible = selected;
            if (page.Overview is { } overview)
            {
                page.Button.SetPressedNoSignal(key == group);
                overview.Visible = key == group && _pages.Values.Count(item => item.Group == group) > 1;
                overview.SetPressedNoSignal(selected);
            }
            else
            {
                page.Button.Visible = page.Group == group;
                page.Button.SetPressedNoSignal(selected);
            }
            if (selected)
                _title.Text = _pages[page.Group].Overview!.Text;
        }
        _shortcut.Text = id switch { "Search" => "Enter", "Time" => WorkspaceText.T("SimulatorWorkspace.Space"), _ => "" };
        _shortcut.Visible = _shortcut.Text.Length != 0;
        _sidebar.Visible = !_presentation && id is not null;
    }
}
