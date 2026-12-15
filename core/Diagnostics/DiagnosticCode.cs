using GodotRL.Keys;

namespace GodotRL.Diagnostics;

/// <summary>Typed id of a problem kind (<c>agent.unknown_mode</c>), declared once beside its owner.</summary>
public sealed class DiagnosticCode : Key
{
    public DiagnosticCode(string name, string? label = null) : base(name, label, KeyNameRules.Code) { }
}
