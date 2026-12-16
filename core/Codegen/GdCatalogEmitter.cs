using System;
using System.Linq;
using System.Text;
using GodotRL.Discovery;

namespace GodotRL.Codegen;

/// <summary>Writes <c>runtime/generated/rl_catalog.gd</c>: the plugin's own descriptors as GDScript constants.</summary>
internal static class GdCatalogEmitter
{
    public const string Path = "addons/godot_rl/runtime/generated/rl_catalog.gd";

    public static GeneratedFile Emit(CatalogManifest manifest)
    {
        var b = new StringBuilder();
        b.Append(GeneratedFile.GdHeader).Append('\n');
        b.Append("class_name RLCatalog\n");
        b.Append("extends RefCounted\n");
        b.Append("## What the C# catalog holds that GDScript must know without .NET: head ids, layer kernel ids,\n");
        b.Append("## activation ids, map and binary function ids, value kinds. A staleness test regenerates it and compares.\n");
        b.Append('\n');
        b.Append("## How the GDScript runtime runs a descriptor. Mirrors GodotRL.Discovery.GdSupport.\n");
        b.Append("enum GdSupport { ").Append(string.Join(", ", Enum.GetNames<GdSupport>().Select(GdText.Upper))).Append(" }\n");
        b.Append('\n');

        var heads = manifest.GdKernels.Where(k => k.Role == GdKernelRole.Head && IsBuiltin(manifest.Heads, k.Id)).ToArray();
        var layers = manifest.GdKernels.Where(k => k.Role == GdKernelRole.Layer && IsBuiltin(manifest.Layers, k.Id)).ToArray();
        b.Append("const HEADS := ").Append(GdText.Names(heads.Select(k => k.Id))).Append('\n');
        b.Append("const KERNELS := ").Append(GdText.Names(layers.Select(k => k.Id))).Append('\n');
        b.Append("## The built-in GDScript kernels: id -> [script path, inner class name or &\"\" for the script itself].\n");
        b.Append("## The only list of built-ins; head_kernels.gd and layer_kernels.gd read it, outside kernels are found\n");
        b.Append("## through the global class list.\n");
        AppendScripts(b, "HEAD_KERNEL_SCRIPTS", heads);
        AppendScripts(b, "LAYER_KERNEL_SCRIPTS", layers);
        b.Append("const ACTIVATIONS := ")
            .Append(GdText.Names(manifest.Activations.Where(id => IsBuiltin(manifest.Ops, id)))).Append('\n');
        b.Append("## The map and binary functions the GDScript runtime runs (C# ops with GdSupport.Kernel). The kernels'\n");
        b.Append("## function tables in math_kernels.gd hold exactly these.\n");
        b.Append(Codegen.GdFunctionTables());
        b.Append("const VALUE_KINDS := ").Append(GdText.Names(manifest.ValueKinds.Where(v => v.IsBuiltin).Select(v => v.Id))).Append('\n');
        b.Append("const MODEL_FORMAT := ").Append(manifest.ModelFormat).Append('\n');
        return new GeneratedFile(Path, b.ToString());
    }

    static bool IsBuiltin(System.Collections.Generic.IReadOnlyList<CatalogManifest.Entry> entries, string id) =>
        entries.Any(e => e.Id == id && e.IsBuiltin);

    static void AppendScripts(StringBuilder b, string name, GdKernelScript[] kernels)
    {
        b.Append("const ").Append(name).Append(" := {\n");
        foreach (var k in kernels)
            b.Append('\t').Append(GdText.Name(k.Id)).Append(": [\"").Append(k.ScriptPath).Append("\", ").Append(GdText.Name(k.InnerClass)).Append("],\n");
        b.Append("}\n");
    }
}

/// <summary>GDScript literals.</summary>
internal static class GdText
{
    public static string Name(string id) => $"&\"{id}\"";
    public static string Names(System.Collections.Generic.IEnumerable<string> ids) => "[" + string.Join(", ", ids.Select(Name)) + "]";

    /// <summary><c>Lowered</c> → <c>LOWERED</c>, <c>MetricGroup</c> → <c>METRIC_GROUP</c>.</summary>
    public static string Upper(string memberName) => Keys.KeyName.SnakeOf(memberName).ToUpperInvariant();
}
