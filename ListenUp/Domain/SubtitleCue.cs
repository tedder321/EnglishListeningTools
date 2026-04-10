namespace ListenUp.Domain;

/// <summary>One subtitle line with millisecond timing (SRT / WebVTT).</summary>
public sealed record SubtitleCue(int Index, long StartMs, long EndMs, string Text);
