// SPDX-License-Identifier: GPL-2.0-or-later
using System.Runtime.CompilerServices;
using SpaceTangent.Application.Localization;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Addons;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.World;

namespace SpaceTangent.Application;

public enum CatalogueKind { Star, Planet, Moon, Spacecraft, DwarfPlanet, Asteroid, Comet, Galaxy, Nebula, Cluster, SurfaceLocation, BlackHole }

public sealed record CatalogueObject(ObjectId Id, string Name, CatalogueKind Kind, ObjectId? Parent = null)
{
    public IReadOnlyList<string> Aliases { get; init; } = [];
}

public sealed record CatalogueSearchPage(IReadOnlyList<CatalogueObject> Items, int Total);

public sealed class ObjectCatalogue
{
    internal ObjectCatalogue(IReadOnlyList<ScienceSatellite> satellites, BrightStarCatalogue stars,
        StellarCatalogue spatialStars, DeepSkyIndex deepSky, ExoplanetCatalogue exoplanets, IReadOnlyList<InstalledSscBody> sscBodies, IEnumerable<SscSurfaceLocation> locations, IEnumerable<SampledMission> missions,
        IReadOnlyDictionary<ObjectId, LocalTleSatellite> localSatellites, EarthPlaceCatalogue earthPlaces, DistantStarIndex? distantStars)
    {
        var objects = new List<CatalogueObject> { new(SolarSystemSample.SunId, "Sun", CatalogueKind.Star) };
        objects.AddRange(PlanetCatalogue.Planets.Select(planet =>
            new CatalogueObject(planet.Id, planet.Name, CatalogueKind.Planet, SolarSystemSample.SunId)));
        objects.Add(new(SolarSystemSample.MoonId, "Moon", CatalogueKind.Moon, SolarSystemSample.EarthId));
        objects.AddRange(DemoWorlds.Bodies.Select(body => new CatalogueObject(body.Id, body.Name, body.Surface switch
        {
            DemoWorldSurface.Star => CatalogueKind.Star,
            DemoWorldSurface.Barren => CatalogueKind.Moon,
            _ => CatalogueKind.Planet
        }, body.Parent) { Aliases = [body.NativeName] }));
        var importedIds = sscBodies.Select(body => body.Id).ToHashSet();
        objects.AddRange(NaturalBodyCatalogue.Bodies.Where(body => !importedIds.Contains(body.Id)).Select(body =>
            new CatalogueObject(body.Id, body.Name, body.Kind, body.Parent)));
        objects.AddRange(BlackHoleCatalogue.Default.Entries.Select(hole =>
            new CatalogueObject(hole.Id, hole.Name, CatalogueKind.BlackHole) { Aliases = hole.Aliases }));
        objects.Add(new(SimulationWorld.CygnusCompanionId, "HDE 226868", CatalogueKind.Star, SimulationWorld.CygnusLensId)
            { Aliases = ["HDE-226868"] });
        objects.AddRange(satellites.Select(satellite =>
            new CatalogueObject(satellite.Id, satellite.Name, CatalogueKind.Spacecraft, SolarSystemSample.EarthId)
            { Aliases = localSatellites.TryGetValue(satellite.Id, out var local) ? [local.Name, .. local.Aliases] : [] }));
        var scienceIds = satellites.Select(satellite => satellite.Id).ToHashSet();
        objects.AddRange(localSatellites.Values.Where(satellite => !scienceIds.Contains(satellite.Id))
            .Select(satellite => new CatalogueObject(satellite.Id, satellite.Name, CatalogueKind.Spacecraft, SolarSystemSample.EarthId)
                { Aliases = satellite.Aliases }));
        objects.AddRange(sscBodies.Select(body => new CatalogueObject(body.Id, body.Definition.Name, body.Kind, body.Parent)
            { Aliases = Array.AsReadOnly(body.Definition.Names.Split(':').Skip(1).ToArray()) }));
        objects.AddRange(missions.Select(mission =>
            new CatalogueObject(mission.Id, mission.Name, CatalogueKind.Spacecraft, mission.Arcs[0].Center)));
        objects.AddRange(stars.Stars.Select(star =>
        {
            StellarEntry? spatial = spatialStars.Find(star.Id);
            string name = star.Name.Length == 0 ? FormattableString.Invariant($"HIP {star.Hipparcos}") : star.Name;
            return new CatalogueObject(star.Id, name, CatalogueKind.Star, spatial?.BarycenterId)
                { Aliases = spatial?.Aliases ?? [] };
        }));
        objects.AddRange(spatialStars.Stars.Where(star => stars.Find(star.Id) is null)
            .Select(star => new CatalogueObject(star.Id, star.Name, CatalogueKind.Star, star.BarycenterId)
                { Aliases = star.Aliases }));
        objects.AddRange(exoplanets.Hosts.Where(star => spatialStars.Find(star.Id) is null && stars.Find(star.Id) is null)
            .Select(star => new CatalogueObject(star.Id, star.Name, CatalogueKind.Star) { Aliases = star.Aliases }));
        objects.AddRange(exoplanets.Bodies.Select(body => new CatalogueObject(body.Id, body.Name,
            body.Parent == body.Host ? CatalogueKind.Planet : CatalogueKind.Moon, exoplanets.CanonicalHost(body.Parent)) { Aliases = body.Names }));
        objects.AddRange(deepSky.Objects.Select(body => new CatalogueObject(body.Id,
            body.Name == body.Designation ? body.Name : $"{body.Name} ({body.Designation})", body.Kind switch
            {
                DeepSkyKind.Galaxy => CatalogueKind.Galaxy,
                DeepSkyKind.Nebula => CatalogueKind.Nebula,
                _ => CatalogueKind.Cluster
            }) { Aliases = body.Aliases }));
        objects.AddRange(earthPlaces.Places.Select(place =>
            new CatalogueObject(place.Id, place.EnglishName, CatalogueKind.SurfaceLocation, SolarSystemSample.EarthId)
            {
                Aliases = new[] { place.Name, place.Name.Replace('ё', 'е').Replace('Ё', 'Е') }
                    .Where(alias => alias != place.EnglishName).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
            }));
        _distantStars = distantStars;
        if (distantStars is not null)
        {
            var existing = objects.Select(body => body.Id).ToHashSet();
            foreach (var (id, name, aliases) in distantStars.NamedStars)
                if (existing.Add(id))
                    objects.Add(new(id, name, CatalogueKind.Star) { Aliases = aliases });
        }
        // Sources are independent add-ons, so two of them may claim one ID. The first definition wins, as in the
        // world graph, and the others are reported instead of failing the whole world.
        var unique = new List<CatalogueObject>(objects.Count);
        var duplicates = new List<ObjectId>();
        _byId = new Dictionary<ObjectId, CatalogueObject>(objects.Count);
        foreach (CatalogueObject item in objects)
            if (_byId.TryAdd(item.Id, item))
                unique.Add(item);
            else
                duplicates.Add(item.Id);
        Objects = unique.AsReadOnly();
        SurfaceSites = SurfaceSite.Bind(this, locations);
        foreach (SurfaceSite site in SurfaceSites)
        {
            var location = new CatalogueObject(site.Id, site.Definition.Name, CatalogueKind.SurfaceLocation, site.Body);
            if (_byId.TryAdd(location.Id, location))
                unique.Add(location);
            else
                duplicates.Add(location.Id);
        }
        DuplicateIds = duplicates.AsReadOnly();
    }

