namespace GodotRL.Diagnostics;

/// <summary>How bad a <see cref="Diagnostic"/> is. Mirrored as <c>RLDiagnostic.Severity</c>.</summary>
public enum Severity : byte
{
    Info = 0,
    Warning = 1,
    Error = 2,
}
