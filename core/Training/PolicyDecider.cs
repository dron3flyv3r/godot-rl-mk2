using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Data;
using GodotRL.Keys;
using GodotRL.Seeding;

namespace GodotRL.Training;

/// <summary>
/// Plays a loaded model through the inference runtime (one <see cref="Inference.PolicyAgent"/> per row id). Writes
/// action rows in agent units, as a trainer does.
/// </summary>
public sealed class PolicyDecider : IDecider
{
    readonly Inference.Policy _policy;
    readonly ActMode _mode;
    readonly Dictionary<int, Inference.PolicyAgent> _agents = new();

    /// <param name="mode">Null: <see cref="ActMode.Deterministic"/>.</param>
    public PolicyDecider(Inference.Policy policy, ActMode? mode = null)
    {
        ArgumentNullException.ThrowIfNull(policy);
        _policy = policy;
        _mode = mode ?? ActMode.Deterministic;
    }

    public void Decide(DecisionBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        var rows = batch.Rows;
        var spec = rows.Spec;
        bool masked = spec.Has(Std.Columns.Mask) && spec.WidthOf(Std.Columns.Mask) > 0;
        bool starts = spec.Has(Std.Columns.Start);
        for (int r = 0; r < rows.Count; r++)
        {
            var agent = AgentFor(rows.At(Std.Columns.Agent, r));
            if (starts && rows.At(Std.Columns.Start, r) != 0) agent.ResetMemory();
            agent.Act(rows.Row(Std.Columns.Observation, r), masked ? rows.Row(Std.Columns.Mask, r) : default)
                 .CopyTo(rows.Row(Std.Columns.Action, r));
        }
    }

    Inference.PolicyAgent AgentFor(int id)
    {
        if (!_agents.TryGetValue(id, out var agent))
        {
            agent = new Inference.PolicyAgent(_policy, new Rng((ulong)id + 1)) { Mode = _mode };
            _agents[id] = agent;
        }
        return agent;
    }
}
