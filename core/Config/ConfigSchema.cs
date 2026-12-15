using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using GodotRL.Diagnostics;

namespace GodotRL.Config;

public static class ConfigCodes
{
    public static readonly DiagnosticCode OutOfRange = new("config.out_of_range");
    public static readonly DiagnosticCode UnknownKey = new("config.unknown_key");
    public static readonly DiagnosticCode BadValue = new("config.bad_value");
    public static readonly DiagnosticCode Deprecated = new("config.deprecated");
    public static readonly DiagnosticCode NullEntry = new("config.null_entry");
    public static readonly DiagnosticCode CrossField = new("config.cross_field");
}

/// <summary>One <c>[Hyper]</c> property: name (snake_case), type, default, limits, help.</summary>
public sealed record HyperEntry(string Name, PropertyInfo Property, Type ValueType, object? Default, HyperAttribute Attribute);

/// <summary>
/// The schema of a config record, read once by reflection: entries in declaration order (base first).
/// Drives JSON read/write, validation, the generated Inspector resource, and run-config diffs.
/// </summary>
public sealed class ConfigSchema
{
    ConfigSchema(Type type, IReadOnlyList<HyperEntry> entries)
    {
        Type = type;
        Entries = entries;
    }

    public Type Type { get; }
    public IReadOnlyList<HyperEntry> Entries { get; }

    public static ConfigSchema Of(Type configType) => throw new NotImplementedException();
    public static ConfigSchema Of<T>() => Of(typeof(T));

    public void Check(object config, DiagnosticList diagnostics) => throw new NotImplementedException();
    public void WriteJson(Utf8JsonWriter w, object config) => throw new NotImplementedException();
    /// <summary>Starts from <paramref name="defaults"/> and sets every key present; unknown keys are diagnostics.</summary>
    public object ReadJson(JsonElement json, object defaults, DiagnosticList diagnostics) => throw new NotImplementedException();
}
