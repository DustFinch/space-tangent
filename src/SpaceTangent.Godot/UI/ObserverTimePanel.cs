// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Time;
using SpaceTangent.Godot.Simulation;

namespace SpaceTangent.Godot.UI;

internal sealed record ObserverTimePanelActions(Action<int> TogglePlaying, Action<bool, int> Synchronize,
    Action<string, string> SeekUtc, Action<int, string> SeekTimeline, Action<int, double> Advance,
    Action<DeltaTModel> SetDeltaT, Action UpdateActiveFrame, Action<int, double> SetRate);

// Owns the clock controls and display cache, with observer operations supplied
// separately from construction. It never reads private scene state.
internal sealed class ObserverTimePanel
{
    private readonly SimulatorWorkspace _workspace;
    private readonly ObserverViewHost _host;
    private readonly ObserverTimePanelActions _actions;
    private readonly Func<JulianInstant, DeltaTModel, string> _civilLabel;
    private readonly Label _timeHeading, _calendarTime, _otherCalendars;
    private readonly Button _playFromPanel;
    private readonly CheckButton _sync;
    private readonly OptionButton _deltaT;
    private long? _otherCalendarDay;
    internal OptionButton Model => _deltaT;

    internal ObserverTimePanel(SimulatorWorkspace workspace, ObserverViewHost host,
        ObserverTimePanelActions actions, Func<JulianInstant, DeltaTModel, string> civilLabel)
    {
        _workspace = workspace; _host = host; _actions = actions; _civilLabel = civilLabel;
        var toolbar = workspace.Toolbar;
        var time = _workspace.AddPage("Time", WorkspaceText.T("Time.Time"), "Location");
        _timeHeading = new Label { ThemeTypeVariation = "WorkspaceTitle" };
        time.AddChild(_timeHeading);
        _calendarTime = SimulatorTheme.Detail("");
        time.AddChild(_calendarTime);
        _playFromPanel = SimulatorButtons.Add(time, ViewControls.PlaybackButton(false), () => _actions.TogglePlaying(_host.Active));
        var rates = new HBoxContainer();
        time.AddChild(rates);
        foreach (int rate in new[] { 1, 1000, 1_000_000 })
        {
            var control = SimulatorButtons.Add(rates, WorkspaceText.Quantity($"{rate:N0}×"), () => _actions.SetRate(_host.Active, rate));
            control.Name = "TimeRate" + rate;
            control.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }
        _sync = new CheckButton { Name = "SyncViewTime", ButtonPressed = true };
        _sync.Toggled += enabled => _actions.Synchronize(enabled, _host.Active);
        _sync.TooltipText = WorkspaceText.T("Time.SynchronizeTheClocksOfAllViews");
        toolbar.AddChild(_sync);
        time.AddChild(SimulatorTheme.Section(WorkspaceText.T("Time.GoToDate")));
        var dateFields = new HBoxContainer();
        time.AddChild(dateFields);
        var utcDate = new LineEdit { Name = "UtcDate", PlaceholderText = "YYYY-MM-DD", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var utcTime = new LineEdit { Name = "UtcTime", PlaceholderText = "HH:MM:SS", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        dateFields.AddChild(utcDate);
        dateFields.AddChild(utcTime);
        utcDate.TextSubmitted += _ => _actions.SeekUtc(utcDate.Text, utcTime.Text);
        utcTime.TextSubmitted += _ => _actions.SeekUtc(utcDate.Text, utcTime.Text);
        var dateActions = new HBoxContainer();
        time.AddChild(dateActions);
        SimulatorButtons.Add(dateActions, WorkspaceText.T("Time.Now"), () =>
        {
            DateTime utc = DateTime.UtcNow;
            _actions.SeekUtc(utc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), utc.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
        });
        SimulatorButtons.Add(dateActions, WorkspaceText.T("Time.GoToUtc"), () => _actions.SeekUtc(utcDate.Text, utcTime.Text));
        var epochInput = new LineEdit { PlaceholderText = WorkspaceText.T("Time.JulianDateTdb"), Name = "TimePanelEpoch" };
        epochInput.TextSubmitted += text => _actions.SeekTimeline(_host.Active, text);
        time.AddChild(epochInput);
        time.AddChild(SimulatorTheme.Section(WorkspaceText.T("Time.Step")));
        var steps = new HFlowContainer();
        time.AddChild(steps);
        foreach (var (label, seconds) in new[]
        {
            (WorkspaceText.T("Time.1Y"), -31_557_600), (WorkspaceText.T("Time.1D"), -86400),
            (WorkspaceText.T("ViewHost.1H"), -3600), (WorkspaceText.T("ViewHost.1H2"), 3600),
            (WorkspaceText.T("Time.1D2"), 86400), (WorkspaceText.T("Time.1Y2"), 31_557_600)
        })
            SimulatorButtons.Add(steps, label, () => _actions.Advance(_host.Active, seconds));
        time.AddChild(SimulatorTheme.Section(WorkspaceText.T("Time.TModel")));
        _deltaT = new OptionButton { Name = "DeltaTModel" };
        _deltaT.AddItem(WorkspaceText.T("Time.TEspenakMeeus"), (int)DeltaTModel.EspenakMeeus2006);
        _deltaT.AddItem(WorkspaceText.T("Time.TMorrisonStephenson"), (int)DeltaTModel.MorrisonStephenson2004);
        _deltaT.AddItem(WorkspaceText.T("Time.TFixedOffset"), (int)DeltaTModel.FixedOffset);
        _deltaT.ItemSelected += index => _actions.SetDeltaT((DeltaTModel)_deltaT.GetItemId((int)index));
        time.AddChild(_deltaT);

        var calendars = _workspace.AddPage("Calendars", WorkspaceText.T("Time.Calendars"), "Location");
        calendars.AddChild(SimulatorTheme.Detail(WorkspaceText.T("Time.CivilDayFromUtcOrThe")));
        _otherCalendars = SimulatorTheme.Detail("");
        _otherCalendars.Name = "CalendarLabels";
        calendars.AddChild(_otherCalendars);
        _otherCalendars.VisibilityChanged += () => { if (_otherCalendars.IsVisibleInTree()) _actions.UpdateActiveFrame(); };
    }

    internal void LanguageChanged() => _otherCalendars.Text = "";

    internal void Update(int activeView, ObserverView active, bool synchronized, int viewCount, DeltaTModel model)
    {
        _sync.Visible = viewCount > 1;
        _sync.SetPressedNoSignal(synchronized);
        _sync.Text = synchronized ? WorkspaceText.T("Time.ClocksLinked")
            : WorkspaceText.T("Time.ClocksIndependent");
        string playback = active.Playing ? WorkspaceText.T("Time.Playing") : WorkspaceText.T("Time.Paused");
        _workspace.Observation.Text = $"{WorkspaceText.T("Workspace.View")} {activeView + 1} · {playback}";
        _timeHeading.Text = FormattableString.Invariant($"JD {active.Epoch.ToJulianDate():F6}");
        _calendarTime.Text = _civilLabel(active.Epoch, model) +
            (active.Playing && active.PlaybackRate is { } rate ? " · " + WorkspaceText.Quantity($"{rate:G7}×") : "");
        if (_otherCalendars.IsVisibleInTree())
        {
            var civilDay = CivilCalendarDisplay.CivilDay(active.Epoch, model);
            if (_otherCalendarDay != civilDay?.DayNumber || _otherCalendars.Text.Length == 0)
            {
                _otherCalendarDay = civilDay?.DayNumber;
                _otherCalendars.Text = civilDay is { } date ? CivilCalendarDisplay.Format(date, WorkspaceText.Pack) : WorkspaceText.T("Time.CivilCalendarsUnavailableAtThisEpoch");
            }
        }
        _playFromPanel.Text = ViewControls.PlaybackButton(active.Playing);
    }
}
