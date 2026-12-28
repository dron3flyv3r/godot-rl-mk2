using System;

namespace GodotRL.Tools;

/// <summary>Counts values into the equal bins of a <see cref="Histogram"/>, one value at a time, for more values than fit in memory at once.</summary>
public sealed class HistogramBins
{
    readonly double _low, _high;
    readonly int[] _counts;

    public HistogramBins(double low, double high, int bins)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(bins, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(low, high);
        (_low, _high, _counts) = (low, high, new int[bins]);
    }

    /// <summary>A value outside counts in the bin at that end; one that is not finite does not count.</summary>
    public void Add(float value)
    {
        if (float.IsFinite(value)) _counts[(int)Math.Clamp((value - _low) / (_high - _low) * _counts.Length, 0, _counts.Length - 1)]++;
    }

    public Histogram ToHistogram()
    {
        double width = (_high - _low) / _counts.Length;
        var edges = new float[_counts.Length + 1];
        for (int i = 0; i < edges.Length; i++) edges[i] = (float)Math.Clamp(_low + i * width, float.MinValue, float.MaxValue);
        return new Histogram(edges, [.. _counts]);
    }
}
