using CommunityToolkit.Mvvm.ComponentModel;
using ListenUp.Domain;

namespace ListenUp.ViewModels;

public partial class PracticePhaseEditVm : ObservableObject
{
    [ObservableProperty]
    private string _name = "阶段";

    [ObservableProperty]
    private int _playbackRateIndex = 2;

    public string RateLabel
    {
        get
        {
            var i = Math.Clamp(PlaybackRateIndex, 0, PracticePlaybackRates.Allowed.Length - 1);
            return $"{PracticePlaybackRates.Allowed[i]:0.##}x";
        }
    }

    partial void OnPlaybackRateIndexChanged(int value) => OnPropertyChanged(nameof(RateLabel));

    public PracticePhase ToDomainPhase()
    {
        var n = string.IsNullOrWhiteSpace(Name) ? "" : Name.Trim();
        var idx = Math.Clamp(PlaybackRateIndex, 0, PracticePlaybackRates.Allowed.Length - 1);
        return new PracticePhase(
            n.Length > 0 ? n : "阶段",
            PracticePlaybackRates.Allowed[idx]);
    }
}
