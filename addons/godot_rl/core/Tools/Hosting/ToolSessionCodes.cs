using GodotRL.Diagnostics;

namespace GodotRL.Tools;

public static class ToolSessionCodes
{
    public static readonly DiagnosticCode Threw = new("tool.threw", Severity.Error,
        "A tool stopped with an error; the message holds it, with the file and line when they are known.",
        "Fix the error in the tool's code and build. For a built-in tool, report it.");
    public static readonly DiagnosticCode LoadFailed = new("tool.load_failed", Severity.Error,
        "Something a tool works on (a model, a run) could not be loaded.",
        "Check that the file is there and whole, or choose another one on the tool's page.");
    public static readonly DiagnosticCode OptionRefused = new("tool.option_refused", Severity.Warning,
        "An option was set to a value it does not take, so it kept the one it had.",
        "Choose a value within the option's limits, or one that the chosen model or run has.");
}
