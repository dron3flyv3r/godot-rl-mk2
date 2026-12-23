using System;

namespace GodotRL.SelfPlay;

/// <summary>Every saved line-up is as likely as the others.</summary>
public sealed class UniformSampler : OpponentSampler
{
    public override void Weights(ReadOnlySpan<PoolEntry> pool, float learnerRating, Span<float> weights) => weights[..pool.Length].Fill(1f);
}
