// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Observing;

namespace SpaceTangent.Application;

public sealed class NebulaExperience
{
    public static IReadOnlyList<ObjectId> Featured { get; } = Array.AsReadOnly(new ObjectId[]
    {
        new("dso/m57"), new("dso/m27"), new("dso/m42"), new("dso/b33"),
        new("dso/m16"), new("dso/m1"), new("dso/ngc-7293"), new("dso/ngc-2237")
    });

    public static bool Available(SimulationWorld world, ObjectId id) =>
        world.DeepSky.Find(id) is { } source && PlanetaryNebulaModel.For(source) is not null;

    public const double DurationSeconds = 120;
    public PlanetaryNebulaModel Model { get; }
    public Vector3d CentreKilometers { get; }
    public JourneyTimeline Timeline { get; } = new([
        new("pn-front", "The cloud ahead", "The position comes from the catalogue. The gas, dust and stars inside are illustrative.", 0),
        new("pn-side", "A different direction", "Watch the foreground dust move against the distant glow.", 22),
        new("pn-back", "Around the cloud", "Colour reveals layers of gas at different depths.", 40),
        new("pn-enter", "Crossing the outer envelope", "Enter the same volume seen from outside. Soft emission and extinction remain continuous as the camera passes the boundary.", 60),
        new("pn-inside", "Inside the nebula", "Look through a short column of gas from inside the cloud. The bright centre represents the hot remnant; its visible marker is exaggerated for readability.", 82),
        new("pn-leave", "Emerging from the cloud", "Foreground geometry can obscure the gas, and opaque objects inside it shorten the visible light column. Pause or scrub to compare viewpoints.", 102),
        new("pn-end", "The opposite side", "The cloud is still in the same catalogue location and at the same physical date. Continue with ordinary camera controls, choose another nebula, or restart the tour.", DurationSeconds)
    ]);
    private static readonly Vector3d[] Eyes = [new(0, 0, 4), new(3.2, 0, .7), new(1.7, -2.5, -1), new(.25, -.9, .25), new(.13, .04, .05), new(.3, 1.3, -.15), new(0, 0, -4)];
    private static readonly Vector3d[] Aims = [default, default, default, new(0, .3, 0), new(.5, .2, .1), default, default];

    public NebulaExperience(DeepSkyObject source, Vector3d stellarOrigin)
    {
        if (!stellarOrigin.IsFinite || stellarOrigin.Length > 1e23) throw new ArgumentOutOfRangeException(nameof(stellarOrigin));
        Model = PlanetaryNebulaModel.For(source) ?? throw new OperationUnavailableException("The selected catalogue object has no supported planetary-nebula profile.");
        CentreKilometers = source.PositionKilometers + stellarOrigin;
        var highlight = Model.Shape switch
        {
            PlanetaryNebulaShape.Orion => new JourneyChapter("pn-orion", "Orion Nebula", "Find the four stars of the Trapezium in the bright cavity.", 82),
            PlanetaryNebulaShape.Horsehead => new JourneyChapter("pn-horsehead", "Horsehead Nebula", "A ridge of dust blocks the red glow behind it.", 82),
            PlanetaryNebulaShape.Eagle => new JourneyChapter("pn-eagle", "Eagle Nebula", "Fly between the Pillars of Creation and look up at their bright tips.", 82),
            PlanetaryNebulaShape.Crab => new JourneyChapter("pn-crab", "Crab Nebula", "The pulsar flashes in slow motion between two blue jets.", 82),
            PlanetaryNebulaShape.Helix => new JourneyChapter("pn-helix", "Helix Nebula", "Look along the two tilted shells and their dark knots.", 82),
            PlanetaryNebulaShape.Rosette => new JourneyChapter("pn-rosette", "Rosette Nebula", "Young stars light the folds around the central cavity.", 82),
            _ => null
        };
        if (highlight is not null)
            Timeline = new(Timeline.Chapters.Select(chapter => chapter.Id == "pn-inside" ? highlight : chapter));
    }

    public double PortraitSeconds => Model.Shape == PlanetaryNebulaShape.Orion ? 22 : 0;

    public double FieldOfViewAt(double seconds)
    {
        _ = Timeline.At(seconds);
        if (Model.Shape == PlanetaryNebulaShape.Orion && seconds < 22)
            return 32 + 11 * (1-Smooth(seconds/22));
        double approach = Math.Clamp((seconds - 22) / 38, 0, 1);
        double departure = Math.Clamp((seconds - 93) / 27, 0, 1);
        return 32 + 33 * (Smooth(approach) - Smooth(departure));

        static double Smooth(double t) => t * t * (3 - 2 * t);
    }

