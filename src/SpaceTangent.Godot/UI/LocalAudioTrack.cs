// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;

namespace SpaceTangent.Godot.UI;

/// <summary>One opt-in, session-only loop. No media paths enter scenes, preferences or recordings.</summary>
internal sealed class LocalAudioTrack
{
    internal enum Channel { Music, Ambience }
    private const int MaxBytes = 96 * 1024 * 1024;
    private readonly AudioStreamPlayer _player;
    private readonly Label _name;
    private readonly Button _play, _pause, _stop;
    private readonly HSlider _level;
    private readonly Label _error;
    private bool _requested;
    private float _gain;

    internal LocalAudioTrack(Node owner, Container page, Channel channel)
    {
        string title = WorkspaceText.T("LocalAudio." + channel);
        _player = new() { Name = $"{channel}Player", VolumeDb = -80 };
        owner.AddChild(_player);
        _player.Finished += () => { if (_requested) _player.Play(); };
        var dialog = new FileDialog { Name = $"{channel}Dialog", Title = title,
            Access = FileDialog.AccessEnum.Filesystem, FileMode = FileDialog.FileModeEnum.OpenFile, DeletingEnabled = false };
        dialog.AddFilter("*.ogg,*.mp3,*.wav", title);
        dialog.FileSelected += Load;
        owner.AddChild(dialog);
        SimulatorButtons.Add(page, title + "…", () => dialog.PopupCenteredClamped(new(720, 480))).Name = $"{channel}Open";
        _name = new Label { Name = $"{channel}Name", ClipText = true, Text = "—", TextDirection = Control.TextDirection.Auto };
        page.AddChild(_name);
        _error = SimulatorTheme.Detail(WorkspaceText.T("LocalAudio.Error"));
        _error.Name = $"{channel}Error";
        _error.Hide();
        page.AddChild(_error);
        _level = new HSlider { Name = $"{channel}Level", MinValue = 0, MaxValue = 100, Step = 1, Value = 50 };
        page.AddChild(_level);
        _level.ValueChanged += _ => ShowLevel();
        var row = new HFlowContainer();
        page.AddChild(row);
        _play = SimulatorButtons.Add(row, WorkspaceText.T("Journeys.Play"), () =>
        {
            _requested = true;
            if (!_player.Playing) _player.Play();
            Refresh();
        });
        _pause = SimulatorButtons.Add(row, WorkspaceText.T("Eclipses.Pause"), () => { _requested = false; Refresh(); });
        _stop = SimulatorButtons.Add(row, WorkspaceText.T("Journeys.Stop"), Stop);
        _play.Name = $"{channel}Play";
        _pause.Name = $"{channel}Pause";
        _stop.Name = $"{channel}Stop";
        _level.AccessibilityName = title;
        ShowLevel();
        Refresh();
    }

    private void ShowLevel()
    {
        _level.TooltipText = WorkspaceText.Quantity($"{_level.Value:0}%");
    }

    private void Stop()
    {
        _requested = false;
        _player.Stop();
        _player.StreamPaused = false;
        _gain = 0;
        _player.VolumeDb = -80;
        Refresh();
    }

    private void Refresh()
    {
        _play.Disabled = _player.Stream is null || _requested;
        _pause.Disabled = !_requested;
        _stop.Disabled = _player.Stream is null;
    }

    private void Load(string path)
    {
        try
        {
            if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal) ||
                path.StartsWith("//", StringComparison.Ordinal)) throw new InvalidDataException();
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension is not (".ogg" or ".mp3" or ".wav")) throw new InvalidDataException();
            using var file = File.OpenRead(path);
            if (file.Length is < 12 or > MaxBytes) throw new InvalidDataException();
            byte[] data = new byte[(int)file.Length];
            file.ReadExactly(data);
            AudioStream? stream = extension switch
            {
                ".ogg" => AudioStreamOggVorbis.LoadFromBuffer(data),
                ".mp3" => AudioStreamMP3.LoadFromBuffer(data),
                _ => AudioStreamWav.LoadFromBuffer(data)
            };
            if (stream is null || !(stream.GetLength() > 0)) throw new InvalidDataException();
            Stop();
            _player.Stream = stream;
            _name.Text = Path.GetFileName(path);
            _error.Hide();
            _requested = true;
            _player.Play();
            Refresh();
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            _error.Show();
        }
    }

    internal void Update(double seconds, bool hold)
    {
        if (_player.Stream is null) return;
        bool play = _requested && !hold;
        float target = play ? (float)_level.Value / 100 : 0;
        _gain = Mathf.MoveToward(_gain, target, (float)seconds * 4);
        _player.VolumeDb = _gain > 0 ? Mathf.LinearToDb(_gain) : -80;
        if (_player.StreamPaused != (!play && _gain == 0)) _player.StreamPaused = !play && _gain == 0;
    }
}
