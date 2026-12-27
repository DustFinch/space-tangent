// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using static SpaceTangent.Godot.UI.WorkspaceText;

namespace SpaceTangent.Godot.UI;

internal sealed class JourneyGallery
{
    private readonly PanelContainer _root;
    private readonly VBoxContainer _list;
    private readonly SimulatorWorkspace _workspace;
    private readonly ScrollContainer _scroll;
    private readonly Button _back, _open, _options;
    private readonly Action<JourneyOffer> _select;
    private readonly List<Button> _cards = [];
    private Button? _quick;
    private OptionButton? _nebula;
    internal int SelectedNebula => _nebula?.Selected ?? 0;
    internal bool Visible => _root.Visible;

    internal JourneyGallery(Control parent, SimulatorWorkspace workspace, Action close, Action open, Action options,
        Action<JourneyOffer> select)
    {
        _workspace = workspace;
        _select = select;
        _root = new PanelContainer { Name = "JourneyGallery", Visible = false, MouseFilter = Control.MouseFilterEnum.Stop };
        parent.AddChild(_root);
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.LeftWide);
        _root.AddThemeStyleboxOverride("panel", SimulatorTheme.Box(SimulatorTheme.Rail, SimulatorTheme.Border, 10, 10));
        var page = new VBoxContainer();
        page.AddThemeConstantOverride("separation", 8);
        _root.AddChild(page);
        var header = new HBoxContainer();
        page.AddChild(header);
        header.AddChild(new Label { Text = T("Workspace.Journeys"), ThemeTypeVariation = "WorkspaceTitle",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        _back = SimulatorButtons.Add(header, "×", close);
        _back.TooltipText = T("JourneyGallery.BackEsc");
        _back.Name = "GalleryBack";
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill, FollowFocus = true };
        page.AddChild(_scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 6);
        _scroll.AddChild(_list);
        var actions = new HFlowContainer();
        page.AddChild(actions);
        _open = SimulatorButtons.Add(actions, T("Workspace.OpenScene"), open);
        _open.Name = "GalleryOpen";
        _options = SimulatorButtons.Add(actions, T("JourneyGallery.RouteSettings"), options);
        _options.Name = "GalleryOptions";
        _options.TooltipText = T("JourneyGallery.ChooseM27OrAnotherBlackHole");
        page.AddChild(SimulatorTheme.Detail(T("JourneyGallery.TabSelectEnterWatchEscBack")));
        workspace.Views.ItemRectChanged += () => { if (Visible) workspace.PlaceGallery(_root); };
    }

    internal void Show(IReadOnlyList<JourneyOffer> offers, SimulationWorld world, int selected)
    {
        foreach (Node old in _list.GetChildren()) { _list.RemoveChild(old); old.QueueFree(); }
        _cards.Clear();
        _quick = null;
        _nebula = null;
        foreach (var offer in offers)
        {
            AddCard(offer);
            if (offer.Id == JourneyId.NewHorizons && offer.Available)
            {
                var quick = SimulatorButtons.Add(_list, T("ObjectName.craft/NewHorizons") + " · 01:30",
                    () => _select(offer with { Seconds = NewHorizonsExperience.ShortSeconds }));
                quick.Name = "WatchShortMission";
                _quick = quick;
            }
            if (offer.Id != JourneyId.Nebula || !offer.Available) continue;
            _nebula = new OptionButton
            {
                Name = "GalleryNebula", FitToLongestItem = false, ClipText = true,
                AccessibilityName = T("JourneyGallery.InsideANebula"), ActionMode = BaseButton.ActionModeEnum.Release
            };
            int first = -1;
            foreach (var id in NebulaExperience.Featured)
            {
                int index = _nebula.ItemCount;
                _nebula.AddItem(T("ObjectName." + id.Value));
                bool available = NebulaExperience.Available(world, id);
                _nebula.SetItemDisabled(index, !available);
                if (available && first < 0) first = index;
            }
            _nebula.Select(selected >= 0 && !_nebula.IsItemDisabled(selected) ? selected : first);
            _list.AddChild(_nebula);
        }
        var order = _cards.Concat(_quick is null ? Array.Empty<Button>() : new Button[] { _quick }).Concat(_nebula is null ? Array.Empty<Button>() : new Button[] { _nebula })
            .Concat([_open, _options, _back]).ToArray();
        for (int i = 0; i < order.Length; i++)
        {
            order[i].FocusNext = order[i].GetPathTo(order[(i + 1) % order.Length]);
            order[i].FocusPrevious = order[i].GetPathTo(order[(i + order.Length - 1) % order.Length]);
        }
        _root.Show();
        _root.MoveToFront();
        _workspace.PlaceGallery(_root);
        _scroll.ScrollVertical = 0;
        _cards[0].GrabFocus();
    }

