using System;
using System.Collections.Generic;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Frames;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Peers;
using GodotRL.Distributed.Sync;
using GodotRL.Distributed.Wire;
using GodotRL.Models;
using GodotRL.State;
using GodotRL.Training;

namespace GodotRL.Distributed;

/// <summary>
/// The learner's side of one behavior: answers its workers' <c>Spec</c>s, takes their fragments by its
/// <see cref="SyncStrategy"/>, updates the session, and sends the new weights. Works only on the main thread, and
/// never touches the trainer while an update runs: fragments that arrive meanwhile wait for the next round.
/// <para>Links are kept in worker-id order, so a round's fragments are trained on in that order.</para>
/// <para>Synchronous (<see cref="SyncKind.Rollouts"/>): the run's <see cref="RolloutRounds"/> say when a round is fed,
/// updated and granted; this host does it for its behavior. It updates when its trainer has enough steps, or when every
/// worker sent its whole share (the fragment plan sizes an update by the shares). An off-policy store decides by its
/// readiness alone (a replay store's warm-up and cadence).</para>
/// <para>Streamed (<see cref="SyncKind.Streamed"/>): fragments are added as they come and the session updates whenever
/// the strategy (the store's readiness) says so. A worker gets the newest weights in answer to a fragment, when it holds
/// older ones, so weights go out as often as fragments come in, not once per update (an off-policy update can be a
/// single step's worth).</para>
/// </summary>
internal sealed class LearnerBehaviorHost : ILearnerBehaviorHost
{
    readonly Learner _learner;
    readonly RolloutRounds _rounds;
    readonly List<HostLink> _links = new();
    readonly Queue<ReceivedFragment> _streamed = new();
    readonly List<ReceivedFragment> _fed = new();
    readonly List<ReceivedFragment> _roundIn = new();
    readonly List<ReceivedFragment> _inUpdate = new();
    readonly DiagnosticList _diagnostics = new();
    readonly PolicyWeights _weights;
    ITrainer? _trainer;
    ReusePool<ReceivedFragment>? _pool;
    byte[] _layout = [];
    bool _started;
    bool _updating;
    bool _roundWasFull;
    BehaviorEnded? _ended;
    int _reported;
    int _encodedVersion = -1;
    ITrainer? _encodedFrom;

    public LearnerBehaviorHost(Learner learner, RolloutRounds rounds, TrainingSession session, ushort handle, SyncStrategy sync, LearningMode learning)
    {
        _learner = learner;
        _rounds = rounds;
        Session = session;
        Handle = handle;
        Sync = sync;
        Learning = learning;
        _weights = new PolicyWeights(handle);
    }

    public TrainingSession Session { get; }
    public ushort Handle { get; }
    public SyncStrategy Sync { get; }
    /// <summary>How the behavior's store learns: an off-policy round updates only when the store is ready.</summary>
    public LearningMode Learning { get; }
    public SyncRound Round { get; } = new();
    public string Behavior => Session.Behavior;
    /// <summary>The trainer's update count as of the last completed update.</summary>
    public int Version { get; private set; }
    /// <summary>An update of this behavior runs now (false once its session ended, even during an update it cut short).</summary>
    public bool IsUpdating => _updating && Session.IsUpdating;
    public long Dropped { get; private set; }
    /// <summary>The behavior's active agents over every worker: its trainer's <see cref="ActiveAgents"/>, which <see cref="Feed"/> sets.</summary>
    public int Agents => _trainer?.Get<ActiveAgents>()?.Count ?? 0;

    /// <summary>The session runs for real (not a preflight, not ended): only then are specs answered and steps taken.</summary>
    public bool IsLive => Session.IsActive && !Session.IsPreflight && Session.Trainer is not null;

    /// <summary>
    /// A worker's <c>Spec</c> can be answered: the session runs or has ended (<see cref="End"/>), and the weights the answer
    /// needs can be read (they are encoded already, or no update is changing them).
    /// </summary>
    public bool CanAnswer => (IsLive && (!IsUpdating || HasEncodedWeights)) || _ended is not null;

    public bool IsRollouts => Sync.Kind == SyncKind.Rollouts;
    bool HasEncodedWeights => _encodedVersion == Version && ReferenceEquals(_encodedFrom, _trainer);
    ITrainer Trainer => _trainer!;

    /// <summary>Streamed: completes the update that ended, then feeds what came in and updates when the store is ready.</summary>
    public void PollStream()
    {
        if (!IsLive) return;
        EnsureStarted();
        if (_updating && !Session.IsUpdating && Completed()) _learner.Boundary();
        if (_updating) return;
        if (IsRefused) EndRefused();
        else ProgressStream();
    }

