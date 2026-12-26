using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Algorithms;
using GodotRL.Bridge;
using GodotRL.Curriculum;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Evaluation;
using GodotRL.Keys;
using GodotRL.Observations;
using GodotRL.Policies;
using GodotRL.Teams;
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
/// <para>In self-play an opponent may play some of its agents for a match (<see cref="SinkCasting"/>): their rows never reach the
/// trainer, and their steps, episodes and metrics count nowhere.</para>
/// <para>Steps the trainer refuses (a mask that allows nothing, an image on another scale) end the session as failed, with the
/// problem among the run's; what it learned until then is saved.</para>
/// </summary>
internal sealed class SessionSink : IAgentSink
{
    readonly TrainingSession _session;
    readonly ObservationSpec _observation;
    readonly ActionLayout _layout;
    readonly List<ContinuedStep> _continued = new();
    readonly DecisionBatch _ended;
    readonly SinkEvaluation? _evaluation;
    readonly SinkCasting? _casting;
    readonly List<int> _training = new();
    readonly TeamBoard? _teams;
    readonly int _role;
    readonly bool _hasTeamColumns;
    ITrainer? _recordedFor;
    bool _isEvaluating;
    DecisionBatch _batch;
    int _capacity;

    /// <summary>
    /// For a session that built its trainer (<see cref="TrainingSession.Trainer"/>). With <paramref name="evaluations"/>
    /// (the process's, where the scene runs) it plays the evaluations asked of its behavior on <paramref name="route"/>.
    /// It tells the board of its <paramref name="seat"/> what its agents do, and has them recorded when its algorithm learns from teammates.
    /// </summary>
    public SessionSink(TrainingSession session, ObservationSpec observation, IUpdateRoute? route = null, EvaluationRequests? evaluations = null,
        TeamSeat? seat = null, SinkCasting? casting = null)
    {
        _session = session;
        _casting = casting;
        _observation = observation;
        _layout = (session.Trainer?.Get<PolicyModel>() ?? throw new ArgumentException("The session has no trainer.", nameof(session))).Actions;
        Shape = AgentShape.Of(observation, _layout);
        if (seat is var (teams, role))
        {
            (_teams, _role) = (teams, role);
            _hasTeamColumns = session.Trainer.Get<TeamRecord>() is not null;
            if (_hasTeamColumns) session.Ended += _ => teams.Record(role, null);
            RecordTeams();
        }
        _batch = NewBatch(_capacity = 8);
        _ended = NewBatch(8);
        if (casting is not null) casting.Spec = DecisionBatch.SpecFor(observation, _layout);
        if (route is not null && evaluations is not null) _evaluation = new SinkEvaluation(session, route, evaluations, observation, _layout);
    }

    public AgentShape Shape { get; }

    /// <summary>The decision spec: what a decider reads and writes for one agent's decision.</summary>
    public StepSpec DecisionSpec() => DecisionBatch.SpecFor(_observation, _layout, _hasTeamColumns);

    public void StepClosed(int agent, float reward, StepOutcome outcome, ReadOnlySpan<float> finalObservation)
    {
        if (_evaluation?.TakesClosedStep(agent, reward, outcome) == true || _casting?.TakesClosedStep(agent, outcome) == true) return;
        while (_continued.Count <= agent) _continued.Add(ContinuedStep.None);
        if (outcome == StepOutcome.Continued)
        {
            _continued[agent] = new ContinuedStep(true, reward);
            return;
        }
        _continued[agent] = ContinuedStep.None;
        try { AddEnded(agent, reward, outcome, finalObservation); }
        catch (DiagnosticException problem) { _session.FailOnSteps(problem); }
    }

    /// <summary>The ended steps of this tick go to the trainer together.</summary>
    public void ClosePhaseDone()
    {
        try { EndSteps(); }
        catch (DiagnosticException problem) { _session.FailOnSteps(problem); }
    }

    public void EpisodeEnded(in EpisodeSummary episode)
    {
        if (_casting?.IsCast(episode.Agent) == true) return;
        if (_evaluation is null || _evaluation.PassesEpisode(episode)) _session.OnEpisodeEnded(episode);
    }

    /// <summary>Game metrics go to the session, except while an evaluation plays or an opponent plays the agent (neither records anything).</summary>
    public void Record(int agent, Metric metric, float value, TableVersion version)
    {
        if (_evaluation is not { IsActive: true } && _casting?.IsCast(agent) != true) _session.Record(metric, value, version);
    }

    public void Departed(int agent)
    {
        ClosePhaseDone();
        if (agent < _continued.Count) _continued[agent] = ContinuedStep.None;
        _evaluation?.Departed(agent);
        _casting?.Departed(agent);
        _teams?.Left(_role, agent);
        _session.Trainer?.RemoveAgent(agent);
    }

    public void Decide(DecisionRows rows)
    {
        try { DecideRows(rows); }
        catch (DiagnosticException problem) { _session.FailOnSteps(problem); }
    }

