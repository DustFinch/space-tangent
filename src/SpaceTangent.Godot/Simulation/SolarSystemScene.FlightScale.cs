// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.World;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    // Attach to the canvas, not the layout container. Opening the scale must
    // neither resize the render target nor affect the adjacent observer.
    internal sealed class FlightScale
    {
        private readonly Control _overlay;
        private readonly Button _toggle;
        private readonly Label _readout;
        private readonly ScrollContainer _scroll;
        private readonly List<(Button Button, double Radius)> _steps = [];
        private Vector3d? _eye;
        private ulong _sampleTime;
        private double _speed;
        private string _distance = "";

        internal void ExpireSpeed()
        {
            if (_speed <= 0 || Time.GetTicksMsec() - _sampleTime < 180) return;
            _speed = 0;
            _readout.Text = _distance;
        }

        internal FlightScale(SolarSystemScene scene, ViewControls controls)
        {
            _overlay = new Control { Name = "FlightScale", MouseFilter = Control.MouseFilterEnum.Ignore };
            controls.Canvas.AddChild(_overlay);
            _overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            _toggle = new Button
            {
                Name = "FlightScaleToggle", Text = WorkspaceText.T("Workspace.Scale"),
                ToggleMode = true, FocusMode = Control.FocusModeEnum.None
            };
            _overlay.AddChild(_toggle);
            _readout = new Label
            {
                Name = "FlightDistance", MouseFilter = Control.MouseFilterEnum.Ignore,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
            };
            _readout.AddThemeConstantOverride("outline_size", 5);
            _readout.AddThemeColorOverride("font_outline_color", new Color(.015f,.025f,.045f,.92f));
            _readout.AddThemeColorOverride("font_color", new Color(.71f,.88f,1));
            _overlay.AddChild(_readout);
            _scroll = new ScrollContainer
            {
                Name = "FlightScaleStops", Visible = false, FollowFocus = true,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                MouseFilter = Control.MouseFilterEnum.Stop, MouseForcePassScrollEvents = false
            };
            _overlay.AddChild(_scroll);
            _scroll.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(.03f, .065f, .105f, .95f) });
            var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            _scroll.AddChild(list);
            foreach (var chapter in UniverseJourney.Story.Chapters)
            {
                double radius = UniverseJourney.RadiusAt(chapter.Seconds);
                var button = new Button
                {
                    Name = "Flight_" + chapter.Id, Text = JourneyTitle(chapter),
                    Alignment = HorizontalAlignment.Left, TooltipText = JourneyTitle(chapter) + " · " + ScaleLabel(radius),
                    ClipText = true, FocusMode = Control.FocusModeEnum.None,
                    TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
                };
                list.AddChild(button);
                _steps.Add((button, radius));
                button.Pressed += () =>
                {
                    int view = scene._views.IndexOf(controls);
                    if (view < 0) return;
                    _toggle.ButtonPressed = false;
                    scene.ActivateView(view);
                    scene.Navigation.SeekRange(view, radius);
                };
            }
            _toggle.Toggled += open => _scroll.Visible = open;
            _overlay.Resized += Layout;
            Layout();

            void Layout()
            {
                var size = _overlay.Size;
                var extent = _toggle.GetCombinedMinimumSize();
                float right = size.X - 10;
                _toggle.Position = new(right - extent.X, 9);
                _toggle.Size = extent;
                _readout.Position = new(8, 9);
                _readout.Size = new(Math.Max(0, right - extent.X - 18), extent.Y);
                float width = Math.Min(238, Math.Max(0, right - 10));
                float top = 14 + extent.Y;
                _scroll.Position = new(right - width, top);
                _scroll.Size = new(width, Math.Max(0, size.Y - top - 8));
            }
        }

        public void Update(bool show, NavigationCamera? camera, WorldSnapshot snapshot, SimulationSession session,
            int index, bool manual)
        {
            _overlay.Visible = show && camera.HasValue;
            if (!_overlay.Visible || camera is not { } pose)
            {
                _toggle.ButtonPressed = false;
                _eye = null;
                return;
            }
            ulong now = Time.GetTicksMsec();
            var eye = pose.AnchorKilometers + pose.ResolvePlacement(snapshot, session.DeltaT).OffsetKilometers;
            if (_eye is null || now - _sampleTime >= 100)
            {
                _speed = _eye is { } previous ? (eye - previous).Length * 1000 / Math.Max(1, now - _sampleTime) : 0;
                _sampleTime = now;
                _eye = eye;
            }
            _readout.Visible = manual || _toggle.ButtonPressed;
            if (!_readout.Visible) return;
            _distance = ScaleLabel(pose.RangeKilometers);
            double selection = session.SelectionDistance(index, snapshot);
            if (Math.Abs(selection - pose.RangeKilometers) > pose.RangeKilometers * .01)
                _distance += "   ·   ◎ " + ScaleLabel(selection);
            var text = _distance;
            if (_speed > .5) text += "   ·   " + ScaleLabel(_speed) + "/s";
            _readout.Text = text;
            if (!_scroll.Visible) return;
            var nearest = _steps.MinBy(step => Math.Abs(Math.Log(pose.RangeKilometers / step.Radius)));
            foreach (var step in _steps)
                step.Button.Modulate = step == nearest ? new Color(.44f,.9f,1) : Colors.White;
        }
    }
}
