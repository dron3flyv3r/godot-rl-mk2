using GodotRL.Diagnostics;

namespace GodotRL.Tools;

public static class ToolOptionCodes
{
    public static readonly DiagnosticCode OutOfRange = new("tool.option_out_of_range", Severity.Warning,
        "A tool's option is outside its allowed range; the value it had is kept.",
        "Set it inside the range the message gives.");
    public static readonly DiagnosticCode BadValue = new("tool.option_bad_value", Severity.Warning,
        "A tool's option has a value it cannot take (empty, not a number, or something the chosen inputs do not have); the value it had is kept.",
        "Pick another value on the tool's page.");
}
