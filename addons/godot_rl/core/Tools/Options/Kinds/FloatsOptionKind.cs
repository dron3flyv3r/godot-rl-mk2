using System;
using System.Reflection;
using System.Text.Json;
using GodotRL.Config;

namespace GodotRL.Tools;

/// <summary>A row of numbers a tool's own view edits (an observation).</summary>
public sealed class FloatsOptionKind : ToolOptionKind<float[]>
{
    public override string Id => "floats";
    public override string Label => "Row of numbers";
    public override ToolOptionControl Control => ToolOptionControl.None;
    public override JsonElement Write(float[] value) => OptionJson.Of(value);

    public override bool TryRead(JsonElement json, ToolOptionContext context, out float[]? value)
    {
        value = null;
        if (json.ValueKind != JsonValueKind.Array) return false;
        var row = new float[json.GetArrayLength()];
        int i = 0;
        foreach (var item in json.EnumerateArray())
            if (!SettingJson.TryRead(item, out row[i]) || !float.IsFinite(row[i++])) return false;
        value = row;
        return true;
    }

    internal override SettingFault? FaultOf(object value, PropertyInfo property) =>
        Array.TrueForAll((float[])value, float.IsFinite) ? null
        : new SettingFault($"{SettingRules.LabelOf(property, null)} must hold finite numbers only.");
}
