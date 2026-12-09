// SPDX-License-Identifier: GPL-2.0-or-later
using System.Text;
using System.Text.Json.Nodes;
using SpaceTangent.Core.Addons;
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class ExpectedFailureTests
{
    public static TheoryData<Exception> Expected => new()
    {
        new IOException("disk"), new FileNotFoundException("missing"), new UnauthorizedAccessException("denied"),
        new InvalidDataException("bad"), new FormatException("format"), new System.Text.Json.JsonException("json"),
        new ArgumentOutOfRangeException("epoch"), new NotSupportedException("feature"),
        new OperationUnavailableException("no terrain")
    };

    public static TheoryData<Exception> Defects => new()
    {
        new InvalidOperationException("state"), new ArgumentException("argument"), new ArgumentNullException("value"),
        new KeyNotFoundException("key"), new OverflowException("overflow"), new NullReferenceException(),
        new IndexOutOfRangeException()
    };

    [Theory, MemberData(nameof(Expected))]
    public void DataFileAndUnavailableFailuresAreExpected(Exception error) => Assert.True(ExpectedFailures.IsExpected(error));

    [Theory, MemberData(nameof(Defects))]
    public void DefectsAreNotExpected(Exception error) => Assert.False(ExpectedFailures.IsExpected(error));

    [Fact]
    public void AddOnReadFailuresKeepTheirInputClassificationFromTheCore()
    {
        var error = Assert.Throws<KeyNotFoundException>(() => AddonDiagnostics.Read<int>(AddonStage.Catalog, "pack/bodies.ssc",
            () => throw new KeyNotFoundException("unknown parent")));
        Assert.True(ExpectedFailures.IsExpected(error));
    }

    [Fact]
    public void AnUnavailableOperationIsStillAnInvalidOperation()
    {
        Exception error = new OperationUnavailableException("busy");
        Assert.IsAssignableFrom<InvalidOperationException>(error);
    }

    [Theory]
    [InlineData("selection")] [InlineData("scriptAimTarget")]
    public void AnInvalidObjectIdInAScenarioIsInvalidData(string field)
    {
        var document = JsonNode.Parse("""
            {"format":"spacetangent.scenario","version":1,"views":[{"dayTdb":2451545,"nanosecondsOfDay":0,"camera":"solar","selection":null,"playing":false}],
             "synchronized":false,"clockOwner":0,"activeView":0,"deltaT":"morrisonStephenson2004"}
            """)!.AsObject();
        document["views"]![0]![field] = "Not A Canonical ID";
        var error = Assert.Throws<InvalidDataException>(() => ScenarioFile.Decode(Encoding.UTF8.GetBytes(document.ToJsonString())));
        Assert.IsAssignableFrom<ArgumentException>(error.InnerException);
    }
}
