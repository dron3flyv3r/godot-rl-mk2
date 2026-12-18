using System;
using System.Collections.Generic;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Frames;
using GodotRL.Distributed.Layout;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Peers;
using GodotRL.Distributed.Sync;
using GodotRL.Distributed.Wire;
using GodotRL.State;
using GodotRL.Training;

namespace GodotRL.Distributed;

/// <summary>
/// A worker's side of one behavior: sends its <c>Spec</c>, waits for the handle, loads each <c>Weights</c> into the
/// session's trainer and ships its steps as fragments by the plan the strategy sets (built from the terms the learner
/// sent with the handle, so both sides use one strategy). The trainer only decides and keeps steps here; it never updates.
/// <para>Synchronous rounds: each <c>Weights</c> is the grant of one round. The link loads it (an empty snapshot keeps the
/// version it holds), applies pending synced values, collects its share of the update, ships it, and waits for the next
/// grant (<see cref="NeedsWeights"/>) while the route holds the scene still, so every round starts from the state the
/// last one left. Streamed: it ships a fragment whenever it holds the planned steps and, when newer weights arrive, ships
/// what it holds and loads them at once.</para>
/// </summary>
public sealed class WorkerBehaviorLink
{
    readonly WorkerClient _client;
    readonly Queue<PendingWeights> _pending = new();
    readonly SceneReports _reports = new();
    readonly WireBuffer _steps = new();
    readonly DiagnosticList _diagnostics = new();
    LinkState _state = LinkState.Requesting;
    PendingWeights? _held;
    ITrainer? _loadedInto;
    int _target = 1;
    int _reported;

    internal WorkerBehaviorLink(WorkerClient client, TrainingSession session, ushort request)
    {
        _client = client;
        Session = session;
        Request = request;
        if (session.Trainer is null) throw new ArgumentException("The session has no trainer.", nameof(session));
        session.Callbacks.Add(new EpisodeTap(_reports));
    }

    public TrainingSession Session { get; }
    /// <summary>Null until the learner accepted the behavior's <c>Spec</c>.</summary>
    public ushort? Handle { get; private set; }
    /// <summary>The newest policy version loaded; -1 before the first weights.</summary>
    public int Version { get; private set; } = -1;
    /// <summary>The behavior's strategy on this worker; null until the learner accepted the <c>Spec</c> and sent its terms.</summary>
    public SyncStrategy? Sync { get; private set; }
    public int FragmentsSent { get; private set; }
    public long StepsSent { get; private set; }

    /// <summary>
    /// Its agents must not act until weights arrive: before the first ones, and (synchronous) between a shipped round and
    /// the next grant.
    /// </summary>
    public bool NeedsWeights => _state is LinkState.Requesting or LinkState.Waiting;

    public WorkerPhase Phase => _state switch
    {
        LinkState.Waiting => WorkerPhase.Waiting,
        LinkState.Streaming => WorkerPhase.Streaming,
        LinkState.Collecting => WorkerPhase.Collecting,
        _ => WorkerPhase.Starting,
    };

    internal ushort Request { get; }
    internal bool IsClosed => _state == LinkState.Closed;

    /// <summary>
    /// The steps of this worker's next fragment (fixed when its weights load, at the version boundary), by the strategy's plan for the run's layout (a synced value), the
    /// trainer's update size and the agents it counts (its active agents: on a worker, the agents its scene claimed for the
    /// session). A trainer that counts no agents is taken as one per game copy.
    /// </summary>
    public int FragmentSteps()
    {
        var sync = Sync ?? throw new InvalidOperationException("The learner has not accepted the behavior yet.");
        var (stepsPerUpdate, floor, agents) = TrainerFacts.UpdateSizeOf(Session.Trainer!);
        var layout = _client.Synced.TryGet(RunKeys.Layout, out var known) ? known : new WorkerLayout(1, _client.Args.Copies);
        if (agents <= 0) return sync.PlanFragments(layout, 1, stepsPerUpdate, floor).StepsOf(layout.CopiesPerWorker);
        int perCopy = (agents + layout.CopiesPerWorker - 1) / layout.CopiesPerWorker;
        return sync.PlanFragments(layout, perCopy, stepsPerUpdate, floor).StepsOf(agents);
    }

