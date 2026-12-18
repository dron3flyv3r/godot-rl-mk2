namespace GodotRL.Training;

/// <summary>
/// What a process's scene does in a run, as its route says. <see cref="Collect"/>: the agents act and their steps train
/// (one process, workers). <see cref="Preview"/>: they act with the newest weights, inference only, and nothing they do
/// trains (a learner with a window). <see cref="Idle"/>: they are not ticked (a headless learner).
/// </summary>
public enum SceneDrive : byte { Collect, Preview, Idle }
