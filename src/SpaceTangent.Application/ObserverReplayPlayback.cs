// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Core.Time;

namespace SpaceTangent.Application;

public enum ReplayStep
{
    Waiting,
    Frame,
    CaptureFinalFrame,
    Complete,
}

/// <summary>
/// Plays an observer recording at its own frame rate, independently of the render loop. The playback owns the
/// opened file and the frame reader; disposing it releases both.
/// </summary>
public sealed class ObserverReplayPlayback : IDisposable
{
    private readonly IObserverReplay _frames;
    private readonly Stream? _file;
    private double _remainder;
    private bool _disposed;

    private ObserverReplayPlayback(IObserverReplay frames, Stream? file)
    {
        _frames = frames;
        _file = file;
    }

    public int FrameCount => _frames.FrameCount;

    /// <summary>Where to save the last frame once the recording ends; the replay then holds that frame until saved.</summary>
    public string? FinalCapture { get; set; }

    /// <summary>The recording has ended and its last frame stays on screen for the final capture.</summary>
    public bool FinalFrameHeld { get; private set; }

    public RecordedSceneGeometry? ArchivedGeometry => (_frames as LegacyCameraSequence)?.CurrentGeometry;

    /// <summary>Opens a native <c>.stframes</c> or archived <c>.celframe</c> recording and reads its first frame.</summary>
    public static ObserverReplayPlayback Open(string path, SimulationWorld world, DeltaTModel deltaT,
        out SimulationScenario first)
    {
        var file = File.OpenRead(path);
        ObserverReplayPlayback? playback = null;
        try
        {
            if (Path.GetExtension(path).Equals(".celframe", StringComparison.OrdinalIgnoreCase))
            {
                // Archived camera sequences are decoded completely up front.
                using (file)
                    playback = new(new LegacyCameraSequence(file, world, deltaT), null);
            }
            else
                playback = new(new ObserverFrameSequence.Reader(file), file);
            first = playback._frames.ReadNext() ?? throw new InvalidDataException("The replay is empty.");
            return playback;
        }
        catch
        {
            playback?.Dispose();
            file.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Advances by <paramref name="delta"/> seconds and yields at most one recorded frame per call, so a slow render
    /// frame never skips recorded frames. Reader failures propagate to the caller.
    /// </summary>
    public ReplayStep Advance(double delta, out SimulationScenario? frame)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        frame = null;
        if (FinalFrameHeld)
            return ReplayStep.Waiting;
        _remainder += delta;
        double period = 1.0 / _frames.FramesPerSecond;
        if (_remainder < period)
            return ReplayStep.Waiting;
        _remainder %= period;
        frame = _frames.ReadNext();
        if (frame is not null)
            return ReplayStep.Frame;
        if (FinalCapture is null)
            return ReplayStep.Complete;
        FinalFrameHeld = true;
        return ReplayStep.CaptureFinalFrame;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _frames.Dispose();
        _file?.Dispose();
    }
}
