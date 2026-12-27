using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using GodotRL.Observations;

namespace GodotRL.Tools;

/// <summary>How much each value of an input matters over a whole recording: the mean size of its attribution, for or against.</summary>
public sealed record MeanAttribution(ObservationKey Input, IReadOnlyList<float> Values)
{
    public const int UsualSteps = 600;

    /// <summary>Each value's part of all of them together; they add up to 1, or are all 0 when nothing mattered.</summary>
    public IReadOnlyList<float> Shares { get; } = SharesOf(Values);

    /// <summary>Over at most <paramref name="most"/> steps, evenly spread.</summary>
    public static MeanAttribution Of(AttributionMethod method, ExplainedOutput output, ObservationKey input, Recording recording, int most = UsualSteps,
                                     Action<double>? progress = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(recording);
        return Of(input, StepAttributions.Of(method, output, input, recording, recording.Sample(most), progress, cancellation));
    }

    /// <summary>Over steps that are explained already.</summary>
    public static MeanAttribution Of(ObservationKey input, IReadOnlyList<StepAttribution> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        return new MeanAttribution(input, steps.Count == 0 ? [] : [.. Enumerable.Range(0, steps[0].Values.Length).Select(i => (float)steps.Average(step => Math.Abs((double)step.Values[i])))]);
    }

    internal static float[] SharesOf(IReadOnlyList<float> values)
    {
        double total = values.Sum(value => (double)value);
        return [.. values.Select(value => total > 0 ? (float)(value / total) : 0f)];
    }
}
