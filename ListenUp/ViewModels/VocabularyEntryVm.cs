namespace ListenUp.ViewModels;

public sealed class VocabularyEntryVm(string word, DateTime addedAt)
{
    public string Word { get; } = word;
    public DateTime AddedAt { get; } = addedAt;

    public string DisplayLine => $"{Word}  —  {AddedAt:yyyy-MM-dd HH:mm}";
}
