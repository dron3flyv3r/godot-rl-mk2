using System.Collections.Generic;
using System.Text.Json;
using GodotRL.Config;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>The one gate a new option value passes, from the page or a file as JSON or from a view as the value itself.</summary>
internal static class ToolOptionCheck
{
    /// <summary>False, and reported at the option's name, when the option cannot be set to <paramref name="json"/>. A null clears an optional one.</summary>
    public static bool TryRead(ToolOptionEntry option, JsonElement json, IReadOnlyList<object> inputs, DiagnosticList problems, out object? value)
    {
        value = null;
        if (json.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return AcceptsNone(option, problems);
        if (option.Kind.TryReadValue(json, new ToolOptionContext(option.Property, inputs), out value)) return true;
        value = null;
        var fault = option.Kind.FaultOfRefused(json, option.Property);
        return Refuse(option, fault ?? new SettingFault($"{option.Label} cannot be {json.GetRawText()}."), problems);
    }

    /// <summary>As <see cref="TryRead"/>, for a value a view or a pick already holds.</summary>
    public static bool Accepts(ToolOptionEntry option, object? value, IReadOnlyList<object> inputs, DiagnosticList problems)
    {
        if (value is null) return AcceptsNone(option, problems);
        if (!option.Property.PropertyType.IsInstanceOfType(value))
            return Refuse(option, new SettingFault($"{option.Label} takes a {ToolProperty.NameOf(option.Property.PropertyType)}, not a {ToolProperty.NameOf(value.GetType())}."), problems);
        if (option.Kind.FaultOf(value, option.Property) is { } fault) return Refuse(option, fault, problems);
        return option.Kind.TryReadValue(option.Kind.WriteValue(value), new ToolOptionContext(option.Property, inputs), out _)
            || Refuse(option, new SettingFault($"{option.Label} cannot be {value}."), problems);
    }

    static bool AcceptsNone(ToolOptionEntry option, DiagnosticList problems) =>
        option.IsOptional || Refuse(option, SettingRules.Missing(option.Label), problems);

    static bool Refuse(ToolOptionEntry option, SettingFault fault, DiagnosticList problems)
    {
        problems.Error(fault.IsOutOfRange ? ToolOptionCodes.OutOfRange : ToolOptionCodes.BadValue, option.Name, fault.Message);
        return false;
    }
}
