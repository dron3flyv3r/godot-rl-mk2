using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Bridge;
using GodotRL.Curriculum;
using GodotRL.Data;
using GodotRL.Keys;
using GodotRL.Training;

namespace GodotRL.Academy;

/// <summary>
/// The steps of one behavior's agents into its <see cref="TrainingSession"/>: each decision row carries the reward,
/// outcome and final observation of the step the agent closed before it (the decision spec), ended episodes and
/// game metrics go to the session as they come, and the trainer's stored actions come back in agent units.
/// </summary>
internal sealed class SessionSink : IAgentSink
{
    readonly TrainingSession _session;
    readonly ActionLayout _layout;
    readonly int _observationWidth;
    readonly List<PendingClose> _pending = new();
    readonly List<float[]> _finals = new();
    DecisionBatch _batch;
    int _capacity;

    public SessionSink(TrainingSession session, AgentShape shape, ActionLayout layout)
    {
        _session = session;
        _layout = layout;
        _observationWidth = shape.ObservationWidth;
        _batch = NewBatch(_capacity = 8);
    }

    /// <summary>The decision spec: what a decider reads and writes for one agent's decision.</summary>
    public StepSpec DecisionSpec()
    {
        var spec = new StepSpec();
        spec.Add(Std.Columns.Agent);
        spec.Add(Std.Columns.Observation, _observationWidth);
        spec.Add(Std.Columns.Mask, _layout.MaskSize);
        spec.Add(Std.Columns.Outcome);
        spec.Add(Std.Columns.Reward);
        spec.Add(Std.Columns.FinalObservation, _observationWidth);
        spec.Add(Std.Columns.Start);
        spec.Add(Std.Columns.MemoryReset);
        spec.Add(Std.Columns.Action, _layout.ValueSize);
        spec.Freeze();
        return spec;
    }

    public void StepClosed(int agent, float reward, StepOutcome outcome, ReadOnlySpan<float> finalObservation)
    {
        while (_pending.Count <= agent)
        {
            _pending.Add(PendingClose.None);
            _finals.Add(new float[_observationWidth]);
        }
        finalObservation.CopyTo(_finals[agent]);
        _pending[agent] = new PendingClose(true, reward, outcome);
    }

    public void EpisodeEnded(in EpisodeSummary episode) => _session.OnEpisodeEnded(episode);

    public void Record(Metric metric, float value, TableVersion version) => _session.Record(metric, value, version);

    public void Departed(int agent)
    {
        if (agent < _pending.Count) _pending[agent] = PendingClose.None;
        _session.Trainer?.RemoveAgent(agent);
    }

    public void Decide(DecisionRows rows)
    {
        if (_session.Trainer is not { } trainer || !_session.IsActive) return;
        if (rows.Count > _capacity) _batch = NewBatch(_capacity = Math.Max(rows.Count, _capacity * 2));
        var table = _batch.Rows;
        table.Count = rows.Count;
        for (int row = 0; row < rows.Count; row++) FillRow(table, row, rows);
        trainer.Decide(_batch);
        _layout.ToAgent(table.Column(Std.Columns.Action), rows.Actions, rows.Count);
    }

    void FillRow(StepTable table, int row, DecisionRows rows)
    {
        int agent = rows.AgentAt(row);
        var close = agent < _pending.Count ? _pending[agent] : PendingClose.None;
        table.At(Std.Columns.Agent, row) = agent;
        rows.Observation(row).CopyTo(table.Row(Std.Columns.Observation, row));
        rows.Mask(row).CopyTo(table.Row(Std.Columns.Mask, row));
        table.At(Std.Columns.Outcome, row) = close.Outcome;
        table.At(Std.Columns.Reward, row) = close.Reward;
        var final = table.Row(Std.Columns.FinalObservation, row);
        if (close.Ended) _finals[agent].CopyTo(final);
        else final.Clear();
        table.At(Std.Columns.Start, row) = (byte)(close.Closed ? 0 : 1);
        table.At(Std.Columns.MemoryReset, row) = (byte)(!close.Closed || close.Ended ? 1 : 0);
        if (agent < _pending.Count) _pending[agent] = PendingClose.None;
    }

    DecisionBatch NewBatch(int agents) => new(DecisionSpec(), agents);

    /// <summary>
    /// The step an agent closed since its last decision, carried into its next decision row (an ended step's final
    /// observation waits in the agent's final row).
    /// </summary>
    readonly record struct PendingClose(bool Closed, float Reward, StepOutcome Outcome)
    {
        public static PendingClose None => new(false, 0f, StepOutcome.Continued);
        public bool Ended => Closed && Outcome != StepOutcome.Continued;
    }
}
