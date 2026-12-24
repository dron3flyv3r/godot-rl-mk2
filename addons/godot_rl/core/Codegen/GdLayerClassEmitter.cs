using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using Module = GodotRL.NN.Module;
using GodotRL.Config;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.NN.Graphs;
using GodotRL.NN.Layers;
using GodotRL.Tensors;

namespace GodotRL.Codegen;

/// <summary>
/// Writes one GDScript layer class per one-input <see cref="LayerType"/> (<c>RLLinear</c>, <c>RLConv2D</c>, …): what a
/// network script makes in <c>_build()</c>. The class is named after the settings record (<c>Conv2DSettings</c> →
/// <c>RLConv2D</c>); its constructor takes the record's fields (<see cref="SettingsJson.Fields"/>) in declaration order
/// with the same defaults, and <c>_rl_settings()</c> gives them in node form as <see cref="SettingsJson"/> writes them:
/// required fields always, the others when they differ from their default. Layer types with no input or several
/// (<c>binary</c>, <c>concat</c>, <c>constant</c>) are reached through RLTensor's ops or added by the plugin.
/// Built-in layers go to <c>runtime/network/generated</c> (Plugin target), outside layers to
/// <c>godot_rl_generated/networks</c> (Project target).
/// </summary>
public sealed class GdLayerClassEmitter : CodegenEmitter
{
    internal const string PluginFolder = "addons/godot_rl/runtime/network/generated";
    internal const string ProjectFolder = "godot_rl_generated/networks";
    const string SettingsSuffix = "Settings";

    public static readonly DiagnosticCode UnsupportedSetting = new("codegen.unsupported_layer_setting", Severity.Error,
        "A layer's settings record has a field a GDScript layer class cannot hold, so the layer has no GDScript class.",
        "Give layer settings int, float, bool, string, enum or op (OpKind, RLOpKind in GDScript) fields.");
    public static readonly DiagnosticCode ReservedSettingName = new("codegen.reserved_layer_setting", Severity.Error,
        "A layer setting's GDScript name is a GDScript keyword or a member every layer class has.",
        "Rename the setting.");
    public static readonly DiagnosticCode ClassCollision = new("codegen.layer_class_collision", Severity.Error,
        "Two layer types would get the same GDScript class, because their settings records have the same name.",
        "Rename one of the settings records: the GDScript class is named after it.");

    /// <summary>Names a setting cannot take: GDScript keywords and constants, and members of RLLayer, RLModule and Object.</summary>
    static readonly HashSet<string> Reserved = new(StringComparer.Ordinal)
    {
        "and", "as", "assert", "await", "break", "breakpoint", "class", "class_name", "const", "continue", "elif", "else",
        "enum", "extends", "false", "for", "func", "if", "in", "is", "match", "namespace", "not", "null", "or", "pass",
        "preload", "return", "self", "signal", "static", "super", "trait", "true", "var", "void", "when", "while", "yield",
        "INF", "NAN", "PI", "TAU",
        "forward", "call", "callv", "connect", "disconnect", "emit_signal", "free", "get", "get_class", "get_meta",
        "get_script", "notification", "set", "set_meta", "set_script", "reference", "unreference",
    };

    public override string Id => "gd_layer_classes";

    /// <summary>Whether a layer type gets a GDScript class: it takes exactly one input.</summary>
    public static bool HasClass(LayerType layer) => layer.MinInputs == 1 && layer.MaxInputs == 1;

    /// <summary><c>Conv2DSettings</c> → <c>RLConv2D</c>; the C# twin is the same name without <c>RL</c>.</summary>
    public static string ClassName(LayerType layer)
    {
        string name = layer.SettingsType.Name;
        return "RL" + (name.EndsWith(SettingsSuffix, StringComparison.Ordinal) && name.Length > SettingsSuffix.Length
            ? name[..^SettingsSuffix.Length] : name);
    }

    /// <summary>The script's file name, from the layer id (<c>max_pool2d</c> → <c>rl_max_pool2d.gd</c>).</summary>
    public static string FileName(LayerType layer) => "rl_" + NetworkGraph.IdFor(layer.Id) + ".gd";

    /// <summary>The settings fields a layer class takes, in constructor order (<see cref="SettingsJson.Fields"/>).</summary>
    public static IReadOnlyList<SettingsField> Fields(LayerType layer) => SettingsJson.Of(layer.SettingsType).Fields();

