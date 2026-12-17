// SPDX-License-Identifier: GPL-2.0-or-later
using System.Text;
using SpaceTangent.Application.Localization;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class CatalogueSearchPageTests
{
    [Fact]
    public void BoundedResultsKeepRanksAliasesFilteringAndCountsInALargeCatalogue()
    {
        var text = new StringBuilder("id\tname\tdist_pc\tx_pc\ty_pc\tz_pc\tvx_pc_y\tvy_pc_y\tvz_pc_y\tv_mag\tb_v\tr_km\n");
        for (int index = 1; index <= 100000; index++)
            text.Append(FormattableString.Invariant($"hip/{index}\tStar {index:000000}\t1\t1\t0\t0\t0\t0\t0\t1\t0\t1000\n"));
        var catalogue = new SimulationWorld(new FixedEphemeris(), [], stellar: StellarCatalogue.Read(new StringReader(text.ToString()))).Catalogue;
        Assert.True(catalogue.Objects.Count > 100000);
        foreach (string query in new[] { "", "star", "Star 099999", "HIP/100000", "999", "no such target",
            catalogue.Objects.First(body => body.Aliases.Count != 0).Aliases[0] })
        foreach (Func<CatalogueObject, bool>? include in new Func<CatalogueObject, bool>?[] { null,
            item => item.Kind == CatalogueKind.Star, item => item.Kind != CatalogueKind.Star })
        {
            var all = catalogue.Search(query).Where(item => include?.Invoke(item) != false).ToArray();
            foreach (int limit in new[] { 0, 1, 7, 100 })
            {
                var page = catalogue.SearchPage(query, limit, include);
                Assert.Equal(all.Length, page.Total);
                Assert.Equal(all.Take(limit), page.Items);
            }
        }
        Assert.Equal(new ObjectId("hip/99999"), Assert.Single(catalogue.SearchPage("Star 099999", 1).Items).Id);
        Assert.Equal(100000, catalogue.SearchPage("star", 100).Total);
        Assert.Throws<ArgumentOutOfRangeException>(() => catalogue.SearchPage("", -1));
    }

    [Fact]
    public void SearchIncludesLocalizedNamesOnceAndPreservesCanonicalIdentifiers()
    {
        var catalogue = new SimulationWorld(new FixedEphemeris(), []).Catalogue;
        var pack = LanguagePack.Load("ru");
        var earth = catalogue.Find(SolarSystemSample.EarthId)!;
        Assert.Equal("Earth", earth.Name);
        Assert.Equal("Земля", pack.DisplayName(earth));
        Assert.Equal("Земля", pack.SolarName(earth.Name));
        Assert.Equal("Pyra", pack.SolarName("Pyra"));
        foreach (var query in new[] { "ЗЕМЛЯ", "емля", "Earth", "sol/earth" })
        {
            var page = catalogue.SearchPage(query, 100, language: pack);
            Assert.Equal(earth.Id, page.Items[0].Id);
            Assert.Single(page.Items, item => item.Id == earth.Id);
        }
        Assert.Equal(0, catalogue.SearchPage("Земля", 1, body => body != earth, pack).Total);
        Assert.Equal(earth.Id, catalogue.SearchPage("Земля", 1, language: pack).Items[0].Id);
        Assert.Equal("Earth", LanguagePack.Load(null).DisplayName(earth));
        Assert.Empty(catalogue.Search("Земля"));
        Assert.Equal("Орион", pack.Constellation("ORI"));
        Assert.Equal("custom", pack.Constellation("custom"));
        Assert.Single(pack.FindConstellations("Орион"));
        Assert.Equal(pack.FindConstellations("Orion"), pack.FindConstellations("Ori").Where(x => x.Contains("Orion")));
        Assert.Equal("Сириус", pack.Label(new("hip/32349"), "Sirius"));
        Assert.Equal("Галактика Андромеды (M31)", pack.DisplayName(new(new("dso/m31"), "Andromeda Galaxy", CatalogueKind.Galaxy)));
        Assert.Contains("Jason-1", pack.DisplayName(new(new("norad/26997"), "Jason-1", CatalogueKind.Spacecraft)));
        Assert.Contains("Новые горизонты", pack.DisplayName(new(new("mission/test"), "New Horizons", CatalogueKind.Spacecraft)));
        Assert.Equal("Earth", pack.DisplayName(new(new("custom/earth"), "Earth", CatalogueKind.Planet)));
    }

    private sealed class FixedEphemeris : ISolarSystemEphemeris
    {
        public JulianInstant Start => new(1, 0, TimeScale.Tdb);
        public JulianInstant End => new(4000000, 0, TimeScale.Tdb);
        public SolarSystemSample Sample(JulianInstant epoch) => new(epoch,
            new(new(1e8, 4e7, 2e7), default), default, new(new(384400, 0, 0), default), default);
    }
}
