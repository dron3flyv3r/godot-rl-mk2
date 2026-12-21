using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using GodotRL.Discovery;
using GodotRL.Models;
using GodotRL.Tensors;

namespace GodotRL.NN.Graphs;

/// <summary>
/// A layer settings record as fields of its graph node, found once per settings type by reflection (graph files
/// are read and written at load and export, never per tick). Fields are the snake_case property names; a
/// property named <c>Op</c> is written as <c>fn</c>, since <c>op</c> names the node's layer. Constructor
/// parameters without a default are always written, everything else only when it differs from its default.
/// Values: numbers, flags, text, enums (snake_case names) and <see cref="OpKind"/>s (op ids).
/// </summary>
internal sealed class SettingsJson
{
    static readonly ConcurrentDictionary<Type, SettingsJson> Cache = new();

    /// <summary>Node keys a setting field may not use.</summary>
    public static readonly string[] NodeKeys = ["id", "op", "inputs", "weights", "info"];

    sealed record Field(string Key, PropertyInfo Property, ParameterInfo? Parameter)
    {
        public bool Required => Parameter is { HasDefaultValue: false };
    }

    readonly ConstructorInfo _constructor;
    readonly ParameterInfo[] _parameters;
    readonly Field[] _fields;

    SettingsJson(Type type)
    {
        _constructor = type.GetConstructors().OrderByDescending(c => c.GetParameters().Length).First();
        _parameters = _constructor.GetParameters();
        var fields = new List<Field>();
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetIndexParameters().Length > 0 || property.GetMethod is null) continue;
            var parameter = _parameters.FirstOrDefault(p => string.Equals(p.Name, property.Name, StringComparison.OrdinalIgnoreCase));
            if (parameter is null && property.SetMethod is not { IsPublic: true }) continue;
            fields.Add(new Field(KeyOf(property.Name), property, parameter));
        }
        _fields = fields.ToArray();
    }

    public static SettingsJson Of(Type type) => Cache.GetOrAdd(type, t => new SettingsJson(t));

    /// <summary>
    /// The fields in declaration order (constructor parameters, then settable properties), each with its default: what a
    /// generated layer class takes as its constructor arguments.
    /// </summary>
    public IReadOnlyList<SettingsField> Fields()
    {
        var args = _parameters.Select(p => p.HasDefaultValue ? p.DefaultValue
            : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray();
        object defaults = _constructor.Invoke(args);
        return _fields.OrderBy(f => f.Property.MetadataToken)
            .Select(f => new SettingsField(f.Key, f.Property, f.Required, f.Required ? null : f.Property.GetValue(defaults)))
            .ToArray();
    }

    static string KeyOf(string propertyName)
    {
        string key = Module.SnakeCase(propertyName);
        return key == "op" ? "fn" : key;
    }

    /// <summary>The record with every constructor parameter at its default, required ones taken from <paramref name="like"/>.</summary>
    object Defaults(object like)
    {
        var args = new object?[_parameters.Length];
        for (int i = 0; i < args.Length; i++)
        {
            var p = _parameters[i];
            args[i] = p.HasDefaultValue ? p.DefaultValue
                : _fields.First(f => f.Parameter == p).Property.GetValue(like);
        }
        return _constructor.Invoke(args);
    }

    /// <summary>The ops a settings record names (a map's function, a linear layer's activation).</summary>
    public IEnumerable<OpKind> OpsOf(object settings) => _fields.Select(f => f.Property.GetValue(settings)).OfType<OpKind>();

    public void Write(Utf8JsonWriter w, object settings)
    {
        var defaults = Defaults(settings);
        foreach (var field in _fields)
        {
            object? value = field.Property.GetValue(settings);
            if (!field.Required && Equals(value, field.Property.GetValue(defaults))) continue;
            if (value is null) continue;
            w.WritePropertyName(field.Key);
            WriteValue(w, value);
        }
    }

    static void WriteValue(Utf8JsonWriter w, object value)
    {
        switch (value)
        {
            case int i: w.WriteNumberValue(i); break;
            case float f: w.WriteNumberValue(f); break;
            case double d: w.WriteNumberValue(d); break;
            case bool b: w.WriteBooleanValue(b); break;
            case string s: w.WriteStringValue(s); break;
            case OpKind op: w.WriteStringValue(op.Id); break;
            case Enum e: w.WriteStringValue(Module.SnakeCase(e.ToString())); break;
            default: throw new NotSupportedException($"A layer setting of type {value.GetType().Name} has no file form.");
        }
    }

    /// <summary>The settings from a node's fields; missing optional fields keep their defaults.</summary>
    public object Read(JsonElement node, string path)
    {
        var args = new object?[_parameters.Length];
        for (int i = 0; i < args.Length; i++)
        {
            var p = _parameters[i];
            var field = _fields.First(f => f.Parameter == p);
            args[i] = node.TryGetProperty(field.Key, out var v) && v.ValueKind != JsonValueKind.Null
                ? ReadValue(v, p.ParameterType, path + "." + field.Key)
                : p.HasDefaultValue ? p.DefaultValue
                : throw HeaderJson.Bad(path + "." + field.Key, "Missing.");
        }
        object settings = _constructor.Invoke(args);
        foreach (var field in _fields)
            if (field.Parameter is null && node.TryGetProperty(field.Key, out var v) && v.ValueKind != JsonValueKind.Null)
                field.Property.SetValue(settings, ReadValue(v, field.Property.PropertyType, path + "." + field.Key));
        return settings;
    }

    static object ReadValue(JsonElement value, Type type, string path)
    {
        var t = Nullable.GetUnderlyingType(type) ?? type;
        if (t == typeof(int)) return HeaderJson.WholeOf(value, path);
        if (t == typeof(float)) return HeaderJson.NumberOf(value, path);
        if (t == typeof(double)) return value.ValueKind == JsonValueKind.Number ? value.GetDouble() : throw HeaderJson.Bad(path, "Expected a number.");
        if (t == typeof(bool))
            return value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => throw HeaderJson.Bad(path, "Expected true or false."),
            };
        string text = HeaderJson.TextOf(value, path);
        if (t == typeof(string)) return text;
        if (t == typeof(OpKind))
            return Catalog<OpKind>.TryGet(text, out var op) ? op : throw HeaderJson.Bad(path, $"No op is named '{text}'.");
        if (t.IsEnum)
            foreach (var name in Enum.GetNames(t))
                if (Module.SnakeCase(name) == text) return Enum.Parse(t, name);
        throw HeaderJson.Bad(path, $"'{text}' is not a {t.Name}.");
    }
}
