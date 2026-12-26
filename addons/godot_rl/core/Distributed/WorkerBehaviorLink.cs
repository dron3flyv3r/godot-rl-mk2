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
using GodotRL.Keys;
using GodotRL.State;
using GodotRL.Training;

namespace GodotRL.Distributed;

/// <summary>
/// A worker's side of one behavior: sends its <c>Spec</c>, waits for the handle, loads each <c>Weights</c> into the
/// session's trainer and ships its steps as fragments by the plan the strategy sets (built from the terms the learner
/// sent with the handle, so both sides use one strategy). The trainer only decides and keeps steps here; it never updates.
/// <para>Synchronous rounds: each <c>Weights</c> is the grant of one round. The link loads it (an empty snapshot keeps the
/// version it holds), collects until the worker's round ends, ships what it holds, and waits for the next grant
/// (<see cref="NeedsWeights"/>). The round is the worker's, not the link's: its <see cref="WorkerClient"/> ends and starts it
/// for every synchronous behavior at once. Streamed: it ships a fragment whenever it holds the planned steps and, when newer weights arrive, ships
/// what it holds and loads them at once.</para>
/// <para>Steady state allocates nothing here: received weights are copied into pooled buffers, and each fragment's steps
/// are cut into one kept table and written into one kept buffer.</para>
/// </summary>
public sealed class WorkerBehaviorLink
{
    readonly WorkerClient _client;
    readonly Queue<PendingWeights> _pending = new();
    readonly ReusePool<PendingWeights> _weightsPool = new(static () => new PendingWeights());
    readonly SceneReports _reports = new();
    readonly WireBuffer _steps = new();
    readonly WireBuffer _attached = new();
    readonly WireBuffer _blocks = new();
    readonly DiagnosticList _diagnostics = new();
    readonly HashSet<int> _collectors = new();
    LinkState _state = LinkState.Requesting;
    PendingWeights? _held;
    StepTable? _shipped;
    ITrainer? _loadedInto;
    int _target = 1;
    BehaviorEnded? _announcedEnd;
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
    /// <summary>It takes part in the worker's synchronous round now.</summary>
    internal bool IsCollecting => _state == LinkState.Collecting;
    internal bool HasWeights => _pending.Count > 0;
    /// <summary>It holds its share of an update.</summary>
    internal bool HasShare => Session.Trainer is { } trainer && trainer.PendingSteps >= _target;
    /// <summary>Its steps were refused here, and the learner was told.</summary>
    internal bool IsRefused { get; private set; }
    /// <summary>Why the behavior ended on the learner, once its last weights are loaded; null before.</summary>
    internal BehaviorEnded? Ended { get; private set; }

    /// <summary>
    /// The steps of this worker's next fragment (fixed when its weights load, at the version boundary): its share of an
    /// update by the strategy's plan for the run's workers (a synced value), the trainer's update size and the agents that
    /// count (<see cref="CountedAgents"/>), whichever copies they play in. A trainer that counts no agents is taken as one
    /// per game copy.
    /// </summary>
    public int FragmentSteps()
    {
        var sync = Sync ?? throw new InvalidOperationException("The learner has not accepted the behavior yet.");
        var (stepsPerUpdate, floor, active) = TrainerFacts.UpdateSizeOf(Session.Trainer!);
        int agents = CountedAgents(active);
        var layout = _client.Synced.TryGet(RunKeys.Layout, out var known) ? known : new WorkerLayout(1, _client.Args.Copies);
        if (agents <= 0) return sync.PlanFragments(layout, 1, stepsPerUpdate, floor).StepsOf(layout.CopiesPerWorker);
        return sync.PlanFragments(new WorkerLayout(layout.Workers, 1), agents, stepsPerUpdate, floor).StepsOf(agents);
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
        if (IsClosed || Ended is not null) return;
        if (Sync?.Kind == SyncKind.Streamed && !weights.Snapshot.IsEmpty)
            while (_pending.TryDequeue(out var older)) _weightsPool.Return(older);
        var pending = _weightsPool.Rent();
        pending.Fill(weights, _announcedEnd, _client.Synced.ReceivedCount);
        _pending.Enqueue(pending);
    }

    /// <summary>The behavior ended on the learner: the next weights are its last.</summary>
    internal void AnnounceEnd(in BehaviorEnded message) => _announcedEnd = message;

    /// <summary>Loads its next weights; its round begins with <see cref="BeginCollecting"/>. Returns how many synced values came before them.</summary>
    internal long LoadNext()
    {
        var next = _pending.Dequeue();
        long syncedBefore = next.SyncedBefore;
        Load(next);
        return syncedBefore;
    }

    /// <summary>Collects with the weights it loaded, up to a share planned from the synced values that apply now.</summary>
    internal void BeginCollecting()
    {
        if (Ended is not null) return;
        _target = Math.Max(1, FragmentSteps());
        _state = Sync!.Kind == SyncKind.Rollouts ? LinkState.Collecting : LinkState.Streaming;
    }

    /// <summary>The worker's round ended: whatever the behavior holds goes to the learner, its whole share or not.</summary>
    internal void ShipRound()
    {
        Ship(Session.Trainer!);
        _state = LinkState.Waiting;
    }

