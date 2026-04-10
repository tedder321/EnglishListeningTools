using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ListenUp.Domain;
using ListenUp.Practice;

namespace ListenUp.ViewModels;

public partial class MainViewModel
{
    private readonly PracticeFlowEngine _practiceFlow;

    [ObservableProperty]
    private bool _isPracticeActive;

    [ObservableProperty]
    private PracticeProfileEditVm? _selectedPracticeProfile;

    [ObservableProperty]
    private PracticePhaseEditVm? _selectedPracticePhase;

    [ObservableProperty]
    private string _practiceFlowStateText = "未开始";

    [ObservableProperty]
    private string _practiceRunningProfileName = "";

    [ObservableProperty]
    private string _practicePhaseOrdinalText = "";

    [ObservableProperty]
    private string _practiceCurrentPhaseName = "";

    public ObservableCollection<PracticeProfileEditVm> PracticeProfiles { get; } = new();

    partial void OnIsPracticeActiveChanged(bool value)
    {
        StartPracticeCommand.NotifyCanExecuteChanged();
        StopPracticeCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedPracticeProfileChanged(PracticeProfileEditVm? value) =>
        StartPracticeCommand.NotifyCanExecuteChanged();

    partial void OnIsMediaLoadedChanged(bool value) => StartPracticeCommand.NotifyCanExecuteChanged();

    private void SeedDefaultPracticeProfiles()
    {
        PracticeProfiles.Clear();
        var profile = new PracticeProfileEditVm(Guid.NewGuid(), "精听流");
        profile.Phases.Add(
            new PracticePhaseEditVm
            {
                Name = "盲听",
                PlaybackRateIndex = 2,
            });
        profile.Phases.Add(
            new PracticePhaseEditVm
            {
                Name = "核对",
                PlaybackRateIndex = 1,
            });
        PracticeProfiles.Add(profile);
        SelectedPracticeProfile = profile;
        SelectedPracticePhase = profile.Phases[0];
    }

    private void ApplyPracticePhase(PracticePhase phase)
    {
        PlaybackRateIndex = PracticePlaybackRates.IndexOfRateOrClosest(phase.PlaybackRate);
        ApplyPlaybackRate();
        _mediaPlayer.Stop();
        SeekToMs(0);
        _mediaPlayer.Play();
        _positionTimer.Start();
    }

    private void OnPracticeFlowAllPhasesCompleted()
    {
        IsPracticeActive = false;
        _mediaPlayer.Pause();
        _positionTimer.Stop();
        PracticeFlowStateText = "已结束（全部阶段完成）";
        PracticePhaseOrdinalText = "";
        PracticeCurrentPhaseName = "";
    }

    private void OnPracticePhaseChangedUi(int zeroBasedIndex, int totalPhases, PracticePhase phase, string profileName)
    {
        PracticeRunningProfileName = profileName;
        PracticePhaseOrdinalText = $"阶段 {zeroBasedIndex + 1} / {totalPhases}";
        PracticeCurrentPhaseName = phase.Name;
        PracticeFlowStateText = "练习进行中";
    }

    private bool CanStartPractice() =>
        IsMediaLoaded && SelectedPracticeProfile != null && !IsPracticeActive;

    private bool CanStopPractice() => IsPracticeActive;

    [RelayCommand(CanExecute = nameof(CanStartPractice))]
    private void StartPractice()
    {
        if (SelectedPracticeProfile == null)
            return;

        if (!SelectedPracticeProfile.TryBuild(out var profile, out var err))
        {
            MessageBox.Show(err ?? "配置无效。", "ListenUp", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        IsPracticeActive = true;
        PracticeFlowStateText = "练习进行中";
        _practiceFlow.Start(profile!);
    }

    [RelayCommand(CanExecute = nameof(CanStopPractice))]
    private void StopPractice()
    {
        _practiceFlow.Stop();
        IsPracticeActive = false;
        _mediaPlayer.Pause();
        _positionTimer.Stop();
        PracticeFlowStateText = "未开始";
        PracticeRunningProfileName = "";
        PracticePhaseOrdinalText = "";
        PracticeCurrentPhaseName = "";
    }

    public bool NotifyPracticeMediaEnded()
    {
        if (!_practiceFlow.HandleMediaEnded())
            return false;

        if (!_practiceFlow.IsActive)
        {
            IsPracticeActive = false;
            _positionTimer.Stop();
            PositionMs = DurationMs > 0 ? DurationMs : 0;
        }

        return true;
    }

    [RelayCommand]
    private void AddPracticePhase()
    {
        if (SelectedPracticeProfile == null)
            return;

        var phase = new PracticePhaseEditVm
        {
            Name = $"阶段 {SelectedPracticeProfile.Phases.Count + 1}",
            PlaybackRateIndex = 2,
        };
        SelectedPracticeProfile.Phases.Add(phase);
        SelectedPracticePhase = phase;
    }

    [RelayCommand]
    private void RemovePracticePhase()
    {
        if (SelectedPracticeProfile == null || SelectedPracticePhase == null)
            return;

        if (SelectedPracticeProfile.Phases.Count <= 1)
        {
            MessageBox.Show("至少保留一个阶段。", "ListenUp", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var idx = SelectedPracticeProfile.Phases.IndexOf(SelectedPracticePhase);
        SelectedPracticeProfile.Phases.Remove(SelectedPracticePhase);
        SelectedPracticePhase = SelectedPracticeProfile.Phases[Math.Max(0, idx - 1)];
    }
}