    /// <summary>A setting's member and constructor argument name (<c>KernelHeight</c> → <c>kernel_height</c>).</summary>
    public static string MemberName(SettingsField field) => Module.SnakeCase(field.Property.Name);

    public override IEnumerable<GeneratedFile> Emit(GenerateTarget target, string projectRoot, DiagnosticList diagnostics) =>
        Emit(Catalog<LayerType>.All, target == GenerateTarget.Plugin, diagnostics);

    /// <summary>
    /// The classes of the built-in (<paramref name="builtin"/>) or outside layers among <paramref name="all"/>. Layers whose
    /// classes would share a name get none (reported when one of them is of the side asked for).
    /// </summary>
    internal static IEnumerable<GeneratedFile> Emit(IEnumerable<LayerType> all, bool builtin, DiagnosticList diagnostics)
    {
        string folder = builtin ? PluginFolder : ProjectFolder;
        var layers = all.Where(HasClass).ToArray();
        var clashing = layers.GroupBy(ClassName, StringComparer.Ordinal).Where(g => g.Count() > 1).ToArray();
        foreach (var clash in clashing.Where(g => g.Any(l => l.IsBuiltin == builtin)))
            diagnostics.Error(ClassCollision, clash.Key, $"The layers {string.Join(" and ", clash.Select(l => l.Id))} would share the class {clash.Key}.");
        var skipped = clashing.SelectMany(g => g).ToHashSet();
        foreach (var layer in layers.Where(l => l.IsBuiltin == builtin && !skipped.Contains(l)))
            if (Emit(layer, folder, diagnostics) is { } file) yield return file;
    }

    /// <summary>The class of <paramref name="layer"/> in <paramref name="folder"/>; null when a field cannot be expressed (reported).</summary>
    internal static GeneratedFile? Emit(LayerType layer, string folder, DiagnosticList diagnostics)
    {
        var at = diagnostics.Under(layer.Id);
        var fields = new List<GdField>();
        var settings = Fields(layer);
        foreach (var field in settings)
        {
            string name = MemberName(field);
            if (Reserved.Contains(name))
            {
                at.Error(ReservedSettingName, name, $"The setting {field.Property.Name} would be the GDScript member '{name}'.");
                continue;
            }
            if (GdField.Of(field, name) is { } gd) fields.Add(gd);
            else at.Error(UnsupportedSetting, name, $"{field.Property.PropertyType.Name} has no GDScript form.");
        }
        if (fields.Count != settings.Count) return null;
        return new GeneratedFile($"{folder}/{FileName(layer)}", Render(layer, fields));
    }

    static string Render(LayerType layer, IReadOnlyList<GdField> fields)
    {
        var b = new StringBuilder();
        b.Append(GeneratedFile.GdHeader).Append('\n');
        b.Append("@tool\n");
        b.Append("class_name ").Append(ClassName(layer)).Append('\n');
        b.Append("extends RLLayer\n");
        b.Append("## A ").Append(layer.Label).Append(" layer of a network script. Make it in _build() with its output sizes and\n");
        b.Append("## settings only: its input sizes come from the observations.\n");
        b.Append("##\n");
        b.Append("## The layer ").Append(GdText.Name(layer.Id)).Append(", generated from ").Append(layer.SettingsType.FullName).Append(".\n");
        var enums = fields.Select(f => f.Enum).OfType<Type>().Distinct().ToArray();
        foreach (var type in enums) AppendEnum(b, type);
        if (fields.Count > 0) b.Append('\n');
        foreach (var field in fields)
        {
            if (field.Help is { } help) b.Append("## ").Append(help).Append('\n');
            b.Append("var ").Append(field.Name).Append(": ").Append(field.Type).Append('\n');
        }
        b.Append("\n\n");
        b.Append("## Makes the layer; call it in _build().\n");
        b.Append("func _init(").Append(string.Join(", ", fields.Select(f => f.Parameter))).Append(") -> void:\n");
        foreach (var field in fields) b.Append('\t').Append(field.Name).Append(" = ").Append(field.Name).Append("_\n");
        if (fields.Count == 0) b.Append("\tpass\n");
        b.Append("\n\n");
        b.Append("func _rl_op() -> StringName:\n");
        b.Append("\treturn ").Append(GdText.Name(layer.Id)).Append('\n');
        b.Append("\n\n");
        b.Append("func _rl_settings() -> Dictionary:\n");
        b.Append("\tvar fields := {}\n");
        foreach (var field in fields) field.AppendWrite(b);
        b.Append("\treturn fields\n");
        return b.ToString();
    }

