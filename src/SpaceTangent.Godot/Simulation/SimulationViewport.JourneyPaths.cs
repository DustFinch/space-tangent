// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;

namespace SpaceTangent.Godot.Simulation;

internal partial class SimulationViewport
{
    private IReadOnlyList<JourneyPath>? _journeyPaths;
    private readonly List<StandardMaterial3D> _journeyPathMaterials = [];
    private MeshInstance3D? _journeyPathNode;
    private ImmediateMesh? _journeyPathMesh;
    internal int JourneyOverviewPathCount => !_renderResourcesClosed && _journeyPathNode?.Visible == true ? _journeyPaths?.Count ?? 0 : 0;

    internal void SetJourneyOverview(IReadOnlyList<JourneyPath>? paths)
    {
        if (_renderResourcesClosed || ReferenceEquals(paths, _journeyPaths)) return;
        if (paths is not null && (paths.Count > 16 || paths.Any(path => path.PointsKilometers.Count is < 2 or > 512 ||
                path.PointsKilometers.Any(point => !point.IsFinite))))
            throw new ArgumentOutOfRangeException(nameof(paths));
        _journeyPaths = paths;
        _journeyPathNode?.Hide(); _journeyPathMesh?.ClearSurfaces();
        foreach (var material in _journeyPathMaterials) material.Dispose();
        _journeyPathMaterials.Clear();
        if (paths is not null)
            foreach (var path in paths) _journeyPathMaterials.Add(LineMaterial(path.Color, path.Name == "New Horizons" ? 1 : .55));
    }

    private void DrawJourneyOverview(Func<Vector3d, (Vector3 Position, double Scale)> project)
    {
        if (_journeyPaths is null || !ShowPlanetOrbits) { _journeyPathNode?.Hide(); return; }
        if (_journeyPathMesh is null)
        {
            _journeyPathMesh = new();
            _journeyPathNode = new() { Mesh = _journeyPathMesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(_journeyPathNode);
        }
        _journeyPathMesh.ClearSurfaces();
        for (int i = 0; i < _journeyPaths.Count; i++)
        {
            _journeyPathMesh.SurfaceBegin(Mesh.PrimitiveType.LineStrip, _journeyPathMaterials[i]);
            foreach (var point in _journeyPaths[i].PointsKilometers) _journeyPathMesh.SurfaceAddVertex(project(point).Position);
            _journeyPathMesh.SurfaceEnd();
        }
        _journeyPathNode!.Show();
    }

    private void CloseJourneyOverview()
    {
        if (_journeyPathNode is not null) { _journeyPathNode.Hide(); _journeyPathNode.Mesh = null; }
        _journeyPathMesh?.Dispose(); _journeyPathMesh = null;
        foreach (var material in _journeyPathMaterials) material.Dispose();
        _journeyPathMaterials.Clear(); _journeyPaths = null;
    }
}
