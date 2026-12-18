namespace GodotRL.Distributed;

/// <summary>Whether a placement runs in a process of a given role.</summary>
public static class ModulePlacements
{
    /// <summary>
    /// A learner runs every placement (it trains, and its scene is the preview); a worker or calibration trial runs
    /// <see cref="ModulePlacement.Scene"/> and <see cref="ModulePlacement.Everywhere"/>; one process runs all.
    /// </summary>
    public static bool RunsIn(this ModulePlacement placement, ProcessRole role) => role switch
    {
        ProcessRole.Worker or ProcessRole.Calibrate => placement != ModulePlacement.Training,
        _ => true,
    };
}
