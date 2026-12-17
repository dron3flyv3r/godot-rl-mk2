using GodotRL.Keys;

namespace GodotRL.Diagnostics;

/// <summary>
/// Typed id of a problem kind (<c>agent.unknown_mode</c>), declared once beside its owner together with its
/// <see cref="Description"/>: how bad it is, what it means and how to fix it.
/// </summary>
public sealed class DiagnosticCode : Key
{
    public DiagnosticCode(string name, Severity severity, string summary, string fix) : base(name, null, KeyNameRules.Code) =>
        Description = new DiagnosticDescription(severity, summary, fix);

    DiagnosticCode(string name) : base(name, null, KeyNameRules.Code) { }

    /// <summary>How bad it is, what it means and how to fix it; null for a code <see cref="Named"/> did not find declared.</summary>
    public DiagnosticDescription? Description { get; }

    /// <summary>
    /// The declared code of this name, else a code without a description: one another language or process reported
    /// (a GDScript code, whose description sits beside its GDScript declaration).
    /// </summary>
    public static DiagnosticCode Named(string name) => KeyIndex.Find<DiagnosticCode>(name) ?? new DiagnosticCode(name);
}
