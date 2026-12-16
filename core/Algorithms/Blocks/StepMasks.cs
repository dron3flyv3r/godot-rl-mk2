using System;
using GodotRL.Actions;
using GodotRL.Data;
using GodotRL.Devices;
using GodotRL.Keys;
using GodotRL.Tensors;

namespace GodotRL.Algorithms;

/// <summary>The stored action masks of some step rows as a tensor, for an <see cref="ActionDistribution"/>.</summary>
internal static class StepMasks
{
    /// <summary>[rows, mask size] as 1 (allowed) and 0; null when the layout or the table has no masks.</summary>
    public static Tensor? Of(StepTable steps, ReadOnlySpan<int> rows, ActionLayout layout, Device device)
    {
        int width = layout.MaskSize;
        if (width == 0 || !steps.Spec.Has(Std.Columns.Mask)) return null;
        var masks = Tensor.Zeros(device, rows.Length, width);
        using var write = masks.OpenWrite();
        for (int i = 0; i < rows.Length; i++)
        {
            var row = steps.Row(Std.Columns.Mask, rows[i]);
            var into = write.Values.Slice(i * width, width);
            for (int j = 0; j < width; j++) into[j] = row[j];
        }
        return masks;
    }
}
