using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ListenUp.Domain;

namespace ListenUp.Subtitle;

/// <summary>Minimal WebVTT parser (cues with -->, ignores STYLE/REGION notes).</summary>
public sealed partial class VttSubtitleParser : ISubtitleParser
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
            var line = lines[i].Trim();
            if (string.IsNullOrEmpty(line)
                || line.StartsWith("WEBVTT", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("NOTE", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("STYLE", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("REGION", StringComparison.OrdinalIgnoreCase))
            {
                i++;
                continue;
            }

            var match = TimeLineRegex.Match(line);
            if (!match.Success)
            {
                i++;
                continue;
            }

            var start = ParseVttTime(match.Groups[1].Value);
            var end = ParseVttTime(match.Groups[2].Value);
            i++;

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

            while (i < lines.Length && string.IsNullOrWhiteSpace(lines[i]))
                i++;
        }

        return cues;
    }

    /// <summary>Parses 00:00:01.000 or 00:01.000 (mm:ss.mmm).</summary>
    private static long ParseVttTime(string s)
    {
        s = s.Trim();
        var parts = s.Split(':');
        int h, m;

        if (parts.Length == 3)
        {
            _ = int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out h);
            _ = int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out m);
            return ParseSecMs(parts[2], h, m);
        }

        if (parts.Length == 2)
        {
            h = 0;
            _ = int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out m);
            return ParseSecMs(parts[1], h, m);
        }

        return 0;
    }

    private static long ParseSecMs(string secMsPart, int h, int m)
    {
        var sp = secMsPart.Split('.');
        _ = int.TryParse(sp[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var sec);
        var frac = sp.Length > 1 ? sp[1] : "0";
        if (frac.Length > 3)
            frac = frac[..3];
        else if (frac.Length < 3)
            frac = frac.PadLeft(3, '0');
        _ = int.TryParse(frac, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ms);
        return (h * 3600L + m * 60L + sec) * 1000L + ms;
    }

    // Optional cue settings after end time (e.g. align:start)
    [GeneratedRegex(@"^((?:\d{2}:)?\d{2}:\d{2}\.\d{1,3})\s*-->\s*((?:\d{2}:)?\d{2}:\d{2}\.\d{1,3})(?:\s+.*)?$", RegexOptions.CultureInvariant)]
    private static partial Regex MyRegex();
}
