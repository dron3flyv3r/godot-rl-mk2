using System;
using System.Threading;
using GodotRL.Seeding;

namespace GodotRL.Statistics;

/// <summary>
/// Intervals of a mean that ask nothing of how the values are spread: the sample is drawn again from itself many times, and the interval holds the middle 95% of
/// the means (Efron's percentile bootstrap). The seed is fixed, so the same values always give the same interval.
/// </summary>
public static class Bootstrap
{
    public const int Draws = 10_000;

    const ulong Seed = 20_261_228;

    /// <summary>Where the true mean most likely is. One value says nothing about the spread, so its interval has no width.</summary>
    public static Interval OfMean(ReadOnlySpan<float> values, CancellationToken cancellation = default)
    {
        var rng = new Rng(Seed);
        var means = new double[Draws];
        AddMeans(values, means, sign: 1, rng, cancellation);
        return MiddleOf(means);
    }

    /// <summary>Where the true mean of <paramref name="first"/> minus that of <paramref name="second"/> most likely is.</summary>
    public static Interval OfDifference(ReadOnlySpan<float> first, ReadOnlySpan<float> second, CancellationToken cancellation = default)
    {
        var rng = new Rng(Seed);
        var differences = new double[Draws];
        AddMeans(first, differences, sign: 1, rng, cancellation);
        AddMeans(second, differences, sign: -1, rng, cancellation);
        return MiddleOf(differences);
    }

    /// <summary>
    /// Adds the mean of one new sample to each of <paramref name="sums"/>. A sample drawn from itself spreads a little less than it should, by √((n − 1) / n); its
    /// distance to the mean is widened by that much, which matters below some tens of values.
    /// </summary>
    static void AddMeans(ReadOnlySpan<float> values, Span<double> sums, int sign, Rng rng, CancellationToken cancellation)
    {
        if (values.IsEmpty) throw new ArgumentException("There is no mean of no values.", nameof(values));
        double mean = MeanOf(values);
        double widening = values.Length > 1 ? Math.Sqrt(values.Length / (values.Length - 1.0)) : 1;
        for (int draw = 0; draw < sums.Length; draw++)
        {
            cancellation.ThrowIfCancellationRequested();
            double sum = 0;
            for (int i = 0; i < values.Length; i++) sum += values[rng.NextInt(values.Length)] - mean;
            sums[draw] += sign * (mean + widening * sum / values.Length);
        }
    }

    static double MeanOf(ReadOnlySpan<float> values)
    {
        double sum = 0;
        foreach (float value in values) sum += value;
        return sum / values.Length;
    }

    static Interval MiddleOf(double[] means)
    {
        Array.Sort(means);
        const double tail = (1 - Interval.Confidence) / 2;
        return new Interval(AtShare(means, tail), AtShare(means, 1 - tail));
    }

    static double AtShare(double[] sorted, double share)
    {
        double place = share * (sorted.Length - 1);
        int below = (int)place;
        return below + 1 < sorted.Length ? sorted[below] + (place - below) * (sorted[below + 1] - sorted[below]) : sorted[below];
    }
}
