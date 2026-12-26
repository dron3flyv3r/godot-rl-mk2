using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Keys;

namespace GodotRL.Tools.BuiltIn;

/// <summary>A run as the checks look at it: how a metric is now, and how it was at the start. "Now" is the newest points of a chosen number.</summary>
public sealed class HealthHistory(TrainingRun run, int window)
{
    public TrainingRun Run => run;
    public int Window => window;
    public bool Has(Metric metric) => run.Has(metric);
    /// <summary>The metric's points without the ones that are no number, which only one check is about.</summary>
    public Series Of(Metric metric)
    {
        var all = run.Of(metric);
        if (all.Y.All(float.IsFinite)) return all;
        int[] kept = [.. Enumerable.Range(0, all.Count).Where(i => float.IsFinite(all.Y[i]))];
        return new Series(all.Name, [.. kept.Select(i => all.X[i])], [.. kept.Select(i => all.Y[i])]);
    }

    /// <summary>The start and now do not overlap, and the run has trained for <paramref name="steps"/>.</summary>
    public bool IsLongEnough(Series series, int steps = 0)
    {
        ArgumentNullException.ThrowIfNull(series);
        return series.Count >= 2 * window && series.X[^1] >= steps;
    }

    /// <summary>The middle of the newest values: one odd update does not move it.</summary>
    public float Now(Series series)
    {
        ArgumentNullException.ThrowIfNull(series);
        return MedianOf(series.Last(window).Y);
    }

    public float AtStart(Series series)
    {
        ArgumentNullException.ThrowIfNull(series);
        return MedianOf(series.First(window).Y);
    }

    /// <summary>The same for each stretch of the run, from its start; a last stretch that is too short is left out.</summary>
    public IReadOnlyList<float> Stretches(Series series)
    {
        ArgumentNullException.ThrowIfNull(series);
        return [.. series.Y.Chunk(window).Where(stretch => stretch.Length == window).Select(MedianOf)];
    }

    static float MedianOf(IReadOnlyList<float> values)
    {
        if (values.Count == 0) return 0;
        float[] sorted = [.. values.Order()];
        int middle = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[middle] : sorted[middle - 1] + (sorted[middle] - sorted[middle - 1]) / 2;
    }
}
