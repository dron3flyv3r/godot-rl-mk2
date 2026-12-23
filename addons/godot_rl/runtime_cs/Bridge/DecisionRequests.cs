using System.Collections.Generic;

namespace GodotRL.Bridge;

/// <summary>The externally decided agents that decide this tick: observations and masks concatenated in agent order.</summary>
internal sealed class DecisionRequests
{
    public List<int> Agents { get; } = new();
    public List<float> Observations { get; } = new();
    public List<byte> Masks { get; } = new();
    /// <summary>One per agent: its team's instance id, or <see cref="Teams.TeamBoard.NoTeam"/>.</summary>
    public List<long> Teams { get; } = new();
    /// <summary>The teams whose match was reset since the last decisions.</summary>
    public List<long> OverTeams { get; } = new();

    public void Clear()
    {
        Agents.Clear();
        Observations.Clear();
        Masks.Clear();
        Teams.Clear();
        OverTeams.Clear();
    }
}
