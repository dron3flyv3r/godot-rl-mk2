using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Bridge;
using GodotRL.Curriculum;
using GodotRL.Data;
using GodotRL.Keys;
using GodotRL.Observations;
using GodotRL.Policies;
using GodotRL.Training;

namespace GodotRL.Academy;

/// <summary>
/// The steps of one behavior's agents into its <see cref="TrainingSession"/>. A terminated or truncated step goes to the
/// trainer at the end of the close phase (<see cref="ITrainer.EndSteps"/>), so it trains even when its agent waits
/// for its arena mates or leaves before it decides again; a continued step waits for the agent's next decision row,
/// whose observation is its next observation. Ended episodes and game metrics go to the session as they come, and
/// the trainer's actions (agent units) go back to the agents. Rows are shaped by the trainer's own action layout.
/// </summary>
internal sealed class SessionSink : IAgentSink
{
    readonly TrainingSession _session;
    readonly ObservationSpec _observation;
    readonly ActionLayout _layout;
    readonly List<ContinuedStep> _continued = new();
    readonly DecisionBatch _ended;
    DecisionBatch _batch;
    int _capacity;

    /// <summary>For a session that built its trainer (<see cref="TrainingSession.Trainer"/>).</summary>
    public SessionSink(TrainingSession session, ObservationSpec observation)
    {
        _session = session;
        _observation = observation;
        _layout = (session.Trainer?.Get<PolicyModel>() ?? throw new ArgumentException("The session has no trainer.", nameof(session))).Actions;
        Shape = AgentShape.Of(observation, _layout);
        _batch = NewBatch(_capacity = 8);
        _ended = NewBatch(8);
    }

    public AgentShape Shape { get; }

    /// <summary>The decision spec: what a decider reads and writes for one agent's decision.</summary>
    public StepSpec DecisionSpec() => DecisionBatch.SpecFor(_observation, _layout);

    public void StepClosed(int agent, float reward, StepOutcome outcome, ReadOnlySpan<float> finalObservation)
    {
        while (_continued.Count <= agent) _continued.Add(ContinuedStep.None);
        if (outcome == StepOutcome.Continued)
        {
            _continued[agent] = new ContinuedStep(true, reward);
            return;
        }
        _continued[agent] = ContinuedStep.None;
        var rows = _ended.Rows;
        int row = rows.Count;
        rows.Count = row + 1;
        rows.At(Std.Columns.Agent, row) = agent;
        rows.At(Std.Columns.Reward, row) = reward;
        rows.At(Std.Columns.Outcome, row) = outcome;
        finalObservation.CopyTo(rows.Row(Std.Columns.FinalObservation, row));
    }

    /// <summary>The ended steps of this tick go to the trainer together.</summary>
    public void ClosePhaseDone() => EndSteps();

    public void EpisodeEnded(in EpisodeSummary episode) => _session.OnEpisodeEnded(episode);

    public void Record(Metric metric, float value, TableVersion version) => _session.Record(metric, value, version);

    public void Departed(int agent)
    {
        EndSteps();
        if (agent < _continued.Count) _continued[agent] = ContinuedStep.None;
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
        table.Column(Std.Columns.Action).CopyTo(rows.Actions);
    }

    void EndSteps()
    {
        var rows = _ended.Rows;
        if (rows.Count == 0) return;
        if (_session.Trainer is { } trainer && _session.IsActive) trainer.EndSteps(_ended);
        rows.Count = 0;
    }

    void FillRow(StepTable table, int row, DecisionRows rows)
    {
        int agent = rows.AgentAt(row);
        var step = agent < _continued.Count ? _continued[agent] : ContinuedStep.None;
        table.At(Std.Columns.Agent, row) = agent;
        rows.Observation(row).CopyTo(table.Row(Std.Columns.Observation, row));
        if (_layout.MaskSize > 0) rows.Mask(row).CopyTo(table.Row(Std.Columns.Mask, row));
        table.At(Std.Columns.Outcome, row) = StepOutcome.Continued;
        table.At(Std.Columns.Reward, row) = step.Reward;
        table.Row(Std.Columns.FinalObservation, row).Clear();
        table.At(Std.Columns.Start, row) = (byte)(step.Closed ? 0 : 1);
        if (agent < _continued.Count) _continued[agent] = ContinuedStep.None;
    }

    DecisionBatch NewBatch(int agents) => new(DecisionSpec(), agents);

    /// <summary>
    /// A continued step an agent closed since its last decision, carried into its next decision row. No step to
    /// carry means the row starts an episode.
    /// </summary>
    readonly record struct ContinuedStep(bool Closed, float Reward)
    {
        public static ContinuedStep None => new(false, 0f);
    }
}
