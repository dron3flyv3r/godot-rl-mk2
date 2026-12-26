using System;
using System.Buffers;
using System.Text.Json;
using Godot;

namespace GodotRL.Tools;

/// <summary>An option's stored value as a Godot value and back.</summary>
static class JsonValue
{
    public static Variant ToGodot(JsonElement json) => json.ValueKind switch
    {
        JsonValueKind.String => json.GetString()!,
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Number when json.TryGetInt64(out long whole) => whole,
        JsonValueKind.Number => json.GetDouble(),
        JsonValueKind.Array => ArrayOf(json),
        JsonValueKind.Object => DictionaryOf(json),
        _ => default,
    };

    /// <summary>What has no JSON form (an object, a NaN) is null, which a required option refuses.</summary>
    public static JsonElement FromGodot(Variant value)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer)) Write(writer, value);
        using var document = JsonDocument.Parse(buffer.WrittenMemory);
        return document.RootElement.Clone();
    }

    static Godot.Collections.Array ArrayOf(JsonElement json)
    {
        var array = new Godot.Collections.Array();
        foreach (var item in json.EnumerateArray()) array.Add(ToGodot(item));
        return array;
    }

    static Godot.Collections.Dictionary DictionaryOf(JsonElement json)
    {
        var dictionary = new Godot.Collections.Dictionary();
        foreach (var field in json.EnumerateObject()) dictionary[field.Name] = ToGodot(field.Value);
        return dictionary;
    }

    static void Write(Utf8JsonWriter writer, Variant value)
    {
        switch (value.VariantType)
        {
            case Variant.Type.Bool: writer.WriteBooleanValue(value.AsBool()); break;
            case Variant.Type.Int: writer.WriteNumberValue(value.AsInt64()); break;
            case Variant.Type.Float when double.IsFinite(value.AsDouble()): writer.WriteNumberValue(value.AsDouble()); break;
            case Variant.Type.String or Variant.Type.StringName or Variant.Type.NodePath: writer.WriteStringValue(value.AsString()); break;
            case Variant.Type.PackedFloat32Array: WriteArray(writer, value.AsFloat32Array(), static (w, number) => Write(w, number)); break;
            case Variant.Type.PackedStringArray: WriteArray(writer, value.AsStringArray(), static (w, text) => w.WriteStringValue(text)); break;
            case Variant.Type.Array: WriteArray(writer, [.. value.AsGodotArray()], Write); break;
            case Variant.Type.Dictionary: WriteObject(writer, value.AsGodotDictionary()); break;
            default: writer.WriteNullValue(); break;
        }
    }

    static void WriteArray<T>(Utf8JsonWriter writer, T[] items, Action<Utf8JsonWriter, T> write)
    {
        writer.WriteStartArray();
        foreach (var item in items) write(writer, item);
        writer.WriteEndArray();
    }

    static void WriteObject(Utf8JsonWriter writer, Godot.Collections.Dictionary fields)
    {
        writer.WriteStartObject();
        foreach (var (key, value) in fields)
        {
            writer.WritePropertyName(key.AsString());
            Write(writer, value);
        }
        writer.WriteEndObject();
    }
}
