using System.Collections.Generic;
using Godot;
using GodotRL.Diagnostics;

namespace GodotRL;

/// <summary>Problems as the editor's GDScript reads them: the dictionaries <c>RLDiagnostic.from_dict</c> takes.</summary>
static class EditorProblems
{
    public static Godot.Collections.Array Of(DiagnosticList diagnostics) => Of(diagnostics.All);

    public static Godot.Collections.Array Of(IEnumerable<Diagnostic> diagnostics)
    {
        var array = new Godot.Collections.Array();
        foreach (var diagnostic in diagnostics)
            array.Add(new Godot.Collections.Dictionary
            {
                ["severity"] = diagnostic.Severity.ToString().ToLowerInvariant(),
                ["code"] = diagnostic.Code.Name,
                ["path"] = diagnostic.Path,
                ["message"] = diagnostic.Message,
            });
        return array;
    }
}
