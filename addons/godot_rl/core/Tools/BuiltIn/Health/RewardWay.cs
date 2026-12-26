using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>Where a run's reward came from, how far it got and where it is now: averages of as many points as the page looks at.</summary>
/// <param name="Uncertainty">The standard error of <paramref name="Start"/>.</param>
/// <param name="BestStep">In the middle of the best stretch.</param>
sealed record RewardWay(double Start, double Uncertainty, double Best, double BestStep, double Now)
{
    public static RewardWay Of(Series reward, int window)
    {
        var first = reward.First(window).Y;
        double start = Average(first);
        double uncertainty = Math.Sqrt(first.Average(value => (value - start) * (value - start)) / first.Count);
        var (best, at) = reward.Y.Chunk(window).Select((stretch, i) => (stretch, i)).Where(chunk => chunk.stretch.Length == window)
            .Select(chunk => (Average(chunk.stretch), chunk.i * window + window / 2)).MaxBy(stretch => stretch.Item1);
        return new RewardWay(start, uncertainty, best, reward.X[at], Average(reward.Last(window).Y));
    }

    public bool HasImproved(double moreThanLuck) => Best - Start > moreThanLuck * Uncertainty;

    public bool IsWorseThanAtStart(double moreThanLuck) => Start - Now > moreThanLuck * Uncertainty;

    /// <summary>It had improved, and less than the share <paramref name="kept"/> of that is left.</summary>
    public bool HasFallen(double moreThanLuck, double kept) =>
        HasImproved(moreThanLuck) && Best - Now > moreThanLuck * Uncertainty && Now - Start < kept * (Best - Start);

    static double Average(IReadOnlyList<float> values) => values.Average(value => (double)value);
}