    private readonly Dictionary<ObjectId, CatalogueObject> _byId;

    /// <summary>IDs that more than one source defined; only the first definition is in the catalogue.</summary>
    public IReadOnlyList<ObjectId> DuplicateIds { get; }
    public IReadOnlyList<CatalogueObject> Objects { get; }
    internal IReadOnlyList<SurfaceSite> SurfaceSites { get; }
    private readonly DistantStarIndex? _distantStars;
    // Keep only the few hundred translated aliases in catalogue order. Do not retain retired packs.
    private readonly ConditionalWeakTable<LanguagePack, (int Index, string Name)[]> _localized = new();

    private (int, string)[] TranslatedNames(LanguagePack language)
    {
        var entries = new List<(int, string)>();
        for (int i = 0; i < Objects.Count; i++)
            if (language.ObjectAlias(Objects[i]) is { } name) entries.Add((i, name));
        return entries.ToArray();
    }

    public CatalogueObject? Find(ObjectId id) => _byId.GetValueOrDefault(id) ??
        ((_distantStars?.Find(id) ?? FlightStars.Find(id)) is { } star ? new(star.Id, star.Name, CatalogueKind.Star) { Aliases = star.Aliases } :
        UniverseSurvey.Find(id) is { } galaxy ? new(id, galaxy.Name, CatalogueKind.Galaxy) : null);

