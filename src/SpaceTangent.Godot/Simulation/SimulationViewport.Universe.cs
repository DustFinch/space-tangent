// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.World;

namespace SpaceTangent.Godot.Simulation;

internal partial class SimulationViewport
{
    private UniverseField? _universe;
    internal bool SurveyVisible => _universe?.SurveyVisible == true;
    internal bool ManualRequested { get; set; }
    internal bool ManualFlight { get; set; }
    private bool _universeClean;
    internal void SetUniverseClean(bool clean) => _universeClean = clean;
    internal void SetUniverse(UniverseJourney? route, double seconds = 0, UniverseDisplay display = UniverseDisplay.Cinematic)
    {
        if (_renderResourcesClosed) return;
        if (route is null)
        {
            _universe?.Hide();
            return;
        }
        (_universe ??= new UniverseField(this)).Set(seconds, display);
    }

    private sealed class UniverseField(SimulationViewport owner)
    {
        private readonly (MultiMeshInstance3D Node, ShaderMaterial Material)?[] _layers = new (MultiMeshInstance3D, ShaderMaterial)?[3];
        private double _seconds;
        private UniverseDisplay _mode;
        private bool _enabled;
        private UniverseGuide? _guide;

        public bool SurveyVisible => _layers[2]?.Node.Visible == true;
        public bool Guided => _enabled;
        private Vector3d _eye;
        private Basis _basis;
        private Vector2 _size;
        private float _tangent;
        private double _distance;
        private bool _canPick;

        public ObjectId? Pick(Vector2 point)
        {
            if (_guide?.Pick(point) is { } mark) return mark;
            if (!_canPick) return null;
            // Do the screen-space query only on a click. A hidden survey shell
            // cannot intercept clicks intended for a foreground object.
            var picker = new PointPicker(point, _basis, _tangent, _size);
            int shell = -1, row = -1;
            for (int layer = 0; layer < _layers.Length; layer++)
            {
                if (_layers[layer]?.Node.Visible != true) continue;
                var points = UniverseSurvey.Shell(layer);
                for (int i = 0; i < points.Count; i++)
                {
                    var p = points[i].Megaparsecs;
                    if (!picker.Near(p - _eye, out double error) || _distance < .105 * p.Length) continue;
                    picker.Accept(error);
                    (shell, row) = (layer, i);
                }
            }
            return row < 0 ? null : UniverseSurvey.Target(shell, row);
        }

        public void Set(double seconds, UniverseDisplay mode)
        {
            _enabled = true;
            _seconds = seconds;
            _mode = mode;
        }

        public void Hide()
        {
            _enabled = false;
            ClearFrame();
        }

        public void ClearFrame()
        {
            _canPick = false;
            _guide?.Hide();
            foreach (var layer in _layers) layer?.Node.Hide();
        }

        public void Draw(ObserverView view, Vector3d eye, Camera3D camera, float tangent, WorldSnapshot snapshot)
        {
            bool manual = !_enabled && owner.ManualFlight;
            if (view.Navigation is not { } pose || (!manual && !view.Sky.DeepSky) ||
                !_enabled && !manual && (!view.Sky.LiveGalaxies || pose.RangeKilometers <= .04 * UniverseJourney.Megaparsec))
            {
                ClearFrame();
                return;
            }
            double mpc = manual ? eye.Length : pose.RangeKilometers / UniverseJourney.Megaparsec;
            // At a distant target the local orbit radius can be tiny while
            // the observer still sits hundreds of Mpc from the Solar System.
            mpc = Math.Max(1e-22, mpc);
            // A saved camera or Stay here retains the galaxy layer, but no running tour or guides.
            if (!_enabled)
            {
                _mode = UniverseDisplay.Cinematic;
                _seconds = UniverseJourney.TimeAtRadius(mpc * UniverseJourney.Megaparsec);
            }
            var size = owner.GetViewport().GetVisibleRect().Size;
            var basis = camera.GlobalBasis;
            if ((_enabled || manual) && _guide is null)
            {
                var canvas = new CanvasLayer { Layer = 4 };
                owner.AddChild(canvas);
                _guide = new UniverseGuide { MouseFilter = Control.MouseFilterEnum.Ignore };
                canvas.AddChild(_guide);
                _guide.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            }
            _canPick = manual && view.Sky.DeepSky && mpc > .04;
            (_eye, _basis, _size, _tangent, _distance) = (eye, basis, size, tangent, mpc);
            if (!_enabled && !manual || manual && !view.Sky.DeepSky && _seconds >= 220) _guide?.Hide();
            else _guide!.UpdatePose(snapshot, owner.CatalogueWorld!.StellarOrigin, eye, basis, tangent,
                _seconds, _mode, mpc, owner._universeClean, manual, !view.Sky.HideOrbits);
            if (!view.Sky.DeepSky)
            {
                foreach (var layer in _layers) layer?.Node.Hide();
                return;
            }
            double slice = manual || _mode == UniverseDisplay.Observed ? 0 :
                UniverseJourney.Blend(_seconds, 565, 630) * (1 - .06 * UniverseJourney.Blend(_seconds, 665, 717));
            for (int i = 0; i < _layers.Length; i++)
            {
                double reveal = i switch
                {
                    0 => UniverseJourney.Blend(mpc, .04, .23),
                    1 => UniverseJourney.Blend(mpc, 1.5, 8),
                    _ => UniverseJourney.Blend(mpc, 20, 80)
                };
                if (reveal <= 0)
                {
                    _layers[i]?.Node.Hide();
                    continue;
                }
                var (node, shader) = _layers[i] ??= Create(i);
                PointCamera(shader, eye, basis, tangent, size);
                shader.SetShaderParameter("manual", manual);
                shader.SetShaderParameter("scale_mpc", (float)mpc);
                shader.SetShaderParameter("reveal", (float)reveal);
                shader.SetShaderParameter("slice", (float)slice);
                shader.SetShaderParameter("style", (int)_mode);
                node.Show();
            }
        }

        private (MultiMeshInstance3D, ShaderMaterial) Create(int index)
        {
            var points = UniverseSurvey.Shell(index);
            var node = owner.CreatePointField("universe");
            var shader = (ShaderMaterial)node.MaterialOverride;
            shader.SetShaderParameter("shell", index);
            var mesh = node.Multimesh;
            mesh.InstanceCount = points.Count;
            // Use one upload per shell. The shader projects the equatorial positions directly,
            // keeping ordinary scene coordinates out of the megaparsec calculations.
            var buffer = new float[points.Count * 16];
            for (int i = 0; i < points.Count; i++)
            {
                var point = points[i];
                int offset = 16 * i;
                buffer[offset] = buffer[offset + 5] = buffer[offset + 10] = 1;
                buffer[offset + 12] = (float)point.Megaparsecs.X;
                buffer[offset + 13] = (float)point.Megaparsecs.Y;
                buffer[offset + 14] = (float)point.Megaparsecs.Z;
                buffer[offset + 15] = point.Warmth + point.Light / 256f;
            }
            mesh.Buffer = buffer;
            return (node, shader);
        }
    }
}
