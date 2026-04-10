using ListenUp.Domain;

namespace ListenUp.Practice;

/// <summary>Practice session: advance phase when the whole media ends.</summary>
public sealed class PracticeFlowEngine
{
    private readonly Action<PracticePhase> _applyPhase;
    private readonly Action _onAllPhasesCompleted;
    private readonly Action<int, int, PracticePhase, string> _onPhaseChanged;

    private PracticeProfile? _profile;
    private int _phaseIndex;

    public PracticeFlowEngine(
        Action<PracticePhase> applyPhase,
        Action onAllPhasesCompleted,
        Action<int, int, PracticePhase, string> onPhaseChanged)
    {
        _applyPhase = applyPhase;
        _onAllPhasesCompleted = onAllPhasesCompleted;
        _onPhaseChanged = onPhaseChanged;
    }

    public bool IsActive { get; private set; }

    public void Start(PracticeProfile profile)
    {
        Stop();
        _profile = profile;
        _phaseIndex = 0;
        IsActive = true;
        var first = profile.Phases[0];
        _applyPhase(first);
        _onPhaseChanged(0, profile.Phases.Count, first, profile.Name);
    }

    public void Stop()
    {
        IsActive = false;
        _profile = null;
        _phaseIndex = 0;
    }

    /// <summary>
    /// Call from media <c>EndReached</c>. Returns <c>true</c> if the event was consumed (practice running).
    /// </summary>
    public bool HandleMediaEnded()
    {
        if (!IsActive || _profile == null)
            return false;

        if (_phaseIndex >= _profile.Phases.Count - 1)
        {
            IsActive = false;
            _profile = null;
            _onAllPhasesCompleted();
            return true;
        }

        _phaseIndex++;
        var phase = _profile.Phases[_phaseIndex];
        _applyPhase(phase);
        _onPhaseChanged(_phaseIndex, _profile.Phases.Count, phase, _profile.Name);
        return true;
    }
}