    /// <summary>Streamed, once per tick after the agents ticked: ships the fragment once it holds its steps and loads newer weights.</summary>
    internal void PollStream()
    {
        if (_state != LinkState.Streaming || Session.Trainer is not { } trainer) return;
        if (HasShare) ShipStream(trainer);
        if (!_pending.TryDequeue(out var newer)) return;
        if (trainer.PendingSteps > 0) ShipStream(trainer);
        Load(newer);
        _client.Synced.ApplyPending();
        BeginCollecting();
    }

    void ShipStream(ITrainer trainer)
    {
        _client.StreamShips();
        Ship(trainer);
    }

    /// <summary>
    /// The session ended on this worker alone. When its steps were refused, the learner is told and ends the behavior for the
    /// whole run; what this worker still holds of it is not sent. When a callback finished it here,
    /// the learner still trains the behavior and waits
    /// for this worker in every round, so a synchronous link stays in the rounds and ships what is left, then empty fragments.
    /// </summary>
    internal void Leave()
    {
        if (IsClosed) return;
        if (Session.RefusedSteps is { } problems && Handle is { } handle)
        {
            IsRefused = true;
            _client.Send(new StepsRefused(handle, problems));
            if (IsCollecting) _client.CutRound();
            Close();
        }
        else if (Sync?.Kind == SyncKind.Streamed) Close();
    }

    internal void Close()
    {
        _state = LinkState.Closed;
        _pending.Clear();
    }

    /// <summary>Full weights are loaded and kept (a new trainer gets them, <see cref="Reload"/>); a grant goes back to the pool at once.</summary>
    void Load(PendingWeights weights)
    {
        if (!weights.IsGrant)
        {
            if (_held is { } replaced) _weightsPool.Return(replaced);
            _held = weights;
            _loadedInto = Session.Trainer;
            PolicyWeights.Load(Session.Trainer!, weights.Snapshot, weights.Statistics, _diagnostics);
        }
        else _weightsPool.Return(weights);
        Version = weights.Version;
        if (weights.Ending is { } ending)
        {
            Ended = ending;
            Close();
        }
        ReportDiagnostics();
    }

    /// <summary>The session built a new trainer (a preflight's, then the run's): it gets the weights the old one held.</summary>
    internal void Reload()
    {
        if (_held is null || Session.Trainer is not { } trainer || ReferenceEquals(trainer, _loadedInto)) return;
        _loadedInto = trainer;
        _shipped = null;
        PolicyWeights.Load(trainer, _held.Snapshot, _held.Statistics, _diagnostics);
    }

    /// <summary>The closed steps, the statistic deltas and the scene's reports since the last fragment, as one fragment.</summary>
    void Ship(ITrainer trainer)
    {
        var steps = TakeSteps(trainer);
        _steps.Clear();
        StepColumns.Write(_steps, steps);
        var deltas = SyncedStatistics.TakeDeltas(trainer.State);
        var reports = _reports.Take(Session.GameMetrics);
        bool full = steps.Count >= _target;
        NoteCollectors(steps);
        int agents = Sync!.Kind == SyncKind.Rollouts ? _collectors.Count : trainer.Get<ActiveAgents>()?.Count ?? 0;
        _client.Send(new Fragment(Handle!.Value, Version, FragmentsSent, agents, full, _steps.WrittenMemory, deltas, reports, BlocksOf(trainer)));
        FragmentsSent++;
        StepsSent += steps.Count;
    }

    /// <summary>What belongs to the steps just taken without being a column of them (<see cref="IStepAttachment"/>).</summary>
    ReadOnlyMemory<byte> BlocksOf(ITrainer trainer)
    {
        if (trainer.Get<IStepAttachment>() is not { } attachment) return ReadOnlyMemory<byte>.Empty;
        _attached.Clear();
        attachment.WriteTaken(_attached);
        _blocks.Clear();
        FragmentBlocks.Begin(_blocks, 1);
        FragmentBlocks.Write(_blocks, attachment.Block, _attached.Written);
        return _blocks.WrittenMemory;
    }

    /// <summary>
    /// The agents the next share is planned for. In synchronous rounds: those that collected steps in the last round, so
    /// agents that sit out don't raise the step floor; after a round without steps, before the first one, and when streaming,
    /// the trainer's <paramref name="active"/> agents (on a worker, the agents its scene claimed for the session).
    /// </summary>
    int CountedAgents(int active) => active > 0 && _collectors.Count > 0 ? _collectors.Count : active;

    void NoteCollectors(StepTable steps)
    {
        if (Sync!.Kind != SyncKind.Rollouts) return;
        _collectors.Clear();
        foreach (int agent in steps.Column(Std.Columns.Agent)) _collectors.Add(agent);
    }

    /// <summary>The trainer's closed steps: the first time in the table it makes, which is kept and refilled after.</summary>
    StepTable TakeSteps(ITrainer trainer)
    {
        if (_shipped is null) return _shipped = trainer.TakeSteps();
        trainer.TakeSteps(_shipped);
        return _shipped;
    }

    void ReportDiagnostics()
    {
        for (; _reported < _diagnostics.All.Count; _reported++) RLLog.Report(_diagnostics.All[_reported]);
    }

    enum LinkState : byte { Requesting, Collecting, Waiting, Streaming, Closed }
}
