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
    /// The run: its launch mode's id, physics ticks so far, the scene check's length (a check only), whether it is
    /// finished, the engine speed, the run folder (absent when nothing is written), the sessions, the problems and, when the
    /// run's route decides how the process exits (a worker), its exit code.
    /// </summary>
    [GdMirror(AcademyStatus.Script, Member = "RLKeys")]
    public static class AcademyStatusKeys
    {
        public static readonly StringName Mode = "mode", Ticks = "ticks", PreflightTicks = "preflight_ticks", Finished = "finished",
            TimeScale = "time_scale", RunFolder = "run_folder", Sessions = "sessions", Diagnostics = "diagnostics", ExitCode = "exit_code";
    }

    /// <summary>
    /// One behavior's session: its state (a <c>SessionState</c>), its folder, how it finished (a <c>FinishKind</c>), and
    /// its run sections by key (the objects run.json holds: description, progress, shape and every callback's own). A
    /// value that is unknown is absent.
    /// </summary>
    [GdMirror(AcademyStatus.SessionScript, Member = "RLKeys")]
    public static class SessionStatusKeys
    {
        public static readonly StringName Behavior = "behavior", State = "state", Folder = "folder", Finish = "finish",
            FinishDetail = "finish_detail", Sections = "sections";
    }

    /// <summary>One problem (a <c>Diagnostic</c>): severity as its <c>Severity</c> value, code, path and message.</summary>
    [GdMirror(AcademyStatus.Script, Member = "RLDiagnosticKeys")]
    public static class DiagnosticKeys
    {
        public static readonly StringName Severity = "severity", Code = "code", Path = "path", Message = "message";
    }
}
