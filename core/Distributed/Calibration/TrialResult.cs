using GodotRL.Distributed.Layout;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// What one trial gave the search: the layout, its total speed over all workers, the agents of one game copy, the copy
/// trace of its traced worker (<see cref="IsolationJudge.TracedWorker"/>), the isolation verdict the
/// <see cref="IsolationJudge"/> gave it, or why it failed.
/// </summary>
public readonly record struct TrialResult(WorkerLayout Layout, float StepsPerSecond, int AgentsPerCopy, CopyTrace? Trace, string? Failure)
{
    public IsolationVerdict Isolation { get; init; } = IsolationVerdict.Unchecked;

    public bool Failed => Failure is not null;
    public bool IsolationLeak => Isolation.Leaks;

    public static TrialResult Failing(WorkerLayout layout, string failure) => new(layout, 0f, 0, null, failure);
}
