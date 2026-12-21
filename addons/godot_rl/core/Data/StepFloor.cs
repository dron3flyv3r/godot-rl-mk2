using System;
using GodotRL.Diagnostics;

namespace GodotRL.Data;

/// <summary>
/// The per-agent step floor setting of an on-policy update. With many agents each agent's piece of a rollout gets short,
/// so an update uses at least every active agent × the floor steps (<see cref="UpdateSize"/>), never fewer than
/// <c>StepsPerUpdate</c>.
/// </summary>
public readonly record struct StepFloor
{
    public static readonly DiagnosticCode RaisesUpdate = new("training.floor_raises_update", Severity.Info,
        "The step floor makes each update bigger than Steps per update: every agent gives an update at least the floor's steps.",
        "Nothing to fix if the larger update is fine. To keep your own number, raise Steps per update, train with fewer agents or copies, or set the algorithm's Step Floor to Off or Fixed.");

    StepFloor(StepFloorMode mode, int steps)
    {
        Mode = mode;
        Steps = steps;
    }

    public static StepFloor Auto => new(StepFloorMode.Auto, 0);
    public static StepFloor Off => new(StepFloorMode.Off, 0);

    public static StepFloor Fixed(int steps)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(steps, 1);
        return new StepFloor(StepFloorMode.Fixed, steps);
    }

    /// <summary>The floor of a mode and a count (the Inspector's pair): the count is read for <see cref="StepFloorMode.Fixed"/> only.</summary>
    public static StepFloor Of(StepFloorMode mode, int fixedSteps) => mode switch
    {
        StepFloorMode.Fixed => Fixed(fixedSteps),
        StepFloorMode.Off => Off,
        _ => Auto,
    };

    public StepFloorMode Mode { get; }
    /// <summary>The count of a <see cref="StepFloorMode.Fixed"/> floor; 0 otherwise.</summary>
    public int Steps { get; }

    /// <summary>The floor in steps per agent: the algorithm's for Auto (0 without the capability), 0 for Off.</summary>
    public int Resolve(IStepFloor? algorithm) => Mode switch
    {
        StepFloorMode.Fixed => Steps,
        StepFloorMode.Auto => algorithm?.MinStepsPerAgent ?? 0,
        _ => 0,
    };

    /// <summary>The steps one update uses: the larger of <paramref name="stepsPerUpdate"/> and agents × floor.</summary>
    public static int UpdateSize(int stepsPerUpdate, int agents, int floor) =>
        Math.Max(stepsPerUpdate, checked(Math.Max(0, agents) * Math.Max(0, floor)));
}
