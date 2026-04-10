using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ListenUp.Domain;
using ListenUp.Subtitle;
using Microsoft.Win32;

namespace ListenUp.ViewModels;

public partial class MainViewModel
{
    private IReadOnlyList<SubtitleCue> _subtitleCues = [];

    /// <summary>Temp <c>.srt</c> from <see cref="EmbeddedSubtitleExtractor"/>; deleted when cleared or replaced.</summary>
    private string? _ffmpegExtractedSubtitleTempPath;

    [ObservableProperty]
    private string _subtitleStatusText = "No subtitle loaded.";

    [ObservableProperty]
    private bool _isSubtitleTextVisible = true;

    [ObservableProperty]
    private string? _pendingWord;

    [ObservableProperty]
    private bool _isWordFlyoutOpen;

    public ObservableCollection<SubtitleTokenDisplay> SubtitleTokens { get; } = [];

    public ObservableCollection<VocabularyEntryVm> VocabularyItems { get; } = [];

    public bool HasSubtitleLoaded => _subtitleCues.Count > 0;

    partial void OnIsWordFlyoutOpenChanged(bool value)
    {
        if (!value)
            PendingWord = null;
    }

    public void TryAutoLoadSubtitle(string videoPath)
    {
        var dir = Path.GetDirectoryName(videoPath);
        var name = Path.GetFileNameWithoutExtension(videoPath);
        if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(name))
            return;

        foreach (var ext in new[] { ".srt", ".vtt" })
        {
            var p = Path.Combine(dir, name + ext);
            if (File.Exists(p))
            {
                try
                {
                    LoadSubtitleFromPath(p, quiet: true);
                }
                catch
                {
                    SubtitleStatusText = $"Found {ext} but failed to parse.";
                }

                return;
            }
        }

        if (EmbeddedSubtitleExtractor.TryExtractFirstTextSubtitle(videoPath, out var tempSrt, out _))
        {
            try
            {
                LoadSubtitleFromPath(tempSrt, quiet: true);
                SubtitleStatusText = $"Embedded (FFmpeg) — {_subtitleCues.Count} cue(s)";
            }
            catch
            {
                TryDeleteFile(tempSrt);
                ClearSubtitles(showStatus: false);
                SubtitleStatusText = "Embedded subtitle found but failed to parse.";
            }

            return;
        }

