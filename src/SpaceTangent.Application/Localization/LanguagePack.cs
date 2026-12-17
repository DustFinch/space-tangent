// SPDX-License-Identifier: GPL-2.0-or-later
using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace SpaceTangent.Application.Localization;

/// <summary>Interface language preferences are independent of the current simulation and the host culture.</summary>
public sealed record InterfaceLanguage(string Code, string NativeName)
{
    public bool RightToLeft => Code is "ar" or "ur";

    public static IReadOnlyList<InterfaceLanguage> Supported { get; } = Array.AsReadOnly<InterfaceLanguage>(
    [
        new("en", "English"),
        new("ru", "Русский"),
        new("uk", "Українська"),
        new("de", "Deutsch"),
        new("fr", "Français"),
        new("it", "Italiano"),
        new("es", "Español (España)"),
        new("es-419", "Español (Latinoamérica)"),
        new("pt-BR", "Português (Brasil)"),
        new("pt-PT", "Português (Portugal)"),
        new("pl", "Polski"),
        new("tr", "Türkçe"),
        new("cs", "Čeština"),
        new("hu", "Magyar"),
        new("zh-Hans", "简体中文"),
        new("zh-Hant", "繁體中文"),
        new("ja", "日本語"),
        new("ko", "한국어"),
        new("th", "ไทย"),
        new("vi", "Tiếng Việt"),
        new("id", "Bahasa Indonesia"),
        new("hi", "हिन्दी"),
        new("bn", "বাংলা"),
        new("ar", "العربية"),
        new("ur", "اردو")
    ]);

    public static InterfaceLanguage Resolve(string? request)
    {
        string tag = request?.Trim().Replace('_', '-').ToLowerInvariant() ?? "";
        string[] parts = tag.Split('-');
        string? region = parts.Skip(1).FirstOrDefault(part => part.Length is 2 or 3);
        string code = parts[0] switch
        {
            "zh" when parts.Contains("hant") => "zh-Hant",
            "zh" when parts.Contains("hans") => "zh-Hans",
            "zh" => parts.Any(p => p is "tw" or "hk" or "mo") ? "zh-Hant" : "zh-Hans",
            "pt" => parts.Skip(1).Contains("pt") ? "pt-PT" : "pt-BR",
            "es" when region is "419" or "ar" or "bo" or "br" or "bz" or "cl" or
                "co" or "cr" or "cu" or "do" or "ec" or "gt" or "hn" or "mx" or "ni" or "pa" or "pe" or
                "pr" or "py" or "sv" or "us" or "uy" or "ve" => "es-419",
            _ => parts[0]
        };
        return Supported.FirstOrDefault(x => x.Code == code) ?? Supported[0];
    }
}

/// <summary>Immutable embedded resources. Do not change the process culture or localize serialized identifiers.</summary>
public sealed partial class LanguagePack
{
    private static readonly Lazy<LanguagePack> English = new(() => new(InterfaceLanguage.Supported[0]));
    private readonly FrozenDictionary<string, string> _strings;
    public InterfaceLanguage Language { get; }
    public CultureInfo Culture { get; }

