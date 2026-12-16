using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using GodotRL.Curriculum;
using GodotRL.Diagnostics;
using GodotRL.Training;

namespace GodotRL.Bridge;

/// <summary>
/// Drives every registered agent in two phases per physics tick (close all, then begin/decide/end), after all
/// game code (priority <see cref="Priority"/>), through their <see cref="IAgentGroup"/>s only: the GDScript group
/// (<see cref="GdStepperProxy"/>) and any other group an agent brings (the C# twin's). Per tick: every group's
/// <c>CloseAll</c> into one <see cref="ClosedSteps"/>, steps to each claimed agent's <see cref="IAgentSink"/>, then
/// every sink's <see cref="IAgentSink.ClosePhaseDone"/>; every
/// group's <c>BeginAll</c> into one <see cref="DecisionRequests"/>, one <see cref="DecisionRows"/> per sink to its
/// <see cref="IAgentSink.Decide"/>, each group's action rows back through <c>ApplyActions</c>; every group's
/// <c>EndAll</c>; every group's <c>TakeRecords</c> to <see cref="IAgentSink.Record"/>; then <see cref="Ticked"/>.
/// Each group's entries are read from the span it appended (counts before and after its call).
/// </summary>
internal sealed partial class AgentStepper : Node
{
    public const int Priority = 1_000_000_000;

    static readonly DiagnosticCode UnknownAgent = new("agent.unknown_in_batch");
    static readonly DiagnosticCode ShapeDiffers = new("agent.shape_differs");

    readonly List<IAgent> _agents = new();
    readonly List<IAgentGroup> _groups = new();
    readonly Dictionary<IAgent, Membership> _claims = new();
    readonly Dictionary<IAgentSink, SinkState> _sinks = new();
    readonly List<SinkState> _sinkOrder = new();
    readonly ClosedSteps _closed = new();
    readonly DecisionRequests _requests = new();
    readonly RecordedMetrics _records = new();
    readonly List<CloseSpan> _closeSpans = new();
    readonly List<RequestSpan> _requestSpans = new();
    readonly List<(int First, int End)> _recordSpans = new();
    readonly List<RequestRow> _requestRows = new();
    float[] _actions = new float[64];

    public AgentStepper() => ProcessPhysicsPriority = Priority;

    /// <summary>After every tick, once all groups ran every phase (the Academy polls its sessions here).</summary>
    public event Action? Ticked;

    /// <summary>The claimed agents, in claim order.</summary>
    public IReadOnlyList<IAgent> Agents => _agents;
    /// <summary>The groups this stepper ticks, in the order they were added (driven, or of a claimed agent).</summary>
    public IReadOnlyList<IAgentGroup> Groups => _groups;

    /// <summary>Ticks <paramref name="group"/> from now on, also its agents nobody claimed (they act locally).</summary>
    public void Drive(IAgentGroup group)
    {
        if (!_groups.Contains(group)) _groups.Add(group);
    }

    /// <summary>
    /// <paramref name="agent"/> is decided by <paramref name="sink"/> from now on: it becomes external and gets the
    /// sink's lowest free agent id. Every agent of one sink must have the same shape.
    /// </summary>
    public void Claim(IAgent agent, IAgentSink sink)
    {
        if (_claims.ContainsKey(agent)) return;
        var shape = AgentShape.Of(agent.Observation, agent.Actions);
        if (!_sinks.TryGetValue(sink, out var state))
        {
            state = new SinkState(sink, new DecisionRows(shape));
            _sinks[sink] = state;
            _sinkOrder.Add(state);
        }
        else if (state.Rows.Shape != shape)
        {
            RLLog.ErrorOnce(ShapeDiffers, $"Its rows are {shape}; the other agents of its behavior have {state.Rows.Shape}.",
                agent.Body.GetPath());
            return;
        }
        _claims[agent] = new Membership(state, state.Join(agent), shape);
        _agents.Add(agent);
        Drive(agent.Group);
        agent.IsExternal = true;
    }

    public void Release(IAgent agent)
    {
        if (!_claims.Remove(agent, out var claim)) return;
        claim.State.Leave(claim.Id);
        claim.State.Sink.Departed(claim.Id);
        _agents.Remove(agent);
        agent.IsExternal = false;
    }

    /// <summary>The sink's id of a claimed agent; -1 when unclaimed.</summary>
    public int IdOf(IAgent agent) => _claims.TryGetValue(agent, out var claim) ? claim.Id : -1;

    public override void _PhysicsProcess(double delta) => Tick();

    /// <summary>One tick for every agent of every group.</summary>
    public void Tick()
    {
        CloseAll();
        BeginAll();
        Decide();
        ApplyActions();
        foreach (var group in _groups) group.EndAll();
        TakeRecords();
        Ticked?.Invoke();
    }

    void CloseAll()
    {
        _closed.Clear();
        _closeSpans.Clear();
        foreach (var group in _groups)
        {
            int first = _closed.Agents.Count, firstFinal = _closed.FinalObservations.Count, firstEpisode = _closed.Episodes.Count;
            group.CloseAll(_closed);
            _closeSpans.Add(new CloseSpan(first, _closed.Agents.Count, firstFinal, firstEpisode, _closed.Episodes.Count));
        }
        for (int g = 0; g < _groups.Count; g++) RouteClosed(_groups[g], _closeSpans[g]);
        foreach (var state in _sinkOrder) state.Sink.ClosePhaseDone();
    }

