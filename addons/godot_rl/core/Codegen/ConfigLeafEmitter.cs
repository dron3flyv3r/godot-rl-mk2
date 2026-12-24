using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using GodotRL.Config;
using GodotRL.Diagnostics;
using GodotRL.Discovery;

namespace GodotRL.Codegen;

/// <summary>
/// Writes the Inspector resource of every <see cref="ConfigKind"/> (<c>RLPpoConfig</c>, <c>RLAdamConfig</c>) from its config's
/// <c>[Hyper]</c> properties: one export per entry (named like the property, part prefix dropped), a <c>Use…</c> toggle
/// before an optional value, a <c>…Schedule</c> slot per schedule, one resource export per slot (holding the kind the
/// config holds by default), and <c>CreateCore</c>, which builds the config from the exports. An entry marked
/// <see cref="ShownWhenAttribute"/> is hidden in <c>_ValidateProperty</c> while its setting holds another value; that
/// setting's export refreshes the Inspector when it changes. An enum export has its values spelled out there too
/// (<c>ConfigLeaves.SpellEnumNames</c>: "KeepRunning" reads "Keep Running").
/// </summary>
public sealed class ConfigLeafEmitter : CodegenEmitter
{
    internal const string PluginFolder = "addons/godot_rl/training/Config";
    internal const string ProjectFolder = "godot_rl_generated/configs";
    const double StepWithoutRange = 0.0001;

    public static readonly DiagnosticCode NameCollision = new("codegen.name_collision", Severity.Error,
        "Two settings of a config would get the same Inspector name.",
        "Rename one of the settings.");
    public static readonly DiagnosticCode GroupNamedLikeASetting = new("codegen.group_named_like_a_setting", Severity.Error,
        "An Inspector group of a config has the name of one of its settings, so GDScript cannot reach that setting through a typed variable.",
        "Give the group another name in [Hyper(Group = ...)].");
    public static readonly DiagnosticCode ScheduleDefault = new("codegen.schedule_default", Severity.Error,
        "A schedule's default cannot be shown in the Inspector.",
        "Use a constant or a linear schedule from a non-zero start as the default.");
    public static readonly DiagnosticCode NestedSlot = new("codegen.nested_slot", Severity.Error,
        "A config slot sits inside a part or another slot.",
        "Put slots directly on the config.");
    public static readonly DiagnosticCode BadShownWhen = new("codegen.bad_shown_when", Severity.Error,
        "A config setting is shown only for a value of another setting the Inspector cannot read that way.",
        "Name a bool or enum setting of the same config in [ShownWhen], with a value of its type.");

    public override string Id => "config_leaves";

    /// <summary>The leaf of every built-in kind (Plugin target) or of every outside one (Project target).</summary>
    public override IEnumerable<GeneratedFile> Emit(GenerateTarget target, string projectRoot, DiagnosticList diagnostics)
    {
        bool builtin = target == GenerateTarget.Plugin;
        string folder = builtin ? PluginFolder : ProjectFolder;
        foreach (var kind in ConfigKinds.All.Where(k => k.IsBuiltin == builtin))
            if (Emit(kind, folder, diagnostics) is { } leaf) yield return leaf;
    }

    /// <summary>The leaf in <paramref name="folder"/>; null when the config cannot be expressed (each reason is a diagnostic).</summary>
    internal static GeneratedFile? Emit(ConfigKind kind, string folder, DiagnosticList diagnostics)
    {
        var schema = ConfigSchema.Of(kind.ConfigType);
        var problems = new DiagnosticList();
        var at = problems.Under(kind.LeafName);
        at.AddRange(schema.Problems);
        var exports = schema.Entries.Where(e => !e.InSlot).Select(e => new Export(e, ScheduleOf(e, e.Default, at))).ToList();
        var slots = schema.Slots.Select(slot => new SlotExport(slot, OverridesOf(slot, at), kind.ConfigType)).ToList();
        foreach (var slot in slots.Where(s => s.Slot.Parts.Count > 0))
            at.Error(NestedSlot, slot.Slot.Path, "A slot must sit directly on the config, not inside a part or another slot.");
        foreach (var clash in exports.Select(e => (e.Name, Path: e.Entry.Path)).Concat(slots.Select(s => (s.Name, Path: s.Slot.Path)))
                     .GroupBy(e => e.Name, StringComparer.Ordinal).Where(g => g.Count() > 1))
            at.Error(NameCollision, clash.Key, $"{string.Join(" and ", clash.Select(e => e.Path))} would share the export '{clash.Key}'.");
        foreach (string group in GroupsNamedLikeASetting([.. exports, .. slots]))
            at.Error(GroupNamedLikeASetting, group, $"The group '{group}' has the name of the setting '{group}'.");
        var conditions = ConditionsOf(exports, at);
        diagnostics.AddRange(problems);
        if (problems.HasErrors) return null;

        var b = new StringBuilder();
        b.Append(GeneratedFile.CsHeader).Append('\n');
        b.Append("#nullable enable\n");
        b.Append("using Godot;\n");
        b.Append("using GodotRL.Diagnostics;\n");
        b.Append("using static GodotRL.ConfigLeaves;\n");
        b.Append('\n');
        b.Append("namespace GodotRL;\n");
        b.Append('\n');
        b.Append("/// <summary>").Append(Xml(kind.Label)).Append(": the Inspector face of <see cref=\"").Append(TypeName(kind.ConfigType))
            .Append("\"/>, generated from its [Hyper] properties.</summary>\n");
        b.Append("[GlobalClass]\n");
        b.Append("public partial class ").Append(kind.LeafName).Append(" : ").Append(kind.LeafBase).Append('\n');
        b.Append("{\n");

        string? openGroup = null;
        var members = exports.Cast<LeafMember>().Concat(slots).ToList();
        foreach (var group in members.Select(m => m.Group).Distinct().OrderBy(g => g is null ? 0 : 1))
            foreach (var member in members.Where(m => m.Group == group))
            {
                string? opens = group != openGroup ? group : null;
                if (member is Export export) AppendExport(b, export, opens, conditions.Any(c => c.Setting == export));
                else AppendSlot(b, (SlotExport)member, opens);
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
                if (s.Shape is { } endFactor) b.Append(" = ").Append(ShapeLiteral(endFactor)).Append(';');
                b.Append('\n');
            }
        }

