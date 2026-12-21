using System.Collections.Generic;
using GodotRL.Data;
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
    /// The budget of several behaviors: a layout is allowed only when every one of them allows it. That is the budget whose
    /// Steps per update holds the fewest agents at its floor (a behavior without a floor bounds nothing); none bounds:
    /// <see cref="Unbounded"/>. The calibration counts every agent of a copy against each behavior, which can only keep a
    /// behavior's update inside its budget.
    /// </summary>
    public static CalibrationBudget Strictest(IEnumerable<CalibrationBudget> budgets)
    {
        var strictest = Unbounded;
        foreach (var budget in budgets)
            if (budget.Bounds && (!strictest.Bounds || budget.AgentsAtMost < strictest.AgentsAtMost)) strictest = budget;
        return strictest;
    }

    /// <summary>
    /// Whether <paramref name="layout"/> keeps the update at Steps per update: its agents at the floor fit inside it
    /// (<see cref="StepFloor.UpdateSize"/>), or larger updates are allowed. One process is always allowed, since no layout can
    /// make it smaller.
    /// </summary>
    public bool Allows(WorkerLayout layout, int agentsPerCopy)
    {
        if (!Bounds || layout == new WorkerLayout(1, 1)) return true;
        return StepFloor.UpdateSize(StepsPerUpdate, layout.Agents(agentsPerCopy), FloorPerAgent) <= StepsPerUpdate;
    }

    bool Bounds => !AllowLargerUpdates && FloorPerAgent > 0;

    /// <summary>The most agents that fit at the floor.</summary>
    long AgentsAtMost => StepsPerUpdate / FloorPerAgent;
}
