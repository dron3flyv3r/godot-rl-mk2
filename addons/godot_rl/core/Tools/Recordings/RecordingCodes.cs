using GodotRL.Diagnostics;

namespace GodotRL.Tools;

public static class RecordingCodes
{
    const string RecordAgain = "Record the scene again on the Tools tab.";

    public static readonly DiagnosticCode Unreadable = new("recording.unreadable", Severity.Error,
        "A recording file cannot be read.",
        "Check that the file is still there and that no other program locks it, or record the scene again on the Tools tab.");
    public static readonly DiagnosticCode NotARecording = new("recording.not_a_recording", Severity.Error,
        "The file is not a recording, or one of a GodotRL version with another file format.",
        RecordAgain);
    public static readonly DiagnosticCode BadHeader = new("recording.bad_header", Severity.Error,
        "The start of a recording file is damaged: it does not say what the agent saw and did.",
        RecordAgain);
    public static readonly DiagnosticCode Empty = new("recording.empty", Severity.Error,
        "A recording ended before one whole step was written.",
        "Record the scene again, and let it run until an agent has acted.");
    public static readonly DiagnosticCode Damaged = new("recording.damaged", Severity.Warning,
        "A recording file is damaged in the middle; only the steps before that place are used.",
        "The steps before it are fine to look at. Record the scene again to have them all.");
}
