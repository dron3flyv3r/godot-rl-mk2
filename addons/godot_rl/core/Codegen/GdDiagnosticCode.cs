using GodotRL.Diagnostics;

namespace GodotRL.Codegen;

/// <summary>
/// A diagnostic code a plugin GDScript file names: declared (<c>const NAME := &amp;"area.what"</c>, with the
/// <see cref="Description"/> its <c>##</c> lines give, or null) or reported inline (<c>&amp;"area.what"</c> in code).
/// <see cref="Where"/> is <c>res://path:line</c>.
/// </summary>
public sealed record GdDiagnosticCode(string Name, string Where, bool IsDeclaration, DiagnosticDescription? Description);
