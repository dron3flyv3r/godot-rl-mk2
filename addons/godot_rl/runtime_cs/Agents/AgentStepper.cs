using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using GodotRL.Actions;
using GodotRL.Curriculum;
using GodotRL.Diagnostics;
using GodotRL.Teams;
using GodotRL.Training;

namespace GodotRL.Bridge;

/// <summary>
/// Drives every registered agent in two phases per physics tick (close all, then begin/decide/end), after all
/// game code (priority <see cref="Priority"/>), through their <see cref="IAgentGroup"/>s only: the GDScript group
/// (<see cref="GdStepperProxy"/>) and any other group an agent brings (the C# twin's). Per tick: every group's
/// <c>CloseAll</c> into one <see cref="ClosedSteps"/>, steps to each claimed agent's <see cref="IAgentSink"/>, then
/// every sink's <see cref="IAgentSink.ClosePhaseDone"/>; every group's <c>BeginAll</c> into one <see cref="DecisionRequests"/>, one <see cref="DecisionRows"/> per sink to its
/// <see cref="IAgentSink.Decide"/> (what a sink asks of an agent in its rows is passed on), each group's action rows
/// back through <c>ApplyActions</c>; every group's
/// <c>EndAll</c>, then its <c>TakeRecords</c> to <see cref="IAgentSink.Record"/>; then <see cref="Ticked"/>. When a new match may bring
/// other players (<see cref="IMatchListener.ChangesPlayers"/>), records are also taken before the begin phase, so what an agent recorded as its episode ended goes to
/// whoever played that match.
/// Each group's entries are read from the span it appended (counts before and after its call). A row of an agent
/// nobody claimed is skipped by that agent's own widths (and its action row is zeros), so the rows after it stay
/// aligned.
/// </summary>
internal sealed partial class AgentStepper : Node
{
    public const int Priority = 1_000_000_000;