    private static ObjectId? DistantDesignation(string query)
    {
        string value = query.ToLowerInvariant();
        if (value.StartsWith('#'))
            value = "stc/" + value[1..];
        if (value.Length <= 4 || value[3] is not (' ' or '/') ||
            value[..3] is not ("hip" or "tyc" or "stc"))
            return null;
        string number = value[4..].Trim();
        if (number.Length is 0 or > 16 || !number.All(character => char.IsAsciiDigit(character) || character == '-'))
            return null;
        return new(value[..3] + "/" + number);
    }

    /// <summary>Counts matching entries without materializing matches beyond the requested page in each rank.</summary>
    /// <remarks>Substring matching still scans the catalogue. Include is applied before ranking and the page limit.</remarks>
    public CatalogueSearchPage SearchPage(string query, int limit, Func<CatalogueObject, bool>? include = null,
        LanguagePack? language = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(limit);
        query = query.Trim();
        var counts = new int[3];
        var ranked = new List<CatalogueObject>[] { [], [], [] };
        ObjectId? designation = _distantStars is null || query.Length == 0 ? null : DistantDesignation(query);
        int designationRank = -1;
        var translated = query.Length == 0 || language is null || language.Language.Code == "en"
            ? [] : _localized.GetValue(language, TranslatedNames);
        int next = 0;
        for (int index = 0; index < Objects.Count; index++)
        {
            var body = Objects[index];
            string? localized = next < translated.Length && translated[next].Index == index ? translated[next++].Name : null;
            if (include is not null && !include(body)) continue;
            int rank = query.Length == 0 ? 0 : Math.Min(Rank(body.Name), Rank(body.Id.Value));
            for (int alias = 0; query.Length != 0 && rank != 0 && alias < body.Aliases.Count; alias++)
                rank = Math.Min(rank, Rank(body.Aliases[alias]));
            if (rank != 0 && localized is not null)
                rank = Math.Min(rank, Rank(localized));
            if (rank >= counts.Length) continue;
            counts[rank]++;
            if (ranked[rank].Count < limit) ranked[rank].Add(body);
            if (body.Id == designation) designationRank = rank;
        }
        if (counts[0] == 0 && designation is { } id && Find(id) is { } identified &&
            (include is null || include(identified)))
        {
            if (designationRank >= 0)
            {
                counts[designationRank]--;
                ranked[designationRank].RemoveAll(item => item.Id == id);
            }
            counts[0]++;
            if (limit != 0) ranked[0].Add(identified);
        }
        var items = new List<CatalogueObject>(Math.Min(limit, 100));
        foreach (var rank in ranked)
            foreach (CatalogueObject item in rank)
            {
                if (items.Count == limit) break;
                items.Add(item);
            }
        return new(items.AsReadOnly(), counts.Sum());

        int Rank(string value)
        {
            const StringComparison comparison = StringComparison.OrdinalIgnoreCase;
            if (value.Equals(query, comparison)) return 0;
            if (value.StartsWith(query, comparison)) return 1;
            return value.Contains(query, comparison) ? 2 : 3;
        }
    }

    public IReadOnlyList<CatalogueObject> Search(string query)
    {
        query = query.Trim();
        if (query.Length == 0)
            return Objects;

        var ranked = new List<CatalogueObject>[] { [], [], [] };
        for (int index = 0; index < Objects.Count; index++)
        {
            CatalogueObject body = Objects[index];
            int rank = Math.Min(Rank(body.Name), Rank(body.Id.Value));
            for (int alias = 0; rank != 0 && alias < body.Aliases.Count; alias++)
                rank = Math.Min(rank, Rank(body.Aliases[alias]));
            if (rank < ranked.Length)
                ranked[rank].Add(body);
        }
        if (_distantStars is not null && ranked[0].Count == 0 &&
            DistantDesignation(query) is { } id && Find(id) is { } identified)
        {
            ranked[1].Remove(identified);
            ranked[2].Remove(identified);
            ranked[0].Add(identified);
        }
        return [.. ranked[0], .. ranked[1], .. ranked[2]];

        int Rank(string value)
        {
            const StringComparison comparison = StringComparison.OrdinalIgnoreCase;
            if (value.Equals(query, comparison))
                return 0;
            if (value.StartsWith(query, comparison))
                return 1;
            return value.Contains(query, comparison) ? 2 : 3;
        }
    }
}
