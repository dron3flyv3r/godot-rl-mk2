using System;
using System.Collections.Generic;

namespace GodotRL.Tools;

/// <summary>How many values fall between each two neighbouring edges.</summary>
public sealed record Histogram(IReadOnlyList<float> Edges, IReadOnlyList<int> Counts) : Result
{
    /// <summary>The bins, by place from 0, that are drawn in the colour of a warning.</summary>
    public IReadOnlyList<int> WarnedBins { get; init; } = [];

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

        return Between(low, high, values, bins);
    }

    /// <summary>Equal bins from <paramref name="low"/> to <paramref name="high"/>, so several histograms can be compared. A value outside counts in the bin at that end.</summary>
    public static Histogram Of(ReadOnlySpan<float> values, float low, float high, int bins = 40)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(bins, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(low, high);
        return Between(low, high, values, bins);
    }

    static Histogram Between(double low, double high, ReadOnlySpan<float> values, int bins)
    {
        var counted = new HistogramBins(low, high, bins);
        foreach (float value in values) counted.Add(value);
        return counted.ToHistogram();
    }
}
