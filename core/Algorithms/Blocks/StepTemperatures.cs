using System;
using GodotRL.Data;
using GodotRL.Devices;
using GodotRL.Keys;
using GodotRL.Tensors;

namespace GodotRL.Algorithms;

/// <summary>The stored sampling temperatures of some step rows as a tensor, for an <see cref="Actions.ActionDistribution"/>.</summary>
internal static class StepTemperatures
{
    /// <summary>[rows]; null when every row acted at 1 (no extra operation) or the table has no temperatures.</summary>
    public static Tensor? Of(StepTable steps, ReadOnlySpan<int> rows, Device device)
    {
        var column = Std.Settings.Temperature.Column;
        if (!steps.Spec.Has(column) || AllOne(steps, rows)) return null;
        var temperatures = Tensor.Zeros(device, rows.Length);
        using var write = temperatures.OpenWrite();
        for (int i = 0; i < rows.Length; i++) write.Values[i] = steps.At(column, rows[i]);
        return temperatures;
    }

    static bool AllOne(StepTable steps, ReadOnlySpan<int> rows)
    {
        foreach (int row in rows)
            if (steps.At(Std.Settings.Temperature.Column, row) != 1f) return false;
        return true;
    }
}
