using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Bridge;
using GodotRL.Curriculum;
using GodotRL.Data;
using GodotRL.Distributed.Evaluation;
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
/// <para>When the learner (or this process) asks for an evaluation, the sink plays it (<see cref="SinkEvaluation"/>) before
/// it collects again: from the decision that begins it, the agents act with the frozen weights and nothing reaches the
/// trainer or the session; each agent's open training step ends as truncated at its first decision under the evaluation.</para>
/// </summary>
internal sealed class SessionSink : IAgentSink
{
    readonly TrainingSession _session;
    readonly ObservationSpec _observation;
    readonly ActionLayout _layout;
    readonly List<ContinuedStep> _continued = new();
    readonly DecisionBatch _ended;
    readonly SinkEvaluation? _evaluation;
    DecisionBatch _batch;
    int _capacity;

    /// <summary>
    /// For a session that built its trainer (<see cref="TrainingSession.Trainer"/>). With <paramref name="evaluations"/>
    /// (the process's, where the scene runs) it plays the evaluations asked of its behavior on <paramref name="route"/>.
    /// </summary>
    public SessionSink(TrainingSession session, ObservationSpec observation, IUpdateRoute? route = null, EvaluationRequests? evaluations = null)
    {
        _session = session;
        _observation = observation;
        _layout = (session.Trainer?.Get<PolicyModel>() ?? throw new ArgumentException("The session has no trainer.", nameof(session))).Actions;
        Shape = AgentShape.Of(observation, _layout);
        _batch = NewBatch(_capacity = 8);
        _ended = NewBatch(8);
        if (route is not null && evaluations is not null) _evaluation = new SinkEvaluation(session, route, evaluations, observation, _layout);
    }

    public AgentShape Shape { get; }

    /// <summary>The decision spec: what a decider reads and writes for one agent's decision.</summary>
    public StepSpec DecisionSpec() => DecisionBatch.SpecFor(_observation, _layout);

    public void StepClosed(int agent, float reward, StepOutcome outcome, ReadOnlySpan<float> finalObservation)
    {
        if (_evaluation?.TakesClosedStep(agent, outcome) == true) return;
        while (_continued.Count <= agent) _continued.Add(ContinuedStep.None);
        if (outcome == StepOutcome.Continued)
        {
            _continued[agent] = new ContinuedStep(true, reward);
            return;
        }
        _continued[agent] = ContinuedStep.None;
        AddEnded(agent, reward, outcome, finalObservation);
    }

    /// <summary>The ended steps of this tick go to the trainer together.</summary>
    public void ClosePhaseDone() => EndSteps();

    public void EpisodeEnded(in EpisodeSummary episode)
    {
        if (_evaluation is null || _evaluation.PassesEpisode(episode)) _session.OnEpisodeEnded(episode);
    }

    /// <summary>Game metrics go to the session, except while an evaluation plays (it records nothing).</summary>
    public void Record(Metric metric, float value, TableVersion version)
    {
        if (_evaluation is not { IsActive: true }) _session.Record(metric, value, version);
    }

    public void Departed(int agent)
    {
        EndSteps();
        if (agent < _continued.Count) _continued[agent] = ContinuedStep.None;
        _evaluation?.Departed(agent);
        _session.Trainer?.RemoveAgent(agent);
    }

    public void Decide(DecisionRows rows)
    {
        if (_session.Trainer is not { } trainer || !_session.IsActive) return;
        if (_evaluation is { } evaluation && (evaluation.IsActive || evaluation.TryBegin()))
        {
            Evaluate(evaluation, rows);
            return;
        }
        if (rows.Count > _capacity) _batch = NewBatch(_capacity = Math.Max(rows.Count, _capacity * 2));
        var table = _batch.Rows;
        table.Count = rows.Count;
        for (int row = 0; row < rows.Count; row++) FillRow(table, row, rows);
        trainer.Decide(_batch);
        table.Column(Std.Columns.Action).CopyTo(rows.Actions);
    }

    /// <summary>
    /// A decision under the evaluation: an agent's training step that waits for this row (continued) ends as truncated,
    /// with this row's observation as its final one, so it trains and no step spans the evaluation; then the frozen policy acts.
    /// </summary>
    void Evaluate(SinkEvaluation evaluation, DecisionRows rows)
    {
        for (int row = 0; row < rows.Count; row++)
        {
            int agent = rows.AgentAt(row);
            if (agent >= _continued.Count || !_continued[agent].Closed) continue;
            AddEnded(agent, _continued[agent].Reward, StepOutcome.Truncated, rows.Observation(row));
            _continued[agent] = ContinuedStep.None;
            evaluation.Interrupted(agent);
        }
        EndSteps();
        evaluation.Decide(rows);
    }

    /// <summary>A step that ends without a new decision, for the trainer at the next <see cref="EndSteps"/>.</summary>
    void AddEnded(int agent, float reward, StepOutcome outcome, ReadOnlySpan<float> finalObservation)
    {
        var rows = _ended.Rows;
        int row = rows.Count;
        rows.Count = row + 1;
        rows.At(Std.Columns.Agent, row) = agent;
        rows.At(Std.Columns.Reward, row) = reward;
        rows.At(Std.Columns.Outcome, row) = outcome;
        finalObservation.CopyTo(rows.Row(Std.Columns.FinalObservation, row));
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
        _evaluation?.TrainingRow(agent, step.Closed);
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
