using System;
using System.Buffers;
using System.Text.Json;

namespace GodotRL.Tools;

/// <summary>Single JSON values, written without the serializer's reflection (its caches would hold a game's types after a build).</summary>
internal static class OptionJson
{
    public static JsonElement Of(string value) => Write(value, static (w, v) => w.WriteStringValue(v));
    public static JsonElement Of(bool value) => Write(value, static (w, v) => w.WriteBooleanValue(v));
    public static JsonElement Of(long value) => Write(value, static (w, v) => w.WriteNumberValue(v));
    public static JsonElement Of(float value) => Write(value, WriteNumber);
    public static JsonElement Of(double value) => Write(value, WriteNumber);

    public static JsonElement Of(float[] values) => Write(values, static (w, row) =>
    {
        w.WriteStartArray();
        foreach (float value in row) WriteNumber(w, value);
        w.WriteEndArray();
    });

    /// <summary>JSON has no NaN or infinity: null, which no number option reads back.</summary>
    static void WriteNumber(Utf8JsonWriter w, float value)
    {
        if (float.IsFinite(value)) w.WriteNumberValue(value);
        else w.WriteNullValue();
    }

    static void WriteNumber(Utf8JsonWriter w, double value)
    {
        if (double.IsFinite(value)) w.WriteNumberValue(value);
        else w.WriteNullValue();
    }

    static JsonElement Write<T>(T value, Action<Utf8JsonWriter, T> write)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer)) write(writer, value);
        using var document = JsonDocument.Parse(buffer.WrittenMemory);
        return document.RootElement.Clone();
    }
}
