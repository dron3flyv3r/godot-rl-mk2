using Godot;
using GodotRL.Discovery;

namespace GodotRL.Bridge;

internal static partial class RLContract
{
    /// <summary>Where a launch request reaches the Academy: a meta entry on the Academy node, set before it enters the tree.</summary>
    [GdMirror(Script, Member = "")]
    public static class Launch
    {
        internal const string Script = "res://addons/godot_rl/runtime/launch/launch_request.gd";

        public static readonly StringName Meta = "_rl_launch";
        /// <summary>The script's static <c>worker_args(scene, worker)</c>: a worker's request as command-line arguments.</summary>
        public static readonly StringName WorkerArgs = "worker_args";
    }

    /// <summary>
    /// The keys of a launch request (<c>launch_request.gd</c>): its mode's id and what the mode does (builds sessions,
    /// writes a run folder; <c>preflight_ticks</c> only for a scene check: its length in physics ticks), the scene, the
    /// run folder to resume and the run's name. <c>time_scale</c>, <c>total_steps</c> and <c>runs_folder</c> are present
    /// only when the launch replaces the Academy's own; <c>worker</c> only when the process joins a learner (its
    /// <c>WorkerArgs</c>, as <c>WorkerArgsCodec</c> writes them); <c>workers</c> (0: one process, n: n workers) and
    /// <c>recalibrate</c> only when the Train menu's Workers pick replaces the <c>RLMultiProcess</c> node's own for this launch;
    /// <c>side_players</c> (a dictionary of model files by behavior for each side; empty: the heuristic) only for a launch that plays;
    /// <c>model</c> (a model file that plays every agent it fits) and <c>options</c> (the mode's own settings) are for the
    /// launcher, not the Academy.
    /// </summary>
    [GdMirror(Launch.Script, Member = "RLKeys")]
    public static class LaunchKeys
    {
        public static readonly StringName Mode = "mode", BuildsSessions = "builds_sessions", WritesRun = "writes_run",
            Scene = "scene", ResumeFrom = "resume_from", RunName = "run_name", PreflightTicks = "preflight_ticks",
            TimeScale = "time_scale", TotalSteps = "total_steps", RunsFolder = "runs_folder", Worker = "worker",
            Workers = "workers", Recalibrate = "recalibrate", SidePlayers = "side_players", Model = "model", Options = "options";
    }
}
