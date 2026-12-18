using GodotRL.Discovery;

namespace GodotRL.Training.MultiProcess.Launcher;

/// <summary>The id of the worker launch mode (<c>RLWorkerMode</c>), which the learner starts workers in.</summary>
[GdMirror("res://addons/godot_rl/runtime/launch/modes/rl_worker_mode.gd", Member = "Ids")]
public static class WorkerLaunchMode
{
    public const string Worker = "worker";
}
