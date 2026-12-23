using System;
using System.Collections.Generic;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Layout;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Peers;
using GodotRL.Distributed.Status;
using GodotRL.Distributed.Sync;
using GodotRL.Distributed.Wire;
using GodotRL.Seeding;
using GodotRL.Training;

namespace GodotRL.Distributed;

/// <summary>
/// The learner side of a multi-process run: listens for workers, checks each one's <c>Hello</c> and each behavior's
/// <c>Spec</c>, takes their fragments by its sync strategy, updates, and sends weights and synced values back. Never
/// blocks: <see cref="Poll"/> once per tick does all of it. Usable without a scene (over a <c>LoopbackTransport</c>).
/// <para>Its status, synced values and module messages exist from construction; its workers once it has a layout (given in
/// <see cref="LearnerOptions.Layout"/>, or later through <see cref="Begin"/> when calibration finds it). With a launcher
/// it starts workers 1..n at its first poll after that. A worker that stops answering (no heartbeat for
/// <see cref="LearnerOptions.HeartbeatTimeout"/>), closes its channel, exits, or does not say <c>Hello</c> within
/// <see cref="LearnerOptions.JoinTimeout"/> is lost: dropped from the round, started again with the same id and seed up to
/// <see cref="LearnerOptions.Restarts"/> times, then given up. A refused worker (protocol, build, token, signature) is
/// given up at once. When every worker is given up, the run fails. Synchronous runs that lose a worker are marked not
/// reproducible, unless it was refused before the first round was trained. <see cref="Stop"/> is the run's last version
/// boundary.</para>
/// </summary>
public sealed class Learner : IDisposable
{
    public static readonly DiagnosticCode WorkerRefused = new("multiprocess.worker_refused", Severity.Error,
        "A worker process was refused by the learner (another protocol or build, a wrong run token, or a behavior whose policy differs), so it does not take part in the run.",
        "Build the project once more so the learner and its workers run the same code and scene; the message says what differs.");
    public static readonly DiagnosticCode WorkerLost = new("multiprocess.worker_lost", Severity.Error,
        "A worker process was lost more often than its restarts allow, so it was given up; the run goes on with the others.",
        "Read the worker's own output (prefixed \"worker n\") for why it stopped; raise RLMultiProcess.restarts if it only fails now and then.");
    public static readonly DiagnosticCode NotReproducible = new("multiprocess.not_reproducible", Severity.Warning,
        "A synchronous multi-process run lost a worker, so a rerun with the same seed will not give the same model.",
        "Nothing to fix for this run; for a reproducible run, find out why the worker stopped (its output is prefixed \"worker n\").");
    public static readonly DiagnosticCode BadFragment = new("multiprocess.bad_fragment", Severity.Error,
        "A worker's steps could not be trained on (they do not fit the learner's trainer), so they were dropped.",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");

    static readonly TimeSpan ExitGrace = TimeSpan.FromSeconds(3);

    readonly IChannelListener _listener;
    WorkerSlot[] _slots = [];
    readonly List<WorkerPeer> _joining = new();
    readonly List<LearnerBehaviorHost> _hosts = new();
    readonly RolloutRounds _rounds;
    readonly Dictionary<TrainingSession, LearnerBehaviorHost> _bySession = new();
    readonly List<PendingSpec> _specs = new();
    readonly WireBuffer _synced = new();
    readonly Heartbeats _beat;
    readonly AdmissionGate _gate;
    readonly WorkerProcesses _processes;
    readonly TimeProvider _clock;
    long _updateStartedAt;
    string? _failure;
    WorkerLayout? _resumedFrom;
    bool _started;
    bool _stopping;
    bool _disposed;

    public Learner(ITransport transport, LearnerOptions options)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(options);
        Options = options;
        _clock = options.Clock;
        Messages = new ModuleRouter(ProcessRole.Learner);
        Synced = new SyncedValues(ProcessRole.Learner);
        _beat = new Heartbeats(_clock, options.HeartbeatInterval, options.HeartbeatTimeout);
        _gate = new AdmissionGate(options.Token, options.BuildId);
        _rounds = new RolloutRounds(this);
        _processes = new WorkerProcesses(options.Launcher, Print, _clock);
        _listener = transport.Listen(options.Endpoint);
        if (options.Layout is { } layout) Begin(layout, LayoutOrigin.Fixed);
    }

