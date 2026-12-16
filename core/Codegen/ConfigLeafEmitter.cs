using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using GodotRL.Config;
using GodotRL.Diagnostics;
using GodotRL.Discovery;

namespace GodotRL.Codegen;

/// <summary>
/// Writes an algorithm's Inspector resource (<c>RLPpoConfig</c>) from its config's <c>[Hyper]</c> properties: one export
/// per entry (named like the property, part prefix dropped), a <c>Use…</c> toggle before an optional value, a
/// <c>…Schedule</c> slot per schedule, and <c>CreateCore</c>, which builds the config from the exports.
/// </summary>
public sealed class ConfigLeafEmitter : CodegenEmitter
{
    internal const string PluginFolder = "addons/godot_rl/training/Config";
    internal const string ProjectFolder = "godot_rl_generated/configs";

    public static readonly DiagnosticCode NameCollision = new("codegen.name_collision");
    public static readonly DiagnosticCode ScheduleDefault = new("codegen.schedule_default");

    public override string Id => "config_leaves";

    /// <summary>The leaf of every built-in algorithm (Plugin target) or of every outside one (Project target).</summary>
    public override IEnumerable<GeneratedFile> Emit(GenerateTarget target, string projectRoot, DiagnosticList diagnostics)
    {
        bool builtin = target == GenerateTarget.Plugin;
        string folder = builtin ? PluginFolder : ProjectFolder;
        foreach (var kind in Catalog<AlgorithmKind>.All.Where(k => k.IsBuiltin == builtin))
            if (Emit(kind, folder, diagnostics) is { } leaf) yield return leaf;
    }

    /// <summary>The leaf in <paramref name="folder"/>; null when the config cannot be expressed (each reason is a diagnostic).</summary>
    internal static GeneratedFile? Emit(AlgorithmKind kind, string folder, DiagnosticList diagnostics)
    {
        var schema = ConfigSchema.Of(kind.ConfigType);
        var problems = new DiagnosticList();
        var at = problems.Under(kind.LeafName);
        at.AddRange(schema.Problems);
        var exports = schema.Entries.Select(e => new Export(e, ScheduleOf(e, at))).ToList();
        foreach (var clash in exports.GroupBy(e => e.Name, StringComparer.Ordinal).Where(g => g.Count() > 1))
            at.Error(NameCollision, clash.Key, $"{string.Join(" and ", clash.Select(e => e.Entry.Path))} would share the export '{clash.Key}'.");
        diagnostics.AddRange(problems);
        if (problems.HasErrors) return null;

        var b = new StringBuilder();
        b.Append(GeneratedFile.CsHeader).Append('\n');
        b.Append("#nullable enable\n");
        b.Append("using Godot;\n");
        b.Append("using GodotRL.Diagnostics;\n");
        b.Append('\n');
        b.Append("namespace GodotRL;\n");
        b.Append('\n');
        b.Append("/// <summary>").Append(Xml(kind.Label)).Append(": the Inspector face of <see cref=\"").Append(TypeName(kind.ConfigType))
            .Append("\"/>, generated from its [Hyper] properties.</summary>\n");
        b.Append("[GlobalClass]\n");
        b.Append("public partial class ").Append(kind.LeafName).Append(" : RLAlgorithmConfig\n");
        b.Append("{\n");

        string? openGroup = null;
        foreach (var group in exports.Select(e => e.Entry.Group).Distinct().OrderBy(g => g is null ? 0 : 1))
            foreach (var export in exports.Where(e => e.Entry.Group == group))
            {
                AppendExport(b, export, group != openGroup ? group : null);
                openGroup = group;
            }
        var schedules = exports.Where(e => e.Entry.Kind == HyperKind.Schedule).ToList();
        if (schedules.Count > 0)
        {
            string? group = "Schedules";
            foreach (var s in schedules)
            {
                b.Append("    /// <summary>How ").Append(Xml(s.Entry.Label)).Append(" changes over the run; empty keeps it constant.</summary>\n");
                AppendGroup(b, group);
                group = null;
                b.Append("    [Export] public RLSchedule? ").Append(s.Name).Append("Schedule { get; set; }");
                if (s.Shape is { } endFactor) b.Append(" = new RLLinearSchedule { EndFactor = ").Append(Double(endFactor)).Append(" };");
                b.Append('\n');
            }
        }

        b.Append('\n');
        b.Append("    protected override ").Append(TypeName(kind.ConfigType)).Append(" CreateCore(DiagnosticList diagnostics) => new()\n");
        AppendInitializer(b, exports, [], "    ");
        b.Append(";\n");
        b.Append("}\n");
        return new GeneratedFile($"{folder}/{kind.LeafName}.cs", b.ToString());
    }

