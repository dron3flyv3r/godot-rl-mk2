using System;
using System.Collections.Generic;

namespace GodotRL.Tools;

/// <summary>How many values fall between each two neighbouring edges.</summary>
public sealed record Histogram(IReadOnlyList<float> Edges, IReadOnlyList<int> Counts) : Result
{
    /// <summary>Equal bins from the smallest to the largest value. NaN and infinities are not counted; without any other value there are no bins.</summary>
    public static Histogram Of(ReadOnlySpan<float> values, int bins = 40)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(bins, 1);
        double low = double.PositiveInfinity, high = double.NegativeInfinity;
        foreach (float value in values)
        {
            if (!float.IsFinite(value)) continue;
            low = Math.Min(low, value);
            high = Math.Max(high, value);
        }
        if (low > high) return new Histogram([], []);
        if (low == high)
        {
            double margin = low == 0 ? 0.5 : Math.Abs(low) / 2;
            (low, high) = (low - margin, high + margin);
        }

        double width = (high - low) / bins;
        var edges = new float[bins + 1];
        for (int i = 0; i < edges.Length; i++) edges[i] = (float)Math.Clamp(low + i * width, float.MinValue, float.MaxValue);
        var counts = new int[bins];
        foreach (float value in values)
            if (float.IsFinite(value)) counts[Math.Clamp((int)((value - low) / (high - low) * bins), 0, bins - 1)]++;
        return new Histogram(edges, counts);
    }
}