    /// <summary>
    /// A worker asks to train this behavior: accepted when its policy signature is this trainer's. One that asks after the
    /// behavior ended gets its last weights at once.
    /// </summary>
    public void Answer(WorkerPeer peer, ushort request, ReadOnlyMemory<byte> signature)
    {
        if (_ended is null) EnsureStarted();
        var problems = new DiagnosticList();
        if (!SignatureBytes.TryRead(signature, problems, out var theirs) || CheckSignature(theirs, problems))
        {
            peer.Send(SpecAnswer.Refusal(request, problems.ToString()));
            _learner.RefuseSpec(peer, Behavior, problems.ToString());
            return;
        }
        peer.Send(new SpecAnswer(request, true, Handle, Sync.Terms, ""));
        peer.Link(Handle, this);
        var link = new HostLink(peer);
        if (_ended is { } ended)
        {
            SendLast(link, ended);
            return;
        }
        int at = 0;
        while (at < _links.Count && _links[at].Worker < peer.Worker) at++;
        _links.Insert(at, link);
        if (IsRollouts) _rounds.Join(this, link);
        else
        {
            link.FirstRound = 0;
            Round.Expect(peer.Worker);
            SendWeights(link);
        }
    }

    /// <summary>A fragment, decoded now (the message is valid during its dispatch only) and kept for its round.</summary>
    public void Receive(int worker, in Fragment message)
    {
        if (LinkOf(worker) is not { } link || _pool is null) return;
        if (message.Round != link.Received)
            throw new WireFormatException($"Worker {worker} sent fragment {message.Round} of '{Behavior}'; the learner expected {link.Received}.");
        if (IsRollouts && link.FirstRound < 0)
            throw new WireFormatException($"Worker {worker} sent a fragment of '{Behavior}' before it was granted a round.");
        var fragment = _pool.Rent();
        try
        {
            StepColumns.Read(message.Steps.Span, _layout, fragment.Steps);
        }
        catch
        {
            Recycle(fragment);
            throw;
        }
        link.Received++;
        fragment.Fill(worker, link.FirstRound + message.Round, message.PolicyVersion, message.Agents, message.Full, message.StatisticDeltas.Span,
            message.Episodes.Span, message.Blocks.Span);
        if (IsRollouts) link.Waiting.Enqueue(fragment);
        else _streamed.Enqueue(fragment);
    }

    /// <summary>The worker's trainer refused what its game wrote: kept until the round that happened in, so a rerun ends at the same point.</summary>
    public void Refuse(int worker, in StepsRefused message)
    {
        if (LinkOf(worker) is { } link) link.RefusedFor = message.Problems;
    }

    /// <summary>A worker's steps were refused, in the current round when the behavior syncs by rounds: the behavior trains no further.</summary>
    public bool IsRefused => RefusedFor() is not null;

    /// <summary>The run's end of a refused behavior, with the problem the first worker found.</summary>
    public void EndRefused()
    {
        if (!IsLive || RefusedFor() is not { } problems) return;
        var found = new DiagnosticList();
        foreach (var problem in problems) found.Add(problem);
        Session.FailOnSteps(new DiagnosticException(found));
    }

    IReadOnlyList<Diagnostic>? RefusedFor()
    {
        foreach (var link in _links)
            if (link.RefusedFor is { } problems && (!IsRollouts || link.NextRound <= Round.Round)) return problems;
        return null;
    }

    /// <summary>A worker was lost: its fragments that were not trained on go, and the round no longer waits for it. True when the round was waiting for it.</summary>
    public bool Drop(int worker)
    {
        bool expected = Round.Expects(worker);
        Round.Drop(worker);
        if (LinkOf(worker) is not { } link) return expected;
        _links.Remove(link);
        Discard(link);
        int count = _streamed.Count;
        for (int i = 0; i < count; i++)
        {
            var fragment = _streamed.Dequeue();
            if (fragment.Worker == worker) Recycle(fragment);
            else _streamed.Enqueue(fragment);
        }
        return expected;
    }

    /// <summary>
    /// The session ended while the run goes on: every worker is told, with the last weights, and leaves the behavior's
    /// rounds; what it still sends is ignored.
    /// </summary>
    public void End(StopReason reason, string text)
    {
        if (_ended is not null || Session.Trainer is null) return;
        TakeTrainer();
        Version = Trainer.UpdateCount;
        var ended = new BehaviorEnded(Handle, reason, text);
        _ended = ended;
        foreach (var link in _links)
        {
            SendLast(link, ended);
            Discard(link);
            Round.Drop(link.Worker);
        }
        _links.Clear();
        while (_streamed.TryDequeue(out var fragment)) Recycle(fragment);
    }

    void SendLast(HostLink link, in BehaviorEnded ended)
    {
        link.Peer.Send(ended);
        SendWeights(link);
    }

