// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private WindowRecording? _movie;
    private int _moviePreviousFps;
    private int? _movieFrameLimit;
    private string? _screenshotPath;
    private bool _restoreAfterPhoto, _restoreAfterMovie;
    private int _settleCaptureFrames;

    // Normal F10 capture and script requests retain their original framing.
    private void CaptureClean(bool video)
    {
        if (video && MovieActive) { _ = StopRecording(); return; }
        if (_screenshotPath is not null || Replaying || _preparing is not null ||
            (!video && MovieActive && !_viewHost.CleanFrame)) return;
        bool restore = !_viewHost.CleanFrame;
        if (restore) ToggleCleanFrame();
        if (video ? StartRecording() : QueueScreenshot())
        {
            if (video) _restoreAfterMovie = restore;
            else _restoreAfterPhoto = restore;
            _settleCaptureFrames = restore ? 2 : 0;
        }
        else if (restore) ToggleCleanFrame();
    }

    private void RestoreCaptureUi()
    {
        if (_viewHost.CleanFrame && CanStartSceneWork) ToggleCleanFrame();
    }

    private readonly Queue<string> _scriptScreenshots = new();
    private ObserverReplayPlayback? _replay;
    private bool _captureConnected;
    private Task<RecordingResult>? _encoding;
    private bool _captureFailed;

    internal int RecordedFrames => _movie?.FramesWritten ?? 0;
    internal bool Replaying => _replay is not null;
    private bool MovieActive => _movie is not null;
    private bool PathsRequireImmediate => MovieActive || Replaying || _screenshotPath is not null || _scriptScreenshots.Count > 0;

    private void ConnectCapture()
    {
        if (DisplayServer.GetName() == "headless")
            return;
        RenderingServer.FramePostDraw += CaptureDrawnFrame;
        _captureConnected = true;
    }

    private void DisconnectCapture()
    {
        if (_captureConnected)
            RenderingServer.FramePostDraw -= CaptureDrawnFrame;
        // StopRecording can already be awaiting the worker. Join the worker itself,
        // never the continuation scheduled on Godot's main thread.
        var encoding = _encoding;
        if (_movie is { } movie)
        {
            _movie = null;
            Engine.MaxFps = _moviePreviousFps;
            encoding = movie.Finish();
        }
        if (encoding is not null)
        {
            try { encoding.GetAwaiter().GetResult(); }
            catch (Exception error) when (IsLoadError(error)) { GD.Print("Recording ended: " + error.Message); }
        }
        CloseReplay();
    }

    internal bool QueueScreenshot(string? output = null)
    {
        if (!_captureConnected)
        {
            _status.Text = WorkspaceText.T("Recording.ARenderedViewportIsNeededFor");
            return false;
        }
        try
        {
            _screenshotPath = output is null ? CaptureStem() + ".png" : CaptureNames.ResolvePath(output);
            if (Session is not null) Refresh();
            return true;
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = WorkspaceText.T("Recording.CouldNotPrepareScreenshot") + error.Message;
            return false;
        }
    }

    private void QueueScriptScreenshot(string name)
    {
        if (!_captureConnected)
        {
            _status.Text = WorkspaceText.T("Recording.ARenderedViewportIsNeededFor");
            return;
        }
        CaptureNames.RequireScriptName(name);
        if (_scriptScreenshots.Count >= 32)
            throw new OperationUnavailableException(WorkspaceText.T("Recording.TooManyScriptScreenshotsAreQueued"));
        string output = name.Length == 0 ? CaptureStem() + ".png" :
            Path.Combine(CaptureDirectory(), CaptureNames.WithPngExtension(name));
        // A script never replaces an existing capture: the name gets the first free numeric suffix instead.
        _scriptScreenshots.Enqueue(CaptureNames.FirstFree(output,
            path => File.Exists(path) || _scriptScreenshots.Contains(path, StringComparer.OrdinalIgnoreCase)));
        if (Session is not null) Refresh();
    }

    private void ToggleRecording()
    {
        if (_movie is not null)
            _ = StopRecording();
        else
            StartRecording();
    }

    internal bool StartRecording(int? frameLimit = null)
    {
        if (!_captureConnected || _encoding is not null || _movie is not null || Replaying)
        {
            _status.Text = WorkspaceText.T("Recording.StartRecordingFromARenderedLive");
            return false;
        }
        try
        {
            // UI units can be scaled. Encode the actual drawable pixels at high DPI.
            using var pixels = GetViewport().GetTexture().GetImage();
            var size = pixels.GetSize();
            int width = (int)size.X & ~1, height = (int)size.Y & ~1;
            if (width is < 2 or > 8192 || height is < 2 or > 8192)
                throw new OperationUnavailableException(WorkspaceText.T("Recording.TheViewportSizeIsOutsideThe"));
            _movie = new(CaptureStem(), width, height);
            _moviePreviousFps = Engine.MaxFps;
            Engine.MaxFps = WindowRecording.FramesPerSecond;
            _movieFrameLimit = frameLimit;
            Refresh();
            _status.Text = WorkspaceText.T("Recording.RecordingShiftF10ToStop");
            return true;
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = WorkspaceText.T("Recording.CouldNotStartRecording") + error.Message;
            return false;
        }
    }

    internal async Task<RecordingResult?> StopRecording()
    {
        if (_movie is not { } movie)
            return null;
        _movie = null;
        _movieFrameLimit = null;
        if (_restoreAfterMovie)
        {
            _restoreAfterMovie = false;
            RestoreCaptureUi();
        }
        _encoding = movie.Finish();
        Engine.MaxFps = _moviePreviousFps;
        try
        {
            var result = await _encoding;
            if (CanStartSceneWork)
                _status.Text = WorkspaceText.T("Recording.SavedFramesFramesVideo",
                    ("frames", $"{result.Frames}"),
                    ("video", $"{result.Video}"));
            return result;
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _captureFailed = true;
            if (CanStartSceneWork)
                _status.Text = WorkspaceText.T("Recording.CouldNotFinishRecording") + error.Message;
            return null;
        }
        finally { _encoding = null; }
    }

    private void CaptureDrawnFrame()
    {
        if (_settleCaptureFrames > 0) { _settleCaptureFrames--; return; }
        if (_restoreAfterMovie && !_viewHost.CleanFrame) { _ = StopRecording(); return; }
        if (_screenshotPath is { } output)
        {
            _screenshotPath = null;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(output)!);
                using var image = GetViewport().GetTexture().GetImage();
                if (image.SavePng(output) != Error.Ok)
                    throw new IOException("PNG encoding failed.");
                _status.Text = WorkspaceText.T("Recording.ScreenshotSavedOutput", ("output", $"{output}"));
            }
            catch (Exception error) when (IsLoadError(error))
            {
                _captureFailed = true;
                _status.Text = WorkspaceText.T("Recording.CouldNotSaveScreenshot") + error.Message;
            }
        }
        if (_restoreAfterPhoto)
        {
            _restoreAfterPhoto = false;
            Callable.From(RestoreCaptureUi).CallDeferred();
        }
        if (_scriptScreenshots.Count > 0)
        {
            using var image = GetViewport().GetTexture().GetImage();
            byte[] png = image.SavePngToBuffer();
            while (_scriptScreenshots.TryDequeue(out string? scriptOutput))
            {
                try
                {
                    if (png.Length == 0)
                        throw new IOException("PNG encoding failed.");
                    using var file = File.Open(scriptOutput, FileMode.CreateNew, System.IO.FileAccess.Write, FileShare.None);
                    file.Write(png);
                    _status.Text = WorkspaceText.T("Recording.ScreenshotSavedScriptoutput", ("scriptOutput", $"{scriptOutput}"));
                }
                catch (Exception error) when (IsLoadError(error))
                {
                    _status.Text = WorkspaceText.T("Recording.CouldNotSaveScriptScreenshot") + error.Message;
                    GD.Print(_status.Text);
                }
            }
        }
        if (_movie is not { } movie || Session is not { } session)
            return;
        if (movie.IsDone || _movieFrameLimit is <= 0)
        {
            _ = StopRecording();
            return;
        }
        var frame = GetViewport().GetTexture().GetImage();
        if (frame.GetWidth() != movie.Width || frame.GetHeight() != movie.Height)
            frame.Resize(movie.Width, movie.Height);
        if (movie.Enqueue(frame, session.CaptureScenario(_active)))
            _movieFrameLimit--;
        else
            _ = StopRecording();
    }

    internal bool StartReplay(string path)
    {
        if (MovieActive)
        {
            _status.Text = WorkspaceText.T("Recording.StopRecordingBeforeOpeningAReplay");
            return false;
        }
        CloseReplay();
        try
        {
            _replay = ObserverReplayPlayback.Open(path, Session!.World, Session.DeltaT, out var first);
            ApplyScenario(first);
            _status.Text = WorkspaceText.T("Recording.ReplayingFramecountObserverFrames",
                ("frameCount", $"{_replay.FrameCount}"));
            return true;
        }
        catch (Exception error) when (IsLoadError(error))
        {
            CloseReplay();
            _status.Text = WorkspaceText.T("Recording.CouldNotOpenObserverReplay") + error.Message;
            return false;
        }
    }

    private bool AdvanceReplay(double delta)
    {
        if (_replay is not { } replay)
            return false;
        if (replay.FinalFrameHeld)
        {
            if (_screenshotPath is null)
                CompleteReplay(replay.FrameCount);
            return true;
        }
        try
        {
            switch (replay.Advance(delta, out var frame))
            {
                case ReplayStep.Frame:
                    ApplyScenario(frame!);
                    break;
                case ReplayStep.CaptureFinalFrame:
                    // Keep the final archive geometry alive until FramePostDraw has saved it.
                    if (!QueueScreenshot(replay.FinalCapture))
                        throw new InvalidDataException(_status.Text);
                    break;
                case ReplayStep.Complete:
                    CompleteReplay(replay.FrameCount);
                    break;
            }
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _captureFailed = true;
            CloseReplay();
            _status.Text = WorkspaceText.T("Recording.CouldNotAdvanceObserverReplay") + error.Message;
            GD.Print(_status.Text);
        }
        return true;
    }

    private void CompleteReplay(int frames)
    {
        CloseReplay();
        for (int index = 0; index < Session!.ViewCount; index++)
            Session.SetPlaying(index, false);
        Refresh();
        _status.Text = WorkspaceText.T("Recording.ReplayCompleteFramesFrames", ("frames", $"{frames}"));
        GD.Print(_status.Text);
    }

    private void CloseReplay()
    {
        _replay?.Dispose();
        _replay = null;
    }

    private static string CaptureDirectory()
    {
        string? configured = System.Environment.GetEnvironmentVariable("SPACETANGENT_CAPTURE_OUTPUT");
        string directory = string.IsNullOrWhiteSpace(configured)
            ? ProjectSettings.GlobalizePath("user://captures") : CaptureNames.ResolvePath(configured);
        return Directory.CreateDirectory(directory).FullName;
    }

    private static string CaptureStem()
    {
        return Path.Combine(CaptureDirectory(), CaptureNames.Stem(DateTime.UtcNow, Guid.NewGuid()));
    }
}