    private LanguagePack(InterfaceLanguage language)
    {
        Language = language;
        Culture = CultureInfo.GetCultureInfo(language.Code);
        var assembly = typeof(LanguagePack).Assembly;
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var resource in assembly.GetManifestResourceNames())
        {
            if (!resource.StartsWith("Locale.", StringComparison.Ordinal) ||
                !resource.EndsWith("." + language.Code + ".json", StringComparison.Ordinal)) continue;
            using var stream = assembly.GetManifestResourceStream(resource)!;
            using var document = JsonDocument.Parse(stream);
            foreach (var entry in document.RootElement.EnumerateObject())
            {
                string? value = entry.Value.GetString();
                if (string.IsNullOrWhiteSpace(value) || !entries.TryAdd(entry.Name, value))
                    throw new InvalidDataException($"Empty or duplicate translation in {resource}: {entry.Name}");
            }
        }
        if (entries.Count == 0) throw new InvalidDataException($"Missing language resources for {language.Code}.");
        _strings = entries.ToFrozenDictionary(StringComparer.Ordinal);
        _objectNames = entries.Where(entry => entry.Key.StartsWith(ObjectPrefix, StringComparison.Ordinal))
            .ToFrozenDictionary(entry => entry.Key[ObjectPrefix.Length..], entry => entry.Value, StringComparer.Ordinal);
    }

    public static LanguagePack Load(string? code)
    {
        InterfaceLanguage language = InterfaceLanguage.Resolve(code);
        return language.Code == "en" ? English.Value : new(language);
    }

    public string? Find(string key) => _strings.GetValueOrDefault(key) ??
        (Language.Code == "en" ? null : English.Value._strings.GetValueOrDefault(key));

    public string Text(string key, params ReadOnlySpan<(string Name, string Value)> fields)
    {
        string text = Find(key) ?? throw new KeyNotFoundException(key);
        return fields.IsEmpty ? text : Substitute(text, fields, Language.RightToLeft);
    }

    // One pass: braces in a user-entered name must not expand into subsequent parameters.
    internal static string Substitute(string text, ReadOnlySpan<(string Name, string Value)> fields, bool isolate = false)
    {
        var result = new StringBuilder(text.Length);
        int start = 0;
        int open;
        while ((open = text.IndexOf('{', start)) >= 0)
        {
            int end = text.IndexOf('}', open + 1);
            if (end < 0) throw new FormatException(text);
            var name = text.AsSpan(open + 1, end - open - 1);
            int i = 0;
            while (i < fields.Length && !name.SequenceEqual(fields[i].Name)) i++;
            if (i == fields.Length) throw new FormatException($"Unknown placeholder: {name}");
            result.Append(text, start, open - start);
            string value = fields[i].Value;
            if (isolate && value.Length != 0) result.Append('\u2068').Append(value).Append('\u2069');
            else result.Append(value);
            start = end + 1;
        }
        return result.Append(text, start, text.Length - start).ToString();
    }

    public string ObjectCount(int count) =>
        Text("ObjectSearch.Count." + Cardinal(Language.Code, count), ("count", count.ToString("N0", Culture)));

    // Normalize only numeric user input, never a file, identifier or command-line argument.
    public static string NumericInput(string text)
    {
        if (text.All(char.IsAscii)) return text.Replace(',', '.');
        var result = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            if (char.IsAsciiDigit(c)) result.Append(c);
            else if (char.IsDigit(c)) result.Append((char)('0' + CharUnicodeInfo.GetDecimalDigitValue(c)));
            else result.Append(c switch { ',' or '٫' or '．' => '.', '−' or '－' => '-', '：' => ':', _ => c });
        }
        return result.ToString();
    }

    public static bool TryNumber(string text, out double value) =>
        double.TryParse(NumericInput(text), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && double.IsFinite(value);

    // Cardinal categories for non-negative integral UI counts. Scientific quantities use explicit symbols.
    public static string Cardinal(string language, int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        int last = value % 10, pair = value % 100;
        return language switch
        {
            "ja" or "ko" or "zh-Hans" or "zh-Hant" or "th" or "vi" or "id" => "other",
            "ru" or "uk" when last == 1 && pair != 11 => "one",
            "pl" when value == 1 => "one",
            "ru" or "uk" or "pl" => last is >= 2 and <= 4 && pair is not (>= 12 and <= 14) ? "few" : "many",
            "cs" when value is >= 2 and <= 4 => "few",
            "ar" => value switch
            {
                0 => "zero", 1 => "one", 2 => "two",
                _ when pair is >= 3 and <= 10 => "few",
                _ when pair >= 11 => "many", _ => "other"
            },
            "fr" or "pt-BR" or "hi" or "bn" when value == 0 => "one",
            "fr" or "pt-BR" or "pt-PT" or "es" or "es-419" or "it"
                when value > 0 && value % 1_000_000 == 0 => "many",
            _ => value == 1 ? "one" : "other"
        };
    }
}
