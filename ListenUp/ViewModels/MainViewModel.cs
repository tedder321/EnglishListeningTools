using System.IO;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LibVLCSharp.Shared;
using ListenUp.Persistence;
using ListenUp.Practice;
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

    private EventHandler<EventArgs>? _firstFramePrimeHandler;

    /// <summary>For LibVLCSharp.WPF <see cref="LibVLCSharp.WPF.VideoView"/>.</summary>
    public MediaPlayer MediaPlayer => _mediaPlayer;

    [ObservableProperty]
    private bool _isRightPaneVisible = true;

    [ObservableProperty]
    private string _currentFileLabel = "未打开媒体文件";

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

    /// <summary>Bottom band over the video to cover burned-in subtitles (implemented with a Popup above the LibVLC HWND).</summary>
    [ObservableProperty]
    private bool _isVideoSubtitleMaskOn;

    /// <summary>Height of the mask band as a percent of the video viewport height (10–50).</summary>
    [ObservableProperty]
    private int _subtitleMaskHeightPercent = 26;

    public MainViewModel()
    {
        try
        {
            ListenUpDatabase.Initialize();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"无法初始化本地数据库（{ex.Message}）。最近打开将无法持久化。",
                "ListenUp",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        _libVlc = new LibVLC();
        _mediaPlayer = new MediaPlayer(_libVlc);
        _mediaPlayer.LengthChanged += OnLengthChanged;
        _mediaPlayer.EndReached += OnEndReached;
        _mediaPlayer.Playing += OnMediaPlayerPlaying;

        _positionTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher.CurrentDispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _positionTimer.Tick += OnPositionTick;

        _mediaPlayer.Volume = Volume;
        ApplyPlaybackRate();
        RefreshPlaybackTimeDisplay();

        _practiceFlow = new PracticeFlowEngine(
            ApplyPracticePhase,
            OnPracticeFlowAllPhasesCompleted,
            OnPracticePhaseChangedUi);
        BootstrapPersistedState();
        SeedDefaultPracticeProfiles();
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

    private void DetachFirstFramePrimeHandler()
    {
        if (_firstFramePrimeHandler == null)
            return;
        _mediaPlayer.Playing -= _firstFramePrimeHandler;
        _firstFramePrimeHandler = null;
    }

    /// <summary>
    /// LibVLC often shows a black surface until playback has started once. Brief muted play + pause on first <see cref="MediaPlayer.Playing"/> leaves the first frame visible while still "stopped" for the user.
    /// </summary>
    private void PrimeFirstFramePreview()
    {
        DetachFirstFramePrimeHandler();

        EventHandler<EventArgs>? onFirstPlaying = null;
        onFirstPlaying = (_, _) =>
        {
            if (onFirstPlaying != null)
                _mediaPlayer.Playing -= onFirstPlaying;
            _firstFramePrimeHandler = null;
            _ = Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                _mediaPlayer.Pause();
                _mediaPlayer.Volume = Math.Clamp(Volume, 0, 100);
                _mediaPlayer.Time = 0;
                PositionMs = 0;
                RefreshPlaybackTimeDisplay();
            });
        };

        _firstFramePrimeHandler = onFirstPlaying;
        _mediaPlayer.Playing += onFirstPlaying;
        _mediaPlayer.Volume = 0;
        if (!_mediaPlayer.Play())
        {
            DetachFirstFramePrimeHandler();
            _mediaPlayer.Volume = Math.Clamp(Volume, 0, 100);
        }
    }

    /// <summary>
    /// LibVLC may resume from the video surface (not our Play command). Keep the UI timer in sync whenever playback actually starts.
    /// </summary>
    private void OnMediaPlayerPlaying(object? sender, EventArgs e)
    {
        _ = Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            _positionTimer.Start();
            if (!IsProgressDragging && _mediaPlayer.IsPlaying)
                PositionMs = _mediaPlayer.Time;
        });
    }

    private void OnEndReached(object? sender, EventArgs e)
    {
        _ = Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            if (NotifyPracticeMediaEnded())
                return;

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
        // Do not stop _positionTimer: LibVLC can resume from the VideoView without invoking Play(), and OnPositionTick already skips updates while !IsPlaying.
    }

    /// <summary>Keyboard shortcut friendly play/pause; delegates to the same paths as Play/Pause commands.</summary>
    [RelayCommand]
    private void TogglePlayPause()
    {
        if (!IsMediaLoaded)
            return;
        if (_mediaPlayer.IsPlaying)
            Pause();
        else
            Play();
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
            if (IsPracticeActive)
                StopPractice();

            DetachFirstFramePrimeHandler();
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
            TouchRecentMedia(path);

            PrimeFirstFramePreview();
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

    [RelayCommand]
    private void ToggleRightPane()
    {
        IsRightPaneVisible = !IsRightPaneVisible;
    }

    [RelayCommand]
    private void ToggleVideoSubtitleMask() => IsVideoSubtitleMaskOn = !IsVideoSubtitleMaskOn;

    public void Dispose()
    {
        if (IsPracticeActive)
            StopPractice();

        DeleteEmbeddedExtractTempIfSet();
        DetachFirstFramePrimeHandler();
        _positionTimer.Stop();
        _positionTimer.Tick -= OnPositionTick;
        _mediaPlayer.LengthChanged -= OnLengthChanged;
        _mediaPlayer.EndReached -= OnEndReached;
        _mediaPlayer.Playing -= OnMediaPlayerPlaying;
        _mediaPlayer.Stop();
        _mediaPlayer.Media?.Dispose();
        _mediaPlayer.Dispose();
        _libVlc.Dispose();
    }
}
