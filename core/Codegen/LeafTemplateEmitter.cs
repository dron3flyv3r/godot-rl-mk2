using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GodotRL.Diagnostics;

namespace GodotRL.Codegen;

/// <summary>
/// The plugin's leaf families: every <see cref="LeafTemplate"/> under the addon, each variant written as its own file
/// (GDScript into <c>runtime/generated/</c>, C# into <c>runtime_cs/Generated/</c>). A new family is a new template file.
/// </summary>
public sealed class LeafTemplateEmitter : CodegenEmitter
{
    public const string Folder = "addons/godot_rl";
    public const string GdFolder = "addons/godot_rl/runtime/generated";
    public const string CsFolder = "addons/godot_rl/runtime_cs/Generated";
    const string GdExtension = ".gd.template";
    const string CsExtension = ".cs.template";

    public static readonly DiagnosticCode DuplicateLeaf = new("codegen.duplicate_leaf");

    public override string Id => "leaf_templates";

    public override IEnumerable<GeneratedFile> Emit(GenerateTarget target, string projectRoot, DiagnosticList diagnostics)
    {
        if (target != GenerateTarget.Plugin) return [];
        var files = new List<GeneratedFile>();
        var seen = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var template in Templates(projectRoot, diagnostics))
            foreach (var variant in template.Variants)
            {
                if (!seen.TryAdd(variant.ClassName, template.Path))
                {
                    diagnostics.Error(DuplicateLeaf, template.Path, $"{variant.ClassName} is also a leaf of {seen[variant.ClassName]}.");
                    continue;
                }
                string path = template.IsGdScript ? $"{GdFolder}/{variant.GdFileName}" : $"{CsFolder}/{variant.CsFileName}";
                files.Add(new GeneratedFile(path, template.Render(variant)));
            }
        return files;
    }

    /// <summary>Every usable template under the addon, in path order.</summary>
    public static IReadOnlyList<LeafTemplate> Templates(string projectRoot, DiagnosticList diagnostics)
    {
        var folder = Path.Combine(projectRoot, Folder);
        if (!Directory.Exists(folder)) return [];
        var templates = new List<LeafTemplate>();
        foreach (var file in Directory.EnumerateFiles(folder, "*.template", SearchOption.AllDirectories)
                     .Where(f => f.EndsWith(GdExtension, StringComparison.Ordinal) || f.EndsWith(CsExtension, StringComparison.Ordinal))
                     .Select(f => Path.GetRelativePath(projectRoot, f).Replace('\\', '/'))
                     .Order(StringComparer.Ordinal))
        {
            string source = File.ReadAllText(Path.Combine(projectRoot, file), Encoding.UTF8);
            if (LeafTemplate.Parse(file, source, diagnostics) is { } template) templates.Add(template);
        }
        return templates;
    }
}
