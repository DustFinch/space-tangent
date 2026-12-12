// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Observing;

namespace SpaceTangent.Godot.Simulation;

internal partial class SimulationViewport
{
    private bool _liveGalacticVolume;
    private DeepSkyIndex? _liveGalaxyCatalogue;
    internal bool LiveGalacticVolumeVisible => !_renderResourcesClosed && _liveGalacticVolume && GalacticSkyVisible;

    private void ConfigureLiveGalaxies(ShaderMaterial material, DeepSkyIndex catalogue)
    {
        if (ReferenceEquals(_liveGalaxyCatalogue, catalogue)) return;
        _liveGalaxyCatalogue = catalogue;
        var galaxies = LiveGalaxyGeometry.FromCatalogue(catalogue);
        material.SetShaderParameter("live_centres", galaxies.Select(galaxy => V(galaxy.CentreKiloparsecs)).ToArray());
        material.SetShaderParameter("live_majors", galaxies.Select(galaxy => V(galaxy.Major)).ToArray());
        material.SetShaderParameter("live_normals", galaxies.Select(galaxy => V(galaxy.Normal)).ToArray());
        material.SetShaderParameter("live_bounds", galaxies.Select(galaxy => new Vector3((float)galaxy.BoundKiloparsecs,
            (float)galaxy.BoundKiloparsecs, (float)Math.Min(galaxy.BoundKiloparsecs, Math.Max(galaxy.ScaleHeight * 6, galaxy.BarAxes.Z * 3)))).ToArray());
        material.SetShaderParameter("live_disks", galaxies.Select(galaxy => new Vector4((float)galaxy.DiskLight,
            (float)galaxy.ScaleLength, (float)galaxy.ScaleHeight, (float)galaxy.Clumping)).ToArray());
        material.SetShaderParameter("live_rings", galaxies.Select(galaxy => new Vector4((float)galaxy.RingRadius,
            (float)galaxy.RingWidth, (float)galaxy.RingLight, (float)galaxy.Dust)).ToArray());
        material.SetShaderParameter("live_bars", galaxies.Select(galaxy => new Vector4((float)galaxy.BarAxes.X,
            (float)galaxy.BarAxes.Y, (float)galaxy.BarAxes.Z, (float)galaxy.BarLight)).ToArray());
        material.SetShaderParameter("live_disk_colors", galaxies.Select(galaxy => V(galaxy.DiskColor)).ToArray());
        material.SetShaderParameter("live_bar_colors", galaxies.Select(galaxy => V(galaxy.BarColor)).ToArray());
        static Vector3 V(Vector3d point) => new((float)point.X, (float)point.Y, (float)point.Z);
    }
}
