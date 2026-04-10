namespace ListenUp.ViewModels;

/// <summary>One segment in the subtitle wrap panel (word vs punctuation/space).</summary>
public sealed class SubtitleTokenDisplay(string text, bool isWord)
{
    public string Text { get; } = text;
    public bool IsWord { get; } = isWord;
}
