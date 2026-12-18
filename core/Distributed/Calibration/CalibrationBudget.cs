using GodotRL.Distributed.Layout;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// What bounds the update size, as the floor cap reads it: Steps per update, the per-agent step floor in steps (0 = none)
/// and whether a larger update is allowed (<c>RLMultiProcess.allow_larger_updates</c>). Part of what a cached layout is
/// valid for, since another budget can allow another layout.
/// </summary>
public readonly record struct CalibrationBudget(int StepsPerUpdate, int FloorPerAgent, bool AllowLargerUpdates)
{
    /// <summary>No bound: any layout is allowed.</summary>
    public static CalibrationBudget Unbounded => new(int.MaxValue, 0, true);

    /// <summary>
    /// Whether <paramref name="layout"/> keeps the update at Steps per update: its agents × the floor fit inside it, or larger
    /// updates are allowed. One process is always allowed, since no layout can make it smaller.
    /// </summary>
    public bool Allows(WorkerLayout layout, int agentsPerCopy)
    {
        if (AllowLargerUpdates || FloorPerAgent <= 0 || layout == new WorkerLayout(1, 1)) return true;
        return (long)layout.Agents(agentsPerCopy) * FloorPerAgent <= StepsPerUpdate;
    }
}
