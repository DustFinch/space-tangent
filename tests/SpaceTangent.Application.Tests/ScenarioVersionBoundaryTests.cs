// SPDX-License-Identifier: GPL-2.0-or-later
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class ScenarioVersionBoundaryTests
{
    private const string Minimal = """
        {"format":"spacetangent.scenario","version":1,"views":[{"dayTdb":2451545,"nanosecondsOfDay":0,"camera":"solar","selection":null,"playing":false}],
         "synchronized":false,"clockOwner":0,"activeView":0,"deltaT":"morrisonStephenson2004"}
        """;

    private static SimulationScenario Decode(JsonObject document) =>
        ScenarioFile.Decode(Encoding.UTF8.GetBytes(document.ToJsonString()));

    [Theory]
    [InlineData(0)] [InlineData(2)] [InlineData(51)] [InlineData(52)] [InlineData(53)]
    public void OnlyTheCurrentFormatVersionIsAccepted(int version)
    {
        var document = JsonNode.Parse(Minimal)!.AsObject();
        Assert.Single(Decode(document).Views);
        document["version"] = version;
        var error = Assert.Throws<InvalidDataException>(() => Decode(document));
        Assert.Contains("Unsupported scenario version", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1)] [InlineData(52)]
    public void RetiredDevelopmentScenesWithoutTheSignatureAreRejected(int version)
    {
        var document = JsonNode.Parse(Minimal)!.AsObject();
        document.Remove("format");
        document["version"] = version;
        var error = Assert.Throws<InvalidDataException>(() => Decode(document));
        Assert.Contains("Unsupported scenario format", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)] [InlineData("other.scenario")] [InlineData(1)]
    public void AForeignOrInvalidFormatSignatureIsRejected(object? format)
    {
        var document = JsonNode.Parse(Minimal)!.AsObject();
        document["format"] = System.Text.Json.JsonSerializer.SerializeToNode(format);
        Assert.Throws<InvalidDataException>(() => Decode(document));
    }

    [Fact]
    public void ScenesSharedLinksAndRecordingsUseTheSameCurrentPayload()
    {
        var session = SharedClockTests.Create();
        session.Split();
        session.Synchronize(false, 0);
        session.Step(1, 3600);
        var scenario = session.CaptureScenario(1);
        RequireHeader(ScenarioFile.Encode(scenario));

        string link = SceneLink.Write(scenario);
        string payload = link[SceneLink.Scheme.Length..].Replace('-', '+').Replace('_', '/');
        RequireHeader(Convert.FromBase64String(payload.PadRight((payload.Length + 3) / 4 * 4, '=')));
        var fromLink = SceneLink.Read(link, session.World, session.DeltaT).Scenario;
        Assert.Equal(scenario.Views.ToArray(), fromLink.Views.ToArray());
        Assert.Equal(scenario.DeltaT, fromLink.DeltaT);

        using var recording = new MemoryStream();
        using (var writer = new ObserverFrameSequence.Writer(recording, 30))
        {
            writer.Append(scenario);
            writer.Complete();
        }
        recording.Position = 0;
        using var reader = new ObserverFrameSequence.Reader(recording);
        Assert.Equal(scenario.Views.ToArray(), reader.ReadNext()!.Views.ToArray());
        Assert.Null(reader.ReadNext());

        static void RequireHeader(byte[] bytes)
        {
            var document = JsonNode.Parse(bytes)!;
            Assert.Equal("spacetangent.scenario", document["format"]!.GetValue<string>());
            Assert.Equal(1, document["version"]!.GetValue<int>());
        }
    }

    [Theory]
    [InlineData("missing-views", "missing views")]
    [InlineData("navigation-range", "invalid camera pose")]
    [InlineData("field", "field of view")]
    [InlineData("rate", "playback rate")]
    [InlineData("lighttime", "light-time offset")]
    public void InvalidCameraStateIsRejectedBeforeRestore(string fault, string diagnostic)
    {
        var document = JsonNode.Parse(Minimal)!.AsObject();
        var view = document["views"]![0]!;
        switch (fault)
        {
            case "missing-views": document["views"] = null; break;
            case "navigation-range": view["navigation"] = JsonNode.Parse("{\"rangeKilometers\":0}"); break;
            case "field": view["fieldOfViewDegrees"] = 0; break;
            case "rate": view["playbackRate"] = 1e9; break;
            case "lighttime": view["lightTimeOffsetNanoseconds"] = 1; break;
        }
        var error = Assert.Throws<InvalidDataException>(() => Decode(document));
        Assert.Contains(diagnostic, error.Message, StringComparison.OrdinalIgnoreCase);
    }

    // Hand-authored wire documents: every sky field is part of the single current format.
    [Theory]
    [InlineData("{\"stars\":true}")]
    [InlineData("{\"deepSky\":true}")]
    [InlineData("{\"meteors\":true}")]
    [InlineData("{\"cultureId\":\"western\"}")]
    [InlineData("{\"surveyId\":\"local\"}")]
    [InlineData("{\"eclipticGrid\":true}")]
    [InlineData("{\"constellationBoundaries\":true}")]
    [InlineData("{\"meteorRadiants\":true}")]
    [InlineData("{\"minorBodyLabels\":true}")]
    [InlineData("{\"hideSatellites\":true}")]
    [InlineData("{\"hideCometTails\":true}")]
    [InlineData("{\"cinematicBlackHoles\":true}")]
    [InlineData("{\"openClusterLabels\":true}")]
    [InlineData("{\"hideClouds\":true}")]
    [InlineData("{\"hideAtmospheres\":true}")]
    [InlineData("{\"hideTerrain\":true}")]
    [InlineData("{\"pointerCoordinates\":true}")]
    [InlineData("{\"zodiacalLight\":true}")]
    [InlineData("{\"starlink\":false}")]
    [InlineData("{\"smallBodies\":0}")]
    [InlineData("{\"markings\":2}")]
    [InlineData("{\"markings\":1}")]
    [InlineData("{\"markings\":4096}")]
    [InlineData("{\"markings\":16384}")]
    public void EverySkyFieldIsAcceptedByTheCurrentFormat(string sky)
    {
        var document = JsonNode.Parse(Minimal)!.AsObject();
        document["views"]![0]!["sky"] = JsonNode.Parse(sky);
        var restored = Decode(document);
        Assert.Single(restored.Views);
        Assert.Equal(2451545, restored.Views[0].Epoch.Day);
    }
}
