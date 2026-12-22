using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using GodotRL.Diagnostics;
using GodotRL.Discovery;

namespace GodotRL.Codegen;

/// <summary>
/// Writes <c>runtime/generated/rl_catalog.gd</c> from a <see cref="CatalogManifest"/>: the enums, each family's
/// built-in ids (kernel families: the built-ins that have a kernel, then their kernel scripts), the lists and the
/// constants. Nothing here names a family: a new one appears by its attribute.
/// </summary>
public sealed class GdCatalogEmitter : CodegenEmitter
{
    internal const string Path = "addons/godot_rl/runtime/generated/rl_catalog.gd";

    public override string Id => "rl_catalog";

    /// <summary>The Plugin target's <c>rl_catalog.gd</c>, measured against the GDScript kernels under <paramref name="projectRoot"/>.</summary>
    public override IEnumerable<GeneratedFile> Emit(GenerateTarget target, string projectRoot, DiagnosticList diagnostics)
    {
        if (target != GenerateTarget.Plugin) yield break;
        var kernels = GdKernelScan.Find(projectRoot, diagnostics);
        var manifest = CatalogManifest.Build(kernels);
        Codegen.CheckKernels(manifest, kernels, diagnostics);
        yield return Emit(manifest);
    }

    internal static GeneratedFile Emit(CatalogManifest manifest)
    {
        var b = new StringBuilder();
        b.Append(GeneratedFile.GdHeader).Append('\n');
        b.Append("# docs: internal\nclass_name RLCatalog\n");
        b.Append("extends RefCounted\n");
        b.Append("## What the C# catalog holds that GDScript must know without .NET: the built-in ids of every [GdCatalog]\n");
        b.Append("## family, the [GdCatalogList] views and the [GdCatalogConstant] values. A staleness test regenerates it\n");
        b.Append("## and compares. The *_KERNEL_SCRIPTS dictionaries are the only lists of built-in kernels; outside kernels\n");
        b.Append("## are found through the global class list.\n");
        b.Append('\n');
        foreach (var type in manifest.Enums) AppendEnum(b, type);
        foreach (var family in manifest.Families) AppendFamily(b, family);
        foreach (var list in manifest.Lists) b.Append(ListLine(list));
        foreach (var constant in manifest.Constants)
            b.Append("const ").Append(constant.ConstName).Append(" := ").Append(GdText.Literal(constant.Value)).Append('\n');
        return new GeneratedFile(Path, b.ToString());
    }

    internal static string ListLine(CatalogList list) => $"const {list.ConstName} := {GdText.Names(list.Ids)}\n";

    static void AppendEnum(StringBuilder b, Type type)
    {
        b.Append("## Mirrors ").Append(type.FullName).Append(".\n");
        var members = Enum.GetNames(type).Select((name, index) =>
        {
            long value = Convert.ToInt64(Enum.Parse(type, name), CultureInfo.InvariantCulture);
            return value == index ? GdText.Upper(name) : $"{GdText.Upper(name)} = {value.ToString(CultureInfo.InvariantCulture)}";
        });
        b.Append("enum ").Append(type.Name).Append(" { ").Append(string.Join(", ", members)).Append(" }\n\n");
    }

    static void AppendFamily(StringBuilder b, CatalogFamily family)
    {
        if (!family.HasGdKernels)
        {
            b.Append(ListLine(new CatalogList(family.ConstName, family.Entries.Where(e => e.IsBuiltin).Select(e => e.Id).ToArray())));
            return;
        }
        var kernels = family.Kernels.Where(k => IsBuiltinIn(family.Entries, k.Id)).ToArray();
        b.Append(ListLine(new CatalogList(family.ConstName, kernels.Select(k => k.Id).ToArray())));
        if (family.KernelScripts is null) return;
        b.Append("## id -> [script path, inner class name or &\"\" for the script itself].\n");
        b.Append("const ").Append(family.KernelScripts).Append(" := {\n");
        foreach (var k in kernels)
            b.Append('\t').Append(GdText.Name(k.Id)).Append(": [\"").Append(k.ScriptPath).Append("\", ").Append(GdText.Name(k.InnerClass)).Append("],\n");
        b.Append("}\n");
    }

    static bool IsBuiltinIn(IReadOnlyList<CatalogEntry> entries, string id) => entries.Any(e => e.Id == id && e.IsBuiltin);
}
