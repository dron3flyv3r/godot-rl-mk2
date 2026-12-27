using System.Collections.Generic;
using System.Text.Json;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>A value asked for but not in the tool yet. One the user just gave is reported when it does not fit; a saved one is dropped quietly.</summary>
sealed record OptionEdit(JsonElement Value, bool FromUser);

sealed record OptionSetting(ToolOptionEntry Entry, object? Value, JsonElement Json);

/// <summary>A value for every option, checked against the loaded inputs.</summary>
sealed record OptionSet(IReadOnlyList<OptionSetting> Settings, IReadOnlyList<Diagnostic> Refused)
{
    /// <summary>Why a required option has no value; null when all have one. One the tool left out needs none.</summary>
    public string? MissingReason(IReadOnlySet<string> leftOut)
    {
        foreach (var (entry, value, _) in Settings)
            if (value is null && !entry.IsOptional && !leftOut.Contains(entry.Name))
                return entry.Kind.Control == ToolOptionControl.Choice ? $"There is nothing to choose for {entry.Label}." : $"{entry.Label} needs a value.";
        return null;
    }
}
