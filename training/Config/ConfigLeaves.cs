using System;
using Godot;
using GodotRL.Config;
using GodotRL.Diagnostics;

namespace GodotRL;

/// <summary>What every generated config leaf calls from its <c>CreateCore</c> (<c>using static</c>).</summary>
public static class ConfigLeaves
{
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

    /// <summary>After a setting another export is shown for changed: the Inspector shows or hides that export.</summary>
    public static void RefreshInspector(GodotObject leaf)
    {
        ArgumentNullException.ThrowIfNull(leaf);
        if (Engine.IsEditorHint()) leaf.NotifyPropertyListChanged();
    }
}
