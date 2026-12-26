using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>A tool object with one set of inputs. Other inputs get another object, so nothing the tool kept in fields can be out of date.</summary>
sealed class OpenTool
{
    static readonly JsonElement Null = JsonSerializer.SerializeToElement<string?>(null);

    readonly ToolSchema _schema;
    readonly object[] _inputs;
    readonly Dictionary<string, object?> _defaults;

    public OpenTool(ToolSchema schema, IReadOnlyList<IReadOnlyList<LoadedInput>> loaded)
    {
        _schema = schema;
        _inputs = loaded.SelectMany(values => values).Select(input => input.Value).ToArray();
        Problems = loaded.SelectMany(values => values).SelectMany(input => input.Problems).ToArray();
        Tool = (RLTool)Activator.CreateInstance(schema.ToolType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.DoNotWrapExceptions, null, null, null)!;
        _defaults = schema.Options.ToDictionary(option => option.Name, option => option.Property.GetValue(Tool));
        foreach (var (entry, values) in schema.Inputs.Zip(loaded)) Set(entry.Property, InputValue(entry, values));
        Availability = Tool.Check();
        OptionCandidates = Availability.IsReady
            ? schema.Options.Where(option => option.Kind.Control == ToolOptionControl.Choice)
                .ToDictionary(option => option.Name, option => option.Kind.CandidatesOf(ContextOf(option)))
            : [];
    }

    public RLTool Tool { get; }
    public Availability Availability { get; }
    public IReadOnlyList<Diagnostic> Problems { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<ToolCandidate>> OptionCandidates { get; }
    public bool IsPrepared { get; set; }

    /// <summary>For each option the first that fits: the edit, the value it had, the class's default, the first candidate.</summary>
    public OptionSet Fit(IReadOnlyDictionary<string, OptionEdit> edits, IReadOnlyDictionary<string, JsonElement> before)
    {
        var refused = new List<Diagnostic>();
        var settings = new List<OptionSetting>();
        foreach (var option in _schema.Options)
        {
            object? value;
            if (edits.TryGetValue(option.Name, out var edit))
            {
                if (TryRead(option, edit.Value, out value)) { settings.Add(Setting(option, value)); continue; }
                if (edit.FromUser)
                    refused.Add(new Diagnostic(Severity.Warning, ToolSessionCodes.OptionRefused, option.Name, $"{option.Label} does not take {edit.Value}."));
            }
            settings.Add(Setting(option, before.TryGetValue(option.Name, out var had) && TryRead(option, had, out value) ? value : DefaultOf(option)));
        }
        return new OptionSet(settings, refused);
    }

    public void SetOptions(OptionSet options)
    {
        foreach (var (entry, value, _) in options.Settings) Set(entry.Property, value);
    }

    public Task Press(ToolActionEntry action, ToolRun run) => action.Method.CreateDelegate<Func<ToolRun, Task>>(Tool)(run);

    object? DefaultOf(ToolOptionEntry option)
    {
        object? value = _defaults[option.Name];
        if (option.Kind.Control != ToolOptionControl.Choice || (value is null && option.IsOptional)) return value;
        if (value is not null && TryRead(option, option.Kind.WriteValue(value), out object? fitting)) return fitting;
        return OptionCandidates[option.Name] is [var first, ..] && TryRead(option, JsonSerializer.SerializeToElement(first.Key), out object? chosen) ? chosen : null;
    }

    bool TryRead(ToolOptionEntry option, JsonElement json, out object? value)
    {
        value = null;
        if (json.ValueKind == JsonValueKind.Null) return option.IsOptional;
        return option.Kind.TryReadValue(json, ContextOf(option), out value) && value is not null;
    }

    ToolOptionContext ContextOf(ToolOptionEntry option) => new(option.Property, _inputs);

    static OptionSetting Setting(ToolOptionEntry option, object? value) => new(option, value, value is null ? Null : option.Kind.WriteValue(value));

    static object? InputValue(ToolInputEntry entry, IReadOnlyList<LoadedInput> values)
    {
        if (values.Count == 0) return null;
        if (!entry.IsList) return values[0].Value;
        var list = Array.CreateInstance(entry.Kind.ValueType, values.Count);
        for (int i = 0; i < values.Count; i++) list.SetValue(values[i].Value, i);
        return list;
    }

    void Set(PropertyInfo property, object? value) => property.SetValue(Tool, value, BindingFlags.DoNotWrapExceptions, null, null, null);
}
