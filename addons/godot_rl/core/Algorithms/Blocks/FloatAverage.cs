using System;

namespace GodotRL.Algorithms;

/// <summary>Means in the old float arithmetic, which the goldens were recorded with.</summary>
internal static class FloatAverage
{
    /// <summary>The sum in double, the mean rounded to float on purpose (as a float average would be), returned as double.</summary>
    public static double Mean(ReadOnlySpan<float> values)
    {
        double sum = 0;
        foreach (float value in values) sum += value;
        return (float)(sum / values.Length);
    }
}
