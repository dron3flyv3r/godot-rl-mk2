namespace GodotRL.Diagnostics;

/// <summary>One problem: severity, typed code, the path of what is wrong, and a message for people.</summary>
public sealed record Diagnostic(Severity Severity, DiagnosticCode Code, string Path, string Message)
{
    /// <summary>The one text form, shared with GDScript's <c>RLDiagnostic.format()</c>.</summary>
    public override string ToString() =>
        Path.Length == 0 ? $"{Message} [{Code.Name}]" : $"{Path}: {Message} [{Code.Name}]";
}
