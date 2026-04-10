using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ListenUp.Domain;

namespace ListenUp.Subtitle;

public static partial class SubtitleFileLoader
{
    private static readonly Regex EnglishWordRegex = MyWordRegex();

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

    /// <summary>
    /// English words: <see cref="EnglishWordRegex"/> (<c>don't</c> is one word).
    /// Gaps (spaces, punctuation, CJK) are non-clickable segments.
    /// </summary>
    public static IReadOnlyList<(string Text, bool IsWord)> TokenizeForWordPick(string plain)
    {
        if (string.IsNullOrEmpty(plain))
            return [];

        var list = new List<(string, bool)>();
        var last = 0;
        foreach (Match m in EnglishWordRegex.Matches(plain))
        {
            if (m.Index > last)
                list.Add((plain[last..m.Index], false));
            list.Add((m.Value, true));
            last = m.Index + m.Length;
        }

        if (last < plain.Length)
            list.Add((plain[last..], false));

        return list;
    }

    [GeneratedRegex(@"[A-Za-z]+(?:'[A-Za-z]+)?", RegexOptions.CultureInvariant)]
    private static partial Regex MyWordRegex();
}
