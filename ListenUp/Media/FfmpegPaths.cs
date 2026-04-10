using System.Diagnostics.CodeAnalysis;
using System.IO;

namespace ListenUp.Media;
/// <summary>
/// Portable FFmpeg layout: <c>{AppBase}/ffmpeg/ffmpeg.exe</c> and <c>ffprobe.exe</c> (see <c>ffmpeg/README.txt</c>).
/// </summary>
public static class FfmpegPaths
{
    public static string BundledFfmpegDirectory => Path.Combine(AppContext.BaseDirectory, "ffmpeg");

    public static bool TryGetExecutables([NotNullWhen(true)] out string? ffmpeg, [NotNullWhen(true)] out string? ffprobe)
    {
        var dir = BundledFfmpegDirectory;
        ffmpeg = Path.Combine(dir, "ffmpeg.exe");
        ffprobe = Path.Combine(dir, "ffprobe.exe");
        if (File.Exists(ffmpeg) && File.Exists(ffprobe))
            return true;

        ffmpeg = null;
        ffprobe = null;
        return false;
    }
}
