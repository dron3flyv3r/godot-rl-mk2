using Godot;
using GodotRL.Discovery;

namespace GodotRL.Bridge;

internal static partial class RLContract
{
    /// <summary>Where a launch request reaches the Academy: a meta entry on the Academy node, set before it enters the tree.</summary>
    [GdMirror(Script, Member = "")]
    public static class Launch
    {
        internal const string Script = "res://addons/godot_rl/training/Launch/launch_request.gd";

        public static readonly StringName Meta = "_rl_launch";
    }

    /// <summary>
    /// The keys of a launch request (<c>launch_request.gd</c>): its mode (a <see cref="LaunchMode"/>), scene, the run folder
    /// to resume, the run's name and the preflight's length in physics ticks. <c>time_scale</c>, <c>total_steps</c> and
    /// <c>runs_folder</c> are present only when the launch replaces the Academy's own.
    /// </summary>
    [GdMirror(Launch.Script, Member = "Keys")]
    public static class LaunchKeys
    {
        public static readonly StringName Mode = "mode", Scene = "scene", ResumeFrom = "resume_from", RunName = "run_name",
            PreflightTicks = "preflight_ticks", TimeScale = "time_scale", TotalSteps = "total_steps",
            RunsFolder = "runs_folder";
    }
}
