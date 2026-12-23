namespace GodotRL.Training.Session;

/// <summary>The rating in a rated run, else the reward; with stages, the later stage first.</summary>
public sealed class DefaultRanking(bool byStage) : IProgressRanking
{
    public bool ByStage { get; } = byStage;
    public bool IsBetter(in ProgressReading candidate, in ProgressReading best) =>
        ByStage && candidate.Stage.Index != best.Stage.Index
            ? candidate.Stage.Index > best.Stage.Index
            : candidate.Rating is { } rating && best.Rating is { } bestRating ? rating > bestRating : candidate.Reward > best.Reward;
}
