using System;

namespace GodotRL.Diagnostics;

/// <summary>Thrown where a path must stop; carries every collected problem.</summary>
public sealed class DiagnosticException(DiagnosticList diagnostics) : Exception(diagnostics.ToString())
{
    public DiagnosticList Diagnostics { get; } = diagnostics;

    public static DiagnosticException Of(DiagnosticCode code, string path, string message)
    {
        var list = new DiagnosticList();
        list.Error(code, path, message);
        return new DiagnosticException(list);
    }
}
