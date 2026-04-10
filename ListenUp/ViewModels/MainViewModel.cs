using System.IO;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LibVLCSharp.Shared;
using Microsoft.Win32;

namespace ListenUp.ViewModels;

public partial class MainViewModel : ObservableObject, IDisposable
{
    private static readonly float[] PlaybackRates = [0.5f, 0.75f, 1f, 1.25f, 1.5f, 2f];

    private readonly LibVLC _libVlc;
    private readonly MediaPlayer _mediaPlayer;
    private readonly DispatcherTimer _positionTimer;

    /// <summary>Last successfully opened media path (for embedded subtitle extraction).</summary>
    private string? _currentMediaPath;

    /// <summary>For LibVLCSharp.WPF <see cref="LibVLCSharp.WPF.VideoView"/>.</summary>
    public MediaPlayer MediaPlayer => _mediaPlayer;

    [ObservableProperty]
    private bool _isRightPaneVisible = true;

    [ObservableProperty]
    private string _currentFileLabel = "No media";

    [ObservableProperty]
    private bool _isMediaLoaded;

    [ObservableProperty]
    private long _positionMs;

    [ObservableProperty]
    private long _durationMs;

    [ObservableProperty]
    private int _volume = 80;

    [ObservableProperty]
    private int _playbackRateIndex = 2;

    [ObservableProperty]
    private string _playbackRateDisplay = "1x";

    [ObservableProperty]
    private string _playbackTimeDisplay = "00:00 / 00:00";

    /// <summary>While true, progress slider is driven by the user; timer skips position sync.</summary>
    [ObservableProperty]
    private bool _isProgressDragging;

    public MainViewModel()
    {
        _libVlc = new LibVLC();
        _mediaPlayer = new MediaPlayer(_libVlc);
        _mediaPlayer.LengthChanged += OnLengthChanged;
        _mediaPlayer.EndReached += OnEndReached;

        _positionTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher.CurrentDispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _positionTimer.Tick += OnPositionTick;

        _mediaPlayer.Volume = Volume;
        ApplyPlaybackRate();
        RefreshPlaybackTimeDisplay();
    }

    partial void OnPositionMsChanged(long value) => RefreshPlaybackTimeDisplay();

    partial void OnDurationMsChanged(long value) => RefreshPlaybackTimeDisplay();

    private void RefreshPlaybackTimeDisplay()
    {
        PlaybackTimeDisplay = $"{FormatMediaTime(PositionMs)} / {FormatMediaTime(DurationMs)}";
    }

    /// <summary>Updates time text while dragging the progress slider (before seek is committed).</summary>
    public void UpdatePlaybackTimePreview(long positionMs)
    {
        PlaybackTimeDisplay = $"{FormatMediaTime(positionMs)} / {FormatMediaTime(DurationMs)}";
    }

    private static string FormatMediaTime(long ms)
    {
        var t = TimeSpan.FromMilliseconds(Math.Max(0, ms));
        if (t.TotalHours >= 1)
            return $"{(int)t.TotalHours}:{t.Minutes:D2}:{t.Seconds:D2}";
        return $"{t.Minutes:D2}:{t.Seconds:D2}";
    }

    private void OnLengthChanged(object? sender, EventArgs e)
    {
        _ = Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            DurationMs = _mediaPlayer.Length;
        });
    }

    private void OnEndReached(object? sender, EventArgs e)
    {
        _ = Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            _positionTimer.Stop();
            PositionMs = DurationMs > 0 ? DurationMs : 0;
        });
    }

    private void OnPositionTick(object? sender, EventArgs e)
    {
        if (IsProgressDragging || !_mediaPlayer.IsPlaying)
            return;

        PositionMs = _mediaPlayer.Time;
    }

    partial void OnVolumeChanged(int value)
    {
        _mediaPlayer.Volume = Math.Clamp(value, 0, 100);
    }

    partial void OnPlaybackRateIndexChanged(int value)
    {
        ApplyPlaybackRate();
    }

    private void ApplyPlaybackRate()
    {
        var idx = Math.Clamp(PlaybackRateIndex, 0, PlaybackRates.Length - 1);
        var r = PlaybackRates[idx];
        _mediaPlayer.SetRate(r);
        PlaybackRateDisplay = $"{r:0.##}x";
    }

    [RelayCommand]
    private void Play()
    {
        if (!IsMediaLoaded)
            return;

        _mediaPlayer.Play();
        _positionTimer.Start();
    }

    [RelayCommand]
    private void Pause()
    {
        _mediaPlayer.Pause();
        _positionTimer.Stop();
    }

    [RelayCommand]
    private void OpenMedia()
    {
        var dlg = new OpenFileDialog
        {
            Filter = "Video|*.mp4;*.mkv;*.avi;*.webm|Audio|*.mp3;*.wav;*.flac|All files|*.*"
        };

        if (dlg.ShowDialog() == true)
            LoadMediaFromPath(dlg.FileName);
    }

    public void LoadMediaFromPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;

        try
        {
            _positionTimer.Stop();
            _mediaPlayer.Stop();
            _mediaPlayer.Media?.Dispose();

            var media = new LibVLCSharp.Shared.Media(_libVlc, path, FromType.FromPath);
            _mediaPlayer.Media = media;
            _currentMediaPath = path;
            CurrentFileLabel = Path.GetFileName(path);
            IsMediaLoaded = true;
            PositionMs = 0;
            DurationMs = 0;
            RefreshPlaybackTimeDisplay();

            _ = media.Parse(MediaParseOptions.ParseLocal);

            ApplyPlaybackRate();

            ClearSubtitles(showStatus: false);
            TryAutoLoadSubtitle(path);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Failed to load media:{Environment.NewLine}{ex.Message}",
                "ListenUp",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    public void SeekToMs(long ms)
    {
        if (!IsMediaLoaded)
            return;

        var max = DurationMs > 0 ? DurationMs : long.MaxValue;
        ms = Math.Clamp(ms, 0, max);
        _mediaPlayer.Time = ms;
        PositionMs = ms;
    }

    public void BeginProgressDrag() => IsProgressDragging = true;

    public void EndProgressDrag(long seekToMs)
    {
        IsProgressDragging = false;
        SeekToMs(seekToMs);
    }

    /// <summary>Placeholder for subtitle / settings (Phase 3+).</summary>
    [RelayCommand]
    private void Dummy()
    {
        MessageBox.Show(
            "MVVM binding works (DummyCommand).",
            "ListenUp",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    [RelayCommand]
    private void ToggleRightPane()
    {
        IsRightPaneVisible = !IsRightPaneVisible;
    }

    public void Dispose()
    {
        DeleteEmbeddedExtractTempIfSet();
        _positionTimer.Stop();
        _positionTimer.Tick -= OnPositionTick;
        _mediaPlayer.LengthChanged -= OnLengthChanged;
        _mediaPlayer.EndReached -= OnEndReached;
        _mediaPlayer.Stop();
        _mediaPlayer.Media?.Dispose();
        _mediaPlayer.Dispose();
        _libVlc.Dispose();
    }
}