    static void AppendEnum(StringBuilder b, Type type)
    {
        b.Append("\n## The choices of ").Append(type.Name).Append(".\n");
        b.Append("##\n");
        b.Append("## Mirrors ").Append(type.FullName).Append(".\n");
        var members = Enum.GetNames(type).Select(name =>
            $"{GdText.Upper(name)} = {Convert.ToInt64(Enum.Parse(type, name), CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture)}");
        b.Append("enum ").Append(GdField.EnumName(type)).Append(" { ").Append(string.Join(", ", members)).Append(" }\n");
        b.Append("const ").Append(GdField.KeysConst(type)).Append(" := {");
        b.Append(string.Join(", ", Enum.GetNames(type).Select(name => $"{GdField.EnumName(type)}.{GdText.Upper(name)}: \"{Module.SnakeCase(name)}\"")));
        b.Append("}\n");
    }

    /// <summary>One setting as a GDScript member: its name, type, constructor default and how it is written into the node.</summary>
    sealed record GdField(SettingsField Field, string Name, string Type, Kind Form, Type? Enum)
    {
        public string? Help => Field.Property.GetCustomAttribute<HyperAttribute>()?.Help ?? OpHelp;

        string? OpHelp => Form != Kind.Op ? null
            : Field.Required ? "The elementwise op of RLOp that every value goes through."
            : "The function applied to the output, an elementwise op of RLOp; null for none.";

        public string Parameter => Field.Required ? $"{Name}_: {Type}" : $"{Name}_: {Type} = {Literal(Field.Default)}";

        /// <summary>With the plugin's prefix: a script does not load when a game has a global class named like an enum in it.</summary>
        public static string EnumName(Type enumType) => enumType.Name.StartsWith("RL", StringComparison.Ordinal) ? enumType.Name : "RL" + enumType.Name;

        public static string KeysConst(Type enumType) => "_" + GdText.Upper(enumType.Name) + "_KEYS";

        public static GdField? Of(SettingsField field, string name)
        {
            var type = Nullable.GetUnderlyingType(field.Property.PropertyType) ?? field.Property.PropertyType;
            if (type == typeof(int)) return new(field, name, "int", Kind.Plain, null);
            if (type == typeof(float) || type == typeof(double)) return new(field, name, "float", Kind.Float, null);
            if (type == typeof(bool)) return new(field, name, "bool", Kind.Plain, null);
            if (type == typeof(string)) return new(field, name, "String", Kind.Plain, null);
            if (type == typeof(OpKind)) return new(field, name, "RLOpKind", Kind.Op, null);
            if (type.IsEnum) return new(field, name, EnumName(type), Kind.Enum, type);
            return null;
        }

        string Literal(object? value) => Form switch
        {
            Kind.Op => value is OpKind op ? OpLiteral(op) : "null",
            Kind.Enum => $"{EnumName(Enum!)}.{GdText.Upper(value!.ToString()!)}",
            _ => value is null ? "\"\"" : GdText.Literal(value),
        };

        string Value => Form switch
        {
            Kind.Op => $"String({Name}.id)",
            Kind.Enum => $"{KeysConst(Enum!)}[{Name}]",
            _ => Name,
        };

        /// <summary>A built-in network op by its RLOp member, any other by its id.</summary>
        static string OpLiteral(OpKind op) =>
            op.IsBuiltin && op.Family is OpFamily.Map or OpFamily.Binary ? "RLOp." + GdText.Upper(op.Id) : $"RLOpKind.named({GdText.Name(op.Id)})";

        public void AppendWrite(StringBuilder b)
        {
            string set = $"fields[\"{Field.Key}\"] = {Value}\n";
            if (Field.Required)
            {
                b.Append('\t').Append(set);
                return;
            }
            string differs = Form switch
            {
                Kind.Float => $"_rl_float_differs({Name}, {Literal(Field.Default)})",
                Kind.Op => $"RLOpKind.id_of({Name}) != {GdText.Name((Field.Default as OpKind)?.Id ?? "")}",
                _ => $"{Name} != {Literal(Field.Default)}",
            };
            b.Append("\tif ").Append(differs).Append(":\n");
            b.Append("\t\t").Append(set);
        }
    }

    enum Kind { Plain, Float, Op, Enum }
}
