using System;

namespace GodotRL.SelfPlay;

/// <summary>Turns match results into numbers that say who is stronger. Built-in: <see cref="EloRating"/>.</summary>
public abstract class RatingSystem
{
    /// <summary>The rating an untrained policy starts at.</summary>
    public abstract float Initial { get; }

    /// <summary>The share of the points <paramref name="rating"/> is expected to take from <paramref name="opponent"/>, 0 to 1 (a draw is 0.5).</summary>
    public abstract float Expected(float rating, float opponent);

    /// <summary>How much each side's rating changes by this match, in the order of <paramref name="sides"/>.</summary>
    public abstract void Changes(ReadOnlySpan<RatedSide> sides, Span<float> changes);
}
