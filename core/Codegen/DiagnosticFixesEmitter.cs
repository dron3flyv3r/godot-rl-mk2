using System.Collections.Generic;
using System.Text;
using GodotRL.Diagnostics;

namespace GodotRL.Codegen;

/// <summary>
/// Writes <see cref="Path"/>: how to fix each diagnostic code of the plugin, from the descriptions beside the codes'
/// declarations (<see cref="DiagnosticReference"/>), so the editor shows the same fix as the guide. Problems with the
/// descriptions are reported once, by the guide's reference section.
/// </summary>
public sealed class DiagnosticFixesEmitter : CodegenEmitter
{
    public const string Path = "addons/godot_rl/editor/generated/diagnostic_fixes.gd";

    public override string Id => "diagnostic_fixes";

    public override IEnumerable<GeneratedFile> Emit(GenerateTarget target, string projectRoot, DiagnosticList diagnostics)
    {
        if (target != GenerateTarget.Plugin) yield break;
        yield return Emit(DiagnosticReference.Collect(projectRoot, new DiagnosticList()));
    }

    public static GeneratedFile Emit(IReadOnlyList<DiagnosticEntry> entries)
    {
        var b = new StringBuilder();
        b.Append(GeneratedFile.GdHeader).Append('\n');
        b.Append("extends RefCounted\n");
        b.Append("## How to fix each diagnostic code of the plugin, from the description beside the code's declaration (C# or\n");
        b.Append("## GDScript). The editor shows it next to a problem (check_advice.gd). Preloaded, no class_name.\n");
        b.Append('\n');
        b.Append("const FIXES: Dictionary[StringName, String] = {\n");
        foreach (var entry in entries)
            b.Append('\t').Append(GdText.Name(entry.Name)).Append(": ").Append(GdText.Literal(entry.Description.Fix)).Append(",\n");
        b.Append("}\n");
        return new GeneratedFile(Path, b.ToString());
    }
}
