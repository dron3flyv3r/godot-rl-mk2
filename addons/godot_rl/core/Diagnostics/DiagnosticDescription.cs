using System;

namespace GodotRL.Diagnostics;

/// <summary>
/// What a <see cref="DiagnosticCode"/> tells people: how bad it is, what went wrong, and what to change. Written once
/// beside the code's declaration; the guide's diagnostic reference is generated from it.
/// </summary>
public sealed record DiagnosticDescription
{
    public DiagnosticDescription(Severity severity, string summary, string fix)
    {
        Severity = severity;
        Summary = Required(summary, nameof(summary));
        Fix = Required(fix, nameof(fix));
    }

    /// <summary>The severity the code is reported with.</summary>
    public Severity Severity { get; }

    /// <summary>What went wrong, in one sentence a game developer understands.</summary>
    public string Summary { get; }

    /// <summary>What to change so the problem goes away.</summary>
    public string Fix { get; }

    static string Required(string text, string name) =>
        string.IsNullOrWhiteSpace(text) ? throw new ArgumentException("A diagnostic code needs this text.", name) : text.Trim();
}
