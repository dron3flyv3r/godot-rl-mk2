using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using GodotRL.Diagnostics;
using GodotRL.Keys;

namespace GodotRL.Config;

public static class ConfigCodes
{
    public static readonly DiagnosticCode OutOfRange = new("config.out_of_range");
    public static readonly DiagnosticCode UnknownKey = new("config.unknown_key");
    public static readonly DiagnosticCode BadValue = new("config.bad_value");
    public static readonly DiagnosticCode Deprecated = new("config.deprecated");
    public static readonly DiagnosticCode NullEntry = new("config.null_entry");
    public static readonly DiagnosticCode CrossField = new("config.cross_field");
    /// <summary>A public settable property with neither <c>[Hyper]</c> nor <c>[CodeOnly]</c>.</summary>
    public static readonly DiagnosticCode UndeclaredProperty = new("config.undeclared_property");
    /// <summary>A <c>[Hyper]</c> on a type that is neither a value nor a config part.</summary>
    public static readonly DiagnosticCode BadHyperType = new("config.bad_hyper_type");
}

/// <summary>What a <c>[Hyper]</c> property holds; decides its JSON form, its checks and its Inspector field.</summary>
public enum HyperKind : byte { Bool = 0, Int = 1, Long = 2, Float = 3, Double = 4, Enum = 5, Schedule = 6 }

/// <summary>
/// One <c>[Hyper]</c> property: name (snake_case), the property, its value type (the underlying type of a nullable),
/// the default (from a fresh config), and the attribute. <see cref="Path"/> is the dotted C# path through config parts
/// (<c>Optimizer.LearningRate</c>), the same string diagnostics carry.
/// </summary>
public sealed record HyperEntry(string Name, PropertyInfo Property, Type ValueType, object? Default, HyperAttribute Attribute)
{
    public required string Path { get; init; }
    public required HyperKind Kind { get; init; }
    /// <summary>The part properties from the config down to the record that declares <see cref="Property"/>.</summary>
    public required IReadOnlyList<PropertyInfo> Parts { get; init; }
    /// <summary>The attribute's group, else the nearest part's.</summary>
    public string? Group { get; init; }

    /// <summary>A nullable property: null means the feature is off.</summary>
    public bool IsOptional => Nullable.GetUnderlyingType(Property.PropertyType) is not null;
    public string Label => Attribute.Label ?? KeyName.WordsOf(Property.Name);

    /// <summary>The value in <paramref name="config"/> (reflection: run start, files and the editor, never per tick).</summary>
    public object? Get(object config)
    {
        object? owner = config;
        foreach (var part in Parts) owner = owner is null ? null : part.GetValue(owner);
        return owner is null ? null : Property.GetValue(owner);
    }
}

/// <summary>
/// The schema of a config record, read once by reflection: entries in declaration order (base first, a config
/// part's entries where the part is declared). Drives JSON read/write, validation, the generated Inspector resource,
/// and run-config diffs.
/// </summary>
public sealed class ConfigSchema
{
    static readonly ConcurrentDictionary<Type, ConfigSchema> Cache = new();
    static readonly MethodInfo MemberwiseCloneMethod =
        typeof(object).GetMethod(nameof(MemberwiseClone), BindingFlags.Instance | BindingFlags.NonPublic)!;

    readonly Level _root;

    ConfigSchema(Type type, Level root, DiagnosticList problems)
    {
        Type = type;
        _root = root;
        Problems = problems;
        var entries = new List<HyperEntry>();
        Collect(root, entries);
        Entries = entries;
    }

    public Type Type { get; }
    public IReadOnlyList<HyperEntry> Entries { get; }
    /// <summary>What reading the declarations found wrong (undeclared properties, <c>[Hyper]</c> on unsupported types).</summary>
    public DiagnosticList Problems { get; }

    public static ConfigSchema Of(Type configType) => Cache.GetOrAdd(configType, Read);
    public static ConfigSchema Of<T>() => Of(typeof(T));

    /// <summary>The entry at a dotted path (<c>Optimizer.LearningRate</c>), or null.</summary>
    public HyperEntry? Find(string path)
    {
        foreach (var e in Entries)
            if (e.Path == path) return e;
        return null;
    }

    /// <summary>
    /// The declaration problems, then the declared checks of every entry: a value where one is required, finite
    /// numbers, <c>Min</c>/<c>Max</c>, defined enum values, schedule bounds.
    /// </summary>
    public void Check(object config, DiagnosticList diagnostics)
    {
        RequireType(config);
        diagnostics.AddRange(Problems);
        foreach (var entry in Entries)
        {
            object? value = entry.Get(config);
            if (value is null)
            {
                if (!entry.IsOptional) diagnostics.Error(ConfigCodes.BadValue, entry.Path, $"{entry.Label} needs a value.");
                continue;
            }
            switch (entry.Kind)
            {
                case HyperKind.Bool:
                    break;
                case HyperKind.Enum:
                    if (!Enum.IsDefined(entry.ValueType, value))
                        diagnostics.Error(ConfigCodes.BadValue, entry.Path, $"{entry.Label} is {value}, which is not a {entry.ValueType.Name}.");
                    break;
                case HyperKind.Schedule:
                    var (low, high) = ((Schedule)value).Bounds;
                    CheckNumber(entry, low, diagnostics);
                    if (high != low) CheckNumber(entry, high, diagnostics);
                    break;
                default:
                    CheckNumber(entry, Convert.ToDouble(value, CultureInfo.InvariantCulture), diagnostics);
                    break;
            }
        }
    }

