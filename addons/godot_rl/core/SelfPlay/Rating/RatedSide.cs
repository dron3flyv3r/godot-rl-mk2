namespace GodotRL.SelfPlay;

/// <summary>One side of a finished match: its rating before the match and its place (1 = first; equal places are a draw).</summary>
public readonly record struct RatedSide(float Rating, int Rank);
