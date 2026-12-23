using Godot;

namespace GodotRL;

/// <summary>The game's own <c>_heuristic()</c> as an opponent in <see cref="RLSelfPlay"/>: beat the bot you wrote, and know by how much.</summary>
[GlobalClass]
public partial class RLHeuristicOpponent : RLOpponent
{
    internal override string KindName => "Your bot";

    protected internal override ListedOpponent Read(RunSetup setup, string name) => new(name, Weight, Rating, null);
}
