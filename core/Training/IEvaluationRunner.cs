namespace GodotRL.Training;

/// <summary>Plays evaluation episodes with a frozen policy. Seam: the core session never needs one.</summary>
public interface IEvaluationRunner
{
    void Start(State.PolicySnapshot snapshot, int episodes);
    void Cancel();
}
