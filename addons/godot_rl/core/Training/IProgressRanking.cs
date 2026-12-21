namespace GodotRL.Training;

/// <summary>Single-answer contract: which of two readings is better (best model, curriculum stage-then-reward).</summary>
[Exclusive("rank models", ExclusiveScope.Behavior)]
public interface IProgressRanking
{
    bool IsBetter(in ProgressReading candidate, in ProgressReading best);
}
