using System;

namespace GodotRL.SelfPlay;

/// <summary>Prefers line-ups about as strong as the learner: the weight halves for every <see cref="Window"/> points of difference.</summary>
public sealed class RatingWindowSampler : OpponentSampler
{
    public const float DefaultWindow = 200f;

    public RatingWindowSampler(float window = DefaultWindow)
    {
        if (!float.IsFinite(window) || window <= 0f) throw new ArgumentOutOfRangeException(nameof(window), window, "The rating window must be a positive number.");
        Window = window;
    }

    public float Window { get; }

    /// <summary>Weights are relative to the closest entry, so they never all round to 0 however far off the pool is.</summary>
    public override void Weights(ReadOnlySpan<PoolEntry> pool, float learnerRating, Span<float> weights)
    {
        float closest = float.PositiveInfinity;
        foreach (var entry in pool) closest = MathF.Min(closest, MathF.Abs(entry.Rating - learnerRating));
        for (int i = 0; i < pool.Length; i++)
            weights[i] = MathF.Pow(2f, (closest - MathF.Abs(pool[i].Rating - learnerRating)) / Window);
    }
}