    /// <summary>One export: its entry, and for a schedule its start value and, when it decays linearly, the end factor.</summary>
    sealed record Export(HyperEntry Entry, (double Start, double? Shape)? Schedule)
    {
        public string Name => Entry.Property.Name;
        public double? Shape => Schedule?.Shape;
    }

    static (double Start, double? Shape)? ScheduleOf(HyperEntry entry, DiagnosticList problems)
    {
        if (entry.Kind != HyperKind.Schedule) return null;
        switch (entry.Default)
        {
            case ConstantSchedule c:
                return (c.Value, null);
            case LinearSchedule l when l.Start != 0:
                return (l.Start, l.End / l.Start);
            case LinearSchedule { End: 0 }:
                return (0, null);
            default:
                problems.Error(ScheduleDefault, entry.Path,
                    $"The default {entry.Default?.GetType().Name ?? "null"} cannot be shown in the Inspector; use a constant or a linear schedule from a non-zero start.");
                return null;
        }
    }

    /// <summary>A member's lines: doc comment, the group it opens (if any), the export.</summary>
    static void AppendExport(StringBuilder b, Export export, string? opensGroup)
    {
        var e = export.Entry;
        string help = e.Attribute.Help ?? e.Label;
        if (e.IsOptional)
        {
            b.Append("    /// <summary>Turns ").Append(Xml(e.Label)).Append(" on; off leaves it unset.</summary>\n");
            AppendGroup(b, opensGroup);
            opensGroup = null;
            b.Append("    [Export] public bool Use").Append(export.Name).Append(" { get; set; }");
            if (e.Default is not null) b.Append(" = true;");
            b.Append('\n');
        }
        b.Append("    /// <summary>").Append(Xml(help)).Append("</summary>\n");
        AppendGroup(b, opensGroup);
        b.Append("    ").Append(ExportAttribute(e)).Append(" public ").Append(ExportType(e)).Append(' ').Append(export.Name)
            .Append(" { get; set; } = ").Append(DefaultLiteral(export)).Append(";\n");
    }

    static void AppendGroup(StringBuilder b, string? group)
    {
        if (group is not null) b.Append("    [ExportGroup(\"").Append(group).Append("\")]\n");
    }

    static void AppendInitializer(StringBuilder b, List<Export> exports, IReadOnlyList<System.Reflection.PropertyInfo> parts, string indent)
    {
        b.Append(indent).Append("{\n");
        string inner = indent + "    ";
        var here = exports.Where(e => e.Entry.Parts.Count >= parts.Count && e.Entry.Parts.Take(parts.Count).SequenceEqual(parts)).ToList();
        var written = new HashSet<System.Reflection.PropertyInfo>();
        foreach (var export in here)
        {
            if (export.Entry.Parts.Count == parts.Count)
            {
                b.Append(inner).Append(export.Name).Append(" = ").Append(CoreValue(export)).Append(",\n");
                continue;
            }
            var part = export.Entry.Parts[parts.Count];
            if (!written.Add(part)) continue;
            b.Append(inner).Append(part.Name).Append(" = new()\n");
            AppendInitializer(b, exports, [.. parts, part], inner);
            b.Append(",\n");
        }
        b.Append(indent).Append('}');
    }

