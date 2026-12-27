// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;
using SpaceTangent.Application.Localization;
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class LocalizationTests
{
    [Fact]
    public void EveryUniverseChapterAndModeHasALocalizedLabel()
    {
        foreach (var language in InterfaceLanguage.Supported)
        {
            var pack = LanguagePack.Load(language.Code);
            foreach (var chapter in UniverseJourney.Story.Chapters)
                foreach (string part in new[] { "title", "caption" })
                    Check($"Chapter.{chapter.Id}.{part}");
            foreach (string name in new[] { "Title", "Controls", "Attractor", "Model", "Mpc", "Observed", "Cinematic", "Structure" })
                Check($"Universe.{name}");

            void Check(string key)
            {
                string text = pack.Text(key);
                Assert.False(string.IsNullOrWhiteSpace(text) || text == key, $"{language.Code} {key}");
            }
        }
    }

    [Theory]
    [InlineData("zh_Hans_HK", "zh-Hans")]
    [InlineData("zh-Hant-CN", "zh-Hant")]
    [InlineData("zh_TW", "zh-Hant")]
    [InlineData("zh-SG", "zh-Hans")]
    [InlineData("zh-MO", "zh-Hant")]
    [InlineData("pt_PT", "pt-PT")]
    [InlineData("pt_BR", "pt-BR")]
    [InlineData("es_ES", "es")]
    [InlineData("es-MX", "es-419")]
    [InlineData("es_Latn_AR", "es-419")]
    [InlineData("ur-PK", "ur")]
    [InlineData("AR_eg", "ar")]
    [InlineData("fr_CA", "fr")]
    [InlineData("bn_IN", "bn")]
    public void ResolveRegionalAndScriptCodes(string tag, string expected) =>
        Assert.Equal(expected, InterfaceLanguage.Resolve(tag).Code);

    [Fact]
    public void EveryDirectedPreferenceChangeRoundTripsThroughTheEmbeddedCatalogues()
    {
        var directory = Directory.CreateTempSubdirectory();
        string file = Path.Combine(directory.FullName, "locale");
        try
        {
            var languages = InterfaceLanguage.Supported;
            Assert.Equal(25, languages.Count);
            var reference = languages.ToDictionary(x => x.Code, x => LanguagePack.Load(x.Code));
            int transitions = 0;
            foreach (var first in languages)
            {
                foreach (var next in languages.Where(other => other != first))
                {
                    Assert.True(LanguagePreference.TrySave(file, first));
                    var before = LanguagePack.Load(LanguagePreference.Read(file, next.Code).Code);
                    Assert.Equal(first, before.Language);
                    Assert.True(LanguagePreference.TrySave(file, next));
                    var after = LanguagePack.Load(LanguagePreference.Read(file, first.Code).Code);
                    Assert.Equal(next, after.Language);
                    Assert.Equal(next.Code is "ar" or "ur", after.Language.RightToLeft);
                    foreach (string key in new[] { "Workspace.Settings", "Time.Time", "Chapter.ev-present.caption" })
                    {
                        Assert.Equal(reference[first.Code].Text(key), before.Text(key));
                        Assert.Equal(reference[next.Code].Text(key), after.Text(key));
                    }
                    foreach (int count in new[] { 0, 1, 2, 4, 12, 21, 100, 1_000_000 })
                        Assert.DoesNotContain("{count}", after.ObjectCount(count));
                    transitions++;
                }
            }
            Assert.Equal(600, transitions);
        }
        finally { File.Delete(file); directory.Delete(); }
    }

    [Fact]
    public void EmbeddedMessagesUseNamedFieldsWithoutChangingTheMachineCulture()
    {
        var culture = CultureInfo.CurrentCulture;
        Assert.Equal("English", InterfaceLanguage.Resolve("no-such-locale").NativeName);
        var ru = LanguagePack.Load(" ru_RU ");
        Assert.Equal("ru", ru.Language.Code);
        Assert.False(ru.Language.RightToLeft);
        Assert.Same(culture, CultureInfo.CurrentCulture);
        Assert.Equal("назад", ru.Text("Direction.Back"));
        Assert.Equal("back", LanguagePack.Load(null).Text("Direction.Back"));
        Assert.Null(ru.Find("Unknown"));
        Assert.Throws<KeyNotFoundException>(() => ru.Text("Unknown"));
        Assert.Same(LanguagePack.Load("en-US"), LanguagePack.Load("en"));
    }

    [Fact]
    public void PlaceholderValuesAreOpaqueAndMayChangeOrder()
    {
        (string, string)[] args = [("name", "{size}"), ("size", "3")];
        Assert.Equal("3 · {size} 3", LanguagePack.Substitute("{size} · {name} {size}", args));
        Assert.Throws<FormatException>(() => LanguagePack.Substitute("{bad}", args));
        Assert.Throws<FormatException>(() => LanguagePack.Substitute("left {", args));
        Assert.Contains("a{kernel}b", LanguagePack.Load("ru").Text("Failure.InstallKernel", ("kernel", "a{kernel}b")));
    }

    [Theory]
    [InlineData("ja", 1, "other")]
    [InlineData("en", 1, "one")]
    [InlineData("uk", 21, "one")]
    [InlineData("ru", 11, "many")]
    [InlineData("ru", 102, "few")]
    [InlineData("pl", 1, "one")]
    [InlineData("pl", 21, "many")]
    [InlineData("pl", 13, "many")]
    [InlineData("cs", 3, "few")]
    [InlineData("ar", 0, "zero")]
    [InlineData("ar", 1, "one")]
    [InlineData("ar", 2, "two")]
    [InlineData("ar", 103, "few")]
    [InlineData("ar", 99, "many")]
    [InlineData("ar", 102, "other")]
    [InlineData("pt-PT", 0, "other")]
    [InlineData("pt-BR", 0, "one")]
    [InlineData("fr", 1000000, "many")]
    [InlineData("bn", 0, "one")]
    public void WholeNumberCategories(string language, int count, string category) =>
        Assert.Equal(category, LanguagePack.Cardinal(language, count));

    [Fact]
    public void NegativeCountsAreRejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => LanguagePack.Cardinal("en", -1));

    [Fact]
    public void LocaleSelectionPrecedenceIsOverrideThenValidPreferenceThenSystem()
    {
        string directory = Directory.CreateTempSubdirectory().FullName;
        string path = Path.Combine(directory, "locale");
        try
        {
            Assert.Equal("ru", LanguagePreference.Read(path, "ru_RU").Code);
            Assert.True(LanguagePreference.TrySave(path, InterfaceLanguage.Resolve("en")));
            Assert.Equal("en", LanguagePreference.Read(path, "ru_RU").Code);
            Assert.Equal("ru", LanguagePreference.Read(path, "en", "ru").Code);
            Assert.Equal("en", File.ReadAllText(path));
            Assert.True(LanguagePreference.TrySave(path, InterfaceLanguage.Resolve("ru")));
            Assert.Equal("ru", LanguagePreference.Read(path, "en").Code);
            File.WriteAllText(path, "unrecognized");
            Assert.Equal("ru", LanguagePreference.Read(path, "ru_RU").Code);
            File.WriteAllText(path, new string('a', 200));
            Assert.Equal("en", LanguagePreference.Read(path, "en").Code);
            Assert.False(LanguagePreference.TrySave(directory, InterfaceLanguage.Resolve("ru")));
            Assert.False(LanguagePreference.TrySave(path, new InterfaceLanguage("xx", "Unknown")));
            Assert.Single(Directory.GetFiles(directory));
        }
        finally { File.Delete(path); Directory.Delete(directory); }
    }

    [Fact]
    public void LocalNumbersAndBidirectionalValuesStayOnThePresentationBoundary()
    {
        Assert.True(LanguagePack.TryNumber("−۱۲٫۵", out var height));
        Assert.Equal(-12.5, height);
        Assert.True(LanguagePack.TryNumber("১০০,০", out var altitude));
        Assert.Equal(100, altitude);
        Assert.Equal("-0044-03-15", LanguagePack.NumericInput("−００４４-०३-१५"));
        Assert.Equal("23:45", LanguagePack.NumericInput("٢٣：٤٥"));
        foreach (string invalid in new[] { "1,23.4", "٤٫٠٫٠", "Infinity", "", "1e999" })
            Assert.False(LanguagePack.TryNumber(invalid, out _));
        var ru = LanguagePack.Load("ru");
        Assert.Equal("21 объект", ru.ObjectCount(21));
        Assert.Equal("2 объекта", ru.ObjectCount(2));
        Assert.Equal("11 объектов", ru.ObjectCount(11));
        Assert.Equal("1 object", LanguagePack.Load("en").ObjectCount(1));
        Assert.Equal("\u2068Jason-1\u2069 · \u2068M31\u2069", LanguagePack.Substitute("{craft} · {target}",
            [("craft", "Jason-1"), ("target", "M31")], isolate: true));
    }
}
