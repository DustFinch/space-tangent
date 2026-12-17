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
            _status.Text = WorkspaceText.Choose("A rendered viewport is needed for a screenshot.",
                "Для снимка необходим вид с визуализацией.");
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
            _status.Text = WorkspaceText.Choose("Could not prepare screenshot. ", "Не удалось подготовить снимок. ") + error.Message;
            return false;
        }
    }

    private void QueueScriptScreenshot(string name)
    {
        if (!_captureConnected)
        {
            _status.Text = WorkspaceText.Choose("A rendered viewport is needed for a screenshot.",
                "Для снимка необходим вид с визуализацией.");
            return;
        }
        CaptureNames.RequireScriptName(name);
        if (_scriptScreenshots.Count >= 32)
            throw new OperationUnavailableException(WorkspaceText.Choose("Too many script screenshots are queued.",
                "Слишком много снимков в очереди сценария."));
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
            _status.Text = WorkspaceText.Choose("Start recording from a rendered live scene.",
                "Начните запись в активной сцене с визуализацией.");
            return false;
        }
        try
        {
            Vector2 size = GetViewport().GetVisibleRect().Size;
            int width = (int)size.X & ~1, height = (int)size.Y & ~1;
            if (width is < 2 or > 8192 || height is < 2 or > 8192)
                throw new OperationUnavailableException(WorkspaceText.Choose("The viewport size is outside the movie range.",
                    "Размер вида выходит за пределы допустимого размера видео."));
            _movie = new(CaptureStem(), width, height);
            _moviePreviousFps = Engine.MaxFps;
            Engine.MaxFps = WindowRecording.FramesPerSecond;
            _movieFrameLimit = frameLimit;
            Refresh();
            _status.Text = WorkspaceText.Choose("Recording · Shift+F10 to stop.", "Идёт запись · Shift+F10 для остановки.");
            return true;
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _status.Text = WorkspaceText.Choose("Could not start recording. ", "Не удалось начать запись. ") + error.Message;
            return false;
        }
    }

    internal async Task<RecordingResult?> StopRecording()
    {
        if (_movie is not { } movie)
            return null;
        _movie = null;
        _movieFrameLimit = null;
        _encoding = movie.Finish();
        Engine.MaxFps = _moviePreviousFps;
        try
        {
            var result = await _encoding;
            if (CanStartSceneWork)
                _status.Text = WorkspaceText.Choose($"Saved {result.Frames} frames · {result.Video}",
                    $"Сохранено кадров: {result.Frames} · {result.Video}");
            return result;
        }
        catch (Exception error) when (IsLoadError(error))
        {
            _captureFailed = true;
            if (CanStartSceneWork)
                _status.Text = WorkspaceText.Choose("Could not finish recording. ", "Не удалось завершить запись. ") + error.Message;
            return null;
        }
        finally { _encoding = null; }
    }

    private void CaptureDrawnFrame()
    {
        if (_screenshotPath is { } output)
        {
            _screenshotPath = null;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(output)!);
                using var image = GetViewport().GetTexture().GetImage();
                if (image.SavePng(output) != Error.Ok)
                    throw new IOException("PNG encoding failed.");
                _status.Text = WorkspaceText.Choose($"Screenshot saved · {output}", $"Снимок сохранён · {output}");
            }
            catch (Exception error) when (IsLoadError(error))
            {
                _captureFailed = true;
                _status.Text = WorkspaceText.Choose("Could not save screenshot. ", "Не удалось сохранить снимок. ") + error.Message;
            }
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
                    _status.Text = WorkspaceText.Choose($"Screenshot saved · {scriptOutput}", $"Снимок сохранён · {scriptOutput}");
                }
                catch (Exception error) when (IsLoadError(error))
                {
                    _status.Text = WorkspaceText.Choose("Could not save script screenshot. ",
                        "Не удалось сохранить снимок сценария. ") + error.Message;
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
            _status.Text = WorkspaceText.Choose("Stop recording before opening a replay.",
                "Перед воспроизведением остановите запись.");
            return false;
        }
        CloseReplay();
        try
        {
            _replay = ObserverReplayPlayback.Open(path, Session!.World, Session.DeltaT, out var first);
            ApplyScenario(first);
            _status.Text = WorkspaceText.Choose($"Replaying {_replay.FrameCount} observer frames.",
                $"Воспроизведение записи наблюдателя · кадров: {_replay.FrameCount}.");
            return true;
        }
        catch (Exception error) when (IsLoadError(error))
        {
            CloseReplay();
            _status.Text = WorkspaceText.Choose("Could not open observer replay. ", "Не удалось открыть запись наблюдателя. ") + error.Message;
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
            _status.Text = WorkspaceText.Choose("Could not advance observer replay. ", "Не удалось продолжить воспроизведение. ") + error.Message;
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
        _status.Text = WorkspaceText.Choose($"Replay complete · {frames} frames", $"Воспроизведение завершено · кадров: {frames}");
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
