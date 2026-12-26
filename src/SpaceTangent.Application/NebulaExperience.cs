// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Observing;

namespace SpaceTangent.Application;

public sealed class NebulaExperience
{
    public const double DurationSeconds = 120;
    public PlanetaryNebulaModel Model { get; }
    public Vector3d CentreKilometers { get; }
    public JourneyTimeline Timeline { get; } = new([
        new("pn-front", "A glowing stellar envelope", "The catalogue supplies the nebula's position and representative size. The colourful three-dimensional emission, dust and central-star marker are illustrative, not a reconstruction or a naked-eye view.", 0),
        new("pn-side", "A different direction", "The apparent ring changes when viewed from the side. It is a volume with a hollow inner region and a layered shell, not a camera-facing photograph.", 22),
        new("pn-back", "Around the cloud", "Hydrogen-like red rims and oxygen-like cyan emission separate the illustrative layers. Internal knots and the exact geometry are procedural.", 40),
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
    }

    public double FieldOfViewAt(double seconds)
    {
        double approach = Math.Clamp((seconds - 20) / 40, 0, 1);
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
}
