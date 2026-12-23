using System;
using System.Collections.Generic;
using GodotRL.Bridge;
using GodotRL.Data;
using GodotRL.Keys;
using GodotRL.SelfPlay;
using GodotRL.Training;

namespace GodotRL.Academy;

/// <summary>
/// A <see cref="SessionSink"/>'s agents that an opponent plays (<see cref="MatchCaster"/>): a saved line-up, a model file or the
/// game's heuristic. An agent keeps its player from the start of an episode to its end, whatever happens to its side
/// meanwhile, so an episode trains whole or not at all.
/// </summary>
internal sealed class SinkCasting(MatchCaster caster, string behavior)
{
    readonly List<AgentState> _agents = new();
    readonly List<int> _rows = new();
    readonly List<PolicyDecider> _deciders = new();
    DecisionBatch? _batch;
    int _capacity;

    /// <summary>An opponent plays the agent, or played the episode that just ended.</summary>
    public bool IsCast(int agent) => agent < _agents.Count && _agents[agent].IsCast;

    /// <summary>True when the closed step was an opponent's, which no one records.</summary>
    public bool TakesClosedStep(int agent, StepOutcome outcome)
    {
        if (!IsCast(agent)) return false;
        _agents[agent] = _agents[agent] with { Continues = outcome == StepOutcome.Continued };
        return true;
    }

    /// <summary>True when an opponent answers the row (<see cref="Decide"/>), false when it is the trainer's.</summary>
    /// <param name="isStart">For an agent that trains: this decision begins an episode.</param>
    public bool Takes(DecisionRows rows, int row, bool isStart)
    {
        int agent = rows.AgentAt(row);
        while (_agents.Count <= agent) _agents.Add(default);
        if (IsCast(agent) ? !_agents[agent].Continues : isStart) _agents[agent] = Cast(rows.SideAt(row));
        if (!_agents[agent].IsCast) return false;
        if (_agents[agent].Decider is { } decider)
        {
            _rows.Add(row);
            if (!_deciders.Contains(decider)) _deciders.Add(decider);
        }
        else rows.PlayHeuristic(row);
        return true;
    }

    AgentState Cast(long side)
    {
        var cast = caster.CastOf(side);
        if (cast.IsHeuristic) return new AgentState(true, null, false);
        return cast.Players?.Of(behavior) is { } decider ? new AgentState(true, decider, false) : default;
    }

    /// <summary>The opponents' decisions on the rows they took, one batch per model.</summary>
    public void Decide(DecisionRows rows)
    {
        foreach (var decider in _deciders) Decide(decider, rows);
        _deciders.Clear();
        _rows.Clear();
    }

    void Decide(PolicyDecider decider, DecisionRows rows)
    {
        var table = BatchFor(rows).Rows;
        table.Count = 0;
        foreach (int row in _rows)
        {
            int agent = rows.AgentAt(row);
            if (_agents[agent].Decider != decider) continue;
            int at = table.Count++;
            table.At(Std.Columns.Agent, at) = agent;
            rows.Observation(row).CopyTo(table.Row(Std.Columns.Observation, at));
            if (rows.Shape.MaskWidth > 0) rows.Mask(row).CopyTo(table.Row(Std.Columns.Mask, at));
            table.At(Std.Columns.Start, at) = (byte)(_agents[agent].Continues ? 0 : 1);
        }
        decider.Decide(_batch!);
        int next = 0;
        foreach (int row in _rows)
            if (_agents[rows.AgentAt(row)].Decider == decider) table.Row(Std.Columns.Action, next++).CopyTo(rows.Action(row));
    }

    /// <summary>What the batches are shaped like; set once, by the sink that owns this.</summary>
    public StepSpec? Spec { private get; set; }

    DecisionBatch BatchFor(DecisionRows rows)
    {
        if (_batch is null || rows.Count > _capacity) _batch = new DecisionBatch(Spec!, _capacity = Math.Max(rows.Count, _capacity * 2));
        return _batch;
    }

    /// <summary>The agent left; its id may be handed out again.</summary>
    public void Departed(int agent)
    {
        if (agent < _agents.Count) _agents[agent] = default;
    }

    /// <param name="IsCast">An opponent plays it; without a <paramref name="Decider"/> that is the game's heuristic.</param>
    /// <param name="Continues">Its last step closed and the episode goes on.</param>
    readonly record struct AgentState(bool IsCast, PolicyDecider? Decider, bool Continues);
}