    internal void Hide() => _root.Hide();

    private void AddCard(JourneyOffer offer)
    {
        var (title, model) = Description(offer.Id);
        var panel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        panel.AddThemeStyleboxOverride("panel", SimulatorTheme.Box(new Color("132232"), SimulatorTheme.Border, 1, 1));
        _list.AddChild(panel);
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 8);
        panel.AddChild(row);
        var picture = new TextureRect
        {
            Name = "Preview" + offer.Id, Texture = GD.Load<Texture2D>($"res://UI/Journeys/{offer.Id}.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            CustomMinimumSize = new(77, 68), MouseFilter = Control.MouseFilterEnum.Ignore
        };
        row.AddChild(picture);
        var info = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        info.AddThemeConstantOverride("separation", 2);
        row.AddChild(info);
        var heading = new Label { Text = title, ThemeTypeVariation = "WorkspaceTitle", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        heading.AddThemeFontSizeOverride("font_size", 17);
        info.AddChild(heading);
        info.AddChild(SimulatorTheme.Detail(model));
        var runtime = TimeSpan.FromSeconds(offer.Seconds).ToString(@"mm\:ss");
        var state = SimulatorTheme.Detail(runtime + "  ·  " + Availability(offer));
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
        JourneyId.Eclipse => (T("JourneyGallery.SolarEclipse"), T("JourneyGallery.Dallas8Apr2024Calculated")),
        JourneyId.Halley => (T("JourneyGallery.HalleyFromEarth"), T("JourneyGallery.1986ModelledTail")),
        JourneyId.NewHorizons => (T("ObjectName.craft/NewHorizons"), T("JourneyGallery.EarthToPlutoSpice")),
        JourneyId.Universe => (T("Universe.Title"), T("Universe.Model")),
        JourneyId.LocalGroup => (T("JourneyGallery.TheLocalGroup"), T("JourneyGallery.AndromedaIllustrative")),
        JourneyId.Evolution => (T("JourneyGallery.LifeOfTheSun"), T("JourneyGallery.FutureAgesIllustrative")),
        JourneyId.Nebula => (T("JourneyGallery.InsideANebula"), T("JourneyGallery.M57M27VolumeModel")),
        JourneyId.BlackHole => (T("JourneyGallery.BlackHoles"), T("JourneyGallery.LightBendingModel")),
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    private static string Availability(JourneyOffer offer) => offer.Input switch
    {
        JourneyInput.Available => T("JourneyGallery.Watch"),
        JourneyInput.Surface => T("JourneyGallery.InstallSurfaceSkyMaps"),
        JourneyInput.Ephemeris => T("JourneyGallery.DateOutsideEphemeris"),
        JourneyInput.Comet => T("JourneyGallery.InstallTheHalleyCatalogue"),
        JourneyInput.Mission => T("JourneyGallery.InstallTheMissionSpiceData"),
        JourneyInput.PlanetCentre => T("JourneyGallery.Install") + offer.Kernel,
        JourneyInput.Galaxy => T("JourneyGallery.M31MissingFromCatalogue"),
        JourneyInput.Nebula => T("JourneyGallery.M57MissingFromCatalogue"),
        JourneyInput.Lens => T("JourneyGallery.LensTablesUnavailable"),
        JourneyInput.BlackHole => T("JourneyGallery.MissingSagittariusA"),
        _ => throw new ArgumentOutOfRangeException(nameof(offer))
    };
}
