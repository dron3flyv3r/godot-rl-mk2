using System;
using System.Collections.Generic;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Peers;
using GodotRL.Distributed.Sync;
using GodotRL.Distributed.Wire;
using GodotRL.Training;

namespace GodotRL.Distributed;

/// <summary>
/// The worker side of a multi-process run: connects to the learner, says <c>Hello</c>, applies <c>Welcome</c> and
/// synced values at version boundaries, links each behavior (<see cref="Link"/>), sends heartbeats and exits when told to
/// stop or when the learner goes away. Never blocks: <see cref="Poll"/> once per tick. It connects at its first poll, so
/// the settings below (set with an object initializer) are in place by then. The connection itself (handshake, refusal,
/// stop, silence, exit codes) is the shared <c>ClientLink</c>, the same a calibration trial worker uses.
/// </summary>
public sealed class WorkerClient : IDisposable
{
    public static readonly DiagnosticCode LearnerLost = new("multiprocess.learner_lost", Severity.Error,
        "A worker process lost its learner (it closed, crashed, or went silent), so the worker stops.",
        "Look at the learner's own output for why it stopped; a worker never trains alone.");

    readonly ITransport _transport;
    readonly ModuleLane _lane = new();
    readonly List<WorkerBehaviorLink> _links = new();
    readonly List<WorkerBehaviorLink> _starting = new();
    readonly Dictionary<ushort, WorkerBehaviorLink> _byHandle = new();
    LearnerPeer? _learner;
    ushort _nextRequest = 1;
    long _stepsAtBeat;
    long _beatAt;
    bool _roundIsCut;

