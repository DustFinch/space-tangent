// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;

namespace SpaceTangent.Godot.Simulation;

internal partial class SimulationViewport
{
    private FlightField? _flightStars;
    private float _starGain;
    internal bool SuppressAutomaticSky { get; set; }
    internal bool FieldVisible => _flightStars?.Visible == true;

    private sealed class FlightField(SimulationViewport owner)
    {
        private MultiMeshInstance3D? _node;
        private StellarCatalogue? _source;
        private JulianInstant _epoch;
        private ObjectId? _target;
        private int _excluded;
        private readonly List<StellarEntry> _stars = [];
        private readonly List<Vector3d> _positions = [];
        private Vector3d _eye;
        private Basis _basis;
        private Vector2 _size;
        private float _tangent;
        public bool Visible => _node?.Visible == true;

        public void Hide() => _node?.Hide();

        public void Draw(SimulationWorld world, Vector3d eye, JulianInstant epoch, ObjectId? target,
            Camera3D camera, float tangent, float gain)
        {
            var source = FlightStars.For(world);
            if (_node is null || source != _source ||
                Math.Abs((double)epoch.DifferenceNanoseconds(_epoch)) > 31557600d * JulianInstant.NanosecondsPerSecond)
            {
                _node ??= owner.CreatePointField("flight_stars");
                _source = source;
                _epoch = epoch;
                _stars.Clear();
                _positions.Clear();
                foreach (var star in source.Stars)
                    if (!star.IsBarycenter && star.RadiusKilometers > 0 &&
                        (star.VisualMagnitude <= 8 || star.DistanceParsecs <= 24))
                        _stars.Add(star);
                var mesh = _node.Multimesh;
                mesh.InstanceCount = _stars.Count;
                var buffer = new float[_stars.Count * 16];
                for (int i = 0; i < _stars.Count; i++)
                {
                    var star = _stars[i];
                    var p = star.StateAt(epoch).PositionKilometers / StellarEntry.KilometersPerParsec;
                    _positions.Add(p);
                    int offset = 16 * i;
                    buffer[offset] = buffer[offset + 5] = buffer[offset + 10] = 1;
                    buffer[offset + 12] = (float)p.X;
                    buffer[offset + 13] = (float)p.Y;
                    buffer[offset + 14] = (float)p.Z;
                    // Store hundredths of apparent magnitude at 1 pc and normalized B-V.
                    buffer[offset + 15] = (float)(Math.Round(100 * (star.VisualMagnitude - 5 * Math.Log10(star.DistanceParsecs))) +
                        Math.Clamp((star.ColorIndex + .4) / 2.4, .001, .999));
                }
                if (_stars.Count != 0) mesh.Buffer = buffer;
                _target = null;
                _excluded = -1;
            }
            if (_target != target)
            {
                _target = target;
                // Resolve the target once. Constructing a prefixed identifier for
                // every star on each selection produced thousands of allocations.
                var id = target?.Value;
                if (id?.StartsWith("flight/", StringComparison.Ordinal) == true)
                    id = id[7..];
                _excluded = id is null ? -1 : _stars.FindIndex(s => s.Id.Value == id);
            }
            _eye = eye / StellarEntry.KilometersPerParsec;
            _basis = camera.GlobalBasis;
            _tangent = tangent;
            _size = owner.GetViewport().GetVisibleRect().Size;
            var shader = (ShaderMaterial)_node.MaterialOverride;
            PointCamera(shader, _eye, _basis, tangent, _size);
            shader.SetShaderParameter("gain", gain);
            shader.SetShaderParameter("excluded", _excluded);
            _node.Show();
        }

        public ObjectId? Pick(Vector2 pixel)
        {
            if (!Visible || _source is null) return null;
            var picker = new PointPicker(pixel, _basis, _tangent, _size);
            int best = -1;
            for (int i = 0; i < _stars.Count; i++)
            {
                if (i == _excluded) continue;
                var star = _stars[i];
                var d = _positions[i] - _eye;
                if (picker.Near(d, out var error) &&
                    star.VisualMagnitude + 5 * Math.Log10(d.Length / star.DistanceParsecs) < 9.5)
                {
                    picker.Accept(error);
                    best = i;
                }
            }
            return best < 0 ? null : FlightStars.Target(_source, _stars[best].Id);
        }
    }

    private sealed class PointPicker(Vector2 pixel, Basis basis, float tangent, Vector2 size)
    {
        private readonly Vector3d _forward = ToAxis(-basis.Z), _east = ToAxis(basis.X), _north = ToAxis(basis.Y);
        private readonly Vector2 _offset = pixel - size * .5f;
        private readonly float _focal = .5f * size.Y / tangent;
        private double _best = 49;
        private static Vector3d ToAxis(Vector3 v) => new(v.X, -v.Z, v.Y);
        public void Accept(double error) => _best = error;
        public bool Near(Vector3d point, out double error)
        {
            error = double.MaxValue;
            double depth = Vector3d.Dot(point, _forward);
            if (depth <= .000001) return false;
            double x = Vector3d.Dot(point, _east) * _focal / depth - _offset.X;
            if (Math.Abs(x) > 7) return false;
            double y = -Vector3d.Dot(point, _north) * _focal / depth - _offset.Y;
            error = x * x + y * y;
            return error < _best;
        }
    }

    private MultiMeshInstance3D CreatePointField(string name)
    {
        var node = new MultiMeshInstance3D
        {
            Visible = false,
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true,
                Mesh = new QuadMesh { Size = Vector2.One }
            },
            MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>($"res://Shaders/{name}.gdshader") },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(-Vector3.One * 10000, Vector3.One * 20000)
        };
        AddChild(node);
        return node;
    }

    private static void PointCamera(ShaderMaterial shader, Vector3d eye, Basis basis, float tangent, Vector2 size)
    {
        static Vector3 Icrs(Vector3 v) => new(v.X, -v.Z, v.Y);
        shader.SetShaderParameter("eye", new Vector3((float)eye.X, (float)eye.Y, (float)eye.Z));
        shader.SetShaderParameter("look", Icrs(-basis.Z));
        shader.SetShaderParameter("east", Icrs(basis.X));
        shader.SetShaderParameter("north", Icrs(basis.Y));
        shader.SetShaderParameter("screen_size", size);
        shader.SetShaderParameter("tangent", tangent);
    }
}
