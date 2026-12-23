using System;
using System.Collections.Generic;

namespace GodotRL.SelfPlay;

/// <summary>How a run plays against itself.</summary>
public sealed record SelfPlayRules
{
    /// <summary>Steps between two saved line-ups.</summary>
    public long SnapshotEverySteps { get; init; } = 50_000;
    /// <summary>The line-ups that play older versions of themselves. The others always play their newest one, and are rated only as opponents.</summary>
    public Func<LineUp, bool> KeepsVersions { get; init; } = static _ => true;
    /// <summary>Saved line-ups kept; the oldest makes room.</summary>
    public int PoolSize { get; init; } = 10;
    /// <summary>The chance to meet the newest policy.</summary>
    public float PlayLatestRatio { get; init; } = 0.5f;
    public OpponentSampler Sampler { get; init; } = new UniformSampler();
    public RatingSystem Rating { get; init; } = new EloRating();
    public IReadOnlyList<FixedOpponent> Opponents { get; init; } = [];
}
