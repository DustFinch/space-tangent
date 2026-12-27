// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.World;

namespace SpaceTangent.Godot.Simulation;

internal partial class SimulationViewport
{
    private UniverseField? _universe;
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

        public bool Guided => _enabled;
        public ObjectId? Pick(Vector2 point) => _guide?.Pick(point);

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
            double mpc = pose.RangeKilometers / UniverseJourney.Megaparsec;
            // A saved camera or Stay here retains the galaxy layer, but no running tour or guides.
            if (!_enabled)
            {
                _mode = UniverseDisplay.Cinematic;
                _seconds = UniverseJourney.TimeAtRadius(pose.RangeKilometers);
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
            if (!_enabled && !manual) _guide?.Hide();
            else _guide!.UpdatePose(snapshot, owner.CatalogueWorld!.StellarOrigin, eye, basis, tangent,
                _seconds, _mode, mpc, owner._universeClean, manual, !view.Sky.HideOrbits);
            if (!view.Sky.DeepSky)
            {
                foreach (var layer in _layers) layer?.Node.Hide();
                return;
            }
            double slice = _mode == UniverseDisplay.Observed ? 0 :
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
                shader.SetShaderParameter("eye", new Vector3((float)eye.X, (float)eye.Y, (float)eye.Z));
                shader.SetShaderParameter("look", Icrs(-basis.Z));
                shader.SetShaderParameter("east", Icrs(basis.X));
                shader.SetShaderParameter("north", Icrs(basis.Y));
                shader.SetShaderParameter("screen_size", size);
                shader.SetShaderParameter("tangent", tangent);
                shader.SetShaderParameter("scale_mpc", (float)mpc);
                shader.SetShaderParameter("reveal", (float)reveal);
                shader.SetShaderParameter("slice", (float)slice);
                shader.SetShaderParameter("style", (int)_mode);
                node.Show();
            }
        }

        private static Vector3 Icrs(Vector3 v) => new(v.X, -v.Z, v.Y);

        private (MultiMeshInstance3D, ShaderMaterial) Create(int index)
        {
            var points = index switch { 0 => UniverseSurvey.Nearby, 1 => UniverseSurvey.Regional, _ => UniverseSurvey.Distant };
            var shader = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/universe.gdshader") };
            shader.SetShaderParameter("shell", index);
            var mesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true,
                Mesh = new QuadMesh { Size = Vector2.One }, InstanceCount = points.Count
            };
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
            var node = new MultiMeshInstance3D
            {
                Multimesh = mesh, MaterialOverride = shader, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                CustomAabb = new Aabb(-Vector3.One * 10000, Vector3.One * 20000)
            };
            owner.AddChild(node);
            return (node, shader);
        }
    }
}
