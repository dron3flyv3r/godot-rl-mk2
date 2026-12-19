namespace GodotRL.Distributed;

/// <summary>
/// What of an Academy module runs in a process (<see cref="ModulePlacements.PresenceIn(ModulePlacement, ProcessRole, Training.SceneDrive)"/>).
/// <see cref="Absent"/>: it is neither configured nor asked for anything. <see cref="SceneSide"/>: it is configured
/// (<c>ConfigureRun</c>, so its parameter provider, synced-value watches and module channels work), but none of its
/// session parts (callback, step transform, curriculum, ranking, evaluation) join this process's sessions: a
/// <see cref="ModulePlacement.Scene"/> module on a learner, whose scene only previews. <see cref="Full"/>: both.
/// </summary>
public enum ModulePresence : byte { Absent, SceneSide, Full }
