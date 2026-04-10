namespace ListenUp.ViewModels;

public sealed class RecentMediaItemVm(string fullPath, string displayLabel)
{
    public string FullPath { get; } = fullPath;
    public string DisplayLabel { get; } = displayLabel;
}
