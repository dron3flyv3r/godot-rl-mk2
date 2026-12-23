using System;

namespace GodotRL.SelfPlay;

/// <summary>
/// Says how likely each saved line-up is to be the next opponent. It gives odds, not a pick, so it runs only where
/// training happens; every process then draws its own matches from the same odds.
/// </summary>
public abstract class OpponentSampler
{
    /// <summary>One weight per entry of <paramref name="pool"/> (oldest first), 0 or more; they need not add up to 1.</summary>
    public abstract void Weights(ReadOnlySpan<PoolEntry> pool, float learnerRating, Span<float> weights);
}
