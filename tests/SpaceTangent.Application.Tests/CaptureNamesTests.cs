// SPDX-License-Identifier: GPL-2.0-or-later
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class CaptureNamesTests
{
    [Theory]
    [InlineData("")]
    [InlineData("bad\0capture.png")]
    public void MalformedCapturePathsAreExpectedInputFailures(string path)
    {
        var error = Assert.Throws<InvalidDataException>(() => CaptureNames.ResolvePath(path));
        Assert.IsAssignableFrom<ArgumentException>(error.InnerException);
        Assert.True(ExpectedFailures.IsExpected(error));
    }

    [Fact]
    public void ANullCapturePathRemainsACallerDefect()
    {
        var error = Assert.Throws<ArgumentNullException>(() => CaptureNames.ResolvePath(null!));
        Assert.False(ExpectedFailures.IsExpected(error));
    }

    [Theory]
    [InlineData("moon.png")]
    [InlineData("Луна.png")]
    public void RelativeCapturePathsResolveWithoutChangingTheFilename(string filename)
    {
        string expected = Path.Combine(Environment.CurrentDirectory, "captures", filename);
        Assert.Equal(expected, CaptureNames.ResolvePath(Path.Combine("captures", filename)));
        Assert.Equal(expected, CaptureNames.ResolvePath(expected));
    }

    [Theory]
    [InlineData("")]
    [InlineData("moon")]
    [InlineData("moon.png")]
    [InlineData("Луна 2026-12-09")]
    [InlineData("COM0")]
    [InlineData("console")]
    [InlineData("nul-and-void")]
    public void PlainNamesAreAccepted(string name) => CaptureNames.RequireScriptName(name);

    [Theory]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("moon.")]
    [InlineData("moon ")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("c:moon")]
    [InlineData("what?")]
    [InlineData("tab\there")]
    [InlineData("CON")]
    [InlineData("nul.png")]
    [InlineData("com1")]
    [InlineData("LPT9.txt")]
    [InlineData("aux .png")]
    public void NamesThatAreNotPlainOnEveryPlatformAreRejected(string name) =>
        Assert.Throws<InvalidDataException>(() => CaptureNames.RequireScriptName(name));

    [Fact]
    public void TheLengthLimitIsInclusive()
    {
        CaptureNames.RequireScriptName(new string('a', CaptureNames.MaximumScriptNameLength));
        Assert.Throws<InvalidDataException>(() =>
            CaptureNames.RequireScriptName(new string('a', CaptureNames.MaximumScriptNameLength + 1)));
    }

    [Theory]
    [InlineData("moon", "moon.png")]
    [InlineData("moon.png", "moon.png")]
    [InlineData("moon.PNG", "moon.PNG")]
    [InlineData("moon.jpg", "moon.jpg.png")]
    public void ThePngExtensionIsAddedOnce(string name, string expected) =>
        Assert.Equal(expected, CaptureNames.WithPngExtension(name));

    [Fact]
    public void ATakenNameGetsTheFirstFreeNumericSuffix()
    {
        string directory = Path.Combine(Path.GetTempPath(), "captures");
        string moon = Path.Combine(directory, "moon.png");
        Assert.Equal(moon, CaptureNames.FirstFree(moon, _ => false));
        HashSet<string> taken = [moon, Path.Combine(directory, "moon-2.png")];
        Assert.Equal(Path.Combine(directory, "moon-3.png"), CaptureNames.FirstFree(moon, taken.Contains));
    }

    [Fact]
    public void RunningOutOfSuffixesIsAnInputOutputFailure()
    {
        string moon = Path.Combine(Path.GetTempPath(), "moon.png");
        var error = Assert.Throws<IOException>(() => CaptureNames.FirstFree(moon, _ => true));
        Assert.True(ExpectedFailures.IsExpected(error));
    }

    [Fact]
    public void StemsUseInvariantUtcTimeAndTheFullId()
    {
        var id = Guid.Parse("0123456789abcdef0123456789abcdef");
        Assert.Equal("spacetangent-20261209-030405006-0123456789abcdef0123456789abcdef",
            CaptureNames.Stem(new DateTime(2026, 12, 9, 3, 4, 5, 6, DateTimeKind.Utc), id));
    }
}
