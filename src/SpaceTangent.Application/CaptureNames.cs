// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;

namespace SpaceTangent.Application;

/// <summary>File names for screenshots and movies in the captures folder.</summary>
public static class CaptureNames
{
    public const int MaximumScriptNameLength = 120;
    private const int MaximumSuffix = 9999;

    /// <summary>Resolves a user-supplied capture path and reports malformed paths as input data.</summary>
    public static string ResolvePath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        try { return Path.GetFullPath(path); }
        catch (ArgumentException error)
        {
            throw new InvalidDataException("A capture path must be a valid filesystem path.", error);
        }
    }

    /// <summary>A fresh name without extension: UTC time to the millisecond plus a random id.</summary>
    public static string Stem(DateTime utc, Guid id) =>
        $"spacetangent-{utc.ToString("yyyyMMdd-HHmmssfff", CultureInfo.InvariantCulture)}-{id:N}";

    /// <summary>
    /// Rejects a script-supplied screenshot name that is not a plain file name on every platform. An empty name is
    /// valid and means the automatic name.
    /// </summary>
    public static void RequireScriptName(string name)
    {
        if (name.Length > MaximumScriptNameLength || name is "." or ".." || name.EndsWith('.') || name.EndsWith(' ') ||
            name.Any(character => char.IsControl(character) || "<>:\"/\\|?*".Contains(character)) ||
            ReservedWindowsName(name))
            throw new InvalidDataException("A script screenshot needs a plain filename in the captures folder.");
    }

    public static string WithPngExtension(string name) =>
        name.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? name : name + ".png";

    /// <summary>
    /// Returns <paramref name="path"/> or, if it is taken, the first free <c>name-N.png</c> beside it, so a script
    /// never replaces an existing capture.
    /// </summary>
    public static string FirstFree(string path, Func<string, bool> taken)
    {
        string directory = Path.GetDirectoryName(path)!, stem = Path.GetFileNameWithoutExtension(path);
        string candidate = path;
        for (int suffix = 2; taken(candidate); suffix++)
        {
            if (suffix > MaximumSuffix)
                throw new IOException("No free screenshot name remains for this script capture.");
            candidate = Path.Combine(directory, FormattableString.Invariant($"{stem}-{suffix}.png"));
        }
        return candidate;
    }

    private static bool ReservedWindowsName(string name)
    {
        string device = name.Split('.')[0].TrimEnd().ToUpperInvariant();
        return device is "CON" or "PRN" or "AUX" or "NUL" ||
            device.Length == 4 && (device.StartsWith("COM", StringComparison.Ordinal) || device.StartsWith("LPT", StringComparison.Ordinal)) &&
            device[3] is >= '1' and <= '9';
    }
}
