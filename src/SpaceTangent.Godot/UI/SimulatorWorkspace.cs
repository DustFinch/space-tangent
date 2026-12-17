// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;

namespace SpaceTangent.Godot.UI;

internal sealed class SimulatorWorkspace
{
    private readonly record struct Page(Button Button, VBoxContainer Content, string Title, string Group, Button? Overview);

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
            ? WorkspaceText.Choose("Return to window", "Вернуться в окно")
            : WorkspaceText.Choose("Full screen", "На весь экран")) + " · F11 / Alt+Enter\n" +
            WorkspaceText.Choose("Hide or show controls · F9", "Скрыть или вернуть интерфейс · F9");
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
        var close = new Button { Text = "×", TooltipText = WorkspaceText.Choose("Close panel", "Закрыть панель"), FocusMode = Control.FocusModeEnum.None };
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
        var closeCard = new Button { Name = "CloseObjectCard", Text = "×", TooltipText = WorkspaceText.Choose("Collapse object details", "Свернуть сведения об объекте"),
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
        _goTo = CameraButton(actions, "GoToObject", WorkspaceText.Choose("Go to", "Перелететь"), WorkspaceText.Choose("Fly to the selected object · Esc cancels the flight",
            "Перелететь к выбранному объекту · Esc отменяет перелёт"), goTo);
        _track = CameraButton(actions, "TrackObject", WorkspaceText.Choose("Track", "Следить"), WorkspaceText.Choose("Keep the selected object centered as time advances",
            "Удерживать выбранный объект в центре при изменении времени"), track);
        facts.AddChild(new HSeparator());
        facts.AddChild(SimulatorTheme.Section(WorkspaceText.Choose("Current state", "Текущее состояние")));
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
        _goTo.Text = star ? WorkspaceText.Choose("Point at", "Навести камеру")
            : flying ? WorkspaceText.Choose("Stop flight", "Остановить перелёт") : WorkspaceText.Choose("Go to", "Перелететь");
        _goTo.TooltipText = star ? WorkspaceText.Choose("Point the surface observer at this star", "Навести камеру на звезду с поверхности")
            : WorkspaceText.Choose("Fly to the selected object · Esc cancels the flight", "Перелететь к объекту · Esc отменяет полёт");
        _track.Text = tracking ? WorkspaceText.Choose("Stop tracking", "Прекратить слежение") : WorkspaceText.Choose("Track", "Следить");
        if (target is null)
            return;
        _objectDetails.Text = details;
    }

    private void UpdateObjectCard()
    {
        _detailsToggle.Visible = _shownObject is not null;
        _detailsToggle.SetPressedNoSignal(_detailsExpanded);
        _detailsToggle.TooltipText = _detailsExpanded
            ? WorkspaceText.Choose("Collapse object details", "Свернуть сведения об объекте")
            : WorkspaceText.Choose("Show object details", "Показать сведения об объекте");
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
        _pages.Add(id, new(button, content, title, group ?? id, overview));
        return content;
    }

    internal void AddRailSeparator() => _rail.AddChild(new HSeparator());

    internal void AddGalleryButton(Action toggle)
    {
        var button = new Button
        {
            Name = "JourneysRail", TooltipText = WorkspaceText.Choose("Journeys", "Путешествия"),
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
                _title.Text = _pages[page.Group].Title;
        }
        _shortcut.Text = id switch { "Search" => "Enter", "Time" => WorkspaceText.Choose("Space", "Пробел"), _ => "" };
        _shortcut.Visible = _shortcut.Text.Length != 0;
        _sidebar.Visible = !_presentation && id is not null;
    }
}
