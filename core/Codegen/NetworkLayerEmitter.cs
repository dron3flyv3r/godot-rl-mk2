using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.NN.Layers;
using GodotRL.NN.Networks;

namespace GodotRL.Codegen;

/// <summary>
/// Writes the network script class of every <see cref="LayerType"/> (<c>Linear</c>, <c>Conv2D</c>, an outside
/// <c>Prelu</c>): named after its settings record (<c>LinearSettings</c> → <c>Linear</c>), in
/// <see cref="NetworkLayer"/>'s namespace, with one constructor argument per settings field in the record's order (its
/// constructor's parameters, then its other init properties), then the caller's file and line for
/// <see cref="NetworkLayer.Source"/>. Built-in layers go to the plugin, outside ones to the project.
/// </summary>
public sealed class NetworkLayerEmitter : CodegenEmitter
{
    internal const string PluginFolder = "addons/godot_rl/core/NN/Networks/Generated";
    internal const string ProjectFolder = "godot_rl_generated/networks";
    const string SettingsSuffix = "Settings";

    /// <summary>The C# keywords an argument name must not be (written with '@').</summary>
    static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue",
        "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally",
        "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params", "private", "protected",
        "public", "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string",
        "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
        "using", "virtual", "void", "volatile", "while",
    };

    public static readonly DiagnosticCode NameCollision = new("codegen.layer_name_collision", Severity.Error,
        "Two layer types, or a layer type and a network class, would get the same network class name.",
        "Rename one of the settings records (the class is named after it, without 'Settings').");
    public static readonly DiagnosticCode Unsupported = new("codegen.layer_unsupported", Severity.Error,
        "A layer's settings record cannot be written as a network class constructor.",
        "Make the settings record public, with a public constructor and defaults of a number, bool, enum, string or null.");

    public override string Id => "network_layers";

    public override IEnumerable<GeneratedFile> Emit(GenerateTarget target, string projectRoot, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        bool builtin = target == GenerateTarget.Plugin;
        var taken = TakenNames(diagnostics);
        foreach (var layer in Catalog<LayerType>.All.Where(l => l.IsBuiltin == builtin))
        {
            if (taken[ClassName(layer.SettingsType)] != layer.SettingsType) continue;
            if (Emit(layer, builtin ? PluginFolder : ProjectFolder, diagnostics) is { } file) yield return file;
        }
    }

    /// <summary>The network class name of a settings record: its name without <c>Settings</c>.</summary>
    public static string ClassName(Type settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        string name = settings.Name;
        return name.EndsWith(SettingsSuffix, StringComparison.Ordinal) && name.Length > SettingsSuffix.Length
            ? name[..^SettingsSuffix.Length] : name + "Layer";
    }

    /// <summary>Each class name with the settings it belongs to; a name two layers or a hand-written network type would share is reported and kept by none.</summary>
    static Dictionary<string, Type?> TakenNames(DiagnosticList diagnostics)
    {
        var taken = new Dictionary<string, Type?>(StringComparer.Ordinal);
        foreach (var type in typeof(NetworkLayer).Assembly.GetTypes())
            if (type.Namespace == typeof(NetworkLayer).Namespace && !type.IsNested && !type.Name.Contains('<') && GeneratedFor(type) is null)
                taken[type.Name.Split('`')[0]] = null;
        foreach (var layer in Catalog<LayerType>.All)
        {
            string name = ClassName(layer.SettingsType);
            if (!taken.TryGetValue(name, out var owner)) taken[name] = layer.SettingsType;
            else if (owner != layer.SettingsType)
            {
                diagnostics.Error(NameCollision, layer.Id,
                    $"The layer '{layer.Id}' would get the network class '{name}', which {(owner is null ? "a network type" : "the settings " + owner.FullName)} has.");
                taken[name] = null;
            }
        }
        return taken;
    }

    /// <summary>The settings a generated class is for (it extends <c>NetworkLayer&lt;TSettings&gt;</c>); null for any other type.</summary>
    static Type? GeneratedFor(Type type) =>
        type.BaseType is { IsGenericType: true } b && b.GetGenericTypeDefinition() == typeof(NetworkLayer<>) ? b.GetGenericArguments()[0] : null;

    internal static GeneratedFile? Emit(LayerType layer, string folder, DiagnosticList diagnostics)
    {
        var settings = layer.SettingsType;
        var problems = diagnostics.Under(layer.Id);
        var arguments = ArgumentsOf(settings, problems);
        if (arguments is null) return null;
        string name = ClassName(settings);
        string settingsName = TypeName(settings);

        var b = new StringBuilder();
        b.Append(GeneratedFile.CsHeader).Append('\n');
        b.Append("#nullable enable\n");
        b.Append("using System.Runtime.CompilerServices;\n");
        b.Append('\n');
        b.Append("namespace ").Append(typeof(NetworkLayer).Namespace).Append(";\n");
        b.Append('\n');
        b.Append("/// <summary>The <c>").Append(Xml(layer.Id)).Append("</c> layer (").Append(Xml(layer.Label))
            .Append(") in a network script: one node per call, with these settings. Input sizes are found when the network is traced.</summary>\n");
        b.Append("public sealed class ").Append(name).Append(" : NetworkLayer<").Append(settingsName).Append(">\n");
        b.Append("{\n");
        b.Append("    public ").Append(name).Append('(');
        foreach (var argument in arguments)
        {
            b.Append(argument.Type).Append(' ').Append(argument.Name);
            if (argument.Default is { } literal) b.Append(" = ").Append(literal);
            b.Append(", ");
        }
        b.Append("[CallerFilePath] string callerFile = \"\", [CallerLineNumber] int callerLine = 0)\n");
        b.Append("        : base(new ").Append(settingsName).Append('(')
            .Append(string.Join(", ", arguments.Where(a => !a.IsInit).Select(a => a.Name))).Append(')');
        var inits = arguments.Where(a => a.IsInit).ToArray();
        if (inits.Length > 0) b.Append(" { ").Append(string.Join(", ", inits.Select(a => a.Property + " = " + a.Name))).Append(" }");
        b.Append(", SourceAt(callerFile, callerLine)) { }\n");
        b.Append("}\n");
        return new GeneratedFile($"{folder}/{name}.cs", b.ToString());
    }

    /// <summary>One constructor argument: the settings field it sets, its C# type, name and default literal (null: required).</summary>
    sealed record Argument(string Property, string Type, string Name, string? Default, bool IsInit);

    /// <summary>The record's widest public constructor's parameters, then its init-only properties no parameter sets; null when one cannot be written.</summary>
    static List<Argument>? ArgumentsOf(Type settings, DiagnosticList problems)
    {
        if (!settings.IsPublic && !settings.IsNestedPublic)
        {
            problems.Error(Unsupported, settings.Name, $"{settings.FullName} is not public.");
            return null;
        }
        var constructor = settings.GetConstructors()
            .Where(c => !(c.GetParameters() is [var only] && only.ParameterType == settings))
            .OrderByDescending(c => c.GetParameters().Length).FirstOrDefault();
        if (constructor is null)
        {
            problems.Error(Unsupported, settings.Name, $"{settings.FullName} has no public constructor.");
            return null;
        }
        var nullability = new NullabilityInfoContext();
        var arguments = new List<Argument>();
        var parameters = constructor.GetParameters();
        foreach (var p in parameters)
        {
            string? literal = p.HasDefaultValue ? Literal(p.DefaultValue, p.ParameterType, problems, p.Name!) : null;
            if (p.HasDefaultValue && literal is null) return null;
            arguments.Add(new Argument(Pascal(p.Name!), TypeName(p.ParameterType, nullability.Create(p)), ArgumentName(p.Name!), literal, false));
        }
        var inits = settings.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Where(p => IsInitOnly(p) && parameters.All(c => !string.Equals(c.Name, p.Name, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(p => p.MetadataToken).ToArray();
        if (inits.Length == 0) return arguments;
        var defaults = DefaultInstance(constructor, parameters, problems, settings);
        if (defaults is null) return null;
        foreach (var p in inits)
        {
            string? literal = Literal(p.GetValue(defaults), p.PropertyType, problems, p.Name);
            if (literal is null) return null;
            arguments.Add(new Argument(p.Name, TypeName(p.PropertyType, nullability.Create(p)), ArgumentName(p.Name), literal, true));
        }
        return arguments;
    }

    static bool IsInitOnly(PropertyInfo property) =>
        property.SetMethod is { IsPublic: true } set && set.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit));

    /// <summary>The record built from its defaults (required parameters as their type's default), to read its init properties' defaults.</summary>
    static object? DefaultInstance(ConstructorInfo constructor, ParameterInfo[] parameters, DiagnosticList problems, Type settings)
    {
        try
        {
            return constructor.Invoke(parameters.Select(p => p.HasDefaultValue ? p.DefaultValue
                : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray());
        }
        catch (TargetInvocationException e)
        {
            problems.Error(Unsupported, settings.Name, $"{settings.Name} cannot be built from its defaults to read its init properties: {e.InnerException?.Message}");
            return null;
        }
    }

    static string? Literal(object? value, Type type, DiagnosticList problems, string name)
    {
        var underlying = Nullable.GetUnderlyingType(type) ?? type;
        switch (value)
        {
            case null: return "null";
            case bool flag: return flag ? "true" : "false";
            case string text: return SymbolDisplay(text);
            case float f: return float.IsPositiveInfinity(f) ? "float.PositiveInfinity" : float.IsNegativeInfinity(f) ? "float.NegativeInfinity"
                : float.IsNaN(f) ? "float.NaN" : f.ToString("R", CultureInfo.InvariantCulture) + "f";
            case double d: return double.IsPositiveInfinity(d) ? "double.PositiveInfinity" : double.IsNegativeInfinity(d) ? "double.NegativeInfinity"
                : double.IsNaN(d) ? "double.NaN" : d.ToString("R", CultureInfo.InvariantCulture) + "d";
            case int or long or short or byte:
                if (underlying.IsEnum) return EnumLiteral(underlying, value);
                return Convert.ToString(value, CultureInfo.InvariantCulture) + (value is long ? "L" : "");
            case Enum: return EnumLiteral(underlying, value);
        }
        problems.Error(Unsupported, name, $"The default of '{name}' ({value}) cannot be written in code.");
        return null;
    }

    static string EnumLiteral(Type type, object value) =>
        Enum.GetName(type, value) is { } member ? TypeName(type) + "." + member
            : "(" + TypeName(type) + ")" + Convert.ToString(Convert.ToInt64(value, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    static string SymbolDisplay(string text) => "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n") + "\"";

    static string TypeName(Type type, NullabilityInfo nullability) =>
        Nullable.GetUnderlyingType(type) is { } inner ? TypeName(inner) + "?"
        : TypeName(type) + (!type.IsValueType && nullability.WriteState == NullabilityState.Nullable ? "?" : "");

    static string TypeName(Type type) =>
        type == typeof(int) ? "int" : type == typeof(float) ? "float" : type == typeof(double) ? "double" : type == typeof(bool) ? "bool"
        : type == typeof(long) ? "long" : type == typeof(string) ? "string"
        : "global::" + type.FullName!.Replace('+', '.');

    static string Pascal(string name) => char.ToUpperInvariant(name[0]) + name[1..];

    static string ArgumentName(string name)
    {
        string camel = char.ToLowerInvariant(name[0]) + name[1..];
        return Keywords.Contains(camel) ? "@" + camel : camel;
    }

    static string Xml(string text) => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
