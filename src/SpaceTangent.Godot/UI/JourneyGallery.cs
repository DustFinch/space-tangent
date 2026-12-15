// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using static SpaceTangent.Godot.UI.WorkspaceText;

namespace SpaceTangent.Godot.UI;

internal sealed class JourneyGallery
{
    private readonly PanelContainer _root;
    private readonly MarginContainer _inset;
    private readonly GridContainer _grid;
    private readonly ScrollContainer _scroll;
    private readonly Button _back, _open, _options;
    private readonly Action<JourneyOffer> _select;
    private readonly List<Button> _cards = [];
    internal bool Visible => _root.Visible;

    internal JourneyGallery(Control parent, Action close, Action open, Action options, Action<JourneyOffer> select)
    {
        _select = select;
        _root = new PanelContainer { Name = "JourneyGallery", Visible = false, MouseFilter = Control.MouseFilterEnum.Stop };
        parent.AddChild(_root);
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddThemeStyleboxOverride("panel", SimulatorTheme.Box(new Color("080f19"), Colors.Transparent, 0, 0));
        _inset = new MarginContainer();
        _root.AddChild(_inset);
        var page = new VBoxContainer();
        page.AddThemeConstantOverride("separation", 14);
        _inset.AddChild(page);
        var header = new HBoxContainer();
        page.AddChild(header);
        var title = new Label { Text = Choose("Journeys", "Путешествия"), ThemeTypeVariation = "WorkspaceTitle",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        title.AddThemeFontSizeOverride("font_size", 30);
        header.AddChild(title);
        _open = SimulatorButtons.Add(header, Choose("Open scene", "Открыть сцену"), open);
        _open.Name = "GalleryOpen";
        _options = SimulatorButtons.Add(header, Choose("Route settings", "Настройки маршрута"), options);
        _options.Name = "GalleryOptions";
        _back = SimulatorButtons.Add(header, Choose("Continue   Esc", "Продолжить   Esc"), close);
        _back.Name = "GalleryBack";
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill, FollowFocus = true };
        page.AddChild(_scroll);
        _grid = new GridContainer { Columns = 4, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _grid.AddThemeConstantOverride("h_separation", 14);
        _grid.AddThemeConstantOverride("v_separation", 14);
        _scroll.AddChild(_grid);
        _root.Resized += Resize;
    }

    private void Resize()
    {
        int side = Math.Max(18, (int)(_root.Size.X - 1420) / 2);
        int vertical = Math.Max(16, (int)(_root.Size.Y - 620) / 2);
        _inset.AddThemeConstantOverride("margin_left", side);
        _inset.AddThemeConstantOverride("margin_right", side);
        _inset.AddThemeConstantOverride("margin_top", vertical);
        _inset.AddThemeConstantOverride("margin_bottom", vertical);
        _grid.Columns = Math.Clamp((int)(_root.Size.X - side * 2) / 258, 1, 4);
    }

    internal void Show(IReadOnlyList<JourneyOffer> offers)
    {
        foreach (Node old in _grid.GetChildren()) { _grid.RemoveChild(old); old.QueueFree(); }
        _cards.Clear();
        foreach (var offer in offers) AddCard(offer);
        var help = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        help.AddThemeStyleboxOverride("panel", SimulatorTheme.Box(Colors.Transparent, SimulatorTheme.Border, 18, 12));
        _grid.AddChild(help);
        var keys = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        keys.AddThemeConstantOverride("separation", 10);
        help.AddChild(keys);
        keys.AddChild(SimulatorTheme.Section(Choose("Keyboard", "Управление")));
        keys.AddChild(new Label { Text = Choose("Tab     Select a journey", "Tab     Выбрать сюжет") });
        keys.AddChild(new Label { Text = Choose("Enter   Start watching", "Enter   Запустить") });
        keys.AddChild(new Label { Text = Choose("Space   Pause or resume", "Пробел   Пауза и просмотр") });
        keys.AddChild(SimulatorTheme.Detail(Choose("Choose M27 or another black hole in Route settings.",
            "В настройках маршрута можно выбрать M27 или другую чёрную дыру.")));
        var order = _cards.Concat([_open, _options, _back]).ToArray();
        for (int i = 0; i < order.Length; i++)
        {
            order[i].FocusNext = order[i].GetPathTo(order[(i + 1) % order.Length]);
            order[i].FocusPrevious = order[i].GetPathTo(order[(i + order.Length - 1) % order.Length]);
        }
        _root.Show();
        _root.MoveToFront();
        Resize();
        _scroll.ScrollVertical = 0;
        _cards[0].GrabFocus();
    }

    internal void Hide() => _root.Hide();

    private void AddCard(JourneyOffer offer)
    {
        var (title, model) = Description(offer.Id);
        var panel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        panel.AddThemeStyleboxOverride("panel", SimulatorTheme.Box(new Color("132232"), SimulatorTheme.Border, 1, 1));
        _grid.AddChild(panel);
        var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddChild(column);
        var picture = new TextureRect
        {
            Name = "Preview" + offer.Id, Texture = GD.Load<Texture2D>($"res://UI/Journeys/{offer.Id}.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            CustomMinimumSize = new(0, 155), MouseFilter = Control.MouseFilterEnum.Ignore
        };
        column.AddChild(picture);
        var body = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        body.AddThemeStyleboxOverride("panel", SimulatorTheme.Box(Colors.Transparent, Colors.Transparent, 12, 8));
        column.AddChild(body);
        var info = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        body.AddChild(info);
        var heading = new Label { Text = title, ThemeTypeVariation = "WorkspaceTitle", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        heading.AddThemeFontSizeOverride("font_size", 20);
        info.AddChild(heading);
        var runtime = TimeSpan.FromSeconds(offer.Seconds).ToString(@"mm\:ss");
        info.AddChild(SimulatorTheme.Detail(runtime + "   ·   " + model));
        var state = SimulatorTheme.Detail(Availability(offer));
        state.Name = "Availability" + offer.Id;
        state.AddThemeColorOverride("font_color", offer.Available ? new Color("8edac7") : new Color("f6c18a"));
        info.AddChild(state);
        var play = new Button { Name = "Watch" + offer.Id, TooltipText = title + "\n" + state.Text,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand, AccessibilityName = title + " · " + state.Text };
        play.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        play.AddThemeStyleboxOverride("hover", SimulatorTheme.Box(new Color("78baff18"), SimulatorTheme.Highlight, 0, 0));
        play.AddThemeStyleboxOverride("pressed", SimulatorTheme.Box(new Color("78baff27"), SimulatorTheme.Ink, 0, 0));
        play.AddThemeStyleboxOverride("focus", SimulatorTheme.Box(Colors.Transparent, SimulatorTheme.Highlight, 0, 0));
        play.Pressed += () => _select(offer);
        panel.AddChild(play);
        _cards.Add(play);
    }

    internal static (string Title, string Model) Description(JourneyId id) => id switch
    {
        JourneyId.Eclipse => (Choose("Solar eclipse", "Солнечное затмение"), Choose("Dallas · 8 Apr 2024 · calculated", "Даллас · 08.04.2024 · расчёт")),
        JourneyId.Halley => (Choose("Halley from Earth", "Галлея с Земли"), Choose("1986 · modelled tail", "1986 · модель хвоста")),
        JourneyId.NewHorizons => ("New Horizons", Choose("Earth to Pluto · SPICE", "От Земли к Плутону · SPICE")),
        JourneyId.LocalGroup => (Choose("The Local Group", "Местная группа"), Choose("Andromeda · illustrative", "Андромеда · иллюстрация")),
        JourneyId.Evolution => (Choose("Life of the Sun", "Жизнь Солнца"), Choose("Future ages · illustrative", "Будущее · иллюстрация")),
        JourneyId.Nebula => (Choose("Inside a nebula", "Внутри туманности"), Choose("M57 / M27 · volume model", "M57 / M27 · объёмная модель")),
        JourneyId.BlackHole => (Choose("Black holes", "Чёрные дыры"), Choose("Light bending · model", "Искривление света · модель")),
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    private static string Availability(JourneyOffer offer) => offer.Input switch
    {
        JourneyInput.Available => Choose("Watch  →", "Смотреть  →"),
        JourneyInput.Surface => Choose("Install surface sky maps", "Нужны карты для наблюдения с Земли"),
        JourneyInput.Ephemeris => Choose("Date outside ephemeris", "Дата за пределами эфемерид"),
        JourneyInput.Comet => Choose("Install the Halley catalogue", "Нужен каталог кометы Галлея"),
        JourneyInput.Mission => Choose("Install the mission SPICE data", "Нужны данные SPICE миссии"),
        JourneyInput.PlanetCentre => Choose("Install ", "Нужен файл ") + offer.Kernel,
        JourneyInput.Galaxy => Choose("M31 missing from catalogue", "В каталоге нет M31"),
        JourneyInput.Nebula => Choose("M57 missing from catalogue", "В каталоге нет M57"),
        JourneyInput.Lens => Choose("Lens tables unavailable", "Нет таблиц линзирования"),
        JourneyInput.BlackHole => Choose("Missing Sagittarius A*", "В каталоге нет Стрельца A*"),
        _ => throw new ArgumentOutOfRangeException(nameof(offer))
    };
}
