// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;

namespace SpaceTangent.Application;

/// <summary>Qualitative inner-system activity, shared by perspective and ground renderers.</summary>
public readonly record struct CometTailShape(Vector3d Away, Vector3d Trail, double LengthKilometers, double Brightness)
{
    public const double FadeDistanceKilometers = 5 * 149_597_870.7;

    public static CometTailShape? Sample(CartesianState comet, CartesianState sun, double nucleusRadiusKilometers)
    {
        if (!double.IsFinite(nucleusRadiusKilometers) || nucleusRadiusKilometers <= 0)
            throw new ArgumentOutOfRangeException(nameof(nucleusRadiusKilometers));
        var relative = comet - sun;
        double distance = relative.PositionKilometers.Length;
        if (!double.IsFinite(distance) || distance <= 0 || distance >= FadeDistanceKilometers) return null;
        var away = relative.PositionKilometers / distance;
        var motion = relative.VelocityKilometersPerSecond;
        var trail = away * Vector3d.Dot(motion, away) - motion;
        if (trail.Length > 0) trail /= trail.Length;
        return new(away, trail, 1e15 / distance * (nucleusRadiusKilometers / 5),
            .5 * Math.Clamp((FadeDistanceKilometers - distance) / (FadeDistanceKilometers * .8), 0, 1));
    }
}
