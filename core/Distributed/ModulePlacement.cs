namespace GodotRL.Distributed;

/// <summary>
/// Where an Academy module runs. <see cref="Training"/>: where the policy trains (one process, the learner).
/// <see cref="Scene"/>: where the scene runs (one process, workers, the learner's preview). <see cref="Everywhere"/>:
/// both. In one process every placement runs, so a module written for workers runs unchanged there.
/// </summary>
public enum ModulePlacement : byte { Training, Scene, Everywhere }
