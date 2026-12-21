using System.Collections.Generic;
using Godot;
using GodotRL.Bridge;

namespace GodotRL.Academy;

/// <summary>
/// The agents under the Academy's root, read from every live group (<see cref="AgentGroups.Live"/>, each group's
/// <see cref="IAgentGroup.Agents"/>) whatever language they are written in; tracks arrivals and departures. A scan
/// reads the agents only when a group joined or left or a group's <see cref="IAgentGroup.Version"/> changed, so a
/// tick without either costs one version read per group.
/// </summary>
internal sealed class AgentRegistry
{
    readonly List<IAgent> _agents = new();
    readonly List<IAgent> _arrived = new();
    readonly List<IAgent> _departed = new();
    readonly HashSet<IAgent> _known = new();
    readonly HashSet<IAgent> _seen = new();
    readonly List<IAgentGroup> _groups = new();
    readonly List<int> _versions = new();
    int _joinVersion = -1;

    /// <summary>
    /// Re-reads the agents under <paramref name="root"/> when membership changed since the last scan; fills
    /// <see cref="Arrived"/> and <see cref="Departed"/> (empty when nothing changed). False when nothing changed.
    /// </summary>
    public bool Scan(Node root)
    {
        _arrived.Clear();
        _departed.Clear();
        var live = AgentGroups.Live;
        if (!Changed(live)) return false;
        _agents.Clear();
        _seen.Clear();
        _groups.Clear();
        _versions.Clear();
        _joinVersion = AgentGroups.Version;
        foreach (var group in live)
        {
            _groups.Add(group);
            _versions.Add(group.Version);
            foreach (var agent in group.Agents)
            {
                if (!GodotObject.IsInstanceValid(agent.Body) || !(agent.Body == root || root.IsAncestorOf(agent.Body))) continue;
                _agents.Add(agent);
                _seen.Add(agent);
                if (_known.Add(agent)) _arrived.Add(agent);
            }
        }
        foreach (var agent in _known)
            if (!_seen.Contains(agent)) _departed.Add(agent);
        foreach (var agent in _departed) _known.Remove(agent);
        return true;
    }

    public IReadOnlyList<IAgent> Agents => _agents;
    /// <summary>Agents found by the last scan that the one before did not have.</summary>
    public IReadOnlyList<IAgent> Arrived => _arrived;
    /// <summary>Agents the scan before had and the last one did not.</summary>
    public IReadOnlyList<IAgent> Departed => _departed;
    /// <summary>The groups the last full scan read.</summary>
    public IReadOnlyList<IAgentGroup> Groups => _groups;

    bool Changed(IReadOnlyList<IAgentGroup> live)
    {
        if (AgentGroups.Version != _joinVersion || live.Count != _groups.Count) return true;
        for (int i = 0; i < live.Count; i++)
            if (live[i] != _groups[i] || live[i].Version != _versions[i]) return true;
        return false;
    }
}
