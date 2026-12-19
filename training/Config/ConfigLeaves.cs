using System;
using System.Collections.Concurrent;
using Godot;
using GodotRL.Config;
using GodotRL.Diagnostics;

namespace GodotRL;

/// <summary>
/// What every generated config leaf calls from its <c>CreateCore</c> and <c>_ValidateProperty</c> (<c>using static</c>),
/// and what a hand-written node or resource calls from its own <c>_ValidateProperty</c> (<see cref="ShownWhenRules"/>,
/// <see cref="SpellEnumNames"/>).
/// </summary>
public static class ConfigLeaves
{
    static readonly ConcurrentDictionary<string, string> SpelledHints = new(StringComparer.Ordinal);

    /// <summary>A schedule export: the start value, shaped by the optional schedule resource (empty = constant).</summary>
    public static Schedule ScheduleOf(double start, RLSchedule? shape) => shape?.ToCore(start) ?? Schedule.Constant(start);

    /// <summary>
    /// A slot export: the kind the Inspector holds, built. An empty slot is an error at <paramref name="path"/> and
    /// <paramref name="fallback"/> (the config's own default) stands in, so the rest of the config still reports its problems.
    /// </summary>
    public static TCore SlotOf<TCore>(IConfigLeaf<TCore>? slot, TCore fallback, DiagnosticList diagnostics, string path)
    {
        if (slot is not null) return slot.ToCore(diagnostics);
        diagnostics.Error(PartCodes.EmptySlot, path, $"{path} is empty: pick a kind.");
        return fallback;
    }

    /// <summary>In a leaf's <c>_ValidateProperty</c>: the export stays saved but leaves the Inspector (a <c>[ShownWhen]</c> setting).</summary>
    public static void HideInInspector(Godot.Collections.Dictionary property)
    {
        ArgumentNullException.ThrowIfNull(property);
        property["usage"] = (long)(property["usage"].As<PropertyUsageFlags>() & ~PropertyUsageFlags.Editor);
    }

    /// <summary>
    /// In a <c>_ValidateProperty</c>: a C# enum export's values read as GDScript's do ("KeepRunning" shows as "Keep Running").
    /// Godot's C# source generator names them as declared and ignores a hint given in <c>[Export]</c>, so the hint is
    /// spelled here; the values stay the same numbers. Only int enums and flags: a string export's hint names its values.
    /// </summary>
    public static void SpellEnumNames(Godot.Collections.Dictionary property)
    {
        ArgumentNullException.ThrowIfNull(property);
        if (property["type"].As<Variant.Type>() != Variant.Type.Int) return;
        if (property["hint"].As<PropertyHint>() is not (PropertyHint.Enum or PropertyHint.Flags)) return;
        property["hint_string"] = SpelledHints.GetOrAdd(property["hint_string"].AsString(), Spelled);
    }

    /// <summary>"KeepRunning,Pause:4" → "Keep Running,Pause:4": each name capitalized as Godot does, each value kept.</summary>
    static string Spelled(string hint)
    {
        var options = hint.Split(',');
        for (int i = 0; i < options.Length; i++)
        {
            int value = options[i].IndexOf(':', StringComparison.Ordinal);
            options[i] = value < 0 ? options[i].Capitalize() : options[i][..value].Capitalize() + options[i][value..];
        }
        return string.Join(',', options);
    }

    /// <summary>After a setting another export is shown for changed: the Inspector shows or hides that export.</summary>
    public static void RefreshInspector(GodotObject leaf)
    {
        ArgumentNullException.ThrowIfNull(leaf);
        if (Engine.IsEditorHint()) leaf.NotifyPropertyListChanged();
    }
}
