// SPDX-License-Identifier: GPL-2.0-or-later
using System.IO.Compression;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Observing;

namespace SpaceTangent.Application;

/// <summary>Compact HYG subset for parallax without a configured spatial catalogue.</summary>
public static class FlightStars
{
    private static readonly Lazy<StellarCatalogue> Local = new(Load);
    public static StellarCatalogue For(SimulationWorld world) =>
        world.Stellar.Stars.Count == 0 ? Local.Value : world.Stellar;

    // Keep optional catalogue identifiers independent of the installed sky and
    // of direction-only stars. Saved flight targets remain valid after reload.
    public static ObjectId Target(StellarCatalogue source, ObjectId id) =>
        Local.IsValueCreated && ReferenceEquals(Local.Value, source) ? new("flight/" + id.Value) : id;

    internal static StellarEntry? Find(ObjectId id) =>
        id.Value is { Length: > 11 } name && (name.StartsWith("flight/hip/", StringComparison.Ordinal) || name.StartsWith("flight/hyg/", StringComparison.Ordinal)) &&
        Local.Value.Find(new ObjectId(name[7..])) is { } entry ? entry with { Id = id } : null;

    private static StellarCatalogue Load()
    {
        using var resource = typeof(FlightStars).Assembly.GetManifestResourceStream("FlightStars.gz")!;
        using var stream = new GZipStream(resource, CompressionMode.Decompress);
        using var reader = new StreamReader(stream);
        return StellarCatalogue.Read(reader);
    }
}
