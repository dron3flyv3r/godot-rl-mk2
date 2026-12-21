using System.Collections.Generic;

namespace GodotRL.Bridge;

/// <summary>The externally decided agents that decide this tick: observations and masks concatenated in agent order.</summary>
internal sealed class DecisionRequests
{
    public List<int> Agents { get; } = new();
    public List<float> Observations { get; } = new();
    public List<byte> Masks { get; } = new();

    public void Clear()
    {
        Agents.Clear();
        Observations.Clear();
        Masks.Clear();
    }
}
