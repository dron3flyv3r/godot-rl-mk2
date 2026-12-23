using System;

namespace GodotRL.SelfPlay;

/// <summary>
/// Elo over every pair of sides, so it covers two sides and free-for-all alike. The pairs of one match share
/// <see cref="MaxChange"/>: a match of eight moves a rating no further than a match of two.
/// </summary>
public sealed class EloRating : RatingSystem
{
    public const float DefaultInitial = 1200f, DefaultMaxChange = 16f;
    const float PointsPerTenfoldOdds = 400f;

    public EloRating(float initial = DefaultInitial, float maxChange = DefaultMaxChange)
    {
        if (!float.IsFinite(initial)) throw new ArgumentOutOfRangeException(nameof(initial), initial, "The initial rating must be a finite number.");
        if (!float.IsFinite(maxChange) || maxChange <= 0f) throw new ArgumentOutOfRangeException(nameof(maxChange), maxChange, "The largest change must be a positive number.");
        Initial = initial;
        MaxChange = maxChange;
    }

    public override float Initial { get; }
    /// <summary>The most one match can move the rating of a side. Several sides played by one version add up.</summary>
    public float MaxChange { get; }

    public override float Expected(float rating, float opponent) =>
        1f / (1f + MathF.Pow(10f, (opponent - rating) / PointsPerTenfoldOdds));

    public override void Changes(ReadOnlySpan<RatedSide> sides, Span<float> changes)
    {
        if (changes.Length < sides.Length) throw new ArgumentException("There must be room for one change per side.", nameof(changes));
        changes[..sides.Length].Clear();
        if (sides.Length < 2) return;
        float perPair = MaxChange / (sides.Length - 1);
        for (int a = 0; a < sides.Length; a++)
        for (int b = a + 1; b < sides.Length; b++)
        {
            float change = perPair * (Score(sides[a].Rank, sides[b].Rank) - Expected(sides[a].Rating, sides[b].Rating));
            changes[a] += change;
            changes[b] -= change;
        }
    }

    static float Score(int rank, int opponentRank) => rank < opponentRank ? 1f : rank > opponentRank ? 0f : 0.5f;
}