    public LearnerOptions Options { get; }
    /// <summary>Where workers connect (the listener's endpoint, with a free port filled in).</summary>
    public string Endpoint => _listener.Endpoint;
    public LearnerStatus Status { get; } = new();
    public IReadOnlyList<WorkerState> Workers => Status.Workers;
    public SyncedValues Synced { get; }
    public ModuleRouter Messages { get; }
    /// <summary>True once <see cref="Stop"/> ran: workers are told to stop and new ones are refused.</summary>
    public bool IsStopping => _stopping;
    /// <summary>True once the layout is known (<see cref="Begin"/>); before, <see cref="Poll"/> starts no worker.</summary>
    public bool HasLayout => Status.Layout is not null;

    /// <summary>
    /// The run's layout, once known (by hand: from <see cref="LearnerOptions.Layout"/> at construction; Auto: when
    /// calibration found it): the worker slots, each with its seed, the layout in the status and as a synced value. The
    /// workers start at the next <see cref="Poll"/>. The learner is the one owner of the status's layout and its origin.
    /// </summary>
    public void Begin(WorkerLayout layout, LayoutOrigin origin)
    {
        if (HasLayout) throw new InvalidOperationException($"The learner's layout is already {Status.Layout}.");
        _slots = new WorkerSlot[layout.Workers];
        for (int i = 0; i < _slots.Length; i++)
        {
            int id = i + 1;
            var args = new WorkerArgs(_listener.Endpoint, Options.Token, id, SeedOf(id), layout.CopiesPerWorker, Options.RunId,
                Options.NeedsRendering);
            _slots[i] = new WorkerSlot(args, Options.Restarts);
            Status.Workers.Add(_slots[i].State);
        }
        Status.Layout = layout;
        Status.Origin = origin;
        Synced.Publish(RunKeys.Layout, layout);
        CheckResumedLayout();
    }

