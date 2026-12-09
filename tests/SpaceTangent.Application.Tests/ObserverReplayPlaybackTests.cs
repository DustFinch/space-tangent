// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Time;
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class ObserverReplayPlaybackTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("replay-playback-").FullName;
    private readonly SimulationWorld _world = new(new SharedClockTests.StaticEphemeris(), []);
    private static readonly JulianInstant Epoch = new(2451545, 0, TimeScale.Tdb);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static SimulationScenario Frame(int hour) =>
        new([new ObserverView(Epoch.AddSeconds(hour * 3600.0), CameraMode.Solar, null, false)], false, 0, 0,
            DeltaTModel.MorrisonStephenson2004);

    private string Recording(int framesPerSecond, int frames, string name = "replay.stframes")
    {
        string path = Path.Combine(_directory, name);
        using var file = File.Create(path);
        using var writer = new ObserverFrameSequence.Writer(file, framesPerSecond);
        for (int index = 0; index < frames; index++)
            writer.Append(Frame(index));
        writer.Complete();
        return path;
    }

    private ObserverReplayPlayback Open(string path, out SimulationScenario first) =>
        ObserverReplayPlayback.Open(path, _world, DeltaTModel.MorrisonStephenson2004, out first);

    private static void AssertReleased(string path)
    {
        using var exclusive = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
    }

    [Fact]
    public void FramesFollowTheRecordedRateAndTheEndCompletesTheReplay()
    {
        using var playback = Open(Recording(10, 3), out var first);
        Assert.Equal(Frame(0).Views, first.Views);
        Assert.Equal(3, playback.FrameCount);
        Assert.Null(playback.ArchivedGeometry);

        Assert.Equal(ReplayStep.Waiting, playback.Advance(.06, out var frame));
        Assert.Null(frame);
        Assert.Equal(ReplayStep.Frame, playback.Advance(.06, out frame));
        Assert.Equal(Frame(1).Views, frame!.Views);
        Assert.Equal(ReplayStep.Waiting, playback.Advance(.05, out _));
        Assert.Equal(ReplayStep.Frame, playback.Advance(.05, out frame));
        Assert.Equal(Frame(2).Views, frame!.Views);
        Assert.Equal(ReplayStep.Complete, playback.Advance(.1, out frame));
        Assert.Null(frame);
        Assert.False(playback.FinalFrameHeld);
    }

    [Fact]
    public void ASlowRenderFrameNeverSkipsRecordedFrames()
    {
        using var playback = Open(Recording(30, 3), out _);
        Assert.Equal(ReplayStep.Frame, playback.Advance(5, out var frame));
        Assert.Equal(Frame(1).Views, frame!.Views);
        Assert.Equal(ReplayStep.Frame, playback.Advance(5, out frame));
        Assert.Equal(Frame(2).Views, frame!.Views);
    }

    [Fact]
    public void AFinalCaptureHoldsTheLastFrameUntilTheSceneCompletesTheReplay()
    {
        using var playback = Open(Recording(10, 1), out _);
        playback.FinalCapture = Path.Combine(_directory, "final.png");
        Assert.Equal(ReplayStep.CaptureFinalFrame, playback.Advance(.1, out var frame));
        Assert.Null(frame);
        Assert.True(playback.FinalFrameHeld);
        Assert.Equal(ReplayStep.Waiting, playback.Advance(1, out _));
        Assert.True(playback.FinalFrameHeld);
    }

    [Fact]
    public void DisposingReleasesTheRecordingAndRejectsFurtherSteps()
    {
        string path = Recording(10, 2);
        var playback = Open(path, out _);
        playback.Dispose();
        playback.Dispose();
        AssertReleased(path);
        Assert.Throws<ObjectDisposedException>(() => playback.Advance(1, out _));
    }

    [Fact]
    public void AnEmptyRecordingIsRejectedAndReleased()
    {
        string path = Recording(10, 0);
        var error = Assert.Throws<InvalidDataException>(() => Open(path, out _));
        Assert.Equal("The replay is empty.", error.Message);
        AssertReleased(path);
    }

    [Theory]
    [InlineData("broken.stframes")]
    [InlineData("broken.celframe")]
    public void AnUnreadableRecordingIsRejectedAndReleased(string name)
    {
        string path = Path.Combine(_directory, name);
        File.WriteAllBytes(path, [.. "not a recording at all, just bytes"u8]);
        var error = Assert.ThrowsAny<Exception>(() => Open(path, out _));
        Assert.True(ExpectedFailures.IsExpected(error), error.ToString());
        AssertReleased(path);
    }

    [Fact]
    public void CorruptionAfterTheFirstFrameSurfacesWhileAdvancing()
    {
        string path = Recording(10, 2);
        byte[] data = File.ReadAllBytes(path);
        data[^1] ^= 8;
        File.WriteAllBytes(path, data);
        using var playback = Open(path, out _);
        Assert.Throws<InvalidDataException>(() => playback.Advance(.1, out _));
    }
}
