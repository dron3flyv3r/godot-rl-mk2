namespace GodotRL.Training;

/// <summary>
/// Plays evaluation episodes with a frozen policy and hands each result to its session
/// (<see cref="TrainingSession.OnEvaluated"/>). Seam: the core session never needs one. The session starts one at its
/// cadence (<see cref="SessionOptions.EvaluateEvery"/>), polls it at each of its own polls, and cancels it when it ends.
/// </summary>
public interface IEvaluationRunner
{
    void Start(State.PolicySnapshot snapshot, int episodes);
    void Cancel();
    /// <summary>At each of the session's polls (main thread): a runner that waits on other processes completes here.</summary>
    void Poll() { }
}
