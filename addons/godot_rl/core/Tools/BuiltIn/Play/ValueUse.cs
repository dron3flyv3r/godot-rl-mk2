using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Actions;

namespace GodotRL.Tools.BuiltIn;

/// <summary>How the values of a continuous action are spread: the mean, the standard deviation, and in what share of the steps it was as far as it goes.</summary>
readonly record struct ValueUse(float Mean, float Spread, float AtLimit)
{
    /// <param name="near">How close to a limit counts as at it, as a share of the range.</param>
    public static ValueUse Of(IReadOnlyList<float> values, ContinuousRange range, float near)
    {
        double mean = values.Average(value => (double)value), variance = values.Average(value => (value - mean) * (value - mean));
        float room = near * (range.High - range.Low);
        int atLimit = range.High > range.Low ? values.Count(value => value <= range.Low + room || value >= range.High - room) : 0;
        return new ValueUse((float)mean, (float)Math.Sqrt(variance), (float)atLimit / values.Count);
    }
}