    /// <summary>One JSON object: snake_case names, parts as nested objects, a schedule as a number or its record.</summary>
    public void WriteJson(Utf8JsonWriter w, object config)
    {
        RequireType(config);
        Write(w, _root, config);
    }

    /// <summary>
    /// Starts from <paramref name="defaults"/> (left unchanged) and sets every key present; unknown keys are warnings,
    /// values of the wrong type are errors that keep the default. Ranges are not checked here: call <see cref="Check"/>.
    /// </summary>
    public object ReadJson(JsonElement json, object defaults, DiagnosticList diagnostics)
    {
        RequireType(defaults);
        return Read(json, _root, defaults, "", diagnostics);
    }

    void RequireType(object config)
    {
        if (!Type.IsInstanceOfType(config))
            throw new ArgumentException($"This schema reads {Type.Name}, not {config.GetType().Name}.", nameof(config));
    }

    static void CheckNumber(HyperEntry entry, double value, DiagnosticList diagnostics)
    {
        var a = entry.Attribute;
        if (!double.IsFinite(value))
            diagnostics.Error(ConfigCodes.BadValue, entry.Path, $"{entry.Label} must be a finite number, not {Format(value)}.");
        else if (value < a.Min)
            diagnostics.Error(ConfigCodes.OutOfRange, entry.Path, $"{entry.Label} must be at least {Format(a.Min)}, not {Format(value)}.");
        else if (value > a.Max)
            diagnostics.Error(ConfigCodes.OutOfRange, entry.Path, $"{entry.Label} must be at most {Format(a.Max)}, not {Format(value)}.");
    }

    static string Format(double v) => v.ToString("R", CultureInfo.InvariantCulture);

    // ---- reading the declarations -------------------------------------------------------------------------------

    /// <summary>One record of the config tree: its value entries and its parts, in declaration order.</summary>
    sealed record Level(Type Type, IReadOnlyList<Member> Members);

    /// <summary>A value entry, or a part (a nested config record) with its own level.</summary>
    sealed record Member(PropertyInfo Property, string Name, HyperEntry? Entry, Level? Part);

    static ConfigSchema Read(Type type)
    {
        var problems = new DiagnosticList();
        var root = ReadLevel(type, [], DefaultsOf(type), null, "", problems);
        return new ConfigSchema(type, root, problems);
    }

    static object? DefaultsOf(Type type)
    {
        if (type.IsAbstract || type.GetConstructor(Type.EmptyTypes) is null) return null;
        try { return Activator.CreateInstance(type); }
        catch (TargetInvocationException) { return null; }
    }

    static Level ReadLevel(Type type, IReadOnlyList<PropertyInfo> parts, object? defaults, string? group, string prefix, DiagnosticList problems)
    {
        var members = new List<Member>();
        foreach (var property in PropertiesBaseFirst(type))
        {
            if (property.GetIndexParameters().Length > 0 || property.GetMethod is not { IsPublic: true }) continue;
            if (property.IsDefined(typeof(CodeOnlyAttribute), inherit: true)) continue;
            string path = prefix + property.Name;
            var hyper = property.GetCustomAttribute<HyperAttribute>(inherit: true);
            if (hyper is null)
            {
                if (property.SetMethod is { IsPublic: true })
                    problems.Error(ConfigCodes.UndeclaredProperty, path, "A settable config property needs [Hyper] or [CodeOnly].");
                continue;
            }
            object? value = defaults is null ? null : property.GetValue(defaults);
            var valueType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            if (KindOf(valueType) is { } kind)
            {
                var entry = new HyperEntry(KeyName.SnakeOf(property.Name), property, valueType, value, hyper)
                {
                    Path = path,
                    Kind = kind,
                    Parts = parts,
                    Group = hyper.Group ?? group,
                };
                members.Add(new Member(property, entry.Name, entry, null));
            }
            else if (valueType.IsClass && valueType != typeof(string) && property.SetMethod is not null)
            {
                var part = ReadLevel(valueType, [.. parts, property], value, hyper.Group ?? group, path + ".", problems);
                members.Add(new Member(property, KeyName.SnakeOf(property.Name), null, part));
            }
            else
                problems.Error(ConfigCodes.BadHyperType, path,
                    $"[Hyper] does not take a {valueType.Name}; use a number, bool, enum, Schedule or a config part.");
        }
        return new Level(type, members);
    }

