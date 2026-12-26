using GodotRL.Diagnostics;

namespace GodotRL.Tools;

public static class ToolSessionCodes
{
    public static readonly DiagnosticCode Threw = new("tool.threw", Severity.Error,
        "A tool stopped with an error; the message holds it, with the file and line when they are known.",
        "Fix the error in the tool's code and build. For a built-in tool, report it.");
    public static readonly DiagnosticCode ShowedNothing = new("tool.showed_nothing", Severity.Warning,
        "A tool ran to its end without showing anything, so its page is empty or out of date.",
        "Call run.Show(...) with a result in Run; a Text can say that there is nothing to show (in the tool's code).");
    public static readonly DiagnosticCode LoadFailed = new("tool.load_failed", Severity.Error,
        "Something a tool works on (a model, a run) could not be loaded.",
        "Check that the file is there and whole, or choose another one on the tool's page.");
}
