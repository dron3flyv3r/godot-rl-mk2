using System;

namespace GodotRL.Distributed.Evaluation;

/// <summary>
/// How one evaluation's episodes are shared among the processes that play them, in worker-id order: each gets the same
/// share, and the first ones one more until the remainder is spent. A pure function, so reruns ask the same.
/// </summary>
public static class EvaluationSplit
{
    /// <summary>The share of the player at <paramref name="index"/> (in worker-id order) among <paramref name="players"/>.</summary>
    public static int Share(int episodes, int players, int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(episodes);
        ArgumentOutOfRangeException.ThrowIfLessThan(players, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, players);
        return episodes / players + (index < episodes % players ? 1 : 0);
    }
}
