using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using GodotRL.Diagnostics;

namespace GodotRL.Models;

/// <summary>
/// Typed reads of one JSON object of a model header. Every problem throws a <c>model.bad_header</c> diagnostic
/// naming its path. Whole numbers written as floats (<c>6.0</c>: Godot's JSON writer) read as ints.
/// </summary>
internal readonly struct HeaderJson(JsonElement json, string path)
{
    public JsonElement Element => json;
    public string Path => path;

    public static DiagnosticException Bad(string path, string message) => DiagnosticException.Of(ModelFile.BadHeader, path, message);

    public static HeaderJson Object(JsonElement json, string path) =>
        json.ValueKind == JsonValueKind.Object ? new(json, path) : throw Bad(path, "Expected an object.");

    public bool Has(string key) => json.TryGetProperty(key, out var v) && v.ValueKind != JsonValueKind.Null;

    JsonElement Get(string key) => json.TryGetProperty(key, out var v) && v.ValueKind != JsonValueKind.Null
        ? v : throw Bad(Join(key), "Missing.");

    string Join(string key) => path.Length == 0 ? key : path + "." + key;

    public JsonElement Value(string key) => Get(key);

    public HeaderJson Child(string key) => Object(Get(key), Join(key));

    public int Whole(string key) => WholeOf(Get(key), Join(key));
    public int Whole(string key, int fallback) => Has(key) ? Whole(key) : fallback;

    public float Number(string key) => NumberOf(Get(key), Join(key));
    public float Number(string key, float fallback) => Has(key) ? Number(key) : fallback;

    public bool Flag(string key, bool fallback) =>
        !Has(key) ? fallback
        : Get(key).ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw Bad(Join(key), "Expected true or false."),
        };

    public string Text(string key) => TextOf(Get(key), Join(key));
    public string? Text(string key, string? fallback) => Has(key) ? Text(key) : fallback;

    public IReadOnlyList<HeaderJson> Objects(string key, bool required = true)
    {
        var list = new List<HeaderJson>();
        if (!required && !Has(key)) return list;
        int i = 0;
        foreach (var item in ArrayOf(key)) list.Add(Object(item, $"{Join(key)}[{i++}]"));
        return list;
    }

    public IReadOnlyList<string> Strings(string key, bool required = true)
    {
        var list = new List<string>();
        if (!required && !Has(key)) return list;
        int i = 0;
        foreach (var item in ArrayOf(key)) list.Add(TextOf(item, $"{Join(key)}[{i++}]"));
        return list;
    }

    public int[] Wholes(string key)
    {
        var list = new List<int>();
        int i = 0;
        foreach (var item in ArrayOf(key)) list.Add(WholeOf(item, $"{Join(key)}[{i++}]"));
        return list.ToArray();
    }

    public float[] Numbers(string key)
    {
        var list = new List<float>();
        int i = 0;
        foreach (var item in ArrayOf(key)) list.Add(NumberOf(item, $"{Join(key)}[{i++}]"));
        return list.ToArray();
    }

    JsonElement.ArrayEnumerator ArrayOf(string key)
    {
        var value = Get(key);
        return value.ValueKind == JsonValueKind.Array ? value.EnumerateArray() : throw Bad(Join(key), "Expected a list.");
    }

    /// <summary>Every property as (key, value), for objects keyed by data (weight blocks, metadata).</summary>
    public IEnumerable<(string Key, JsonElement Value)> Properties()
    {
        foreach (var p in json.EnumerateObject()) yield return (p.Name, p.Value);
    }

    public static int WholeOf(JsonElement value, string path)
    {
        if (value.ValueKind != JsonValueKind.Number) throw Bad(path, "Expected a whole number.");
        if (value.TryGetInt32(out int i)) return i;
        double d = value.GetDouble();
        return d == Math.Round(d) && d >= int.MinValue && d <= int.MaxValue
            ? (int)d : throw Bad(path, $"Expected a whole number, got {d.ToString(CultureInfo.InvariantCulture)}.");
    }

    public static float NumberOf(JsonElement value, string path) =>
        value.ValueKind == JsonValueKind.Number ? value.GetSingle() : throw Bad(path, "Expected a number.");

    public static string TextOf(JsonElement value, string path) =>
        value.ValueKind == JsonValueKind.String ? value.GetString()! : throw Bad(path, "Expected text.");
}
