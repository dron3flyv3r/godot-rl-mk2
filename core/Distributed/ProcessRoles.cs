namespace GodotRL.Distributed;

/// <summary>What a process's role says about what it does: the one place each such rule is written.</summary>
public static class ProcessRoles
{
    /// <summary>
    /// A process that only runs the scene for a learner, which started it: a worker or a calibration trial. It never
    /// updates (its sessions' update runner is a <see cref="Training.RemoteUpdateRunner"/>), writes no run, runs no
    /// <see cref="ModulePlacement.Training"/> module, counts the agents its scene claimed, and stops when its learner says so.
    /// </summary>
    public static bool JoinsLearner(this ProcessRole role) => role is ProcessRole.Worker or ProcessRole.Calibrate;

    /// <summary>
    /// A process where training happens: one process or a learner (every role that does not join a learner). It runs the
    /// <see cref="ModulePlacement.Training"/> modules and decides what synced values say.
    /// </summary>
    public static bool Trains(this ProcessRole role) => !role.JoinsLearner();
}