    static HyperKind? KindOf(Type t) =>
        t == typeof(bool) ? HyperKind.Bool
        : t == typeof(int) ? HyperKind.Int
        : t == typeof(long) ? HyperKind.Long
        : t == typeof(float) ? HyperKind.Float
        : t == typeof(double) ? HyperKind.Double
        : t.IsEnum ? HyperKind.Enum
        : typeof(Schedule).IsAssignableFrom(t) ? HyperKind.Schedule
        : null;

    static IEnumerable<PropertyInfo> PropertiesBaseFirst(Type type)
    {
        var chain = new List<Type>();
        for (var t = type; t is not null && t != typeof(object); t = t.BaseType) chain.Add(t);
        chain.Reverse();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var t in chain)
            foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).OrderBy(p => p.MetadataToken))
                if (seen.Add(p.Name)) yield return p;
    }

    static void Collect(Level level, List<HyperEntry> into)
    {
        foreach (var m in level.Members)
            if (m.Entry is not null) into.Add(m.Entry);
            else Collect(m.Part!, into);
    }

    // ---- JSON -----------------------------------------------------------------------------------------------------

    static void Write(Utf8JsonWriter w, Level level, object owner)
    {
        w.WriteStartObject();
        foreach (var m in level.Members)
        {
            w.WritePropertyName(m.Name);
            object? value = m.Property.GetValue(owner);
            if (value is null) w.WriteNullValue();
            else if (m.Part is not null) Write(w, m.Part, value);
            else WriteValue(w, m.Entry!.Kind, value);
        }
        w.WriteEndObject();
    }

    static void WriteValue(Utf8JsonWriter w, HyperKind kind, object value)
    {
        switch (kind)
        {
            case HyperKind.Bool: w.WriteBooleanValue((bool)value); break;
            case HyperKind.Int: w.WriteNumberValue((int)value); break;
            case HyperKind.Long: w.WriteNumberValue((long)value); break;
            case HyperKind.Float: w.WriteNumberValue((float)value); break;
            case HyperKind.Double: w.WriteNumberValue((double)value); break;
            case HyperKind.Enum: w.WriteStringValue(value.ToString()); break;
            case HyperKind.Schedule: ((Schedule)value).WriteJson(w); break;
        }
    }

    static object Read(JsonElement json, Level level, object defaults, string prefix, DiagnosticList diagnostics)
    {
        object result = MemberwiseCloneMethod.Invoke(defaults, null)!;
        if (json.ValueKind != JsonValueKind.Object)
        {
            diagnostics.Error(ConfigCodes.BadValue, prefix.TrimEnd('.'), $"Expected an object, found {json.ValueKind}.");
            return result;
        }
        foreach (var property in json.EnumerateObject())
        {
            var member = level.Members.FirstOrDefault(m => m.Name == property.Name);
            string path = prefix + (member?.Property.Name ?? property.Name);
            if (member is null)
            {
                diagnostics.Warn(ConfigCodes.UnknownKey, path, $"'{property.Name}' is not a setting of {level.Type.Name}; it is ignored.");
                continue;
            }
            if (member.Part is not null)
            {
                var current = member.Property.GetValue(result);
                if (current is null) diagnostics.Error(ConfigCodes.BadValue, path, "This part has no value to start from.");
                else member.Property.SetValue(result, Read(property.Value, member.Part, current, path + ".", diagnostics));
                continue;
            }
            var entry = member.Entry!;
            if (TryReadValue(property.Value, entry, out object? value)) member.Property.SetValue(result, value);
            else diagnostics.Error(ConfigCodes.BadValue, path, $"{entry.Label} cannot be {property.Value.GetRawText()}; the default is kept.");
        }
        return result;
    }

    static bool TryReadValue(JsonElement json, HyperEntry entry, out object? value)
    {
        value = null;
        if (json.ValueKind == JsonValueKind.Null) return entry.IsOptional;
        bool number = json.ValueKind == JsonValueKind.Number;
        switch (entry.Kind)
        {
            case HyperKind.Bool when json.ValueKind is JsonValueKind.True or JsonValueKind.False:
                value = json.GetBoolean();
                return true;
            case HyperKind.Int when number && json.TryGetInt32(out int i):
                value = i;
                return true;
            case HyperKind.Long when number && json.TryGetInt64(out long l):
                value = l;
                return true;
            case HyperKind.Float when number && json.TryGetSingle(out float f):
                value = f;
                return true;
            case HyperKind.Double when number && json.TryGetDouble(out double d):
                value = d;
                return true;
            case HyperKind.Enum when json.ValueKind == JsonValueKind.String
                                     && Enum.TryParse(entry.ValueType, json.GetString(), ignoreCase: false, out var e)
                                     && Enum.IsDefined(entry.ValueType, e!):
                value = e;
                return true;
            case HyperKind.Schedule:
                value = Schedule.ReadJson(json);
                return value is not null;
            default:
                return false;
        }
    }
}
