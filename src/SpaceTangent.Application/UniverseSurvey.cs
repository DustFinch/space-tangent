// SPDX-License-Identifier: GPL-2.0-or-later
using System.Buffers.Binary;
using System.Security.Cryptography;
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
