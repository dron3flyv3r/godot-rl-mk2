using System;

namespace GodotRL.SelfPlay;

/// <summary>
/// An opponent from outside the run (a model file, the game's heuristic). Its rating never moves, so it anchors the scale.
/// </summary>
/// <param name="Weight">Its odds against the whole pool of saved line-ups, which counts as 1.</param>
/// <param name="CanPlay">Whether it can fill a side of this line-up.</param>
public sealed record FixedOpponent(string Name, float Weight, float Rating, Func<LineUp, bool> CanPlay);
