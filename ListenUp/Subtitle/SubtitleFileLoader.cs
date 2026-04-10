using System.IO;
using System.Linq;
using ListenUp.Domain;

namespace ListenUp.Subtitle;

public static class SubtitleFileLoader
{
    public static IReadOnlyList<SubtitleCue> LoadFromFile(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        var text = File.ReadAllText(path);
        return ext switch
        {
            ".srt" => new SrtSubtitleParser().Parse(text),
            ".vtt" => new VttSubtitleParser().Parse(text),
            _ => throw new NotSupportedException($"Subtitle extension '{ext}' is not supported (use .srt or .vtt).")
        };
    }

    public static string BuildPlainText(IReadOnlyList<SubtitleCue> cues) =>
        string.Join(Environment.NewLine, cues.Select(c => c.Text));
}
