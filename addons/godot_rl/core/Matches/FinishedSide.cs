using GodotRL.SelfPlay;

namespace GodotRL.Matches;

/// <summary>One side of a finished match.</summary>
/// <param name="Name">The behaviors that play it (<see cref="LineUp"/>), so two equal sides share a name.</param>
/// <param name="Cast">Who played it.</param>
/// <param name="Rank">Its place; 1 is the best, and equal places are a draw.</param>
public readonly record struct FinishedSide(string Name, Cast Cast, int Rank)
{
    /// <summary>The name of a side that came while the match was on: it is an opponent, but not judged itself.</summary>
    public const string Latecomer = "";
}
