using System;

namespace GodotRL.Algorithms;

/// <summary><c>1 − Var(R − V) / Var(R)</c>: how much of the returns the value estimates explain.</summary>
public static class ExplainedVariance
{
    /// <summary>0 for fewer than two rows or returns whose variance is at most 1e-12.</summary>
    public static float Of(ReadOnlySpan<float> predicted, ReadOnlySpan<float> actual)
    {
        int n = actual.Length;
        if (n < 2) return 0f;
        double meanY = FloatAverage.Mean(actual), squares = 0;
        foreach (float y in actual) squares += (y - meanY) * (y - meanY);
        if (squares / n <= 1e-12) return 0f;
        double meanResidual = 0, residual = 0;
        for (int i = 0; i < n; i++) meanResidual += actual[i] - predicted[i];
        meanResidual /= n;
        for (int i = 0; i < n; i++)
        {
            double d = actual[i] - predicted[i] - meanResidual;
            residual += d * d;
        }
        return (float)(1.0 - residual / squares);
    }
}
