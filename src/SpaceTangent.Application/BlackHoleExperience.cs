// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.World;

namespace SpaceTangent.Application;

public enum CompactEmissionMode { Physical, Illustrative }
public enum CompactRenderQuality { Fast, Balanced, Detailed }

public static class CompactObjectAppearance
{
    /// <summary>A supplied inclination is retained. An unknown axis is invented only for explicitly illustrative emission.</summary>
    public static Vector3d? DiskAxis(BlackHole hole, bool illustrative)
    {
        ArgumentNullException.ThrowIfNull(hole);
        if (hole.DiskAxis() is { } known) return known;
        if (!illustrative) return null;
        var near = hole.Direction * -1;
        var north = new Vector3d(0,0,1) - near * near.Z;
        if (north.Length < 1e-8) north = Vector3d.Cross(near,new(1,0,0));
        north /= north.Length;
        return near * .5 + north * Math.Sqrt(.75);
    }

    public static double RenderScale(CompactRenderQuality quality) => quality switch
    {
        CompactRenderQuality.Fast => .5, CompactRenderQuality.Balanced => .75, CompactRenderQuality.Detailed => 1,
        _ => throw new ArgumentOutOfRangeException(nameof(quality))
    };
}

/// <summary>Safe illustrative camera placements in Schwarzschild radii; no spacecraft dynamics or physical-clock advance.</summary>
public sealed class BlackHoleExperience
{
    public const double DurationSeconds = 150;
    public static IReadOnlyList<ObjectId> Featured { get; } = Array.AsReadOnly(new ObjectId[]
        { new("black-hole/sgra"), new("black-hole/m87"), new("black-hole/cyg-x1") });
    public BlackHole Hole { get; }
    public Vector3d AnchorKilometers { get; }
    private readonly Basis3d _axes;
    private static readonly double[] Radii = [90,45,12,8,55,45,90];
    private static readonly double[] Inclinations = [65,78,70,65,25,80,50];
    private static readonly double[] JetPass = [78,63,70,65,21,76,82];
    private static readonly double[] BinaryPass = [72,82,70,65,25,84,63];
    private static readonly double[] Azimuths = [0,.2,.6,1.2,2.4,Math.PI,Math.Tau];
    public JourneyTimeline Timeline { get; } = new([
        new("bh-approach","Approaching the compact object","Mass and distance come from the installed catalogue. This is a supported illustrative camera path, not free fall. The physical date stays fixed; distances are shown in Schwarzschild radii.",0),
        new("bh-disk","Across the accretion disk","Choose physical or illustrative emission. The physical thin-disk model assumes an accretion rate; it is not an observation. Illustrative colours, corona and jets make the structure readable.",25),
        new("bh-ring","The lensed ring","Bent light reveals the far side of the disk and the background. The apparent shadow is larger than the horizon. Pause to compare emission modes without moving the camera.",55),
        new("bh-close","A close supported pass","The camera remains at least eight Schwarzschild radii from the centre. It does not cross the horizon. This path does not calculate the thrust, tides or radiation needed for a real spacecraft.",80),
        new("bh-polar","Above the disk","The illustrative plasma includes a hot corona and two beamed jets. Their visible-light colours are artistic; unknown disk orientations are supplied only in illustrative mode.",100),
        new("bh-far-side","The other side","Orbit around the same fixed disk axis and compare approaching and receding material. Catalogue spin is retained; missing spin is not fitted to make the image brighter.",125),
        new("bh-end","Return to a wide view","Continue with ordinary navigation, revisit a chapter or choose a different compact object. Cameras, scientific clocks, emission preferences and Delta-T remain independent between views.",DurationSeconds)
    ]);

    public static BlackHoleExperience FromSnapshot(SimulationWorld world, WorldSnapshot snapshot, ObjectId id)
    {
        ArgumentNullException.ThrowIfNull(world);
        var hole=world.BlackHoles.Find(id) ?? throw new OperationUnavailableException("The compact object is absent from the catalogue.");
        ArgumentNullException.ThrowIfNull(snapshot);
        if(!snapshot.TryState(id,out var state)) throw new OperationUnavailableException("The compact object's spatial state is unavailable.");
        return new(hole,world.StellarOrigin,state.PositionKilometers);
    }

    public BlackHoleExperience(BlackHole hole, Vector3d stellarOrigin, Vector3d? installedAnchor = null)
    {
        ArgumentNullException.ThrowIfNull(hole);
        if (!stellarOrigin.IsFinite || stellarOrigin.Length > 1e23 || !hole.PositionKilometers.IsFinite ||
            !hole.Direction.IsFinite || Math.Abs(hole.Direction.Length-1)>1e-8 || hole.DistanceParsecs<=0 ||
            !double.IsFinite(hole.Spin) || hole.Spin is < 0 or > .998 ||
            !double.IsFinite(hole.SchwarzschildRadiusKilometers) || hole.SchwarzschildRadiusKilometers <= 0 ||
            hole.SchwarzschildRadiusKilometers*8 < NavigationCamera.MinRange ||
            hole.SchwarzschildRadiusKilometers > 1e20) throw new ArgumentOutOfRangeException(nameof(hole));
        Hole=hole; AnchorKilometers=installedAnchor??hole.PositionKilometers+stellarOrigin;
        if (!AnchorKilometers.IsFinite || AnchorKilometers.Length > 1e23) throw new ArgumentOutOfRangeException(nameof(stellarOrigin));
        var axis=CompactObjectAppearance.DiskAxis(hole,true)!.Value;
        var major=Vector3d.Cross(axis,new(0,0,1));
        if(major.Length<1e-8) major=Vector3d.Cross(axis,new(1,0,0));
        major/=major.Length; _axes=new(major,Vector3d.Cross(axis,major),axis);
    }

    public NavigationCamera CameraAt(double seconds)
    {
        var position=Timeline.At(seconds); int index=0;
        while(index+1<Timeline.Chapters.Count && Timeline.Chapters[index+1].Seconds<=seconds) index++;
        int next=Math.Min(index+1,Radii.Length-1); double t=position.Fraction; t=t*t*(3-2*t);
        double radius=Math.Exp(Math.Log(Radii[index])+(Math.Log(Radii[next])-Math.Log(Radii[index]))*t);
        var angles = Hole.Id.Value switch
        {
            "black-hole/m87" => JetPass,
            "black-hole/cyg-x1" => BinaryPass,
            _ => Inclinations
        };
        double inclination=(angles[index]+(angles[next]-angles[index])*t)*Math.PI/180;
        double azimuth=Azimuths[index]+(Azimuths[next]-Azimuths[index])*t;
        var offset=_axes.Transform(new(Math.Sin(inclination)*Math.Cos(azimuth),Math.Sin(inclination)*Math.Sin(azimuth),Math.Cos(inclination)));
        var forward=offset*-1; var up=_axes.Z-forward*Vector3d.Dot(_axes.Z,forward); up/=up.Length;
        double range=radius*Hole.SchwarzschildRadiusKilometers;
        return new(AnchorKilometers,range,0,0,Hole.Id,false) { Placement=new(offset*range,forward,up) };
    }
}