    void Discard(HostLink link)
    {
        while (link.Waiting.TryDequeue(out var waiting)) Recycle(waiting);
        if (link.InRound is { } taken) Recycle(taken);
        link.InRound = null;
    }

    void TakeTrainer()
    {
        if (ReferenceEquals(Session.Trainer, _trainer)) return;
        _trainer = Session.Trainer!;
        var spec = _trainer.TakeSteps().Spec;
        _pool = new ReusePool<ReceivedFragment>(() => new ReceivedFragment(spec));
        _layout = StepColumns.LayoutBytes(spec);
    }

    /// <summary>The behavior starts at its trainer's version (a resumed run's update count); synchronous, it enters the rounds.</summary>
    public void EnsureStarted()
    {
        TakeTrainer();
        if (_started) return;
        _started = true;
        Version = Trainer.UpdateCount;
        if (IsRollouts) _rounds.Enter(this);
    }

    /// <summary>True when the signatures differ (the problems say how).</summary>
    bool CheckSignature(PolicySignature theirs, DiagnosticList problems)
    {
        Trainer.Signature.Check(theirs, problems);
        return problems.HasErrors;
    }

    /// <summary>Round <paramref name="round"/> begins: it expects the workers granted it, and those that have yet to join.</summary>
    public void StartRound(int round)
    {
        Round.Start(round, Version);
        foreach (var link in _links) ExpectFrom(link);
        foreach (int worker in _rounds.Awaited) Round.Expect(worker);
    }

    /// <summary>The current round expects the worker when it was granted it.</summary>
    public void ExpectFrom(HostLink link)
    {
        if (link.FirstRound >= 0 && link.FirstRound <= Round.Round) Round.Expect(link.Worker);
    }

    public void Unexpect(int worker) => Round.Drop(worker);

    /// <summary>The round of the next fragment <paramref name="worker"/> sends; null when it was granted none.</summary>
    public int? NextRoundOf(int worker) => LinkOf(worker)?.NextRound;

    /// <summary>The workers' fragments of the current round are taken out of their queues; older ones are dropped.</summary>
    public void GatherRound()
    {
        foreach (var link in _links)
        {
            if (link.FirstRound < 0) continue;
            while (link.Waiting.TryPeek(out var stale) && stale.Round < Round.Round)
            {
                link.Waiting.Dequeue();
                Recycle(stale);
                Dropped++;
            }
            if (link.InRound is not null || !link.Waiting.TryPeek(out var next) || next.Round != Round.Round) continue;
            link.InRound = link.Waiting.Dequeue();
            Round.Add(link.Worker, next.Steps.Count);
        }
        Round.TrainerReady = Trainer.ReadyToUpdate;
    }

    /// <summary>The strategy takes the gathered round as complete.</summary>
    public bool HasRound => Sync.ReadyToUpdate(Round);

    /// <summary>After a fed round: the trainer has enough steps, or (on-policy) every worker gave its whole share.</summary>
    public bool WantsUpdate => Trainer.ReadyToUpdate || (Learning == LearningMode.OnPolicy && _roundWasFull);

    /// <summary>No update of this behavior is running (one that ended may still wait for <see cref="CompleteUpdate"/>).</summary>
    public bool HasEndedUpdate => !IsUpdating || Session.HasEndedUpdate;

    /// <summary>The ended update's after-update steps run now, in the order the rounds complete their behaviors.</summary>
    public void CompleteUpdate()
    {
        if (!_updating) return;
        Session.ReleaseUpdate();
        Completed();
    }

    public void GrantAll(int round)
    {
        foreach (var link in _links)
        {
            Grant(link, round);
            ExpectFrom(link);
        }
    }

    /// <summary>One more round for the worker: the newest weights, or a grant alone when it holds them.</summary>
    public void Grant(HostLink link, int round)
    {
        if (link.FirstRound < 0) link.FirstRound = round;
        if (link.SentVersion == Version) link.Peer.Send(PolicyWeights.Grant(Handle, Version));
        else SendWeights(link);
    }

    void ProgressStream()
    {
        while (_streamed.TryDequeue(out var fragment))
        {
            if (!IsLive)
            {
                Recycle(fragment);
                continue;
            }
            Round.Add(fragment.Worker, fragment.Steps.Count);
            Feed(fragment);
            if (LinkOf(fragment.Worker) is { } link && link.SentVersion < Version) SendWeights(link);
        }
        if (!IsLive) return;
        Round.TrainerReady = Trainer.ReadyToUpdate;
        if (!Sync.ReadyToUpdate(Round)) return;
        Round.Next(Version);
        Update();
        if (!Session.IsUpdating && Completed()) _learner.Boundary();
    }