    static readonly DiagnosticCode UnknownAgent = new("agent.unknown_in_batch", Severity.Error,
        "An agent group handed the training a row for an agent it never claimed; that row is skipped.",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");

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
    /// <summary>The row widths of unclaimed agents whose rows arrived anyway, by their own specs.</summary>
    readonly Dictionary<IAgent, AgentShape> _strayShapes = new();
    float[] _actions = new float[64];

    public AgentStepper() => ProcessPhysicsPriority = Priority;

    /// <summary>After every tick, once all groups ran every phase (the Academy polls its sessions here).</summary>
    public event Action? Ticked;

    /// <summary>Who plays with whom, for algorithms that learn from teammates; null when nobody asked.</summary>
    public TeamBoard? Teams { get; set; }

    /// <summary>Told of every match that begins; null when nobody asked.</summary>
    public IMatchListener? Matches { get; set; }

    /// <summary>The claimed agents, in claim order.</summary>
    public IReadOnlyList<IAgent> Agents => _agents;
    /// <summary>The groups this stepper ticks, in the order they were added (<see cref="Drive"/>).</summary>
    public IReadOnlyList<IAgentGroup> Groups => _groups;

    /// <summary>Ticks <paramref name="group"/> from now on, also its agents nobody claimed (they act locally).</summary>
    public void Drive(IAgentGroup group)
    {
        if (!_groups.Contains(group)) _groups.Add(group);
    }

    /// <summary>Stops ticking <paramref name="group"/> (it left); its claimed agents are released.</summary>
    public void StopDriving(IAgentGroup group)
    {
        if (!_groups.Remove(group)) return;
        for (int i = _agents.Count - 1; i >= 0; i--)
            if (_agents[i].Group == group) Release(_agents[i]);
    }

    /// <summary>
    /// <paramref name="agent"/> is decided by <paramref name="sink"/> from now on: it becomes external and gets the
    /// sink's lowest free agent id. Its group must be driven (<see cref="Drive"/>) for its rows to arrive. Its rows have
    /// the sink's <see cref="IAgentSink.Shape"/>; an agent whose observation is another size is refused (reported once).
    /// </summary>
    public void Claim(IAgent agent, IAgentSink sink)
    {
        if (_claims.ContainsKey(agent)) return;
        var shape = sink.Shape;
        if (agent.Observation.TotalSize != shape.ObservationWidth)
        {
            RLLog.ErrorOnce(RLContract.DiagnosticCodes.AgentShapeDiffers,
                $"It observes {agent.Observation.TotalSize} values; its behavior's rows have {shape.ObservationWidth}.", agent.Body.GetPath());
            return;
        }
        if (!_sinks.TryGetValue(sink, out var state))
        {
            state = new SinkState(sink, new DecisionRows(shape));
            _sinks[sink] = state;
            _sinkOrder.Add(state);
        }
        _strayShapes.Remove(agent);
        _claims[agent] = new Membership(state, state.Join(agent), shape, unchecked((long)agent.Body.GetInstanceId()));
        _agents.Add(agent);
        agent.IsExternal = true;
    }

    public void Release(IAgent agent)
    {
        _strayShapes.Remove(agent);
        if (!_claims.Remove(agent, out var claim)) return;
        if (claim.State.Leave(claim.Id)) agent.PlayHeuristic(false);
        claim.State.Sink.Departed(claim.Id);
        _agents.Remove(agent);
        agent.IsExternal = false;
    }

    /// <summary>The sink's id of a claimed agent; -1 when unclaimed.</summary>
    public int IdOf(IAgent agent) => _claims.TryGetValue(agent, out var claim) ? claim.Id : -1;

    /// <summary>Adds the agents <paramref name="sink"/> decides to <paramref name="into"/>, in claim order.</summary>
    public void AgentsOf(IAgentSink sink, List<IAgent> into)
    {
        foreach (var agent in _agents)
            if (_claims[agent].State.Sink == sink) into.Add(agent);
    }

    /// <summary>
    /// One tick, or none while the tree is paused: a stepper runs in a paused tree only when its Academy keeps polling (a
    /// learner's preview paused for an update), and the scene is frozen then, so its agents are held where they are (no
    /// step, no decision, no episode end) and carry on when it resumes. <see cref="Ticked"/> still fires.
    /// </summary>
    public override void _PhysicsProcess(double delta)
    {
        if (GetTree().Paused) Ticked?.Invoke();
        else Tick();
    }

    /// <summary>One tick for every agent of every group.</summary>
    public void Tick()
    {
        CloseAll();
        if (Matches is { ChangesPlayers: true }) TakeRecords();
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
        if (Teams is { } teams)
            foreach (var (team, amount) in _closed.TeamRewards) teams.Pay(team, amount);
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
            var claim = ClaimOf(group, _closed.Agents[i]);
            if ((claim?.Shape ?? StrayShape(group, _closed.Agents[i])) is not { } shape) break;
            int width = outcome == StepOutcome.Continued ? 0 : shape.ObservationWidth;
            claim?.State.Sink.StepClosed(claim.Id, _closed.Rewards[i], outcome, finals.Slice(final, width));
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
        if (Teams is { } teams)
            foreach (long team in _requests.OverTeams) teams.MatchOver(team);
        if (Matches is { } listener)
            foreach (var match in _requests.Matches) listener.MatchBegins(match, _requests);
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
                AgentShape shape;
                if (ClaimOf(_groups[g], _requests.Agents[i]) is { } claim)
                {
                    shape = claim.Shape;
                    _requestRows.Add(new RequestRow(claim.State, claim.State.Rows.Count, shape.ActionWidth));
                    claim.State.Rows.Add(claim.Id, observations.Slice(observation, shape.ObservationWidth), masks.Slice(mask, shape.MaskWidth), _requests.Teams[i], claim.Self);
                }
                else if (StrayShape(_groups[g], _requests.Agents[i]) is { } stray)
                {
                    shape = stray;
                    _requestRows.Add(new RequestRow(null, 0, shape.ActionWidth));
                }
                else
                {
                    for (; i < span.End; i++) _requestRows.Add(default);
                    break;
                }
                observation += shape.ObservationWidth;
                mask += shape.MaskWidth;
            }
        }
        foreach (var state in _sinkOrder)
            if (state.Rows.Count > 0)
            {
                state.Sink.Decide(state.Rows);
                PassOn(state);
            }
        Teams?.TickDone();
    }

    /// <summary>What the sink asked in its rows: whose episode it ended, and whom the game's heuristic plays (told only when that changes).</summary>
    static void PassOn(SinkState state)
    {
        var rows = state.Rows;
        for (int row = 0; row < rows.Count; row++)
        {
            int id = rows.AgentAt(row);
            if (rows.Interrupts(row)) state.AgentOf(id)?.Interrupt();
            if (state.ChangesHeuristic(id, rows.PlaysHeuristic(row))) state.AgentOf(id)?.PlayHeuristic(rows.PlaysHeuristic(row));
        }
    }

    void ApplyActions()
    {
        for (int g = 0; g < _groups.Count; g++)
        {
            var span = _requestSpans[g];
            int length = 0;
            for (int i = span.First; i < span.End; i++)
            {
                var request = _requestRows[i];
                if (length + request.Width > _actions.Length) Array.Resize(ref _actions, Math.Max(_actions.Length * 2, length + request.Width));
                var row = _actions.AsSpan(length, request.Width);
                if (request.State is { } state) state.Rows.Action(request.Row).CopyTo(row);
                else row.Clear();
                length += request.Width;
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
                    claim.State.Sink.Record(claim.Id, _records.Metrics[i], _records.Values[i], TableVersion.FromWire(_records.TableVersions[i]));
    }

    /// <summary>The claim of the agent at <paramref name="groupIndex"/>; null (reported once) when nobody claimed it.</summary>
    Membership? ClaimOf(IAgentGroup group, int groupIndex)
    {
        if (group.AgentAt(groupIndex) is { } agent && _claims.TryGetValue(agent, out var claim)) return claim;
        RLLog.ErrorOnce(UnknownAgent, $"Group index {groupIndex} is no agent this stepper claimed; its rows are skipped.",
            group.GetType().Name);
        return null;
    }

    /// <summary>
    /// The row widths of an unclaimed agent, by its own specs (default heads); null when the group has no agent at
    /// <paramref name="groupIndex"/>, so its widths, and those of every row after it, are unknown.
    /// </summary>
    AgentShape? StrayShape(IAgentGroup group, int groupIndex)
    {
        if (group.AgentAt(groupIndex) is not { } agent) return null;
        if (_strayShapes.TryGetValue(agent, out var shape)) return shape;
        var layout = agent.Actions.ResolveHeads(HeadCaps.None, new DiagnosticList()).Layout;
        return _strayShapes[agent] = AgentShape.Of(agent.Observation, layout);
    }

    /// <summary>A group's closed steps [First, End) with their first final observation value, and its episodes.</summary>
    readonly record struct CloseSpan(int First, int End, int FirstFinal, int FirstEpisode, int EndEpisode);

    /// <summary>A group's decision requests [First, End) with their first observation value and mask byte.</summary>
    readonly record struct RequestSpan(int First, int End, int FirstObservation, int FirstMask);

    /// <summary>A decision request's action row: row <paramref name="Row"/> of a sink's rows, or zeros without a sink.</summary>
    readonly record struct RequestRow(SinkState? State, int Row, int Width);

    /// <param name="Self">The agent's instance id: its side while it has no team.</param>
    sealed record Membership(SinkState State, int Id, AgentShape Shape, long Self);

    /// <summary>One sink's rows and its agents by id (a freed id is handed out again).</summary>
    sealed class SinkState(IAgentSink sink, DecisionRows rows)
    {
        readonly List<IAgent?> _byId = new();
        readonly List<bool> _heuristics = new();

        public IAgentSink Sink { get; } = sink;
        public DecisionRows Rows { get; } = rows;

        public int Join(IAgent agent)
        {
            int id = _byId.IndexOf(null);
            if (id < 0)
            {
                id = _byId.Count;
                _byId.Add(agent);
                _heuristics.Add(false);
            }
            else _byId[id] = agent;
            return id;
        }

        /// <summary>True when the game's heuristic was playing the agent.</summary>
        public bool Leave(int id)
        {
            _byId[id] = null;
            return ChangesHeuristic(id, false);
        }

        public bool ChangesHeuristic(int id, bool plays)
        {
            if (_heuristics[id] == plays) return false;
            _heuristics[id] = plays;
            return true;
        }

        public IAgent? AgentOf(int id) => id < _byId.Count ? _byId[id] : null;
    }
}
