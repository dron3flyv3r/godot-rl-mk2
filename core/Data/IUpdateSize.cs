namespace GodotRL.Data;

/// <summary>
/// Capability of a trainer whose updates have a size: the setting, the floor, the agents it counts and the steps an
/// update actually uses. <c>RunUpdateSize</c> reports it (the Live page's Algorithm rows).
/// </summary>
public interface IUpdateSize
{
    int StepsPerUpdate { get; }
    StepFloorMode FloorMode { get; }
    /// <summary>Steps per agent; 0 for none.</summary>
    int MinStepsPerAgent { get; }
    int Agents { get; }
    int UsedPerUpdate { get; }
}