    public WorkerClient(ITransport transport, WorkerArgs args)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(args);
        _transport = transport;
        Args = args;
        Synced = new SyncedValues(ProcessRole.Worker);
        Messages = new ModuleRouter(ProcessRole.Worker, _lane);
    }

    public WorkerArgs Args { get; }
    public SyncedValues Synced { get; }
    public ModuleRouter Messages { get; }
    /// <summary>Set when the run is over for this worker: the code it exits with (<see cref="WorkerExitCode"/>).</summary>
    public int? ExitCode => _learner?.ExitCode;
    /// <summary>Why it exits, in words; null while it runs.</summary>
    public string? ExitReason => _learner?.ExitReason;
    /// <summary>Why the learner stopped it, when it did.</summary>
    public StopReason? StoppedFor => _learner?.StoppedFor;
    public bool IsWelcomed => _learner?.IsWelcomed ?? false;
    /// <summary>
    /// A behavior waits for weights, so no agent of the scene may act: before a behavior's first weights, and (synchronous)
    /// between a shipped round and the next grant.
    /// </summary>
    public bool NeedsWeights
    {
        get
        {
            foreach (var link in _links)
                if (link.NeedsWeights) return true;
            return false;
        }
    }
    /// <summary>Every behavior this worker had has ended on the learner, or will because its steps were refused, while the run goes on.</summary>
    internal bool HasOnlyEnded
    {
        get
        {
            foreach (var link in _links)
                if (link.Ended is null && !link.IsRefused) return false;
            return _links.Count > 0;
        }
    }
    /// <summary>The behaviors this worker linked, in the order it did.</summary>
    public IReadOnlyList<WorkerBehaviorLink> Links => _links;

    /// <summary>The build id its <c>Hello</c> carries; the learner refuses another than its own (<see cref="LearnerOptions.BuildId"/>).</summary>
    public string BuildId { get; init; } = "";
    /// <summary>
    /// This worker's strategy for a behavior whose store learns this way, chosen as the learner chose it
    /// (<see cref="LearnerOptions.Sync"/>: pass the same chooser); null: the built-in for the mode. When its terms differ
    /// from the ones the learner sent, the worker is refused (exit code 3), since the two would not plan alike.
    /// </summary>
    public Func<LearningMode, SyncStrategy>? Sync { get; init; }
    public TimeSpan HeartbeatInterval { get; init; } = TimeSpan.FromSeconds(1);
    /// <summary>No word from the learner for this long (from the connect on, so also a learner that never welcomes) means it is gone: the worker exits with code 1.</summary>
    public TimeSpan HeartbeatTimeout { get; init; } = TimeSpan.FromSeconds(10);
    public TimeProvider Clock { get; init; } = TimeProvider.System;

    /// <summary>This worker's side of <paramref name="session"/>'s behavior; its <c>Spec</c> goes out once welcomed.</summary>
    public WorkerBehaviorLink Link(TrainingSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        foreach (var known in _links)
            if (ReferenceEquals(known.Session, session)) return known;
        var link = new WorkerBehaviorLink(this, session, _nextRequest++);
        _links.Add(link);
        if (IsWelcomed && ExitCode is null) link.SendSpec();
        return link;
    }

    /// <summary>The session ended here; the rounds the learner shares with this worker go on (<see cref="WorkerBehaviorLink.Leave"/>).</summary>
    public void Unlink(TrainingSession session)
    {
        foreach (var link in _links)
            if (ReferenceEquals(link.Session, session)) link.Leave();
    }

    /// <summary>
    /// Once per tick, after every agent acted: when the first synchronous behavior holds its share, the round ends for all of
    /// them and each ships what it holds; streamed behaviors ship and load on their own. A refused step ends the round too
    /// (<see cref="CutRound"/>).
    /// </summary>
    internal void PollLinks()
    {
        bool roundEnds = false;
        foreach (var link in _links)
        {
            link.Reload();
            link.PollStream();
            roundEnds |= link.IsCollecting && (_roundIsCut || link.HasShare);
        }
        _roundIsCut = false;
        if (!roundEnds) return;
        Messages.EndRound();
        foreach (var link in _links)
            if (link.IsCollecting) link.ShipRound();
    }

    /// <summary>
    /// A behavior of this round will send no more: the round ends for the others at this tick, so the learner need not wait for a
    /// share that may never fill to take the round, and end the behavior, at the same point in every rerun.
    /// </summary>
    internal void CutRound() => _roundIsCut = true;

    /// <summary>A streamed behavior ships: that ends a round only when no behavior syncs by rounds.</summary>
    internal void StreamShips()
    {
        foreach (var link in _links)
            if (link.Sync?.Kind == SyncKind.Rollouts && !link.IsClosed) return;
        Messages.EndRound();
    }

    /// <summary>
    /// Starts every behavior that waits, once all of them have weights: they load, then the synced values that came before
    /// them apply (a version boundary), then each plans its share. A behavior linked while others collect starts within
    /// their round, which is no boundary.
    /// </summary>
    internal bool TryStart()
    {
        bool waiting = false, boundary = true;
        foreach (var link in _links)
        {
            boundary &= !link.IsCollecting;
            if (!link.NeedsWeights) continue;
            if (!link.HasWeights) return false;
            waiting = true;
        }
        if (!waiting) return false;
        _starting.Clear();
        foreach (var link in _links)
            if (link.NeedsWeights) _starting.Add(link);
        long syncedBefore = 0;
        foreach (var link in _starting) syncedBefore = Math.Max(syncedBefore, link.LoadNext());
        if (boundary) Synced.ApplyPending(syncedBefore);
        foreach (var link in _starting) link.BeginCollecting();
        return true;
    }

    /// <summary>Connects (the first time), reads what the learner sent, and sends a heartbeat when one is due.</summary>
    public void Poll()
    {
        if (ExitCode is not null) return;
        var learner = _learner ??= LinkToLearner();
        learner.Receive();
        if (learner.BeatDue()) learner.Send(new Heartbeat(Phase(), StepsPerSecond(), NewestVersion(), Args.Copies));
    }

    public void Dispose()
    {
        foreach (var link in _links) link.Close();
        _lane.Dispose();
        _learner?.Dispose();
    }

    internal void Send<T>(in T message) where T : struct, IWireMessage<T> => _learner?.Send(message);

    /// <summary>
    /// The learner welcomed this worker: the synced values apply, the module lane opens (the learner reads module
    /// messages only from a welcomed worker), and every behavior's <c>Spec</c> goes out.
    /// </summary>
    internal void OnWelcome(in Welcome welcome)
    {
        _lane.Connect(_learner!.Channel!);
        Synced.ReadAll(welcome.Synced);
        Synced.ApplyPending();
        foreach (var link in _links)
            if (!link.IsClosed) link.SendSpec();
    }

    internal void OnSpecAnswer(in SpecAnswer answer)
    {
        WorkerBehaviorLink? link = null;
        foreach (var candidate in _links)
            if (candidate.Request == answer.Request) link = candidate;
        if (link is null) throw new WireFormatException($"The learner answered spec request {answer.Request}, which this worker never sent.");
        if (!answer.Accepted)
        {
            _learner!.Exit(WorkerExitCode.Refused, $"the learner refused behavior '{link.Session.Behavior}': {answer.Reason}");
            return;
        }
        var sync = SyncStrategy.Choose(Sync, TrainerFacts.LearningOf(link.Session.Trainer!));
        if (sync.Terms != answer.Sync)
        {
            string reason = $"behavior '{link.Session.Behavior}' syncs by {answer.Sync} on the learner but by {sync.Terms} on this worker; " +
                "give both the same sync strategy";
            Send(new Refused(RefuseReason.Sync, reason));
            _learner!.Exit(WorkerExitCode.Refused, reason);
            return;
        }
        link.Accepted(answer.Handle, sync);
        _byHandle[answer.Handle] = link;
    }

    internal void OnWeights(in Weights weights) => LinkOf(weights.Handle).Receive(weights);

    internal void OnBehaviorEnded(in BehaviorEnded message) => LinkOf(message.Handle).AnnounceEnd(message);

    WorkerBehaviorLink LinkOf(ushort handle) => _byHandle.TryGetValue(handle, out var link)
        ? link
        : throw new WireFormatException($"The learner sent a message for behavior handle {handle}, which it never gave this worker.");

    internal void OnModule(in Module module) => _lane.Enqueue(module.Frame.Span);

    /// <summary>
    /// The run is over for this worker: every behavior's link closes. When the learner stopped the run, its <c>Stop</c> is
    /// the last version boundary, so the values it sent just before take effect (the watchers see the run's final values).
    /// </summary>
    internal void OnExit(int code)
    {
        foreach (var link in _links) link.Close();
        if (code == WorkerExitCode.Stopped) Synced.ApplyPending();
    }

    LearnerPeer LinkToLearner()
    {
        _beatAt = Clock.GetTimestamp();
        return new LearnerPeer(this, _transport, Args, BuildId, HeartbeatInterval, HeartbeatTimeout, Clock);
    }

    WorkerPhase Phase()
    {
        var phase = WorkerPhase.Collecting;
        foreach (var link in _links)
        {
            if (link.IsClosed) continue;
            if (link.Phase == WorkerPhase.Waiting) return WorkerPhase.Waiting;
            if (link.Phase == WorkerPhase.Streaming) phase = WorkerPhase.Streaming;
        }
        return phase;
    }

    int NewestVersion()
    {
        int version = -1;
        foreach (var link in _links) version = Math.Max(version, link.Version);
        return version;
    }

    /// <summary>The steps its sessions took per second since the last heartbeat.</summary>
    float StepsPerSecond()
    {
        long steps = 0;
        foreach (var link in _links) steps += link.Session.Trainer?.TotalSteps ?? 0;
        double seconds = Clock.GetElapsedTime(_beatAt).TotalSeconds;
        float rate = seconds > 0 ? (float)((steps - _stepsAtBeat) / seconds) : 0f;
        _stepsAtBeat = steps;
        _beatAt = Clock.GetTimestamp();
        return rate;
    }
}
