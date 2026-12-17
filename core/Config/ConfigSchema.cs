using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Keys;

namespace GodotRL.Config;

public static class ConfigCodes
{
    public static readonly DiagnosticCode OutOfRange = new("config.out_of_range", Severity.Error,
        "An algorithm setting is outside its allowed range.",
        "Set it inside the range the message gives.");
    public static readonly DiagnosticCode UnknownKey = new("config.unknown_key", Severity.Warning,
        "A saved config names a setting the algorithm does not have; it is ignored.",
        "Nothing to fix if you renamed or removed the setting; save the config again to drop it.");
    public static readonly DiagnosticCode BadValue = new("config.bad_value", Severity.Error,
        "An algorithm setting has a value it cannot take (empty, not a number, or not one of its options).",
        "Set the setting in the algorithm's Inspector to a valid value.");
    public static readonly DiagnosticCode Deprecated = new("config.deprecated", Severity.Warning,
        "An algorithm setting is deprecated.",
        "Use the setting the message names instead.");
    public static readonly DiagnosticCode NullEntry = new("config.null_entry", Severity.Error,
        "A list in the algorithm config (transforms or loss terms) has an empty entry.",
        "Fill the entry or remove it.");
    public static readonly DiagnosticCode CrossField = new("config.cross_field", Severity.Error,
        "Two algorithm settings do not fit together (for example a buffer smaller than one batch).",
        "Change one of the two settings the message names.");
    /// <summary>A public settable property with neither <c>[Hyper]</c> nor <c>[CodeOnly]</c>.</summary>
    public static readonly DiagnosticCode UndeclaredProperty = new("config.undeclared_property", Severity.Error,
        "A config has a settable property that is neither [Hyper] nor [CodeOnly].",
        "Mark the property [Hyper] (shown and saved) or [CodeOnly] (in code that extends GodotRL).");
    /// <summary>A <c>[Hyper]</c> on a type that is neither a value nor a config part.</summary>
    public static readonly DiagnosticCode BadHyperType = new("config.bad_hyper_type", Severity.Error,
        "A config property marked [Hyper] has a type the Inspector cannot show.",
        "Use a number, bool, enum, Schedule or config part for [Hyper] properties (in code that extends GodotRL).");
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
    /// <summary>The entry belongs to the kind a slot holds by default; another kind in that slot has other entries.</summary>
    public bool InSlot => Parts.Any(ConfigSchema.IsSlot);

    /// <summary>
    /// The value in <paramref name="config"/> (reflection: run start, files and the editor, never per tick); null when a part
    /// is missing or a slot holds a kind without this setting.
    /// </summary>
    public object? Get(object config)
    {
        object? owner = config;
        foreach (var part in Parts) owner = owner is null ? null : part.GetValue(owner);
        return owner is null || !Property.DeclaringType!.IsInstanceOfType(owner) ? null : Property.GetValue(owner);
    }
}

/// <summary>
/// A slot: a <c>[Hyper]</c> property typed as an abstract <see cref="PartConfig"/> record, holding one kind of it. The
/// <see cref="Default"/> is the kind a fresh config holds; <see cref="Parts"/> are the parts above the slot.
/// </summary>
public sealed record SlotEntry(string Name, PropertyInfo Property, Type SlotType, object Default, HyperAttribute Attribute,
                               string Path, IReadOnlyList<PropertyInfo> Parts, string? Group)
{
    public string Label => Attribute.Label ?? KeyName.WordsOf(Property.Name);
}

/// <summary>
/// The schema of a config record, read once by reflection: entries in declaration order (base first, a config
/// part's entries where the part is declared; a slot's, those of the kind it holds by default). Drives JSON read/write, validation, the generated Inspector resource,
/// and run-config diffs.
/// </summary>
public sealed class ConfigSchema
{
    static readonly ConcurrentDictionary<Type, ConfigSchema> Cache = new();
    static readonly MethodInfo MemberwiseCloneMethod =
        typeof(object).GetMethod(nameof(MemberwiseClone), BindingFlags.Instance | BindingFlags.NonPublic)!;

    /// <summary>The JSON key that names the kind a slot holds.</summary>
    public const string KindKey = "kind";

    readonly Level _root;

    ConfigSchema(Type type, Level root, DiagnosticList problems)
    {
        Type = type;
        _root = root;
        Problems = problems;
        var entries = new List<HyperEntry>();
        var slots = new List<SlotEntry>();
        Collect(root, entries, slots);
        Entries = entries;
        Slots = slots;
    }

    public Type Type { get; }
    public IReadOnlyList<HyperEntry> Entries { get; }
    public IReadOnlyList<SlotEntry> Slots { get; }

