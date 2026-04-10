namespace ListenUp.Domain;

public sealed record PracticeProfile(Guid Id, string Name, IReadOnlyList<PracticePhase> Phases);
