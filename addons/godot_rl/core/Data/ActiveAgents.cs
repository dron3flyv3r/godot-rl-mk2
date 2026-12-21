using System;
using System.Collections.Generic;
using GodotRL.State;

namespace GodotRL.Data;

/// <summary>
/// The agents an on-policy update is scaled by, each giving it at least the step floor: those the trainer saw decide and
/// that have not left, or, where the trainer acts for no agents of its own (the learner of a multi-process run), the
/// <see cref="Total"/> it is told. The agents seen are saved with the trainer, so a resumed run waits for the same
/// update size.
/// </summary>
public sealed class ActiveAgents : IStateful
{
    readonly HashSet<int> _live = new();
    int? _total;

    /// <summary><see cref="Total"/> when it is set, else the agents seen and not gone.</summary>
    public int Count => _total ?? _live.Count;

    /// <summary>The agents over every process, set by the learner; null counts the agents this trainer saw decide.</summary>
    public int? Total
    {
        get => _total;
        set
        {
            if (value is { } total) ArgumentOutOfRangeException.ThrowIfNegative(total);
            _total = value;
        }
    }

    /// <summary>The agents of one decision; allocates only when an agent is new.</summary>
    public void Saw(ReadOnlySpan<int> agents)
    {
        foreach (int agent in agents) _live.Add(agent);
    }

    public void Left(int agent) => _live.Remove(agent);

    /// <summary>The agents seen, in ascending order, so equal runs write equal bytes.</summary>
    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        var agents = new int[_live.Count];
        _live.CopyTo(agents);
        Array.Sort(agents);
        w.Ints("agents", agents);
    }

    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        _live.Clear();
        foreach (int agent in r.Ints("agents")) _live.Add(agent);
    }
}