    /// <summary>A part property whose type is abstract holds one of several kinds.</summary>
    public static bool IsSlot(PropertyInfo part) => part.PropertyType.IsAbstract;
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
        CheckLevel(_root, config, diagnostics);
    }

    void CheckLevel(Level level, object owner, DiagnosticList diagnostics)
    {
        foreach (var member in level.Members)
        {
            object? value = member.Property.GetValue(owner);
            if (member.Entry is { } entry)
                CheckEntry(entry, value, diagnostics);
            else if (value is null)
                diagnostics.Error(ConfigCodes.BadValue, member.Part!.Prefix.TrimEnd('.'), $"{KeyName.WordsOf(member.Property.Name)} needs a value.");
            else
                CheckLevel(member.PartFor(value, diagnostics), value, diagnostics);
        }
    }

    static void CheckEntry(HyperEntry entry, object? value, DiagnosticList diagnostics)
    {
        if (value is null)
        {
            if (!entry.IsOptional) diagnostics.Error(ConfigCodes.BadValue, entry.Path, $"{entry.Label} needs a value.");
            return;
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

    /// <summary>
    /// The rows of a run's summary, in declaration order: each <c>[Hyper(Summary = true)]</c> setting as its label and
    /// value, and each such slot as the label of the kind it holds, followed by that kind's summary settings. With more
    /// than one summarized part, a part's settings carry its label (<c>Actor optimizer · Learning rate</c>).
    /// </summary>
    public IReadOnlyList<SummaryRow> Summary(object config)
    {
        RequireType(config);
        var rows = new List<SummaryRow>();
        Summarize(_root, config, null, SummarizedParts(_root, config) > 1, rows);
        return rows;
    }

    static void Summarize(Level level, object owner, string? partLabel, bool qualify, List<SummaryRow> rows)
    {
        foreach (var m in level.Members)
        {
            object? value = m.Property.GetValue(owner);
            if (m.Entry is { } entry)
            {
                if (entry.Attribute.Summary)
                    rows.Add(new SummaryRow(SummaryText.Sentence(qualify && partLabel is not null ? $"{partLabel} · {entry.Label}" : entry.Label),
                                            SummaryText.Of(entry.Kind, value)));
                continue;
            }
            if (value is null) continue;
            var hyper = m.Property.GetCustomAttribute<HyperAttribute>(inherit: true)!;
            var label = hyper.Label ?? KeyName.WordsOf(m.Property.Name);
            if (hyper.Summary && m.IsSlot) rows.Add(new SummaryRow(SummaryText.Sentence(label), PartKind.Of((PartConfig)value).Label));
            Summarize(m.PartFor(value, new DiagnosticList()), value, label, qualify, rows);
        }
    }

    static int SummarizedParts(Level level, object owner)
    {
        int count = 0;
        foreach (var m in level.Members)
        {
            if (m.Part is null || m.Property.GetValue(owner) is not { } value) continue;
            if (m.Property.GetCustomAttribute<HyperAttribute>(inherit: true)!.Summary) count++;
            count += SummarizedParts(m.PartFor(value, new DiagnosticList()), value);
        }
        return count;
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
    sealed record Level(Type Type, IReadOnlyList<Member> Members, IReadOnlyList<PropertyInfo> Parts, string? Group, string Prefix)
    {
        /// <summary>This level for another kind of the same slot: its own declarations, under the same parts and path.</summary>
        public Level Rebuilt(Type kind, DiagnosticList problems) => ReadLevel(kind, Parts, DefaultsOf(kind), Group, Prefix, problems);
    }

    /// <summary>
    /// A value entry, or a part (a nested config record) with its own level; for a slot, the level of the kind a fresh
    /// config holds.
    /// </summary>
    sealed record Member(PropertyInfo Property, string Name, HyperEntry? Entry, Level? Part, object? Default = null)
    {
        public bool IsSlot => Part is not null && IsSlotProperty(Property);

        /// <summary>The level to read <paramref name="value"/> with: the part's own, or for a slot the level of the kind it holds.</summary>
        public Level PartFor(object value, DiagnosticList problems) =>
            IsSlot && value.GetType() != Part!.Type ? Part.Rebuilt(value.GetType(), problems) : Part!;
    }

    static bool IsSlotProperty(PropertyInfo part) => IsSlot(part);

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
                var partType = valueType;
                if (IsSlot(property))
                {
                    if (!typeof(PartConfig).IsAssignableFrom(valueType) || value is null)
                    {
                        problems.Error(ConfigCodes.BadHyperType, path,
                            $"A slot is an abstract {nameof(PartConfig)} record with a default kind; {valueType.Name} has " +
                            (typeof(PartConfig).IsAssignableFrom(valueType) ? "no initial value." : $"no {nameof(PartConfig)} base."));
                        continue;
                    }
                    partType = value.GetType();
                }
                var part = ReadLevel(partType, [.. parts, property], value, hyper.Group ?? group, path + ".", problems);
                if (IsSlot(property) && part.Members.Any(m => m.Name == KindKey))
                    problems.Error(ConfigCodes.BadHyperType, path, $"A kind in a slot cannot have a setting named '{KindKey}': the file uses that key for the kind's id.");
                members.Add(new Member(property, KeyName.SnakeOf(property.Name), null, part, value));
            }
            else
                problems.Error(ConfigCodes.BadHyperType, path,
                    $"[Hyper] does not take a {valueType.Name}; use a number, bool, enum, Schedule or a config part.");
        }
        return new Level(type, members, parts, group, prefix);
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

    static void Collect(Level level, List<HyperEntry> entries, List<SlotEntry> slots)
    {
        foreach (var m in level.Members)
        {
            if (m.Entry is not null)
            {
                entries.Add(m.Entry);
                continue;
            }
            if (m.IsSlot)
            {
                var hyper = m.Property.GetCustomAttribute<HyperAttribute>(inherit: true)!;
                slots.Add(new SlotEntry(m.Name, m.Property, m.Property.PropertyType, m.Default!, hyper, m.Part!.Prefix.TrimEnd('.'),
                                        level.Parts, hyper.Group ?? level.Group));
            }
            Collect(m.Part!, entries, slots);
        }
    }

    // ---- JSON -----------------------------------------------------------------------------------------------------

    static void Write(Utf8JsonWriter w, Level level, object owner, string? kindId = null)
    {
        w.WriteStartObject();
        if (kindId is not null) w.WriteString(KindKey, kindId);
        foreach (var m in level.Members)
        {
            w.WritePropertyName(m.Name);
            object? value = m.Property.GetValue(owner);
            if (value is null) w.WriteNullValue();
            else if (m.IsSlot) Write(w, m.PartFor(value, new DiagnosticList()), value, PartKind.Of((PartConfig)value).Id);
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

    static object Read(JsonElement json, Level level, object defaults, string prefix, DiagnosticList diagnostics, bool namesKind = false)
    {
        object result = MemberwiseCloneMethod.Invoke(defaults, null)!;
        if (json.ValueKind != JsonValueKind.Object)
        {
            diagnostics.Error(ConfigCodes.BadValue, prefix.TrimEnd('.'), $"Expected an object, found {json.ValueKind}.");
            return result;
        }
        foreach (var property in json.EnumerateObject())
        {
            if (namesKind && property.Name == KindKey) continue;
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
                else if (member.IsSlot) member.Property.SetValue(result, ReadSlot(property.Value, member, current, path, diagnostics));
                else member.Property.SetValue(result, Read(property.Value, member.Part, current, path + ".", diagnostics));
                continue;
            }
            var entry = member.Entry!;
            if (TryReadValue(property.Value, entry, out object? value)) member.Property.SetValue(result, value);
            else diagnostics.Error(ConfigCodes.BadValue, path, $"{entry.Label} cannot be {property.Value.GetRawText()}; the default is kept.");
        }
        return result;
    }

    /// <summary>
    /// A slot's object: its <c>kind</c> picks the record (the slot's current kind when absent; another kind starts from its own
    /// defaults), the other keys set that record's settings.
    /// </summary>
    static object ReadSlot(JsonElement json, Member slot, object current, string path, DiagnosticList diagnostics)
    {
        if (json.ValueKind == JsonValueKind.Object && json.TryGetProperty(KindKey, out var named))
        {
            var kind = named.ValueKind == JsonValueKind.String ? KindNamed(named.GetString()!, slot.Property.PropertyType) : null;
            if (kind is null)
            {
                diagnostics.Error(PartCodes.UnknownKind, path + "." + KindKey,
                    $"{named.GetRawText()} is not a kind of {KeyName.WordsOf(slot.Property.Name)}; the default is kept.");
                return current;
            }
            if (kind.ConfigType != current.GetType()) current = DefaultsOf(kind.ConfigType)!;
        }
        return Read(json, slot.PartFor(current, diagnostics), current, path + ".", diagnostics, namesKind: true);
    }

    static PartKind? KindNamed(string id, Type slotType) =>
        Catalog<PartKind>.TryGet(id, out var kind) && slotType.IsAssignableFrom(kind.ConfigType) ? kind : null;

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
