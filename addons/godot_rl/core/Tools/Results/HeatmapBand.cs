using System;
using System.Collections.Generic;

namespace GodotRL.Tools;

/// <summary>A label under <paramref name="Count"/> columns of a <see cref="Heatmap"/> from <paramref name="First"/> on, which is counted from 0.</summary>
public sealed record HeatmapBand(string Label, int First, int Count)
{
    /// <summary>One band for each run of equal labels, given the label of every column: the action of every step.</summary>
    public static IReadOnlyList<HeatmapBand> Runs(IReadOnlyList<string> labels)
    {
        ArgumentNullException.ThrowIfNull(labels);
        var bands = new List<HeatmapBand>();
        for (int i = 0, first = 0; i < labels.Count; i++)
        {
            if (i + 1 < labels.Count && labels[i + 1] == labels[i]) continue;
            bands.Add(new HeatmapBand(labels[i], first, i + 1 - first));
            first = i + 1;
        }
        return bands;
    }
}
