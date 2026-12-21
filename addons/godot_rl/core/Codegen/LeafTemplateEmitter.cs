using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GodotRL.Diagnostics;

namespace GodotRL.Codegen;

/// <summary>
/// Every leaf family is one <see cref="LeafTemplate"/> file, each variant written as its own file. The Plugin target
/// writes the addon's families (GDScript into <c>runtime/generated/</c>, C# into <c>runtime_cs/Generated/</c>); the Project
/// target finds the templates anywhere else in the project, in a game or in an outside addon, and writes each
/// family's files beside its template. A new family, built-in or outside, is a new template file.
/// </summary>
public sealed class LeafTemplateEmitter : CodegenEmitter
{
    public const string Folder = "addons/godot_rl";
    public const string GdFolder = "addons/godot_rl/runtime/generated";
    public const string CsFolder = "addons/godot_rl/runtime_cs/Generated";
    const string GdExtension = ".gd.template";
    const string CsExtension = ".cs.template";
    const string GodotIgnoreFile = ".gdignore";
    static readonly string[] BuildFolders = ["bin", "obj"];

    public static readonly DiagnosticCode DuplicateLeaf = new("codegen.duplicate_leaf", Severity.Error,
        "Two leaf templates make a class of the same name.",
        "Rename the leaf in one of the templates.");

    public override string Id => "leaf_templates";

    public override IEnumerable<GeneratedFile> Emit(GenerateTarget target, string projectRoot, DiagnosticList diagnostics)
    {
        var files = new List<GeneratedFile>();
        var seen = new Dictionary<(bool IsGdScript, string ClassName), string>();
        foreach (var template in Templates(projectRoot, target, diagnostics))
            foreach (var variant in template.Variants)
            {
                if (!seen.TryAdd((template.IsGdScript, variant.ClassName), template.Path))
                {
                    diagnostics.Error(DuplicateLeaf, template.Path, $"{variant.ClassName} is also a leaf of {seen[(template.IsGdScript, variant.ClassName)]}.");
                    continue;
                }
                files.Add(new GeneratedFile(OutputPath(target, template, variant), template.Render(variant)));
            }
        return files;
    }

    /// <summary>
    /// Every usable template of <paramref name="target"/>, in path order: the addon's for the Plugin target, every other
    /// one in the project for the Project target (hidden and build folders, and those Godot ignores, left out).
    /// </summary>
    public static IReadOnlyList<LeafTemplate> Templates(string projectRoot, GenerateTarget target, DiagnosticList diagnostics)
    {
        var templates = new List<LeafTemplate>();
        foreach (var file in TemplateFiles(projectRoot, target).Order(StringComparer.Ordinal))
        {
            string source = File.ReadAllText(Path.Combine(projectRoot, file), Encoding.UTF8);
            if (LeafTemplate.Parse(file, source, diagnostics) is { } template) templates.Add(template);
        }
        return templates;
    }

    static string OutputPath(GenerateTarget target, LeafTemplate template, LeafVariant variant)
    {
        string file = template.IsGdScript ? variant.GdFileName : variant.CsFileName;
        if (target == GenerateTarget.Plugin) return $"{(template.IsGdScript ? GdFolder : CsFolder)}/{file}";
        string folder = Path.GetDirectoryName(template.Path)!.Replace('\\', '/');
        return folder.Length == 0 ? file : $"{folder}/{file}";
    }

    static IEnumerable<string> TemplateFiles(string projectRoot, GenerateTarget target)
    {
        string start = target == GenerateTarget.Plugin ? Path.Combine(projectRoot, Folder) : projectRoot;
        return Directory.Exists(start) ? TemplateFilesUnder(projectRoot, start, target) : [];
    }

    static IEnumerable<string> TemplateFilesUnder(string projectRoot, string folder, GenerateTarget target)
    {
        foreach (var file in Directory.EnumerateFiles(folder))
            if (file.EndsWith(GdExtension, StringComparison.Ordinal) || file.EndsWith(CsExtension, StringComparison.Ordinal))
                yield return Path.GetRelativePath(projectRoot, file).Replace('\\', '/');
        foreach (var child in Directory.EnumerateDirectories(folder))
        {
            string name = Path.GetFileName(child);
            bool skipped = name.StartsWith('.') || BuildFolders.Contains(name) || File.Exists(Path.Combine(child, GodotIgnoreFile))
                || (target == GenerateTarget.Project && Path.GetRelativePath(projectRoot, child).Replace('\\', '/') == Folder);
            if (skipped) continue;
            foreach (var file in TemplateFilesUnder(projectRoot, child, target)) yield return file;
        }
    }
}
