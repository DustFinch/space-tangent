// SPDX-License-Identifier: GPL-2.0-or-later
using System.Buffers.Binary;
using System.Security.Cryptography;
using SpaceTangent.Core.Observing;
using SpaceTangent.Contracts;

namespace SpaceTangent.Application;

public readonly record struct SurveyGalaxy(Vector3d Megaparsecs, byte Warmth, byte Light);

/// <summary>Equatorial positions from the nearby galaxy, 2MRS and DESI DR1 tables.</summary>
public static class UniverseSurvey
{
    private static readonly Lazy<IReadOnlyList<SurveyGalaxy>[]> Data = new(Load);
    public static IReadOnlyList<SurveyGalaxy> Nearby => Data.Value[0];
    public static IReadOnlyList<SurveyGalaxy> Regional => Data.Value[1];
    public static IReadOnlyList<SurveyGalaxy> Distant => Data.Value[2];

    public static Vector3d HomeCentre { get; } = GalacticLight.ToEquatorial.Transform(GalacticLight.SunKiloparsecs) * -.001;

    public static IReadOnlyList<SurveyGalaxy> Shell(int index) =>
        index switch { 0 => Nearby, 1 => Regional, 2 => Distant, _ => throw new ArgumentOutOfRangeException(nameof(index)) };

    // These are row addresses in the pinned STU1 resource, not published catalogue numbers.
    public static ObjectId Target(int shell, int row)
    {
        if ((uint)row >= Shell(shell).Count) throw new ArgumentOutOfRangeException(nameof(row));
        return new(FormattableString.Invariant($"survey/v1/{shell}/{row}"));
    }

    internal static (Vector3d Position, string Name, double Radius)? Find(ObjectId id)
    {
        if (id.Value == "dso/milky-way") return (HomeCentre, "Milky Way", .016);
        if (id.Value is not { Length: >= 13 and <= 18 } key || !key.StartsWith("survey/v1/", StringComparison.Ordinal) ||
            key[10] is < '0' or > '2' || key[11] != '/' || key.Length > 13 && key[12] == '0' ||
            key.AsSpan(12).ContainsAnyExceptInRange('0', '9')) return null;
        int shell = key[10] - '0';
        int row = int.Parse(key.AsSpan(12), System.Globalization.CultureInfo.InvariantCulture);
        var points = Shell(shell);
        if (row >= points.Count) return null;
        var point = points[row];
        string survey = shell switch { 0 => "UNGC", 1 => "2MRS", _ => "DESI" };
        return (point.Megaparsecs, $"{survey} · STU1 #{row + 1}", shell == 0 ? .010 : .014);
    }

    private static IReadOnlyList<SurveyGalaxy>[] Load()
    {
        using var input = typeof(UniverseSurvey).Assembly.GetManifestResourceStream("Universe.bin")!;
        var bytes = new byte[input.Length];
        input.ReadExactly(bytes);
        if (!bytes.AsSpan(0, 4).SequenceEqual("STU1"u8) ||
            Convert.ToHexString(SHA256.HashData(bytes)) != "1CE0A4254CE184401CACFACB701AF99BC9A1063FAEEA9CDC071195CB249BC88C")
            throw new InvalidDataException("Unexpected galaxy survey resource.");

        int offset = 16;
        return [Block(4, 2500), Block(8, 200), Block(12, 55)];

        IReadOnlyList<SurveyGalaxy> Block(int header, double scale)
        {
            var galaxies = new SurveyGalaxy[BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(header))];
            for (int i = 0; i < galaxies.Length; i++, offset += 8)
            {
                double Axis(int index) => BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(offset + index)) / scale;
                galaxies[i] = new(new(Axis(0), Axis(2), Axis(4)), bytes[offset + 6], bytes[offset + 7]);
            }
            return Array.AsReadOnly(galaxies);
        }
    }
}
