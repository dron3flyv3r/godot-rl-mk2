using System;

namespace GodotRL.Data;

/// <summary>
/// The per-agent step floor setting of an on-policy update. With many agents each agent's piece of a rollout gets short,
/// so an update uses at least every active agent × the floor steps (<see cref="UpdateSize"/>), never fewer than
/// <c>StepsPerUpdate</c>.
/// </summary>
public readonly record struct StepFloor
{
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
