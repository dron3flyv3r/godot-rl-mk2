namespace GodotRL.SelfPlay;

/// <summary>Who plays a side in its current match, ready to act. <paramref name="Players"/> is null for a live side and for the game's heuristic.</summary>
public readonly record struct SideCast(Cast Cast, SidePlayers? Players)
{
    public static SideCast Live => default;

    public bool IsLive => Cast.IsLive;
    public bool IsHeuristic => !Cast.IsLive && Players is null;
}
