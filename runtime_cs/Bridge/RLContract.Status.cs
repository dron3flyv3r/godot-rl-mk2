using Godot;
using GodotRL.Discovery;

namespace GodotRL.Bridge;

internal static partial class RLContract
{
    /// <summary>
    /// The Academy engine's status, which GDScript reads (<c>academy_status.gd</c>, <c>session_status.gd</c>) to report
    /// a run to the editor: one call returns a dictionary with <see cref="AcademyStatusKeys"/>, holding one dictionary
    /// per session (<see cref="SessionStatusKeys"/>) and one per problem the run found (<see cref="DiagnosticKeys"/>).
    /// </summary>
    [GdMirror(Script, Member = "")]
    public static class AcademyStatus
    {
        internal const string Script = "res://addons/godot_rl/runtime/training/academy_status.gd";
        internal const string SessionScript = "res://addons/godot_rl/runtime/training/session_status.gd";

        public static readonly StringName Method = "Status";
    }

    /// <summary>
    /// The run: its <see cref="LaunchMode"/>, physics ticks so far, the preflight's length (preflight only), whether it is
    /// finished, the engine speed, the run folder (absent when nothing is written), the sessions and the problems.
    /// </summary>
    [GdMirror(AcademyStatus.Script, Member = "Keys")]
    public static class AcademyStatusKeys
    {
        public static readonly StringName Mode = "mode", Ticks = "ticks", PreflightTicks = "preflight_ticks", Finished = "finished",
            TimeScale = "time_scale", RunFolder = "run_folder", Sessions = "sessions", Diagnostics = "diagnostics";
    }

    /// <summary>
    /// One behavior's session: its state (a <c>SessionState</c>), counters, speed, rewards, lesson, folder, how it
    /// finished (a <c>FinishKind</c>), and what it trains (algorithm label, observation size, action branches). A value
    /// that is unknown is absent.
    /// </summary>
    [GdMirror(AcademyStatus.SessionScript, Member = "Keys")]
    public static class SessionStatusKeys
    {
        public static readonly StringName Behavior = "behavior", State = "state", Steps = "steps", Budget = "budget",
            Updates = "updates", Episodes = "episodes", ElapsedSeconds = "elapsed_seconds", StepsPerSecond = "steps_per_second",
            Reward = "reward", BestReward = "best_reward", BestStep = "best_step", Lesson = "lesson", Lessons = "lessons",
            Folder = "folder", Finish = "finish", FinishDetail = "finish_detail", Algorithm = "algorithm",
            ObservationSize = "observation_size", ActionBranches = "action_branches";
    }

    /// <summary>One problem (a <c>Diagnostic</c>): severity as its <c>Severity</c> value, code, path and message.</summary>
    [GdMirror(AcademyStatus.Script, Member = "DiagnosticKeys")]
    public static class DiagnosticKeys
    {
        public static readonly StringName Severity = "severity", Code = "code", Path = "path", Message = "message";
    }
}
