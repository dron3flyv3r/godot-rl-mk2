using System;
using System.Text.Json;

namespace GodotRL.Config;

/// <summary>The JSON forms a setting's value is read from. False for another form: nothing is converted or rounded.</summary>
internal static class SettingJson
{
    public static bool TryRead(JsonElement json, out bool value)
    {
        value = json.ValueKind == JsonValueKind.True;
        return json.ValueKind is JsonValueKind.True or JsonValueKind.False;
    }

    public static bool TryRead(JsonElement json, out int value)
    {
        value = 0;
        return json.ValueKind == JsonValueKind.Number && json.TryGetInt32(out value);
    }

    public static bool TryRead(JsonElement json, out long value)
    {
        value = 0;
        return json.ValueKind == JsonValueKind.Number && json.TryGetInt64(out value);
    }

    public static bool TryRead(JsonElement json, out float value)
    {
        value = 0;
        return json.ValueKind == JsonValueKind.Number && json.TryGetSingle(out value);
    }

    public static bool TryRead(JsonElement json, out double value)
    {
        value = 0;
        return json.ValueKind == JsonValueKind.Number && json.TryGetDouble(out value);
    }

    /// <summary>An enum value by its C# name.</summary>
    public static bool TryReadEnum(JsonElement json, Type enumType, out object? value)
    {
        value = null;
        if (json.ValueKind != JsonValueKind.String
            || !Enum.TryParse(enumType, json.GetString(), ignoreCase: false, out var parsed)
            || !Enum.IsDefined(enumType, parsed!)) return false;
        value = parsed;
        return true;
    }
}
