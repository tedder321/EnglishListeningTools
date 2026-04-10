using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ListenUp.Domain;

namespace ListenUp.ViewModels;

public partial class PracticeProfileEditVm : ObservableObject
{
    public Guid Id { get; }

    [ObservableProperty]
    private string _name;

    public ObservableCollection<PracticePhaseEditVm> Phases { get; } = new();

    public PracticeProfileEditVm(Guid id, string name)
    {
        Id = id;
        _name = name;
    }

    public bool TryBuild(out PracticeProfile? profile, out string? error)
    {
        var list = Phases.Select(p => p.ToDomainPhase()).ToList();
        return PracticeProfileValidation.TryBuild(Id, Name, list, out profile, out error);
    }
}