    void RouteClosed(IAgentGroup group, CloseSpan span)
    {
        var finals = CollectionsMarshal.AsSpan(_closed.FinalObservations);
        int final = span.FirstFinal;
        for (int i = span.First; i < span.End; i++)
        {
            var outcome = _closed.Outcomes[i];
            if (ClaimOf(group, _closed.Agents[i]) is not { } claim) return;
            int width = outcome == StepOutcome.Continued ? 0 : claim.Shape.ObservationWidth;
            claim.State.Sink.StepClosed(claim.Id, _closed.Rewards[i], outcome, finals.Slice(final, width));
            final += width;
        }
        for (int e = span.FirstEpisode; e < span.EndEpisode; e++)
        {
            var episode = _closed.Episodes[e];
            if (ClaimOf(group, episode.Agent) is { } claim) claim.State.Sink.EpisodeEnded(episode with { Agent = claim.Id });
        }
    }

    void BeginAll()
    {
        _requests.Clear();
        _requestSpans.Clear();
        foreach (var group in _groups)
        {
            int first = _requests.Agents.Count, firstObservation = _requests.Observations.Count, firstMask = _requests.Masks.Count;
            group.BeginAll(_requests);
            _requestSpans.Add(new RequestSpan(first, _requests.Agents.Count, firstObservation, firstMask));
        }
    }

    void Decide()
    {
        foreach (var state in _sinkOrder) state.Rows.Clear();
        _requestRows.Clear();
        var observations = CollectionsMarshal.AsSpan(_requests.Observations);
        var masks = CollectionsMarshal.AsSpan(_requests.Masks);
        for (int g = 0; g < _groups.Count; g++)
        {
            var span = _requestSpans[g];
            int observation = span.FirstObservation, mask = span.FirstMask;
            for (int i = span.First; i < span.End; i++)
            {
                if (ClaimOf(_groups[g], _requests.Agents[i]) is not { } claim)
                {
                    for (; i < span.End; i++) _requestRows.Add(default);
                    break;
                }
                var shape = claim.Shape;
                _requestRows.Add(new RequestRow(claim.State, claim.State.Rows.Count));
                claim.State.Rows.Add(claim.Id, observations.Slice(observation, shape.ObservationWidth), masks.Slice(mask, shape.MaskWidth));
                observation += shape.ObservationWidth;
                mask += shape.MaskWidth;
            }
        }
        foreach (var state in _sinkOrder)
            if (state.Rows.Count > 0) state.Sink.Decide(state.Rows);
    }

    void ApplyActions()
    {
        for (int g = 0; g < _groups.Count; g++)
        {
            var span = _requestSpans[g];
            int length = 0;
            for (int i = span.First; i < span.End; i++)
            {
                if (_requestRows[i].State is not { } state) continue;
                var row = state.Rows.Action(_requestRows[i].Row);
                if (length + row.Length > _actions.Length) Array.Resize(ref _actions, Math.Max(_actions.Length * 2, length + row.Length));
                row.CopyTo(_actions.AsSpan(length));
                length += row.Length;
            }
            _groups[g].ApplyActions(_actions.AsSpan(0, length));
        }
    }

    void TakeRecords()
    {
        _records.Clear();
        _recordSpans.Clear();
        foreach (var group in _groups)
        {
            int first = _records.Agents.Count;
            group.TakeRecords(_records);
            _recordSpans.Add((first, _records.Agents.Count));
        }
        for (int g = 0; g < _groups.Count; g++)
            for (int i = _recordSpans[g].First; i < _recordSpans[g].End; i++)
                if (_groups[g].AgentAt(_records.Agents[i]) is { } agent && _claims.TryGetValue(agent, out var claim))
                    claim.State.Sink.Record(_records.Metrics[i], _records.Values[i], TableVersion.FromWire(_records.TableVersions[i]));
    }

    Membership? ClaimOf(IAgentGroup group, int groupIndex)
    {
        if (group.AgentAt(groupIndex) is { } agent && _claims.TryGetValue(agent, out var claim)) return claim;
        RLLog.ErrorOnce(UnknownAgent, $"Group index {groupIndex} is no agent this stepper claimed; its rows are skipped.",
            group.GetType().Name);
        return null;
    }

    /// <summary>A group's closed steps [First, End) with their first final observation value, and its episodes.</summary>
    readonly record struct CloseSpan(int First, int End, int FirstFinal, int FirstEpisode, int EndEpisode);

    /// <summary>A group's decision requests [First, End) with their first observation value and mask byte.</summary>
    readonly record struct RequestSpan(int First, int End, int FirstObservation, int FirstMask);

    readonly record struct RequestRow(SinkState? State, int Row);

    sealed record Membership(SinkState State, int Id, AgentShape Shape);

    /// <summary>One sink's rows and its agents by id (a freed id is handed out again).</summary>
    sealed class SinkState(IAgentSink sink, DecisionRows rows)
    {
        readonly List<IAgent?> _byId = new();

        public IAgentSink Sink { get; } = sink;
        public DecisionRows Rows { get; } = rows;

        public int Join(IAgent agent)
        {
            int id = _byId.IndexOf(null);
            if (id < 0)
            {
                id = _byId.Count;
                _byId.Add(agent);
            }
            else _byId[id] = agent;
            return id;
        }

        public void Leave(int id) => _byId[id] = null;
    }
}
