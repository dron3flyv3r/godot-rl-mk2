using GodotRL.Distributed.Layout;

namespace GodotRL.Distributed.Calibration;

/// <summary>What one trial gave the search: the layout, its total speed over all workers, the agents of one game copy, whether copies leak, or why it failed.</summary>
public readonly record struct TrialResult(WorkerLayout Layout, float StepsPerSecond, int AgentsPerCopy, bool IsolationLeak, string? Failure)
{
    public bool Failed => Failure is not null;

    public static TrialResult Failing(WorkerLayout layout, string failure) => new(layout, 0f, 0, false, failure);
}
