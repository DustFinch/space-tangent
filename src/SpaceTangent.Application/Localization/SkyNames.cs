// SPDX-License-Identifier: GPL-2.0-or-later
using System.Collections.Frozen;
using SpaceTangent.Contracts;

namespace SpaceTangent.Application.Localization;

public sealed partial class LanguagePack
{
    private readonly FrozenDictionary<string, string> _objectNames;
    private const string ObjectPrefix = "ObjectName.";
    private const string ConstellationPrefix = "Constellation.";

    public string? ObjectAlias(CatalogueObject item)
    {
        if (Language.Code == "en") return null;
        if (_objectNames.TryGetValue(item.Id.Value, out string? name)) return name;
        if (item.Kind != CatalogueKind.Spacecraft) return null;
        string? craft = item.Name switch
        {
            "New Horizons" or "NewHorizons" => "craft/NewHorizons",
            "Cassini" or "Cassini-Huygens" => "craft/Cassini",
            "Huygens" => "craft/Huygens",
            "Voyager 1" or "Voyager-1" => "craft/Voyager1",
            "Voyager 2" or "Voyager-2" => "craft/Voyager2",
            _ => null
        };
        return craft is null ? null : _objectNames.GetValueOrDefault(craft);
    }

    public string DisplayName(CatalogueObject item)
    {
        if (ObjectAlias(item) is not { } name || name == item.Name) return item.Name;
        if (item.Kind is CatalogueKind.Spacecraft or CatalogueKind.BlackHole or CatalogueKind.Star &&
            item.Id.Value != "sol/sun")
            return $"{name} · {item.Name}";
        if (item.Id.Value.StartsWith("dso/m", StringComparison.Ordinal))
            return $"{name} ({item.Id.Value[4..].ToUpperInvariant()})";
        return name;
    }

    public string Label(ObjectId id, string source) =>
        Language.Code == "en" ? source : _objectNames.GetValueOrDefault(id.Value, source);

    public string SolarName(string original) => original switch
    {
        "Sun" or "Moon" or "Mercury" or "Venus" or "Earth" or "Mars" or "Jupiter" or "Saturn" or
        "Uranus" or "Neptune" or "Pluto" => Label(new("sol/" + original.ToLowerInvariant()), original),
        _ => original
    };

    private static readonly Lazy<FrozenDictionary<string, string>> Figures = new(() =>
        English.Value._strings.Keys.Where(key => key.StartsWith(ConstellationPrefix, StringComparison.Ordinal))
            .ToFrozenDictionary(key => key[ConstellationPrefix.Length..], key => key, StringComparer.OrdinalIgnoreCase));

    public string Constellation(string abbreviation) =>
        Figures.Value.TryGetValue(abbreviation, out var key) ? Text(key) : abbreviation;

    public IEnumerable<string> FindConstellations(string query)
    {
        query = query.Trim();
        if (query.Length < 2) yield break;
        foreach (var (code, key) in Figures.Value.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var name = Text(key);
            var latin = English.Value.Text(key);
            if (code.Equals(query, StringComparison.OrdinalIgnoreCase) ||
                name.Contains(query, StringComparison.OrdinalIgnoreCase) || latin.Contains(query, StringComparison.OrdinalIgnoreCase))
                yield return name == latin ? $"{name} · {code}" : $"{name} · {latin} · {code}";
        }
    }
}
