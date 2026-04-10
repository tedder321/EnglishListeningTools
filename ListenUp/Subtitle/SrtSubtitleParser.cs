using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ListenUp.Domain;

namespace ListenUp.Subtitle;

/// <summary>Parses SubRip (.srt). Tolerates blank lines and minor spacing.</summary>
public sealed partial class SrtSubtitleParser : ISubtitleParser
{
    private static readonly Regex TimeLineRegex = MyRegex();

    public IReadOnlyList<SubtitleCue> Parse(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return [];

        var lines = content.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');

        var cues = new List<SubtitleCue>();
        var i = 0;
        while (i < lines.Length)
        {
            while (i < lines.Length && string.IsNullOrWhiteSpace(lines[i]))
                i++;

            if (i >= lines.Length)
                break;

            _ = int.TryParse(lines[i].Trim(), out _);
            i++;

            if (i >= lines.Length)
                break;

            var timeLine = lines[i].Trim();
            i++;

            var match = TimeLineRegex.Match(timeLine);
            if (!match.Success)
            {
                while (i < lines.Length && !string.IsNullOrWhiteSpace(lines[i]))
                    i++;
                continue;
            }

            var start = ParseSrtTime(match.Groups[1].Value);
            var end = ParseSrtTime(match.Groups[2].Value);

            var textBuilder = new StringBuilder();
            while (i < lines.Length && !string.IsNullOrWhiteSpace(lines[i]))
            {
                if (textBuilder.Length > 0)
                    textBuilder.Append(' ');
                textBuilder.Append(lines[i].Trim());
                i++;
            }

            var text = textBuilder.ToString().Trim();
            if (text.Length > 0 && end > start)
                cues.Add(new SubtitleCue(cues.Count + 1, start, end, text));
        }

        return cues;
    }

    private static long ParseSrtTime(string s)
    {
        s = s.Trim().Replace(',', '.');
        var parts = s.Split(':');
        if (parts.Length != 3)
            return 0;

        if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var h))
            return 0;
        if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var m))
            return 0;

        var secParts = parts[2].Split('.');
        if (!int.TryParse(secParts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var sec))
            return 0;

        var frac = secParts.Length > 1 ? secParts[1] : "0";
        if (frac.Length > 3)
            frac = frac[..3];
        else if (frac.Length < 3)
            frac = frac.PadLeft(3, '0');

        _ = int.TryParse(frac, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ms);

        return (h * 3600L + m * 60L + sec) * 1000L + ms;
    }

    [GeneratedRegex(@"^(\d{2}:\d{2}:\d{2}[,.]\d{3})\s*-->\s*(\d{2}:\d{2}:\d{2}[,.]\d{3})", RegexOptions.CultureInvariant)]
    private static partial Regex MyRegex();
}
