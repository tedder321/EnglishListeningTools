using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using ListenUp.Media;

namespace ListenUp.Subtitle;

/// <summary>
/// Uses bundled <c>ffprobe</c> / <c>ffmpeg</c> to extract the first <b>text</b> embedded subtitle stream to a temporary <c>.srt</c> file.
/// Image-based tracks (PGS, VOBSUB, …) are skipped.
/// </summary>
public static class EmbeddedSubtitleExtractor
{
    private static readonly HashSet<string> TextSubtitleCodecs = new(StringComparer.OrdinalIgnoreCase)
    {
        "subrip",
        "ass",
        "ssa",
        "mov_text",
        "webvtt",
        "srt",
        "subviewer",
        "microdvd",
        "text",
        "jacosub",
        "sami",
        "stl",
        "subviewer1",
        "vplayer",
        "realtext",
    };

    public static bool TryExtractFirstTextSubtitle(
        string videoPath,
        [NotNullWhen(true)] out string? tempSrtPath,
        [NotNullWhen(false)] out string? errorMessage)
    {
        tempSrtPath = null;
        errorMessage = null;

        if (string.IsNullOrWhiteSpace(videoPath) || !File.Exists(videoPath))
        {
            errorMessage = "Video file not found.";
            return false;
        }

        if (!FfmpegPaths.TryGetExecutables(out var ffmpeg, out var ffprobe))
        {
            errorMessage =
                "Portable FFmpeg not found. Place ffmpeg.exe and ffprobe.exe in the application ffmpeg folder (see ffmpeg/README.txt).";
            return false;
        }

        if (!TryListSubtitleCodecNames(ffprobe, videoPath, out var codecs, out var probeErr))
        {
            errorMessage = probeErr ?? "ffprobe failed.";
            return false;
        }

        var pickedOrdinal = -1;
        for (var i = 0; i < codecs.Count; i++)
        {
            if (IsTextCodec(codecs[i]))
            {
                pickedOrdinal = i;
                break;
            }
        }

        if (pickedOrdinal < 0)
        {
            errorMessage =
                "No text-based embedded subtitle track found (image subtitles such as PGS are not supported).";
            return false;
        }

        tempSrtPath = Path.Combine(Path.GetTempPath(), $"listenup_embed_{Guid.NewGuid():N}.srt");
        try
        {
            var videoArg = QuotePath(videoPath);
            var outArg = QuotePath(tempSrtPath);
            var args = $"-y -hide_banner -loglevel error -i {videoArg} -map 0:s:{pickedOrdinal} -c:s srt {outArg}";
            var (exit, stderr) = RunProcess(ffmpeg, args, TimeSpan.FromMinutes(5));
            if (exit != 0)
            {
                TryDelete(tempSrtPath);
                tempSrtPath = null;
                errorMessage = string.IsNullOrWhiteSpace(stderr)
                    ? $"ffmpeg exited with code {exit}."
                    : stderr.Trim();
                return false;
            }

            if (!File.Exists(tempSrtPath) || new FileInfo(tempSrtPath).Length == 0)
            {
                TryDelete(tempSrtPath);
                tempSrtPath = null;
                errorMessage = "ffmpeg produced an empty subtitle file.";
                return false;
            }

            errorMessage = null;
            return true;
        }
        catch (Exception ex)
        {
            TryDelete(tempSrtPath);
            tempSrtPath = null;
            errorMessage = ex.Message;
            return false;
        }
    }

    private static bool TryListSubtitleCodecNames(
        string ffprobe,
        string videoPath,
        out List<string> codecs,
        out string? error)
    {
        codecs = [];
        error = null;
        var args =
            $"-v error -select_streams s -show_entries stream=codec_name -of json {QuotePath(videoPath)}";
        var (exit, stdout, stderr) = RunProcessWithOutput(ffprobe, args, TimeSpan.FromSeconds(60));
        if (exit != 0)
        {
            error = string.IsNullOrWhiteSpace(stderr) ? $"ffprobe exited with {exit}." : stderr.Trim();
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(stdout);
            if (!doc.RootElement.TryGetProperty("streams", out var arr) || arr.ValueKind != JsonValueKind.Array)
            {
                error = "ffprobe returned no streams.";
                return false;
            }

            foreach (var el in arr.EnumerateArray())
            {
                var codec = el.TryGetProperty("codec_name", out var c) ? c.GetString() ?? "" : "";
                codecs.Add(codec);
            }

            return true;
        }
        catch (Exception ex)
        {
            error = $"Failed to parse ffprobe JSON: {ex.Message}";
            return false;
        }
    }

    private static bool IsTextCodec(string? codec) =>
        !string.IsNullOrEmpty(codec) && TextSubtitleCodecs.Contains(codec);

    private static (int ExitCode, string StdErr) RunProcess(string exe, string arguments, TimeSpan timeout)
    {
        using var p = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            },
        };

        p.Start();
        var outTask = Task.Run(() => p.StandardOutput.ReadToEnd());
        var errTask = Task.Run(() => p.StandardError.ReadToEnd());
        if (!p.WaitForExit((int)timeout.TotalMilliseconds))
        {
            TryKill(p);
            _ = outTask.ContinueWith(_ => { }, TaskScheduler.Default);
            _ = errTask.ContinueWith(_ => { }, TaskScheduler.Default);
            return (-1, "Process timed out.");
        }

        Task.WaitAll(outTask, errTask);
        return (p.ExitCode, errTask.Result);
    }

    private static (int ExitCode, string StdOut, string StdErr) RunProcessWithOutput(
        string exe,
        string arguments,
        TimeSpan timeout)
    {
        using var p = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            },
        };

        p.Start();
        var outTask = Task.Run(() => p.StandardOutput.ReadToEnd());
        var errTask = Task.Run(() => p.StandardError.ReadToEnd());
        if (!p.WaitForExit((int)timeout.TotalMilliseconds))
        {
            TryKill(p);
            return (-1, "", "ffprobe timed out.");
        }

        Task.WaitAll(outTask, errTask);
        return (p.ExitCode, outTask.Result, errTask.Result);
    }

    private static void TryKill(Process p)
    {
        try
        {
            p.Kill(true);
        }
        catch
        {
            // ignore
        }
    }

    private static string QuotePath(string path)
    {
        if (string.IsNullOrEmpty(path))
            return "\"\"";
        return $"\"{path.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    private static void TryDelete(string? path)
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