    internal void SendSpec() =>
        _client.Send(new Spec(Request, Session.Behavior, SignatureBytes.Of(Session.Trainer!.Signature)));

    internal void Accepted(ushort handle, SyncStrategy sync)
    {
        Handle = handle;
        Sync = sync;
    }

    /// <summary>Kept until its round begins (synchronous), or as the newest to load (streamed).</summary>
    internal void Receive(in Weights weights)
    {
        if (IsClosed) return;
        if (Sync?.Kind == SyncKind.Streamed && !weights.Snapshot.IsEmpty) _pending.Clear();
        _pending.Enqueue(new PendingWeights(weights.Version, weights.Snapshot.ToArray(), weights.Statistics.ToArray()));
    }

    /// <summary>When the link needs weights and has them: loads them, applies synced values (the boundary) and starts collecting.</summary>
    internal bool TryStart()
    {
        Reload();
        if (!NeedsWeights || !_pending.TryDequeue(out var weights)) return false;
        Load(weights);
        return true;
    }

    /// <summary>Once per tick, after the agents ticked: ships the fragment once it holds its steps; streamed, loads newer weights.</summary>
    internal void Poll()
    {
        Reload();
        if (_state is not (LinkState.Collecting or LinkState.Streaming) || Session.Trainer is not { } trainer) return;
        if (trainer.PendingSteps >= _target) Ship(trainer);
        if (_state == LinkState.Streaming && _pending.TryDequeue(out var newer))
        {
            if (trainer.PendingSteps > 0) Ship(trainer);
            Load(newer);
        }
        ReportDiagnostics();
    }

    internal void Close()
    {
        _state = LinkState.Closed;
        _pending.Clear();
    }

    void Load(PendingWeights weights)
    {
        if (!weights.IsGrant)
        {
            _held = weights;
            _loadedInto = Session.Trainer;
            PolicyWeights.Load(Session.Trainer!, weights.Snapshot, weights.Statistics, _diagnostics);
        }
        Version = weights.Version;
        _client.Synced.ApplyPending();
        _target = Math.Max(1, FragmentSteps());
        _state = Sync!.Kind == SyncKind.Rollouts ? LinkState.Collecting : LinkState.Streaming;
        ReportDiagnostics();
    }

    /// <summary>The session built a new trainer (a preflight's, then the run's): it gets the weights the old one held.</summary>
    void Reload()
    {
        if (_held is null || Session.Trainer is not { } trainer || ReferenceEquals(trainer, _loadedInto)) return;
        _loadedInto = trainer;
        PolicyWeights.Load(trainer, _held.Snapshot, _held.Statistics, _diagnostics);
    }

    /// <summary>The closed steps, the statistic deltas and the scene's reports since the last fragment, as one fragment.</summary>
    void Ship(ITrainer trainer)
    {
        var steps = trainer.TakeSteps();
        _steps.Clear();
        StepColumns.Write(_steps, steps);
        var deltas = SyncedStatistics.TakeDeltas(trainer.State);
        var reports = _reports.Take(Session.GameMetrics);
        int agents = trainer.Get<ActiveAgents>()?.Count ?? 0;
        _client.Send(new Fragment(Handle!.Value, Version, FragmentsSent, agents, _steps.WrittenMemory, deltas, reports, ReadOnlyMemory<byte>.Empty));
        FragmentsSent++;
        StepsSent += steps.Count;
        if (Sync!.Kind == SyncKind.Rollouts) _state = LinkState.Waiting;
    }

    void ReportDiagnostics()
    {
        for (; _reported < _diagnostics.All.Count; _reported++) RLLog.Report(_diagnostics.All[_reported]);
    }

    enum LinkState : byte { Requesting, Collecting, Waiting, Streaming, Closed }
}
