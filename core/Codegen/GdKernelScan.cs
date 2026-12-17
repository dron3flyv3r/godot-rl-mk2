using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GodotRL.Diagnostics;
using GodotRL.Discovery;

namespace GodotRL.Codegen;

/// <summary>
/// Finds the plugin's built-in GDScript kernels by reading their scripts: a class (the script itself or an inner
/// <c>class</c>) that extends a kernel base of a <see cref="GdCatalogAttribute"/> family (<c>RLHeadKernel</c>,
/// <c>RLLayerKernel</c>, <c>RLRecurrentKernel</c>, or an outside family's) and answers
/// <c>func id() -> StringName: return &amp;"…"</c> with a literal; abstract classes are skipped. What is found is what the
/// generated catalog lists: support is measured, not declared.
/// </summary>
public static class GdKernelScan
{
    /// <summary>Where the built-in kernels live, relative to the project root.</summary>
    public const string Folder = "addons/godot_rl/runtime/inference";

    public static readonly DiagnosticCode KernelWithoutId = new("codegen.gd_kernel_without_id", Severity.Warning,
        "A GDScript kernel has no id() returning a literal, so it is not listed.",
        "Add 'func id() -> StringName: return &\"<id>\"' to the kernel.");
    public static readonly DiagnosticCode DuplicateKernel = new("codegen.duplicate_gd_kernel", Severity.Error,
        "Two GDScript kernels serve the same id.",
        "Give each kernel its own id, or remove one.");

    /// <summary>The kernels of every <see cref="CatalogFamilies"/> family that names kernel bases.</summary>
    public static IReadOnlyList<GdKernelScript> Find(string projectRoot, DiagnosticList diagnostics) =>
        Find(projectRoot, CatalogFamilies.All, diagnostics);

    public static IReadOnlyList<GdKernelScript> Find(string projectRoot, IReadOnlyList<Type> families, DiagnosticList diagnostics)
    {
        var familyByBase = new Dictionary<string, Type>(StringComparer.Ordinal);
        foreach (var family in families)
            foreach (var kernelBase in CatalogFamilies.AttributeOf(family).KernelBases)
                familyByBase.TryAdd(kernelBase, family);
        var folder = Path.Combine(projectRoot, Folder);
        if (!Directory.Exists(folder)) return [];
        var found = new List<GdKernelScript>();
        foreach (var file in Directory.EnumerateFiles(folder, "*.gd", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            string resPath = "res://" + Path.GetRelativePath(projectRoot, file).Replace('\\', '/');
            foreach (var cls in ClassesIn(File.ReadAllLines(file)))
            {
                if (cls.IsAbstract || cls.Extends is null || !familyByBase.TryGetValue(cls.Extends, out var family)) continue;
                if (cls.Id is null)
                {
                    diagnostics.Warn(KernelWithoutId, Where(resPath, cls.Name), "A kernel without 'func id() -> StringName: return &\"…\"' is not listed.");
                    continue;
                }
                var twin = found.FirstOrDefault(k => k.Family == family && k.Id == cls.Id);
                if (twin is not null)
                {
                    diagnostics.Error(DuplicateKernel, Where(resPath, cls.Name), $"Kernel id '{cls.Id}' is also served by {Where(twin.ScriptPath, twin.InnerClass)}.");
                    continue;
                }
                found.Add(new GdKernelScript(cls.Id, family, resPath, cls.Name));
            }
        }
        return found;
    }

    static string Where(string path, string inner) => inner.Length == 0 ? path : $"{path}::{inner}";

    sealed class ScriptClass(string name)
    {
        public string Name { get; } = name;
        public string? Extends { get; set; }
        public string? Id { get; set; }
        public bool IsAbstract { get; set; }
    }

    /// <summary>The script's own class (name "") and its inner classes, with what each extends and its literal id.</summary>
    static IEnumerable<ScriptClass> ClassesIn(string[] lines)
    {
        var top = new ScriptClass("");
        var classes = new List<ScriptClass> { top };
        var current = top;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            string code = StripComment(line).Trim();
            if (code.Length == 0) continue;
            bool indented = char.IsWhiteSpace(line[0]);
            if (!indented)
            {
                current = top;
                if (code.StartsWith("class ", StringComparison.Ordinal))
                {
                    var head = code["class ".Length..].TrimEnd(':').Split(" extends ", StringSplitOptions.TrimEntries);
                    current = new ScriptClass(head[0]) { Extends = head.Length > 1 ? head[1] : null };
                    classes.Add(current);
                    continue;
                }
            }
            if (code.StartsWith("extends ", StringComparison.Ordinal)) current.Extends = code["extends ".Length..].Trim();
            else if (code == "@abstract" || (code.StartsWith("@abstract", StringComparison.Ordinal) && code.Contains("func id("))) current.IsAbstract = true;
            else if (code.StartsWith("func id()", StringComparison.Ordinal)) current.Id = LiteralReturn(lines, i + 1);
        }
        return classes;
    }

    /// <summary>The <c>&amp;"…"</c> of the first statement after a function header, when it is <c>return &amp;"…"</c>.</summary>
    static string? LiteralReturn(string[] lines, int from)
    {
        for (int i = from; i < lines.Length; i++)
        {
            string code = StripComment(lines[i]).Trim();
            if (code.Length == 0) continue;
            const string prefix = "return &\"";
            if (!code.StartsWith(prefix, StringComparison.Ordinal) || !code.EndsWith('"')) return null;
            return code[prefix.Length..^1];
        }
        return null;
    }

    static string StripComment(string line)
    {
        int hash = line.IndexOf('#');
        return hash < 0 ? line : line[..hash];
    }
}