    void DecideRows(DecisionRows rows)
    {
        if (_session.Trainer is not { } trainer || !_session.IsActive) return;
        RecordTeams();
        if (_evaluation is { } evaluation && evaluation.Plays())
        {
            Evaluate(evaluation, rows);
            return;
        }
        _isEvaluating = false;
        if (rows.Count > _capacity) _batch = NewBatch(_capacity = Math.Max(rows.Count, _capacity * 2));
        var table = _batch.Rows;
        _training.Clear();
        for (int row = 0; row < rows.Count; row++)
            if (_casting?.Takes(rows, row, IsStart(rows.AgentAt(row))) != true) _training.Add(row);
        table.Count = _training.Count;
        for (int at = 0; at < _training.Count; at++) FillRow(table, at, rows, _training[at]);
        if (RecordsTeams) TellTeams(table, rows);
        if (_training.Count > 0) trainer.Decide(_batch);
        for (int at = 0; at < _training.Count; at++) table.Row(Std.Columns.Action, at).CopyTo(rows.Action(_training[at]));
        for (int at = 0; RecordsTeams && at < _training.Count; at++) _teams!.Acted(_role, rows.AgentAt(_training[at]), rows.Action(_training[at]));
        _casting?.Decide(rows);
    }

    /// <summary>The agent's next decision begins an episode as far as training knows.</summary>
    bool IsStart(int agent) => agent >= _continued.Count || !_continued[agent].Closed;

    /// <summary>The board writes for the trainer that runs now: a scene check and the run after it each build their own.</summary>
    void RecordTeams()
    {
        if (!_hasTeamColumns || _session.Trainer is not { } trainer || ReferenceEquals(trainer, _recordedFor)) return;
        _recordedFor = trainer;
        _teams!.Record(_role, trainer.Get<TeamRecord>()!.Log);
    }

    bool RecordsTeams => _teams is { IsRecording: true };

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
        if (_hasTeamColumns && !_isEvaluating) _teams!.BreakOff(_role);
        _isEvaluating = true;
        evaluation.Decide(rows);
    }

    /// <summary>
    /// A step that ends without a new decision, for the trainer at the next <see cref="EndSteps"/>. What the trainer will refuse is
    /// refused before the board sees it: other behaviors learn from what their teammates saw last.
    /// </summary>
    void AddEnded(int agent, float reward, StepOutcome outcome, ReadOnlySpan<float> finalObservation)
    {
        RecordTeams();
        var rows = _ended.Rows;
        int row = rows.Count;
        rows.Count = row + 1;
        rows.At(Std.Columns.Agent, row) = agent;
        rows.At(Std.Columns.Reward, row) = reward;
        rows.At(Std.Columns.Outcome, row) = outcome;
        finalObservation.CopyTo(rows.Row(Std.Columns.FinalObservation, row));
        if (!RecordsTeams) return;
        _session.Trainer?.Get<StepCheck>()?.Ended(rows, row);
        _teams!.Ended(_role, agent, outcome, finalObservation);
    }

    void EndSteps()
    {
        var rows = _ended.Rows;
        if (rows.Count == 0) return;
        try
        {
            if (_hasTeamColumns) PlaceEnded(rows);
            if (_session.Trainer is { } trainer && _session.IsActive) trainer.EndSteps(_ended);
        }
        finally
        {
            rows.Count = 0;
        }
    }

    /// <summary>Where the team's frames go on after each ended step.</summary>
    void PlaceEnded(StepTable rows)
    {
        for (int row = 0; row < rows.Count; row++)
            (rows.At(TeamColumns.NextFrame, row), rows.At(TeamColumns.NextSlot, row)) = _teams!.NextOf(_role, rows.At(Std.Columns.Agent, row));
    }

    /// <summary>Row <paramref name="from"/> of the agents' rows as the trainer's row <paramref name="row"/>.</summary>
    void FillRow(StepTable table, int row, DecisionRows rows, int from)
    {
        int agent = rows.AgentAt(from);
        var step = agent < _continued.Count ? _continued[agent] : ContinuedStep.None;
        _evaluation?.TrainingRow(agent, step.Closed);
        table.At(Std.Columns.Agent, row) = agent;
        rows.Observation(from).CopyTo(table.Row(Std.Columns.Observation, row));
        if (_layout.MaskSize > 0) rows.Mask(from).CopyTo(table.Row(Std.Columns.Mask, row));
        table.At(Std.Columns.Outcome, row) = StepOutcome.Continued;
        table.At(Std.Columns.Reward, row) = step.Reward;
        table.Row(Std.Columns.FinalObservation, row).Clear();
        table.At(Std.Columns.Start, row) = (byte)(step.Closed ? 0 : 1);
        if (agent < _continued.Count) _continued[agent] = ContinuedStep.None;
    }

    /// <summary>
    /// Who decides goes to the board, and where its frames have them into <paramref name="table"/>. What the trainer will refuse is
    /// refused here already: a team's frames are saved with the steps, so they stop with the tick before.
    /// </summary>
    void TellTeams(StepTable table, DecisionRows rows)
    {
        try { _session.Trainer?.Get<StepCheck>()?.Decisions(table); }
        catch (DiagnosticException)
        {
            if (_hasTeamColumns) _teams!.BreakOff(_role);
            throw;
        }
        for (int row = 0; row < table.Count; row++)
        {
            int from = _training[row];
            var place = _teams!.Decides(_role, rows.AgentAt(from), rows.TeamAt(from), rows.Observation(from));
            if (_hasTeamColumns) (table.At(TeamColumns.Frame, row), table.At(TeamColumns.Slot, row)) = place;
        }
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
