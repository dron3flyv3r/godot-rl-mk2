using GodotRL.Training;

namespace GodotRL.Distributed;

/// <summary>What of a module with a given placement runs in a process: the one place the placement rule is written.</summary>
public static class ModulePlacements
{
    /// <summary>
    /// In a process whose route has <paramref name="role"/> and <paramref name="scene"/>:
    /// <list type="bullet">
    /// <item><see cref="ModulePlacement.Training"/> runs in full where training happens (one process, a learner) and is
    /// absent elsewhere.</item>
    /// <item><see cref="ModulePlacement.Scene"/> runs in full where steps are collected (one process, workers, calibration
    /// trials); on a learner whose scene previews it runs only its scene side, so the preview plays as the workers do
    /// while the learner's sessions train without it; on a learner whose scene idles it is absent.</item>
    /// <item><see cref="ModulePlacement.Everywhere"/> runs in full in every process.</item>
    /// </list>
    /// So one process runs every placement in full.
    /// </summary>
    public static ModulePresence PresenceIn(this ModulePlacement placement, ProcessRole role, SceneDrive scene) => placement switch
    {
        ModulePlacement.Training => role.Trains() ? ModulePresence.Full : ModulePresence.Absent,
        ModulePlacement.Scene => scene switch
        {
            SceneDrive.Collect => ModulePresence.Full,
            SceneDrive.Preview => ModulePresence.SceneSide,
            _ => ModulePresence.Absent,
        },
        _ => ModulePresence.Full,
    };

    /// <summary><see cref="PresenceIn(ModulePlacement, ProcessRole, SceneDrive)"/> in the process <paramref name="route"/> runs.</summary>
    public static ModulePresence PresenceIn(this ModulePlacement placement, IUpdateRoute route)
    {
        System.ArgumentNullException.ThrowIfNull(route);
        return placement.PresenceIn(route.Role, route.Scene);
    }
}
