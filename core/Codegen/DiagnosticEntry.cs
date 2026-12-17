using GodotRL.Diagnostics;

namespace GodotRL.Codegen;

/// <summary>One code of the diagnostic reference: its name and its description, from C# or GDScript.</summary>
public sealed record DiagnosticEntry(string Name, DiagnosticDescription Description)
{
    /// <summary>The part of the name before its first dot (<c>agent</c> of <c>agent.no_model</c>): the reference's groups.</summary>
    public string Area => Name[..Name.IndexOf('.')];
}
