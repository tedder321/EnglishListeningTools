using ListenUp.Domain;

namespace ListenUp.Subtitle;

public interface ISubtitleParser
{
    IReadOnlyList<SubtitleCue> Parse(string content);
}
