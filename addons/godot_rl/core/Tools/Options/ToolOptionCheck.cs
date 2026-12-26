using System.Collections.Generic;
using System.Text.Json;
using GodotRL.Config;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>The one gate an option value passes, whether the page, a saved file, a view or a click gives it.</summary>
internal static class ToolOptionCheck
{
    /// <summary>False, and reported at the option's name, when the option cannot be set to <paramref name="json"/>. A null clears an optional one.</summary>
    public static bool TryRead(ToolOptionEntry option, JsonElement json, IReadOnlyList<object> inputs, DiagnosticList problems, out object? value)
    {
        value = null;
        if (json.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return option.IsOptional || Refuse(option, SettingRules.Missing(option.Label), problems);
        if (option.Kind.TryReadValue(json, new ToolOptionContext(option.Property, inputs), out value) && value is not null) return true;
        value = null;
        return Refuse(option, option.Kind.FaultOf(json, option.Property) ?? new SettingFault($"{option.Label} cannot be {json.GetRawText()}."), problems);
    }

    static bool Refuse(ToolOptionEntry option, SettingFault fault, DiagnosticList problems)
    {
        problems.Warn(fault.IsOutOfRange ? ToolOptionCodes.OutOfRange : ToolOptionCodes.BadValue, option.Name, fault.Message);
        return false;
    }
}
