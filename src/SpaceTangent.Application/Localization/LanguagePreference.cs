// SPDX-License-Identifier: GPL-2.0-or-later
namespace SpaceTangent.Application.Localization;

/// <summary>Store a canonical locale separately from scenarios, clocks and per-view observing sites.</summary>
public static class LanguagePreference
{
    public static InterfaceLanguage Read(string path, string systemLocale, string? languageOverride = null)
    {
        if (!string.IsNullOrWhiteSpace(languageOverride)) return InterfaceLanguage.Resolve(languageOverride);
        try
        {
            if (new FileInfo(path) is { Exists: true, Length: > 0 and < 128 })
            {
                string code = File.ReadAllText(path).Trim();
                if (InterfaceLanguage.Supported.FirstOrDefault(x => x.Code == code) is { } saved) return saved;
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        return InterfaceLanguage.Resolve(systemLocale);
    }

    public static bool TrySave(string path, InterfaceLanguage choice)
    {
        if (!InterfaceLanguage.Supported.Contains(choice)) return false;
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            try
            {
                File.WriteAllText(temporary, choice.Code);
                File.Move(temporary, path, overwrite: true);
                return true;
            }
            finally { File.Delete(temporary); }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return false; }
    }
}
