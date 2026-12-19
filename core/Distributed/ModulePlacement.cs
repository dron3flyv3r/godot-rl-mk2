namespace GodotRL.Distributed;

/// <summary>
/// Where an Academy module runs (<see cref="ModulePlacements.PresenceIn(ModulePlacement, ProcessRole, Training.SceneDrive)"/>).
/// <see cref="Training"/>: where the policy trains (one process, the learner). <see cref="Scene"/>: where steps are
/// collected (one process, workers), and the scene side only on a learner that previews. <see cref="Everywhere"/>: in
/// every process. In one process every placement runs in full, so a module written for workers runs unchanged there.
/// </summary>
public enum ModulePlacement : byte { Training, Scene, Everywhere }
