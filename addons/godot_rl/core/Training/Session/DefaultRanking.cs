namespace GodotRL.Training.Session;

/// <summary>Reward, else stage then reward when there are stages.</summary>
public sealed class DefaultRanking(bool byStage) : IProgressRanking
{
    public bool ByStage { get; } = byStage;
    public bool IsBetter(in ProgressReading candidate, in ProgressReading best) =>
        ByStage && candidate.Stage.Index != best.Stage.Index
            ? candidate.Stage.Index > best.Stage.Index
            : candidate.Reward > best.Reward;
}