    /// <summary>
    /// Feeds the round's fragments in worker order. They are taken out of the links first, since a callback can end the
    /// session mid-round, which drops the links.
    /// </summary>
    public void FeedRound()
    {
        if (!IsLive) return;
        foreach (var link in _links)
        {
            if (link.InRound is not { } fragment) continue;
            link.InRound = null;
            _roundIn.Add(fragment);
        }
        _roundWasFull = _roundIn.Count > 0;
        int fed = 0;
        for (; fed < _roundIn.Count && IsLive; fed++)
        {
            bool full = _roundIn[fed].Full;
            _roundWasFull &= Feed(_roundIn[fed]) && full;
        }
        for (int unfed = fed; unfed < _roundIn.Count; unfed++) Recycle(_roundIn[unfed]);
        _roundIn.Clear();
    }

    /// <summary>One fragment into the trainer: its statistic deltas, its steps, then its episodes and metrics into the session. False when it was dropped.</summary>
    bool Feed(ReceivedFragment fragment)
    {
        if (!Sync.AcceptFragment(fragment.Version, Version))
        {
            Dropped++;
            Recycle(fragment);
            return false;
        }
        CountAgents(fragment);
        try
        {
            SyncedStatistics.MergeDeltas(Trainer.State, fragment.Deltas, _diagnostics);
            HandOverAttachment(fragment);
            Trainer.AddSteps(fragment.Steps);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            _diagnostics.Error(Learner.BadFragment, $"worker {fragment.Worker}",
                $"A fragment of '{Behavior}' from worker {fragment.Worker} could not be trained on, so it was dropped: {e.Message}");
            Dropped++;
            Recycle(fragment);
            return false;
        }
        _fed.Add(fragment);
        try
        {
            SceneReports.Replay(fragment.Reports, fragment.Worker, Session, _diagnostics);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            _diagnostics.Error(Learner.BadFragment, $"worker {fragment.Worker}",
                $"The episodes and metrics in a fragment of '{Behavior}' from worker {fragment.Worker} could not be read: {e.Message}");
        }
        return true;
    }

    void HandOverAttachment(ReceivedFragment fragment)
    {
        if (Trainer.Get<IStepAttachment>() is not { } attachment) return;
        if (!FragmentBlocks.TryFind(fragment.Blocks, attachment.Block, out var block))
            throw new WireFormatException($"It has no '{attachment.Block.Name}' block.");
        attachment.Receive(block.Span);
    }

    /// <summary>The session's update on its runner (in the background on a learner); BeforeUpdate callbacks run here, on the main thread.</summary>
    public void Update()
    {
        _inUpdate.AddRange(_fed);
        _fed.Clear();
        _updating = true;
        Round.UpdateRunning = true;
        Session.HoldsUpdateEnd = IsRollouts;
        Session.UpdateNow();
    }

    /// <summary>The update's after-update steps ran: true when it made a new version, and the steps it used are free.</summary>
    bool Completed()
    {
        _updating = false;
        Round.UpdateRunning = false;
        int version = IsLive ? Trainer.UpdateCount : Version;
        if (version == Version)
        {
            _fed.InsertRange(0, _inUpdate);
            _inUpdate.Clear();
            return false;
        }
        foreach (var fragment in _inUpdate) Recycle(fragment);
        _inUpdate.Clear();
        Version = version;
        Round.LearnerVersion = version;
        return true;
    }

    /// <summary>The newest weights, encoded once per version (on the main thread, never during an update).</summary>
    void SendWeights(HostLink link)
    {
        if (!HasEncodedWeights)
        {
            _weights.Encode(Trainer);
            _encodedVersion = Version;
            _encodedFrom = _trainer;
        }
        link.Peer.SendEncoded(_weights.Frame);
        link.SentVersion = Version;
    }

    /// <summary>
    /// The worker's agents as its fragment counts them, and the sum over every linked worker as the trainer's active agents, so the
    /// trainer's step floor and update size count the agents of the whole run (the learner decides for none itself).
    /// </summary>
    void CountAgents(ReceivedFragment fragment)
    {
        if (LinkOf(fragment.Worker) is not { } from || Trainer.Get<ActiveAgents>() is not { } active) return;
        from.Agents = fragment.Agents;
        int total = 0;
        foreach (var link in _links) total += link.Agents;
        active.Total = total;
    }

    /// <summary>The newest policy version sent to <paramref name="worker"/>, or -1 when none was.</summary>
    public int SentVersionTo(int worker) => LinkOf(worker)?.SentVersion ?? -1;

    HostLink? LinkOf(int worker)
    {
        foreach (var link in _links)
            if (link.Worker == worker) return link;
        return null;
    }

    void Recycle(ReceivedFragment fragment)
    {
        fragment.Steps.Clear();
        _pool?.Return(fragment);
    }

    public void ReportDiagnostics()
    {
        for (; _reported < _diagnostics.All.Count; _reported++) RLLog.Report(_diagnostics.All[_reported]);
    }
}
