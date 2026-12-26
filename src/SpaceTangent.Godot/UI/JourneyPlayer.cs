// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using static SpaceTangent.Godot.UI.WorkspaceText;

namespace SpaceTangent.Godot.UI;

internal sealed record JourneyActions(Action Toggle, Action<double> Seek, Action Angle, Action Explore, Action Resume,
    Action Stay, Action Return, Action Clean);

internal sealed class JourneyPlayer
{
    private readonly PanelContainer _bar;
    private readonly Panel _locator;
    private NewHorizonsExperience? _route;
    private Vector3d _probe;
    private readonly ColorRect _shade;
    private readonly Button _toggle, _angle, _explore, _resume;
    private readonly Label _caption, _time, _title;
    private readonly HSlider _slider;
    private readonly OptionButton _chapters, _captionSize;
    private readonly CheckButton _subtitles, _gentle;
    private readonly HFlowContainer _commands;
    private double[] _starts = [];
    internal bool Reduced => _gentle.ButtonPressed;
    internal bool Clean { get; private set; }
    internal bool Exploring { get; private set; }

    internal JourneyPlayer(Control parent, JourneyActions actions)
    {
        _shade = new ColorRect { Color = new Color("06122155"), MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        parent.AddChild(_shade);
        _shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _locator = new Panel { Name = "MissionLocator", Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore,
            Position = new(18, 18), Size = new(308, 148) };
        _locator.AddThemeStyleboxOverride("panel", SimulatorTheme.Box(new Color("0a1422dd"), SimulatorTheme.Border, 0, 0));
        parent.AddChild(_locator);
        _locator.Draw += DrawLocator;
        _bar = new PanelContainer { Name = "JourneyPlayer", Visible = false, GrowVertical = Control.GrowDirection.Begin };
        parent.AddChild(_bar);
        _bar.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
        _bar.MinimumSizeChanged += FitBar;
        _bar.AddThemeStyleboxOverride("panel", SimulatorTheme.Box(new Color("0a1422ee"), SimulatorTheme.Border, 18, 10));
        var lines = new VBoxContainer();
        _bar.AddChild(lines);
        var heading = new HBoxContainer();
        lines.AddChild(heading);
        _title = new Label { Name = "PlayerTitle", ThemeTypeVariation = "WorkspaceTitle", ClipText = true,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        heading.AddChild(_title);
        _time = new Label { Name = "PlayerTime", TextDirection = Control.TextDirection.Ltr };
        heading.AddChild(_time);
        _caption = SimulatorTheme.Detail("");
        _caption.Name = "PlayerCaption";
        _caption.AddThemeColorOverride("font_color", SimulatorTheme.Ink);
        _caption.AddThemeFontSizeOverride("font_size", 16);
        lines.AddChild(_caption);
        _slider = new HSlider { Name = "PlayerProgress", Step = .01, LayoutDirection = Control.LayoutDirectionEnum.Ltr };
        _slider.ValueChanged += value => actions.Seek(value);
        lines.AddChild(_slider);
        _commands = new HFlowContainer();
        lines.AddChild(_commands);
        Button Command(string id, string label, Action action)
        {
            var button = SimulatorButtons.Add(_commands, label, () =>
            {
                parent.GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
                action();
            });
            button.Name = "Player" + id;
            return button;
        }
        _toggle = Command("Toggle", "", actions.Toggle);
        _chapters = new OptionButton { Name = "PlayerChapters", CustomMinimumSize = new(204, 0), FitToLongestItem = false };
        _chapters.ItemSelected += index => { _chapters.ReleaseFocus(); actions.Seek(_starts[index]); };
        _commands.AddChild(_chapters);
        _angle = Command("Angle", "", actions.Angle);
        _subtitles = new CheckButton { Name = "PlayerSubtitles", ButtonPressed = true, Text = T("JourneyPlayer.Captions") };
        _subtitles.Toggled += _ => Layout();
        _commands.AddChild(_subtitles);
        _captionSize = new() { Name = "PlayerCaptionSize", AccessibilityName = T("JourneyPlayer.Captions") };
        foreach (int percent in new[] { 100, 125, 150 }) _captionSize.AddItem($"{percent}%");
        _captionSize.ItemSelected += index => CaptionSize((int)index);
        _commands.AddChild(_captionSize);
        _gentle = new CheckButton { Name = "PlayerGentle", Text = T("JourneyPlayer.Gentle"),
            TooltipText = T("JourneyPlayer.HalfSpeedAndDimmerHighlights") };
        _gentle.Toggled += _ => Layout();
        _commands.AddChild(_gentle);
        _explore = Command("Explore", T("JourneyPlayer.ExploreFromHere"), actions.Explore);
        _resume = Command("Resume", T("JourneyPlayer.ResumeRoute"), actions.Resume);
        Command("Stay", T("JourneyPlayer.StayHere"), actions.Stay);
        Command("Return", T("JourneyPlayer.ReturnToOriginalView"), actions.Return);
        Command("Clean", T("JourneyPlayer.HideUiF9"), actions.Clean);
    }

    internal void Describe(string title, double duration, IReadOnlyList<(double Seconds, string Title)> chapters, string angle)
    {
        _title.Text = title;
        _slider.MaxValue = duration;
        _chapters.Clear();
        _starts = chapters.Select(x => x.Seconds).ToArray();
        foreach (var item in chapters) _chapters.AddItem(item.Title);
        _angle.Text = angle;
    }

    internal void Start()
    {
        _shade.MoveToFront();
        _bar.MoveToFront();
        SetMode(false, false);
    }

    internal void SetMode(bool explore, bool clean)
    {
        Exploring = explore;
        Clean = clean;
        Layout();
    }

    private void Layout()
    {
        _bar.Visible = !Clean;
        _locator.Visible = _route is not null && !Clean && !Exploring;
        _shade.Visible = Reduced && !Exploring;
        _captionSize.Visible = _caption.Visible = _subtitles.ButtonPressed && !Exploring;
        _angle.Visible = _angle.Text.Length > 0 && !Exploring;
        _toggle.Visible = _slider.Visible = _chapters.Visible = _subtitles.Visible = _gentle.Visible = _explore.Visible = !Exploring;
        _resume.Visible = Exploring;
        _time.Visible = !Exploring;
        FitBar();
    }

    internal void ToggleSubtitles() => _subtitles.ButtonPressed = !_subtitles.ButtonPressed;
    internal void CycleCaptionSize() => CaptionSize((_captionSize.Selected + 1) % _captionSize.ItemCount);

    private void CaptionSize(int index)
    {
        _subtitles.ButtonPressed = true;
        _captionSize.Select(index);
        _caption.AddThemeFontSizeOverride("font_size", 16 + 4 * index);
        Layout();
    }

    internal double StepChapter(int direction)
    {
        int current = Math.Max(0, Array.FindLastIndex(_starts, start => _slider.Value >= start));
        return _starts[Math.Clamp(current + direction, 0, _starts.Length - 1)];
    }

    internal void AngleLabel(string text)
    {
        if (_angle.Text != text) _angle.Text = text;
    }

    private void FitBar()
    {
        if (!_bar.Visible) return;
        // A wrapping label can report one line per glyph until its parent is laid out.
        _bar.OffsetBottom = 0;
        _bar.OffsetTop = -_bar.GetCombinedMinimumSize().Y;
    }

    internal void EclipseAngle(int angle, bool room)
    {
        _title.Text = angle switch
        {
            1 => T("JourneyPlayer.DallasNewYork"),
            2 => T("JourneyPlayer.DallasEarthFromSpace"),
            _ => T("JourneyPlayer.DallasSolarEclipse")
        };
        _angle.Text = angle switch
        {
            1 => T("JourneyPlayer.EarthFromSpace"),
            2 => T("JourneyPlayer.DallasOnly"),
            _ => T("Player.NewYork")
        };
        _angle.Visible = !Exploring && (room || angle != 0);
    }

    internal void ShowFrame(bool playing, double seconds, string clock, string caption)
    {
        if (Clean || Exploring) return;
        _toggle.Text = playing ? T("Eclipses.Pause") : T("Journeys.Play");
        _slider.SetValueNoSignal(seconds);
        int index = Math.Max(0, Array.FindLastIndex(_starts, start => seconds >= start));
        if (_chapters.Selected != index) _chapters.Select(index);
        _time.Text = TimeSpan.FromSeconds(seconds).ToString(@"mm\:ss") + " / " +
            TimeSpan.FromSeconds(_slider.MaxValue).ToString(@"mm\:ss") + "   ·   " + clock;
        if (_caption.Text != caption) _caption.Text = caption;
    }

    internal void Locate(NewHorizonsExperience? route, Vector3d probe)
    {
        if (_route == route && _probe == probe) return;
        _route = route;
        _probe = probe;
        _locator.Visible = route is not null && !Clean && !Exploring;
        _locator.QueueRedraw();
    }

    private void DrawLocator()
    {
        if (_route is not { } route) return;
        // Orthographic projection on the plane through the three encounter positions.
        var points = route.OverviewPaths[0].PointsKilometers;
        var origin = points[0];
        var axis = route.PlutoPassKilometers - origin;
        var jupiter = route.JupiterPassKilometers - origin;
        if (axis.Length < 1) return;
        var x = axis / axis.Length;
        var across = jupiter - x * Vector3d.Dot(jupiter, x);
        if (across.Length < 1) return;
        var y = across / across.Length;
        Vector2 Project(Vector3d point)
        {
            var v = (point - origin) / axis.Length;
            return new(28 + 246*(float)Vector3d.Dot(v,x), 80 - 246*(float)Vector3d.Dot(v,y));
        }
        var path = points.Select(Project).ToArray();
        _locator.DrawPolyline(path, new Color("6c98bf"), 1.5f, true);
        _locator.DrawCircle(Project(origin), 4, new Color("64b8eb"));
        _locator.DrawCircle(Project(route.JupiterPassKilometers), 5, new Color("e4b890"));
        _locator.DrawCircle(Project(route.PlutoPassKilometers), 4, new Color("e8d9cb"));
        var here = Project(_probe);
        _locator.DrawCircle(here, 8, new Color("f5bd5777"));
        _locator.DrawCircle(here, 3, new Color("fff3be"));
        var font = _title.GetThemeFont("font");
        _locator.DrawString(font, new(13, 23), T("ObjectName.craft/NewHorizons"), HorizontalAlignment.Left, 270, 15, SimulatorTheme.Ink);
        void LabelAt(int left, int top, string key) => _locator.DrawString(font, new(left,top), T(key),
            HorizontalAlignment.Center, 92, 13, SimulatorTheme.Ink);
        LabelAt(0, 120, "Journeys.Earth");
        LabelAt(25, 45, "Journeys.Jupiter");
        LabelAt(211, 120, "Journeys.Pluto");
    }

    internal void Close()
    {
        Locate(null, default);
        _bar.Hide();
        _shade.Hide();
        Exploring = Clean = false;
    }
}