        var enums = exports.Where(e => e.Entry.Kind == HyperKind.Enum).ToList();
        if (conditions.Count > 0 || enums.Count > 0) AppendValidateProperty(b, conditions, enums);

        b.Append('\n');
        b.Append("    protected override ").Append(TypeName(kind.ConfigType)).Append(" CreateCore(DiagnosticList diagnostics) => new()\n");
        AppendInitializer(b, exports, slots, [], "    ");
        b.Append(";\n");
        b.Append("}\n");
        return new GeneratedFile($"{folder}/{kind.LeafName}.cs", b.ToString());
    }

    static IEnumerable<string> GroupsNamedLikeASetting(IReadOnlyList<LeafMember> members) =>
        members.Select(m => m.Group).OfType<string>().Distinct().Intersect(members.Select(m => m.Name), StringComparer.Ordinal);

    /// <summary>One export: its entry, and for a schedule its start value and, when it decays linearly, the end factor.</summary>
    sealed record Export(HyperEntry Entry, (double Start, double? Shape)? Schedule) : LeafMember
    {
        public override string Name => Entry.Property.Name;
        public override string? Group => Entry.Group;
        public double? Shape => Schedule?.Shape;
    }

    /// <summary>A slot's export, and the settings its default kind has that differ from that kind's own defaults, as export assignments.</summary>
    sealed record SlotExport(SlotEntry Slot, IReadOnlyList<(string Name, string Literal)> Overrides, Type Owner) : LeafMember
    {
        public override string Name => Slot.Property.Name;
        public override string? Group => Slot.Group;
    }

    abstract record LeafMember
    {
        public abstract string Name { get; }
        public abstract string? Group { get; }
    }

    /// <summary>An export shown only while <see cref="Setting"/> holds <see cref="Value"/> (<see cref="ShownWhenAttribute"/>).</summary>
    sealed record ShownCondition(Export Shown, Export Setting, object Value);

    /// <summary>Every <see cref="ShownWhenAttribute"/> of the exports; one that names no bool or enum export of the leaf, or a value of another type, is an error.</summary>
    static List<ShownCondition> ConditionsOf(List<Export> exports, DiagnosticList problems)
    {
        var conditions = new List<ShownCondition>();
        foreach (var export in exports)
        {
            if (export.Entry.Property.GetCustomAttribute<ShownWhenAttribute>() is not { } shown) continue;
            var setting = exports.FirstOrDefault(e => e.Name == shown.Setting && e != export);
            if (setting is null || setting.Entry.Kind is not (HyperKind.Bool or HyperKind.Enum) || setting.Entry.IsOptional)
                problems.Error(BadShownWhen, export.Entry.Path, $"'{shown.Setting}' is not a bool or enum setting of this config.");
            else if (shown.Value?.GetType() != setting.Entry.ValueType)
                problems.Error(BadShownWhen, export.Entry.Path, $"{shown.Value} is not a value of {setting.Entry.Path} ({setting.Entry.ValueType.Name}).");
            else conditions.Add(new ShownCondition(export, setting, shown.Value));
        }
        return conditions;
    }

    /// <summary>
    /// <c>_ValidateProperty</c>: each enum export's values spelled out, and each conditional export (and its <c>Use…</c>
    /// toggle) hidden while its setting holds another value.
    /// </summary>
    static void AppendValidateProperty(StringBuilder b, List<ShownCondition> conditions, List<Export> enums)
    {
        b.Append('\n');
        b.Append("    /// <summary>Spells out the values of each enum setting and hides each setting while the setting it is shown for holds another value.</summary>\n");
        b.Append("    public override void _ValidateProperty(global::Godot.Collections.Dictionary property)\n");
        b.Append("    {\n");
        b.Append("        base._ValidateProperty(property);\n");
        b.Append("        var name = property[\"name\"].AsStringName();\n");
        foreach (var e in enums)
            b.Append("        if (name == PropertyName.").Append(e.Name).Append(") SpellEnumNames(property);\n");
        foreach (var c in conditions)
        {
            var names = c.Shown.Entry.IsOptional ? new[] { "Use" + c.Shown.Name, c.Shown.Name } : new[] { c.Shown.Name };
            string test = string.Join(" || ", names.Select(n => $"name == PropertyName.{n}"));
            if (names.Length > 1) test = "(" + test + ")";
            b.Append("        if (").Append(test).Append(" && ").Append(c.Setting.Name).Append(" != ").Append(Literal(c.Setting.Entry, c.Value))
                .Append(") HideInInspector(property);\n");
        }
        b.Append("    }\n");
    }

    /// <summary>The slot's default kind written as the export assignments its leaf needs: only what differs from the kind's own defaults.</summary>
    static IReadOnlyList<(string Name, string Literal)> OverridesOf(SlotEntry slot, DiagnosticList problems)
    {
        var overrides = new List<(string Name, string Literal)>();
        foreach (var entry in ConfigSchema.Of(slot.Default.GetType()).Entries)
        {
            var own = Assignments(entry, entry.Default, problems).ToDictionary(a => a.Name, a => a.Literal);
            overrides.AddRange(Assignments(entry, entry.Get(slot.Default), problems).Where(a => !own.TryGetValue(a.Name, out var literal) || literal != a.Literal));
        }
        return overrides;
    }

    /// <summary>What the leaf's exports hold for <paramref name="value"/> of <paramref name="entry"/>: its value, the toggle of an optional, the shape of a schedule.</summary>
    static IEnumerable<(string Name, string Literal)> Assignments(HyperEntry entry, object? value, DiagnosticList problems)
    {
        string name = entry.Property.Name;
        if (entry.Kind == HyperKind.Schedule)
        {
            var schedule = ScheduleOf(entry, value, problems);
            yield return (name, Literal(entry, schedule?.Start));
            yield return (name + "Schedule", schedule?.Shape is { } endFactor ? ShapeLiteral(endFactor) : "null");
            yield break;
        }
        if (entry.IsOptional) yield return ("Use" + name, value is null ? "false" : "true");
        if (value is not null || !entry.IsOptional) yield return (name, Literal(entry, value));
    }

    static string ShapeLiteral(double endFactor) => "new RLLinearSchedule { EndFactor = " + Double(endFactor) + " }";

    static (double Start, double? Shape)? ScheduleOf(HyperEntry entry, object? value, DiagnosticList problems)
    {
        if (entry.Kind != HyperKind.Schedule) return null;
        switch (value)
        {
            case ConstantSchedule c:
                return (c.Value, null);
            case LinearSchedule l when l.Start != 0:
                return (l.Start, l.End / l.Start);
            case LinearSchedule { End: 0 }:
                return (0, null);
            default:
                problems.Error(ScheduleDefault, entry.Path,
                    $"The default {value?.GetType().Name ?? "null"} cannot be shown in the Inspector; use a constant or a linear schedule from a non-zero start.");
                return null;
        }
    }

    /// <summary>
    /// A member's lines: doc comment, the group it opens (if any), the export. A setting another export is shown for keeps
    /// its value in a field and refreshes the Inspector when it changes.
    /// </summary>
    static void AppendExport(StringBuilder b, Export export, string? opensGroup, bool refreshes)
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
        b.Append("    ").Append(ExportAttribute(export)).Append(" public ").Append(ExportType(e)).Append(' ').Append(export.Name);
        if (!refreshes)
        {
            b.Append(" { get; set; } = ").Append(DefaultLiteral(export)).Append(";\n");
            return;
        }
        string field = "_" + char.ToLowerInvariant(export.Name[0]) + export.Name[1..];
        b.Append('\n');
        b.Append("    {\n");
        b.Append("        get => ").Append(field).Append(";\n");
        b.Append("        set\n");
        b.Append("        {\n");
        b.Append("            ").Append(field).Append(" = value;\n");
        b.Append("            RefreshInspector(this);\n");
        b.Append("        }\n");
        b.Append("    }\n");
        b.Append("    ").Append(ExportType(e)).Append(' ').Append(field).Append(" = ").Append(DefaultLiteral(export)).Append(";\n");
    }

    /// <summary>A slot's lines: doc comment, the group it opens (if any), and the resource export holding the default kind.</summary>
    static void AppendSlot(StringBuilder b, SlotExport slot, string? opensGroup)
    {
        string kindLeaf = "RL" + slot.Slot.Default.GetType().Name;
        b.Append("    /// <summary>").Append(Xml(slot.Slot.Attribute.Help ?? slot.Slot.Label)).Append("</summary>\n");
        AppendGroup(b, opensGroup);
        b.Append("    [Export] public RL").Append(slot.Slot.SlotType.Name).Append("? ").Append(slot.Name).Append(" { get; set; } = new ").Append(kindLeaf);
        if (slot.Overrides.Count == 0) b.Append("();\n");
        else b.Append(" { ").Append(string.Join(", ", slot.Overrides.Select(o => $"{o.Name} = {o.Literal}"))).Append(" };\n");
    }

    static void AppendGroup(StringBuilder b, string? group)
    {
        if (group is not null) b.Append("    [ExportGroup(\"").Append(group).Append("\")]\n");
    }

    static void AppendInitializer(StringBuilder b, List<Export> exports, List<SlotExport> slots, IReadOnlyList<System.Reflection.PropertyInfo> parts, string indent)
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
            AppendInitializer(b, exports, slots, [.. parts, part], inner);
            b.Append(",\n");
        }
        if (parts.Count == 0)
            foreach (var slot in slots)
                b.Append(inner).Append(slot.Name).Append(" = SlotOf(").Append(slot.Name).Append(", new ").Append(TypeName(slot.Owner))
                    .Append("().").Append(slot.Name).Append(", diagnostics, nameof(").Append(slot.Name).Append(")),\n");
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

    static string ExportAttribute(Export export)
    {
        var e = export.Entry;
        if (e.Kind is HyperKind.Bool or HyperKind.Enum) return "[Export]";
        return e.Kind is HyperKind.Int or HyperKind.Long ? WholeExport(e.Attribute) : FractionExport(e.Attribute, export.Schedule?.Start ?? e.Default ?? 0);
    }

    static string WholeExport(HyperAttribute a)
    {
        double high = HighEnd(a);
        return double.IsFinite(a.Min) && double.IsFinite(high) ? RangeExport(a, a.Min, high, 1) : "[Export]";
    }

    /// <summary>
    /// Godot rounds what it shows and takes to the export's step (0.001 without one), so every fraction gets a step its
    /// default fits. An end the setting does not limit is open, and the slider is left out: it has no range to show.
    /// </summary>
    static string FractionExport(HyperAttribute a, object shown)
    {
        double high = HighEnd(a);
        if (double.IsFinite(a.Min) && double.IsFinite(high))
            return RangeExport(a, a.Min, high, Math.Min(StepFor(a.Min, high, a.Log), LastDigitOf(shown)));
        double step = Math.Min(StepWithoutRange, LastDigitOf(shown));
        double low = double.IsFinite(a.Min) ? a.Min : double.IsFinite(high) ? high - 1 : 0;
        return RangeExport(a, low, double.IsFinite(high) ? high : low + 1, step, hasSlider: false);
    }

    static double HighEnd(HyperAttribute a) => double.IsFinite(a.Max) ? a.Max : a.SoftMax;

    static string RangeExport(HyperAttribute a, double low, double high, double step, bool hasSlider = true)
    {
        var parts = new List<string> { Number(low), Number(high), Number(step) };
        if (!double.IsFinite(a.Min)) parts.Add("or_less");
        if (!double.IsFinite(a.Max)) parts.Add("or_greater");
        if (!hasSlider) parts.Add("hide_control");
        else if (a.Log) parts.Add("exp");
        return $"[Export(PropertyHint.Range, \"{string.Join(",", parts)}\")]";
    }

    /// <summary>The place of the last digit <paramref name="number"/> is written with: 0.00001 for 0.00012.</summary>
    static double LastDigitOf(object number)
    {
        string[] written = Convert.ToString(number, CultureInfo.InvariantCulture)!.Split('E');
        int point = written[0].IndexOf('.');
        int decimals = point < 0 ? 0 : written[0].Length - point - 1;
        int exponent = written.Length > 1 ? int.Parse(written[1], CultureInfo.InvariantCulture) : 0;
        return Math.Pow(10, exponent - decimals);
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

    static string DefaultLiteral(Export export) =>
        Literal(export.Entry, export.Entry.Kind == HyperKind.Schedule ? export.Schedule!.Value.Start : export.Entry.Default);

    /// <summary>C# source for <paramref name="value"/> of <paramref name="e"/>'s export; an unset optional shows its fallback.</summary>
    static string Literal(HyperEntry e, object? value)
    {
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