    public NavigationCamera CameraAt(double seconds)
    {
        var position = Timeline.At(seconds);
        int index = 0;
        while (index + 1 < Timeline.Chapters.Count && Timeline.Chapters[index + 1].Seconds <= seconds) index++;
        int next = Math.Min(index + 1, Eyes.Length - 1); double t = position.Fraction; t = t * t * (3 - 2 * t);
        if (Model.Shape >= PlanetaryNebulaShape.Orion) return Passage(index, next, t);
        var eye = Eye(index) * (1 - t) + Eye(next) * t; var aim = Aims[index] * (1 - t) + Aims[next] * t;
        var sight = aim - eye;
        var forward = Model.Axes.Transform(sight); forward /= forward.Length;
        // The ring tour starts and ends on the local Z axis. At a pole the adjacent
        // segment fixes the limiting azimuth, even when seeking directly to that frame.
        var heading = sight;
        if (Math.Abs(heading.X) + Math.Abs(heading.Y) < 1e-10)
        {
            int adjacent = index == 0 ? 1 : Eyes.Length - 2;
            heading = Aims[adjacent] - Eye(adjacent);
        }
        var right = Model.Axes.Transform(new(heading.Y, -heading.X, 0));
        var up = Vector3d.Cross(right, forward);
        up /= up.Length;
        return new(CentreKilometers, Model.Source.RadiusKilometers * Math.Max(1, eye.Length), 0, 0, Model.Source.Id, false)
        { Placement = new(Model.Axes.Transform(eye) * Model.Source.RadiusKilometers, forward, up) };

        Vector3d Eye(int chapter) => Model.Shape == PlanetaryNebulaShape.Bipolar && chapter is 0 or 6
            ? new(0, chapter == 0 ? -4 : 4, 0) : Eyes[chapter];
    }

    // Yaw is unwrapped through the turnaround so scrubbing never flips the horizon.
    // Distances are local catalogue radii, angles are in radians.
    private NavigationCamera Passage(int index, int next, double t)
    {
        var a = Waypoint(index);
        var b = Waypoint(next);
        var eye = a.Eye * (1-t) + b.Eye * t;
        if (index == 0 && Model.Shape == PlanetaryNebulaShape.Orion)
            eye = new(0, 0, a.Eye.Z * Math.Pow(b.Eye.Z / a.Eye.Z, t));
        double yaw = a.Yaw * (1-t) + b.Yaw * t;
        double pitch = a.Pitch * (1-t) + b.Pitch * t;
        var forward = Model.Axes.Transform(new(Math.Sin(yaw)*Math.Cos(pitch), Math.Sin(pitch), -Math.Cos(yaw)*Math.Cos(pitch)));
        var right = Model.Axes.Transform(new(Math.Cos(yaw), 0, Math.Sin(yaw)));
        double radius = Model.Source.RadiusKilometers;
        return new(CentreKilometers, radius * Math.Max(1, eye.Length), 0, 0, Model.Source.Id, false)
        { Placement = new(Model.Axes.Transform(eye) * radius, forward, Vector3d.Cross(right, forward)) };
    }

    private (Vector3d Eye, double Yaw, double Pitch) Waypoint(int chapter) => chapter switch
    {
        0 when Model.Shape == PlanetaryNebulaShape.Orion =>
            (new(0,0,Math.Clamp(Model.Source.DistanceLightYears/Model.Source.RadiusLightYears,4,500)),0,0),
        0 => (new(0,0,4),0,0),
        1 when Model.Shape == PlanetaryNebulaShape.Orion => (new(0,0,4),0,0),
        1 => (new(2.4,0.55,2.1),-0.85,-0.17),
        2 => (new(-1.32,0.23,1.81),0.63,-0.10),
        3 when Model.Shape == PlanetaryNebulaShape.Horsehead => (new(-0.49,0.09,0.83),0.49,0),
        3 => (new(-0.12,0.11,0.94),0.13,-0.11),
        4 => Model.Shape switch
        {
            PlanetaryNebulaShape.Orion => (new(-0.127,-0.051,0.099),0.80,0.37),
            PlanetaryNebulaShape.Horsehead => (new(-0.398,0.156,0.245),0.51,0.17),
            PlanetaryNebulaShape.Eagle => (new(-0.074,0.062,0.21),0.026,0.39),
            PlanetaryNebulaShape.Crab => (new(-0.114,0.034,0.126),0.74,-0.19),
            PlanetaryNebulaShape.Helix => (new(0.13,0.08,0.03),1.43,0.13),
            _ => (new(-0.224,0.015,0.11),0.81,0.15)
        },
        5 => (new(-0.43,-0.21,-1.34),2.82,0.15),
        _ => (new(0,0,-4),Math.PI,0)
    };
}
