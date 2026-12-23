using System.Collections.Generic;
using GodotRL.Models;
using GodotRL.SelfPlay;

namespace GodotRL;

/// <summary>An opponent a self-play run lists besides its own saved line-ups.</summary>
/// <param name="Models">What it plays with, and the behavior each model was trained as (empty when its file does not say); null: the game's heuristic.</param>
public sealed record ListedOpponent(string Name, float Weight, float Rating, IReadOnlyList<(string Behavior, ModelFile Model)>? Models);

/// <summary>How the behaviors of a module play against themselves (<see cref="RunSetup.SelfPlay"/>).</summary>
/// <param name="Rules">All but its opponents and its rating, which the run fills in.</param>
public sealed record SelfPlayPlan(SelfPlayRules Rules, IReadOnlyList<ListedOpponent> Opponents)
{
    /// <summary>The run's pools and ratings; register it in <see cref="RunSetup.State"/>, so they are saved with the run.</summary>
    public League League { get; } = new();
}
