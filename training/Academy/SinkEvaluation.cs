using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Bridge;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Evaluation;
using GodotRL.Keys;
using GodotRL.Observations;
using GodotRL.Policies;
using GodotRL.Training;

namespace GodotRL.Academy;

/// <summary>
/// A <see cref="SessionSink"/>'s evaluation mode, where the scene runs (one process or a worker). At a decision, once the
/// weights of an evaluation the learner asked for are loaded (<see cref="EvaluationRequests.TryBegin"/>), the agents act
/// with those weights frozen into a deterministic decider of their own, and nothing they do reaches the trainer. Each
/// episode that began and ended under the evaluation is added to its tally; once the share has ended the tally is reported
/// (<see cref="EvaluationRequests.Finish"/>) and the agents go back to collecting.
/// <para>Agents are not reset when an evaluation begins: an episode in progress plays on, and only episodes played from
/// their start by the frozen policy are counted (as <c>TrainingLoop.Evaluate</c> counts only episodes it began). An
/// episode that spans the start or the end of an evaluation counts for neither the evaluation nor training progress
/// (<see cref="Origin.Mixed"/>). Its training step that was open when the evaluation began ends as truncated
/// (<see cref="SessionSink"/>), so every step collected still trains and no step spans the evaluation.</para>
/// </summary>
internal sealed class SinkEvaluation
{
    public static readonly DiagnosticCode ExportFailed = new("evaluation.export_failed", Severity.Warning,
        "An evaluation could not freeze the newest weights into a policy of its own, so it played no episodes and gave no progress.",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");

    readonly TrainingSession _session;
    readonly IUpdateRoute _route;
    readonly EvaluationRequests _requests;
    readonly StepSpec _spec;
    readonly bool _masked;
    readonly List<AgentState> _agents = new();
    DecisionBatch _batch;
    int _capacity;
    EvaluationTally? _tally;
    PolicyDecider? _decider;

    public SinkEvaluation(TrainingSession session, IUpdateRoute route, EvaluationRequests requests, ObservationSpec observation, ActionLayout layout)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(requests);
        _session = session;
        _route = route;
        _requests = requests;
        _spec = DecisionBatch.SpecFor(observation, layout);
        _masked = layout.MaskSize > 0;
        _batch = new DecisionBatch(_spec, _capacity = 8);
    }

    /// <summary>An evaluation is being played: the agents act with the frozen policy and record nothing.</summary>
    public bool IsActive => _tally is not null;

    /// <summary>Where an agent's episode began: under training, under an evaluation, or across the start or end of one.</summary>
    public enum Origin : byte { Training, Evaluation, Mixed }

    /// <summary>Begins the oldest evaluation of this session's behavior whose weights are loaded; false when none is ready.</summary>
    public bool TryBegin()
    {
        if (!_requests.AnyWaiting || _session.Trainer is not { } trainer || _route.HandleOf(_session) is not { } handle) return false;
        if (!_requests.TryBegin(handle, _route.PolicyVersionOf(_session), out var tally)) return false;
        try
        {
            _decider = PolicyDecider.Frozen(trainer);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            RLLog.WarnOnce(ExportFailed, $"The evaluation of '{_session.Behavior}' played nothing: {e.Message}", _session.Behavior);
            _requests.Finish(tally);
            return false;
        }
        _tally = tally;
        return true;
    }

    /// <summary>
    /// A step closed: true when it was one the evaluation decided (it never reaches the trainer), false when it is a
    /// training step, which the sink handles as ever.
    /// </summary>
    public bool TakesClosedStep(int agent, StepOutcome outcome)
    {
        if (agent >= _agents.Count || _agents[agent].Step != EvaluationStep.Open) return false;
        Set(agent, _agents[agent] with { Step = outcome == StepOutcome.Continued ? EvaluationStep.Continues : EvaluationStep.None });
        return true;
    }

    /// <summary>The agent's training step that was open when the evaluation began ended (truncated): its episode is mixed.</summary>
    public void Interrupted(int agent) => Set(agent, new AgentState(Origin.Mixed, EvaluationStep.Interrupted));

    /// <summary>
    /// A training decision row of <paramref name="agent"/>: an episode the evaluation began goes on under training
    /// (mixed); a row that carries no step starts a training episode.
    /// </summary>
    public void TrainingRow(int agent, bool carried)
    {
        if (agent >= _agents.Count) return;
        var state = _agents[agent];
        if (state.Step == EvaluationStep.Continues) Set(agent, new AgentState(Origin.Mixed, EvaluationStep.None));
        else if (!carried && state != default) Set(agent, default);
    }

    /// <summary>The evaluation's decisions: the frozen policy acts, deterministic, and no step is recorded.</summary>
    public void Decide(DecisionRows rows)
    {
        if (rows.Count > _capacity) _batch = new DecisionBatch(_spec, _capacity = Math.Max(rows.Count, _capacity * 2));
        var table = _batch.Rows;
        table.Count = rows.Count;
        for (int row = 0; row < rows.Count; row++)
        {
            int agent = rows.AgentAt(row);
            var state = agent < _agents.Count ? _agents[agent] : default;
            bool continues = state.Step == EvaluationStep.Continues;
            var origin = state.Step switch
            {
                EvaluationStep.Continues => state.Origin,
                EvaluationStep.Interrupted => Origin.Mixed,
                _ => Origin.Evaluation,
            };
            Set(agent, new AgentState(origin, EvaluationStep.Open));
            table.At(Std.Columns.Agent, row) = agent;
            rows.Observation(row).CopyTo(table.Row(Std.Columns.Observation, row));
            if (_masked) rows.Mask(row).CopyTo(table.Row(Std.Columns.Mask, row));
            table.At(Std.Columns.Start, row) = (byte)(continues ? 0 : 1);
        }
        _decider!.Decide(_batch);
        table.Column(Std.Columns.Action).CopyTo(rows.Actions);
    }

    /// <summary>
    /// An ended episode: true when it goes to the session (it was played under training), false when the evaluation took
    /// it (counted in the tally) or it is mixed (counted nowhere). The tally that reaches its share is reported.
    /// </summary>
    public bool PassesEpisode(in EpisodeSummary episode)
    {
        int agent = episode.Agent;
        var origin = agent < _agents.Count ? _agents[agent].Origin : Origin.Training;
        if (origin == Origin.Training) return true;
        Set(agent, _agents[agent] with { Origin = Origin.Training });
        if (origin == Origin.Evaluation && _tally is { } tally && tally.Add(episode)) Finish(tally);
        return false;
    }

    /// <summary>The agent left; its id may be handed out again.</summary>
    public void Departed(int agent)
    {
        if (agent < _agents.Count) _agents[agent] = default;
    }

    void Finish(EvaluationTally tally)
    {
        _requests.Finish(tally);
        _tally = null;
        _decider = null;
    }

    void Set(int agent, AgentState state)
    {
        while (_agents.Count <= agent) _agents.Add(default);
        _agents[agent] = state;
    }

    /// <summary>What the evaluation knows of the step an agent is in.</summary>
    enum EvaluationStep : byte
    {
        /// <summary>None of the evaluation's: a training step, or none.</summary>
        None,
        /// <summary>Decided by the evaluation, not closed yet.</summary>
        Open,
        /// <summary>The evaluation's step closed and the episode goes on.</summary>
        Continues,
        /// <summary>The training step open when the evaluation began was ended; the episode goes on.</summary>
        Interrupted,
    }

    readonly record struct AgentState(Origin Origin, EvaluationStep Step);
}
