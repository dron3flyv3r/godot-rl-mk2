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
    readonly SeedSequence? _seeds;
    readonly Dictionary<int, Inference.PolicyAgent> _agents = new();

    /// <param name="mode">Null: <see cref="ActMode.Deterministic"/>.</param>
    /// <param name="seeds">Where each agent's own stream comes from; null: from its id alone.</param>
    public PolicyDecider(Inference.Policy policy, ActMode? mode = null, SeedSequence? seeds = null)
    {
        ArgumentNullException.ThrowIfNull(policy);
        _policy = policy;
        _mode = mode ?? ActMode.Deterministic;
        _seeds = seeds;
    }

    /// <summary>
    /// The trainer's weights as they are now, exported into a decider of their own: it acts with them however the trainer
    /// changes later, and records nothing (an evaluation, a preview).
    /// </summary>
    public static PolicyDecider Frozen(ITrainer trainer, ActMode? mode = null)
    {
        ArgumentNullException.ThrowIfNull(trainer);
        return new PolicyDecider(Inference.Policy.From(trainer.Export(Models.ModelLevel.Final), new Diagnostics.DiagnosticList()), mode);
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
            agent = new Inference.PolicyAgent(_policy, _seeds?.Spawn(id).Rng() ?? new Rng((ulong)id + 1)) { Mode = _mode };
            _agents[id] = agent;
        }
        return agent;
    }
}