    /// <summary>
    /// The run resumes one that spread as <paramref name="previous"/> (its saved state, <see cref="LearnerLayoutState"/>):
    /// its sessions resume from their checkpoints and its workers join afresh, with the seeds of resume number
    /// <paramref name="resume"/>, so they don't replay the episodes the run began with, and resuming the same checkpoint
    /// again gives the same seeds. When the layout this run gets (now or at <see cref="Begin"/>) is another, the run is
    /// marked not reproducible, since its rounds are cut another way.
    /// </summary>
    public void Resumes(WorkerLayout previous, int resume)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(resume, 1);
        _resumedFrom = previous;
        Resume = resume;
        foreach (var slot in _slots)
            if (slot.StartedAt is null) slot.Args = slot.Args with { Seed = SeedOf(slot.Id) };
        CheckResumedLayout();
    }

    /// <summary>How many times this run was resumed: 0 for a fresh run (<see cref="Resumes"/>).</summary>
    public int Resume { get; private set; }

    /// <summary>Worker <paramref name="id"/>'s seed: from the run's seed, and from the resume number once the run was resumed.</summary>
    long SeedOf(int id)
    {
        var workers = SeedSequence.Root(Options.Seed).Spawn("worker");
        if (Resume > 0) workers = workers.Spawn("resume").Spawn(Resume);
        return workers.Spawn(id).Seed;
    }

    /// <summary>
    /// A line a worker process printed (its id, the line). Without a handler each line goes to the log as
    /// "worker n: …"; the editor's Output panel shows the learner's log.
    /// </summary>
    public event Action<int, string>? WorkerOutput;

    /// <summary>
    /// The layout's workers on their first start (never lost, not given up), whether they joined yet or not: a synchronous
    /// run's rounds wait for each of them to join, so its first rounds are cut the same way however late a worker starts.
    /// </summary>
    internal IEnumerable<int> FirstStartWorkers()
    {
        foreach (var slot in _slots)
            if (slot.Restarts == 0 && !slot.IsGone) yield return slot.Id;
    }

    /// <summary>The arguments worker <paramref name="worker"/> is started with (a launcher of one's own, a test's in-process worker).</summary>
    public WorkerArgs ArgsOf(int worker) =>
        SlotOf(worker)?.Args ?? throw new ArgumentOutOfRangeException(nameof(worker), $"Workers are 1..{_slots.Length}.");

    /// <summary>The learner side of <paramref name="session"/>'s behavior; made on first use.</summary>
    public ILearnerBehaviorHost Host(TrainingSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (_bySession.TryGetValue(session, out var known)) return known;
        if (HostNamed(session.Behavior) is not null)
            throw new InvalidOperationException($"The learner already hosts a session of behavior '{session.Behavior}'.");
        var mode = session.Trainer is { } trainer ? TrainerFacts.LearningOf(trainer) : LearningMode.OnPolicy;
        var sync = SyncStrategy.Choose(Options.Sync, mode);
        var host = new LearnerBehaviorHost(this, _rounds, session, checked((ushort)(_hosts.Count + 1)), sync, mode);
        _hosts.Add(host);
        if (host.IsRollouts) _rounds.Add(host);
        _bySession[session] = host;
        return host;
    }

    /// <summary>
    /// <paramref name="session"/> ended while others train on: its workers get its last weights and their agents play on with
    /// them, also a worker that joins later. After the last session, <see cref="Stop"/> ends the run instead.
    /// </summary>
    public void End(TrainingSession session, StopReason reason, string text)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(text);
        if (!_stopping && _bySession.TryGetValue(session, out var host)) host.End(reason, text);
    }

    /// <summary>Accepts workers, reads their messages, updates when the strategy says so, sends weights. Once per tick.</summary>
    public void Poll()
    {
        if (_disposed || !HasLayout) return;
        if (!_started) Start();
        _processes.Forward();
        Accept();
        PollJoining();
        foreach (var slot in _slots) PollSlot(slot);
        if (!_stopping && _beat.Due())
        {
            var beat = new Heartbeat(WorkerPhase.Collecting, 0f, Status.Version, 0);
            foreach (var slot in _slots) slot.Peer?.Send(beat);
        }
        AnswerSpecs();
        _rounds.Poll();
        if (!_rounds.AnyLive)
        {
            Messages.Poll();
            Messages.ArriveStream();
        }
        foreach (var host in _hosts)
        {
            if (!host.IsRollouts) host.PollStream();
            host.ReportDiagnostics();
        }
        RefreshStatus();
        if (_failure is { } failure) FailRun(failure);
    }

    /// <summary>
    /// The run's last version boundary (<see cref="Boundary"/>: values published since the last update take effect here and
    /// go to every connected worker, which applies them when the <c>Stop</c> that follows arrives), then <c>Stop</c> to every
    /// worker, and their channels close; workers that join later are refused.
    /// </summary>
    public void Stop(StopReason reason, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (_stopping) return;
        _stopping = true;
        Boundary();
        foreach (var slot in _slots)
        {
            if (!slot.IsGone) StopRow(slot);
            if (slot.Peer is { } peer)
            {
                peer.Send(new Stop(reason, text));
                Disconnect(slot, "the learner stopped the run", refused: false);
            }
            if (!slot.IsGone) slot.Phase = WorkerPhase.Stopped;
        }
        RefreshStatus();
    }

    /// <summary>
    /// A stopping worker's last row: no speed, and the newest version the learner sent it, which its last heartbeat may
    /// not have reported yet.
    /// </summary>
    void StopRow(WorkerSlot slot)
    {
        slot.StepsPerSecond = 0f;
        foreach (var host in _hosts) slot.Version = Math.Max(slot.Version, host.SentVersionTo(slot.Id));
    }

    /// <summary>Stops the run (if it was not stopped), closes the listener, and ends the worker processes that did not exit in time.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        if (!_stopping) Stop(StopReason.StoppedByUser, "the learner closed");
        _disposed = true;
        _listener.Dispose();
        foreach (var peer in _joining) peer.Close("the learner closed");
        _joining.Clear();
        _processes.WaitUntilSettled(ExitGrace);
    }

    internal WireBuffer SendBuffer { get; } = new();

    /// <summary>A version boundary: pending synced values take effect and go to every worker, before the weights that follow.</summary>
    internal void Boundary()
    {
        Synced.ApplyPending();
        Synced.TakeChanges(SendSynced);
    }

    /// <summary>A worker's <c>Hello</c>: the shared <see cref="AdmissionGate"/>, then this run's own rules for its seat.</summary>
    internal void Admit(WorkerPeer peer, in Hello hello)
    {
        if (_stopping)
        {
            Refuse(peer, null, new Refused(RefuseReason.Stopping, "the run is over"));
            return;
        }
        if (_gate.Check(hello, _slots.Length) is { } refusal)
        {
            Refuse(peer, SlotOf(hello.Worker), refusal);
            return;
        }
        var slot = _slots[hello.Worker - 1];
        if (slot.Peer is not null) Refuse(peer, null, new Refused(RefuseReason.Other, $"worker {slot.Id} is already connected"));
        else if (slot.IsGone) Refuse(peer, null, new Refused(RefuseReason.Other, $"worker {slot.Id} was given up"));
        else Welcome(peer, slot);
    }

    internal void Request(WorkerPeer peer, in Spec spec) =>
        _specs.Add(new PendingSpec(peer, spec.Request, spec.Behavior, spec.Signature.ToArray(), _clock.GetTimestamp()));

    internal void HeardFrom(WorkerPeer peer, in Heartbeat beat)
    {
        if (SlotOf(peer.Worker) is not { } slot) return;
        slot.StepsPerSecond = beat.StepsPerSecond;
        slot.Version = beat.Version;
        if (beat.Phase is WorkerPhase.Collecting or WorkerPhase.Waiting or WorkerPhase.Streaming or WorkerPhase.Evaluating)
            slot.Phase = beat.Phase;
    }

    /// <summary>The worker refused the learner (a mismatch it found itself): it is given up once its channel closes.</summary>
    internal void RefusedBy(WorkerPeer peer, in Refused refused)
    {
        if (SlotOf(peer.Worker) is { } slot) slot.RefusedFor = "the worker refused the learner: " + refused.Text;
        peer.Close("the worker refused the learner: " + refused.Text);
    }

    /// <summary>A spec was refused: the worker exits (code 3) and is given up rather than started again.</summary>
    internal void RefuseSpec(WorkerPeer peer, string behavior, string reason)
    {
        if (SlotOf(peer.Worker) is { } slot) slot.RefusedFor = $"behavior '{behavior}' differs from the learner's: {reason}";
    }

    void SendSynced(Synced message)
    {
        foreach (var slot in _slots) slot.Peer?.Send(message);
    }

    void Start()
    {
        _started = true;
        Synced.ApplyPending();
        Synced.TakeChanges(static _ => { });
        foreach (var slot in _slots) Launch(slot);
    }

    void Accept()
    {
        while (_listener.TryAccept(out var channel))
            if (channel is not null)
                _joining.Add(new WorkerPeer(this, channel, new Heartbeats(_clock, Options.HeartbeatInterval, Options.HeartbeatTimeout)));
    }

    /// <summary>Channels that have not said <c>Hello</c> yet: welcomed ones move to their slot; silent or closed ones go.</summary>
    void PollJoining()
    {
        for (int i = _joining.Count - 1; i >= 0; i--)
        {
            var peer = _joining[i];
            peer.Receive();
            if (peer.IsWelcomed) _joining.RemoveAt(i);
            else if (!peer.IsOpen || peer.Heartbeats.IsSilent)
            {
                peer.Close("it said no Hello in time");
                _joining.RemoveAt(i);
            }
        }
    }

    void PollSlot(WorkerSlot slot)
    {
        if (slot.Peer is { } peer)
        {
            peer.Receive();
            if (!peer.IsOpen) Lose(slot, peer.ClosedFor ?? "its channel closed");
            else if (peer.Heartbeats.IsSilent) Lose(slot, $"no heartbeat for {peer.Heartbeats.Silence.TotalSeconds:0} s");
            return;
        }
        if (slot.IsGone || _stopping) return;
        if (slot.LaunchError is { } error)
        {
            slot.LaunchError = null;
            Lose(slot, "it could not be started: " + error);
        }
        else if (_processes.Of(slot.Id) is { IsRunning: false } exited)
            Lose(slot, $"its process exited with code {exited.ExitCode?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "?"} before it joined");
        else if (_processes.Of(slot.Id) is not null && slot.StartedAt is { } started && _clock.GetElapsedTime(started) > Options.JoinTimeout)
            Lose(slot, $"it did not join within {Options.JoinTimeout.TotalSeconds:0} s");
    }

    void Welcome(WorkerPeer peer, WorkerSlot slot)
    {
        _synced.Clear();
        Synced.WriteAll(_synced);
        peer.Send(new Welcome(Options.RunId, slot.Args.Seed, slot.Args.Copies, _synced.WrittenMemory));
        peer.Welcome(slot.Id);
        slot.Peer = peer;
        slot.Phase = WorkerPhase.Collecting;
        Messages.Attach(slot.Id, peer.Lane);
    }

    void Refuse(WorkerPeer peer, WorkerSlot? slot, in Refused refused)
    {
        peer.Send(refused);
        peer.Close("refused: " + refused.Text);
        if (slot is not null && refused.Reason is RefuseReason.Protocol or RefuseReason.Build or RefuseReason.Token) slot.RefusedFor = refused.Text;
    }

    void AnswerSpecs()
    {
        for (int i = 0; i < _specs.Count; i++)
        {
            var spec = _specs[i];
            if (!spec.Peer.IsOpen)
            {
                _specs.RemoveAt(i--);
                continue;
            }
            var host = HostNamed(spec.Behavior);
            if (host is null && _clock.GetElapsedTime(spec.AskedAt) > Options.UnknownBehaviorTimeout) RefuseUnknown(spec);
            else if (host is { CanAnswer: true }) host.Answer(spec.Peer, spec.Request, spec.Signature);
            else continue;
            _specs.RemoveAt(i--);
        }
    }

    /// <summary>The worker holds its whole scene for an answer, so a behavior that never comes would stop every other one.</summary>
    void RefuseUnknown(PendingSpec spec)
    {
        string reason = $"behavior '{spec.Behavior}' trains on worker {spec.Peer.Worker} but not on the learner; " +
            "an agent that plays it must be in the training scene from the start";
        spec.Peer.Send(SpecAnswer.Refusal(spec.Request, reason));
        if (SlotOf(spec.Peer.Worker) is { } slot) slot.RefusedFor = reason;
    }

    /// <summary>
    /// The worker leaves the run: its channel closes, it is dropped from every round, and its process ends. It is started
    /// again with the same id and seed while it has restarts left; refused, or past its restarts, it is given up.
    /// </summary>
    void Lose(WorkerSlot slot, string reason)
    {
        int? exitCode = _processes.Of(slot.Id)?.ExitCode;
        bool refused = slot.RefusedFor is not null || exitCode == WorkerExitCode.Refused;
        if (slot.Peer is not null) Disconnect(slot, reason, refused);
        else DropFromRounds(slot, reason, refused);
        _processes.End(slot.Id);
        if (_stopping)
        {
            slot.Phase = WorkerPhase.Stopped;
            return;
        }
        if (refused)
        {
            GiveUp(slot, WorkerRefused, $"Worker {slot.Id} was refused: {slot.RefusedFor ?? reason}.");
            return;
        }
        if (slot.Restarts >= Options.Restarts)
        {
            GiveUp(slot, WorkerLost, $"Worker {slot.Id} was lost ({reason}) and has no restarts left ({Options.Restarts}).");
            return;
        }
        slot.Restarts++;
        slot.Phase = WorkerPhase.Restarting;
        RLLog.Warn($"worker {slot.Id} was lost ({reason}); starting it again ({slot.Restarts} of {Options.Restarts}).");
        Launch(slot);
    }

    /// <summary>Closes the worker's channel and drops it from every behavior (<see cref="DropFromRounds"/>).</summary>
    void Disconnect(WorkerSlot slot, string reason, bool refused)
    {
        var peer = slot.Peer!;
        slot.Peer = null;
        Messages.Detach(slot.Id);
        DropFromRounds(slot, reason, refused);
        peer.Close(reason);
    }

    /// <summary>
    /// The worker leaves every behavior, also when it had yet to join. A synchronous round that waited for it makes the run
    /// unrepeatable, unless the worker was refused before the first round was trained: it never sent a step, and a rerun
    /// refuses it again for the same mismatch, so every round is cut the same way.
    /// </summary>
    void DropFromRounds(WorkerSlot slot, string reason, bool refused)
    {
        bool waitedFor = _rounds.Drop(slot.Id);
        foreach (var host in _hosts)
            if (!host.IsRollouts) host.Drop(slot.Id);
        if (waitedFor && !_stopping && !(refused && !_rounds.TrainedARound))
            MarkNotReproducible($"worker {slot.Id} was lost during round {_rounds.Round} ({reason})");
    }

    void CheckResumedLayout()
    {
        if (_resumedFrom is { } previous && Status.Layout is { } layout && previous != layout)
            MarkNotReproducible($"the layout changed on resume: the run had {previous} (workers × copies), it now has {layout}");
    }

    void MarkNotReproducible(string reason)
    {
        if (!Status.Reproducible) return;
        Status.Reproducible = false;
        Status.NotReproducibleReason = reason;
        RLLog.Report(new Diagnostic(Severity.Warning, NotReproducible, "", $"This run is no longer reproducible: {reason}."));
    }

    void GiveUp(WorkerSlot slot, DiagnosticCode code, string message)
    {
        slot.Phase = WorkerPhase.GaveUp;
        RLLog.Report(new Diagnostic(Severity.Error, code, $"worker {slot.Id}", message));
        foreach (var other in _slots)
            if (other.Phase != WorkerPhase.GaveUp) return;
        _failure = $"every worker was given up (the last: {message})";
    }

    /// <summary>Every behavior's session fails; its trainer is not at fault, so each still writes its model and a checkpoint.</summary>
    void FailRun(string failure)
    {
        _failure = null;
        foreach (var host in _hosts)
            if (host.Session.IsActive) host.Session.Finish(new FinishReason(FinishKind.Failed, failure, ByType: nameof(Learner)) { TrainerIntact = true });
    }

    void Launch(WorkerSlot slot)
    {
        if (!_processes.Launches) return;
        slot.StartedAt = _clock.GetTimestamp();
        if (!_processes.TryLaunch(slot.Args, out string? error)) slot.LaunchError = error;
    }

    void Print(int worker, string line)
    {
        if (WorkerOutput is { } handler) handler(worker, line);
        else RLLog.Writer(Severity.Info, $"worker {worker}: {line}");
    }

    /// <summary>The status, in place: every worker's row, the agents of every behavior, and the round of the first one that still trains.</summary>
    void RefreshStatus()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            var state = _slots[i].State;
            if (Status.Workers[i] != state) Status.Workers[i] = state;
        }
        bool updating = false;
        long dropped = 0;
        int agents = 0, version = 0;
        LearnerBehaviorHost? shown = null;
        foreach (var host in _hosts)
        {
            updating |= host.IsUpdating;
            dropped += host.Dropped;
            version = Math.Max(version, host.Version);
            if (!host.IsLive) continue;
            agents += host.Agents;
            shown ??= host;
        }
        if (updating && !Status.Updating) _updateStartedAt = _clock.GetTimestamp();
        Status.Updating = updating;
        Status.UpdateSeconds = updating ? _clock.GetElapsedTime(_updateStartedAt).TotalSeconds : null;
        Status.DroppedFragments = dropped;
        Status.Version = version;
        if (shown is not null) Status.Agents = agents;
        else if (_hosts.Count > 0) shown = _hosts[0];
        else return;
        Status.Sync = shown.Sync.Kind;
        Status.MaxPolicyLag = shown.Sync.MaxPolicyLag;
        Status.Round = shown.Round.Round;
        Status.FragmentsIn = shown.Round.FragmentsIn;
        Status.FragmentsExpected = shown.Round.Expected.Count;
    }

    LearnerBehaviorHost? HostNamed(string behavior)
    {
        foreach (var host in _hosts)
            if (host.Behavior == behavior) return host;
        return null;
    }

    WorkerSlot? SlotOf(int worker) => worker >= 1 && worker <= _slots.Length ? _slots[worker - 1] : null;
}