        ClearSubtitles(showStatus: false);
        SubtitleStatusText = "No matching .srt / .vtt next to video.";
    }

    [RelayCommand]
    private void ExtractEmbeddedSubtitle()
    {
        if (string.IsNullOrWhiteSpace(_currentMediaPath) || !File.Exists(_currentMediaPath))
        {
            MessageBox.Show("Open a video file first.", "ListenUp", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!EmbeddedSubtitleExtractor.TryExtractFirstTextSubtitle(_currentMediaPath, out var tempSrt, out var err))
        {
            MessageBox.Show(
                err ?? "Could not extract embedded subtitle.",
                "ListenUp",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        try
        {
            LoadSubtitleFromPath(tempSrt, quiet: false);
            SubtitleStatusText = $"Embedded (FFmpeg) — {_subtitleCues.Count} cue(s)";
        }
        catch (Exception ex)
        {
            TryDeleteFile(tempSrt);
            MessageBox.Show(
                $"Could not load extracted subtitle:{Environment.NewLine}{ex.Message}",
                "ListenUp",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    [RelayCommand]
    private void OpenSubtitle()
    {
        var dlg = new OpenFileDialog
        {
            Filter = "Subtitles|*.srt;*.vtt|SubRip|*.srt|WebVTT|*.vtt|All files|*.*"
        };

        if (dlg.ShowDialog() == true)
        {
            try
            {
                LoadSubtitleFromPath(dlg.FileName, quiet: false);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Could not load subtitle:{Environment.NewLine}{ex.Message}",
                    "ListenUp",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
    }

    [RelayCommand]
    private void ExportSubtitleText()
    {
        if (_subtitleCues.Count == 0)
        {
            MessageBox.Show("No subtitle loaded.", "ListenUp", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dlg = new SaveFileDialog
        {
            Filter = "Text file|*.txt|All files|*.*",
            DefaultExt = ".txt",
            FileName = "subtitles.txt"
        };

        if (dlg.ShowDialog() != true)
            return;

        var plain = SubtitleFileLoader.BuildPlainText(_subtitleCues);
        File.WriteAllText(dlg.FileName, plain, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    [RelayCommand]
    private void ExportVocabulary()
    {
        if (VocabularyItems.Count == 0)
        {
            MessageBox.Show("Vocabulary is empty.", "ListenUp", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dlg = new SaveFileDialog
        {
            Filter = "Text file|*.txt|All files|*.*",
            DefaultExt = ".txt",
            FileName = "vocabulary.txt"
        };

        if (dlg.ShowDialog() != true)
            return;

        var lines = VocabularyItems.Select(v => v.Word).Distinct(StringComparer.OrdinalIgnoreCase);
        File.WriteAllLines(dlg.FileName, lines, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    public void OpenWordFlyout(string word)
    {
        PendingWord = word;
        IsWordFlyoutOpen = true;
    }

    [RelayCommand]
    private void ConfirmAddPendingWord()
    {
        if (string.IsNullOrWhiteSpace(PendingWord))
        {
            IsWordFlyoutOpen = false;
            return;
        }

        var w = PendingWord.Trim();
        if (VocabularyItems.Any(v => string.Equals(v.Word, w, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show($"'{w}' is already in the list.", "ListenUp", MessageBoxButton.OK, MessageBoxImage.Information);
            IsWordFlyoutOpen = false;
            return;
        }

        VocabularyItems.Insert(0, new VocabularyEntryVm(w, DateTime.Now));
        IsWordFlyoutOpen = false;
    }

    [RelayCommand]
    private void CancelPendingWord()
    {
        IsWordFlyoutOpen = false;
    }

    private void LoadSubtitleFromPath(string path, bool quiet)
    {
        if (!string.Equals(path, _ffmpegExtractedSubtitleTempPath, StringComparison.OrdinalIgnoreCase))
            DeleteEmbeddedExtractTempIfSet();

        _subtitleCues = SubtitleFileLoader.LoadFromFile(path);
        var plain = SubtitleFileLoader.BuildPlainText(_subtitleCues);
        RebuildSubtitleTokens(plain);
        SubtitleStatusText = $"{Path.GetFileName(path)} — {_subtitleCues.Count} cue(s)";
        OnPropertyChanged(nameof(HasSubtitleLoaded));

        if (!quiet && _subtitleCues.Count == 0)
            MessageBox.Show("No cues were parsed from this file.", "ListenUp", MessageBoxButton.OK, MessageBoxImage.Warning);

        _ffmpegExtractedSubtitleTempPath = IsListenUpEmbedTempFile(path) ? path : null;
    }

    private void ClearSubtitles(bool showStatus)
    {
        DeleteEmbeddedExtractTempIfSet();
        _subtitleCues = [];
        SubtitleTokens.Clear();
        if (showStatus)
            SubtitleStatusText = "No subtitle loaded.";
        OnPropertyChanged(nameof(HasSubtitleLoaded));
    }

    private void RebuildSubtitleTokens(string plain)
    {
        SubtitleTokens.Clear();
        foreach (var (text, isWord) in SubtitleFileLoader.TokenizeForWordPick(plain))
        {
            if (text.Length == 0)
                continue;
            SubtitleTokens.Add(new SubtitleTokenDisplay(text, isWord));
        }
    }

    private static bool IsListenUpEmbedTempFile(string path)
    {
        var dir = Path.GetDirectoryName(path);
        var file = Path.GetFileName(path);
        if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(file))
            return false;

        var tempRoot = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var fullDir = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return string.Equals(fullDir, tempRoot, StringComparison.OrdinalIgnoreCase)
            && file.StartsWith("listenup_embed_", StringComparison.OrdinalIgnoreCase)
            && file.EndsWith(".srt", StringComparison.OrdinalIgnoreCase);
    }

    private void DeleteEmbeddedExtractTempIfSet()
    {
        TryDeleteFile(_ffmpegExtractedSubtitleTempPath);
        _ffmpegExtractedSubtitleTempPath = null;
    }

    private static void TryDeleteFile(string? path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // ignore
        }
    }
}
