// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using static SpaceTangent.Godot.UI.WorkspaceText;

namespace SpaceTangent.Godot.UI;

internal sealed record JourneyActions(Action Toggle, Action<double> Seek, Action Angle, Action Explore, Action Resume,
    Action Stay, Action Return, Action Clean);

internal sealed class JourneyPlayer
{
    private readonly PanelContainer _bar;
    private readonly ColorRect _shade;
    private readonly Button _toggle, _angle, _explore, _resume;
    private readonly Label _caption, _time, _title;
    private readonly HSlider _slider;
    private readonly OptionButton _chapters;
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
        _bar = new PanelContainer { Name = "JourneyPlayer", Visible = false, GrowVertical = Control.GrowDirection.Begin };
        parent.AddChild(_bar);
        _bar.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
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
        _shade.Visible = Reduced && !Exploring;
        _caption.Visible = _subtitles.ButtonPressed && !Exploring;
        _angle.Visible = _angle.Text.Length > 0 && !Exploring;
        _toggle.Visible = _slider.Visible = _chapters.Visible = _subtitles.Visible = _gentle.Visible = _explore.Visible = !Exploring;
        _resume.Visible = Exploring;
        _time.Visible = !Exploring;
        _bar.OffsetTop = -_bar.GetCombinedMinimumSize().Y;
        _bar.OffsetBottom = 0;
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

    internal void Close()
    {
        _bar.Hide();
        _shade.Hide();
        Exploring = Clean = false;
    }
}
