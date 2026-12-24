namespace GodotRL.Diagnostics;

/// <summary>How bad a <see cref="Diagnostic"/> is. Mirrored as <c>RLDiagnostic.RLSeverity</c>.</summary>
[GodotRL.Discovery.GdMirror("res://addons/godot_rl/runtime/rl_diagnostic.gd", Member = "RLSeverity")]
public enum Severity : byte
{
    Info = 0,
    Warning = 1,
    Error = 2,
}