    static string CoreValue(Export export)
    {
        var e = export.Entry;
        if (e.Kind == HyperKind.Schedule) return $"ScheduleOf({export.Name}, {export.Name}Schedule)";
        return e.IsOptional ? $"Use{export.Name} ? {export.Name} : ({ExportType(e)}?)null" : export.Name;
    }

    static string ExportType(HyperEntry e) => e.Kind switch
    {
        HyperKind.Bool => "bool",
        HyperKind.Int => "int",
        HyperKind.Long => "long",
        HyperKind.Float => "float",
        HyperKind.Enum => TypeName(e.ValueType),
        _ => "double",
    };

    static string ExportAttribute(HyperEntry e)
    {
        var a = e.Attribute;
        if (e.Kind is HyperKind.Bool or HyperKind.Enum) return "[Export]";
        bool hasMax = double.IsFinite(a.Max);
        double high = hasMax ? a.Max : a.SoftMax;
        if (!double.IsFinite(a.Min) || !double.IsFinite(high)) return "[Export]";
        bool whole = e.Kind is HyperKind.Int or HyperKind.Long;
        var parts = new List<string> { Number(a.Min), Number(high), whole ? "1" : Number(StepFor(a.Min, high, a.Log)) };
        if (!hasMax) parts.Add("or_greater");
        if (a.Log) parts.Add("exp");
        return $"[Export(PropertyHint.Range, \"{string.Join(",", parts)}\")]";
    }

    /// <summary>
    /// A power of ten near a thousandth of the range; a log slider steps finer, below its low end (or a millionth of
    /// its high end when it starts at 0).
    /// </summary>
    static double StepFor(double low, double high, bool log)
    {
        double step = PowerOfTenBelow((high - low) / 1000);
        if (log) step = Math.Min(step, PowerOfTenBelow(low > 0 ? low : high * 1e-6));
        return step;
    }

    static double PowerOfTenBelow(double v) => Math.Pow(10, Math.Floor(Math.Log10(v)));

    static string DefaultLiteral(Export export)
    {
        var e = export.Entry;
        object? value = e.Kind == HyperKind.Schedule ? export.Schedule!.Value.Start : e.Default;
        if (value is null) value = e.IsOptional ? FallbackFor(e) : null;
        return value switch
        {
            bool v => v ? "true" : "false",
            int v => v.ToString(CultureInfo.InvariantCulture),
            long v => v.ToString(CultureInfo.InvariantCulture) + "L",
            float v => Float(v),
            double v => Double(v),
            Enum v => Enum.IsDefined(v.GetType(), v) ? $"{TypeName(v.GetType())}.{v}" : $"({TypeName(v.GetType())}){Convert.ToInt64(v, CultureInfo.InvariantCulture)}",
            _ => "default",
        };
    }

    /// <summary>The value an optional entry shows while it is off: its lower limit, else zero.</summary>
    static object FallbackFor(HyperEntry e)
    {
        double low = double.IsFinite(e.Attribute.Min) ? e.Attribute.Min : 0;
        return e.Kind switch
        {
            HyperKind.Int => (int)low,
            HyperKind.Long => (long)low,
            HyperKind.Float => (float)low,
            HyperKind.Bool => false,
            HyperKind.Enum => Enum.ToObject(e.ValueType, 0),
            _ => low,
        };
    }

    static string Float(float v) => v.ToString("R", CultureInfo.InvariantCulture) + "f";
    static string Double(double v)
    {
        string s = v.ToString("R", CultureInfo.InvariantCulture);
        return s.Contains('.') || s.Contains('E') ? s : s + ".0";
    }

    static string Number(double v) => v.ToString("R", CultureInfo.InvariantCulture).ToLowerInvariant();

    static string TypeName(Type t) => "global::" + t.FullName!.Replace('+', '.');

    static string Xml(string text) => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
