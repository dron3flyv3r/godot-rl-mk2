using Godot;
using GodotRL.Curriculum;
using GodotRL.Diagnostics;

namespace GodotRL.Academy;

/// <summary>
/// The problems a curriculum resource has before a run: what the run would report when it reads the resource (a missing
/// parameter script, a lesson that sets an unknown parameter, a value outside its parameter's range, a lesson without a
/// goal). Loaded by the editor's GDScript by its script path, so the editor code reaches no C# type directly.
/// </summary>
public partial class CurriculumInspection : RefCounted
{
    /// <summary>An array of RLDiagnostic.from_dict forms.</summary>
    public Godot.Collections.Array Problems(Resource curriculum)
    {
        var diagnostics = new DiagnosticList();
        var description = CurriculumCodec.Read(curriculum, diagnostics);
        if (description is not null)
            LessonSource.From(description.Plan, description.Fields, description.Declared, diagnostics, description.SaveAtCompletion);
        return EditorProblems.Of(diagnostics);
    }
}
