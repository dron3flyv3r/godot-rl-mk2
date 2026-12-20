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
/// <para>Synchronous rounds (<see cref="SyncKind.Rollouts"/>): round <c>r</c> is collected with version
/// <c>max(start, r − lag)</c>. Rounds wait for every worker of the layout on its first start until it joins (or is lost),
/// so the first rounds hold the same workers however late one starts. Each <see cref="Weights"/> a worker gets is its grant for one round (an empty snapshot:
/// the version it holds), so it collects exactly the rounds the learner waits for. A round is trained once every worker
/// it expects sent its fragment: deltas, steps and scene reports are merged in worker-id order, never arrival order.
/// An on-policy round is always one update (the fragment plan sizes it). An off-policy store keeps a round's steps and
/// updates only when it is ready (a replay store's warm-up and cadence); a round without an update grants the next one
/// with the version every worker holds, so rounds stay in step and the run still repeats exactly.</para>
/// <para>Streamed (<see cref="SyncKind.Streamed"/>): fragments are added as they come and the session updates whenever
/// the strategy (the store's readiness) says so. A worker gets the newest weights in answer to a fragment, when it holds
/// older ones, so weights go out as often as fragments come in, not once per update (an off-policy update can be a
/// single step's worth).</para>
/// </summary>
internal sealed class LearnerBehaviorHost : ILearnerBehaviorHost
{
    readonly Learner _learner;
    readonly List<HostLink> _links = new();
    readonly Queue<ReceivedFragment> _streamed = new();
    readonly List<ReceivedFragment> _fed = new();
    readonly List<ReceivedFragment> _roundIn = new();
    readonly List<ReceivedFragment> _inUpdate = new();
    /// <summary>Workers on their first start that have not joined this behavior yet: every round expects them.</summary>
    readonly List<int> _awaited = new();
    bool _awaitedKnown;
    readonly DiagnosticList _diagnostics = new();
    readonly PolicyWeights _weights;
    ITrainer? _trainer;
    ReusePool<ReceivedFragment>? _pool;
    byte[] _layout = [];
    bool _started;
    bool _updating;
    int _startVersion;
    int _granted;
    int _reported;
    int _encodedVersion = -1;
    ITrainer? _encodedFrom;

    public LearnerBehaviorHost(Learner learner, TrainingSession session, ushort handle, SyncStrategy sync, LearningMode learning)
    {
        _learner = learner;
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
    /// <summary>A round of this run was trained on: the round counter moved past the one the run started at.</summary>
    public bool TrainedARound => _started && Round.Round > _startVersion;
    /// <summary>The behavior's active agents over every worker: its trainer's <see cref="ActiveAgents"/>, which <see cref="Feed"/> sets.</summary>
    public int Agents => _trainer?.Get<ActiveAgents>()?.Count ?? 0;

    /// <summary>The session runs for real (not a preflight, not ended): only then are specs answered and steps taken.</summary>
    public bool IsLive => Session.IsActive && !Session.IsPreflight && Session.Trainer is not null;

    bool IsRollouts => Sync.Kind == SyncKind.Rollouts;
    int Lag => IsRollouts ? Sync.MaxPolicyLag : 0;
    ITrainer Trainer => _trainer!;

    public void Poll()
    {
        if (!IsLive) return;
        EnsureStarted();
        if (_updating && !Session.IsUpdating) Completed();
        if (!_updating) Progress();
        ReportDiagnostics();
    }

    /// <summary>A worker asks to train this behavior: accepted when its policy signature is this trainer's.</summary>
    public void Answer(WorkerPeer peer, ushort request, ReadOnlyMemory<byte> signature)
    {
        EnsureStarted();
        var problems = new DiagnosticList();
        if (!SignatureBytes.TryRead(signature, problems, out var theirs) || CheckSignature(theirs, problems))
        {
            peer.Send(SpecAnswer.Refusal(request, problems.ToString()));
            _learner.RefuseSpec(peer, Behavior, problems.ToString());
            return;
        }
        peer.Send(new SpecAnswer(request, true, Handle, Sync.Terms, ""));
        var link = new HostLink(peer);
        int at = 0;
        while (at < _links.Count && _links[at].Worker < peer.Worker) at++;
        _links.Insert(at, link);
        peer.Link(Handle, this);
        _awaited.Remove(peer.Worker);
        if (IsRollouts) Grant(link);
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
        fragment.Fill(worker, link.FirstRound + message.Round, message.PolicyVersion, message.Agents, message.StatisticDeltas.Span,
            message.Episodes.Span);
        if (IsRollouts) link.Waiting.Enqueue(fragment);
        else _streamed.Enqueue(fragment);
    }

    /// <summary>A worker was lost: its fragments that were not trained on go, and the round no longer waits for it. True when the round was waiting for it.</summary>
    public bool Drop(int worker)
    {
        if (_awaited.Remove(worker))
        {
            Round.Drop(worker);
            return true;
        }
        if (LinkOf(worker) is not { } link) return false;
        _links.Remove(link);
        while (link.Waiting.TryDequeue(out var waiting)) Recycle(waiting);
        if (link.InRound is { } taken) Recycle(taken);
        link.InRound = null;
        int count = _streamed.Count;
        for (int i = 0; i < count; i++)
        {
            var fragment = _streamed.Dequeue();
            if (fragment.Worker == worker) Recycle(fragment);
            else _streamed.Enqueue(fragment);
        }
        bool expected = false;
        foreach (int id in Round.Expected) expected |= id == worker;
        Round.Drop(worker);
        return expected;
    }

    /// <summary>
    /// The run starts at the trainer's version (a resumed run's update count): the first rounds are granted with it. Once
    /// the layout is known, synchronous rounds await its workers (<see cref="AwaitFirstJoins"/>).
    /// </summary>
    void EnsureStarted()
    {
        if (!ReferenceEquals(Session.Trainer, _trainer))
        {
            _trainer = Session.Trainer!;
            var spec = _trainer.TakeSteps().Spec;
            _pool = new ReusePool<ReceivedFragment>(() => new ReceivedFragment(spec));
            _layout = StepColumns.LayoutBytes(spec);
        }
        if (!_started)
        {
            _started = true;
            _startVersion = Version = Trainer.UpdateCount;
            Round.Start(Version, Version);
            _granted = Version + Lag;
        }
        AwaitFirstJoins();
    }

    /// <summary>The layout's workers on their first start that have not joined yet are awaited, once the layout is known.</summary>
    void AwaitFirstJoins()
    {
        if (_awaitedKnown || !IsRollouts || !_learner.HasLayout) return;
        _awaitedKnown = true;
        foreach (int worker in _learner.FirstStartWorkers())
            if (LinkOf(worker) is null) _awaited.Add(worker);
        ExpectAwaited();
    }

    void ExpectAwaited()
    {
        foreach (int worker in _awaited) Round.Expect(worker);
    }

    /// <summary>True when the signatures differ (the problems say how).</summary>
    bool CheckSignature(PolicySignature theirs, DiagnosticList problems)
    {
        Trainer.Signature.Check(theirs, problems);
        return problems.HasErrors;
    }

    /// <summary>
    /// A worker that joins holds the current version, so it can collect the rounds granted with it: from the waiting round
    /// (at the start, when every first round uses the start version) or the one round <c>version + lag</c>. When that round
    /// is already being trained, its first grant comes with the next weights.
    /// </summary>
    void Grant(HostLink link)
    {
        int first = Math.Max(Round.Round, Version == _startVersion ? _startVersion : Version + Lag);
        if (first > _granted) return;
        link.FirstRound = first;
        SendWeights(link);
        for (int round = first + 1; round <= _granted; round++) link.Peer.Send(PolicyWeights.Grant(Handle, Version));
        if (first == Round.Round) Round.Expect(link.Worker);
    }

    void Progress()
    {
        if (IsRollouts) ProgressRound();
        else ProgressStream();
    }

    void ProgressRound()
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
        if (!Sync.ReadyToUpdate(Round)) return;
        if (!FeedRound()) return;
        Round.Start(Round.Round + 1, Version);
        foreach (var link in _links)
            if (link.FirstRound >= 0 && link.FirstRound <= Round.Round) Round.Expect(link.Worker);
        ExpectAwaited();
        if (Learning == LearningMode.OffPolicy && !Trainer.ReadyToUpdate) GrantWithoutUpdate();
        else Update();
    }

    /// <summary>
    /// A round whose steps did not make the store ready (off-policy): the round boundary still passes (synced values), and
    /// the next round is granted with the version the workers hold; a worker still waiting for its first weights gets them.
    /// </summary>
    void GrantWithoutUpdate()
    {
        _learner.Boundary();
        _granted++;
        foreach (var link in _links)
        {
            if (link.FirstRound < 0)
            {
                link.FirstRound = _granted;
                if (_granted == Round.Round) Round.Expect(link.Worker);
            }
            if (link.SentVersion == Version) link.Peer.Send(PolicyWeights.Grant(Handle, Version));
            else SendWeights(link);
        }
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
    }

    /// <summary>
    /// Feeds the round's fragments in worker order; false when feeding ended the session (a callback finished the run,
    /// which drops the links), so no next round begins. The fragments are taken out of the links first, since that can
    /// happen mid-round.
    /// </summary>
    bool FeedRound()
    {
        foreach (var link in _links)
        {
            if (link.InRound is not { } fragment) continue;
            link.InRound = null;
            _roundIn.Add(fragment);
        }
        int fed = 0;
        for (; fed < _roundIn.Count && IsLive; fed++) Feed(_roundIn[fed]);
        for (int unfed = fed; unfed < _roundIn.Count; unfed++) Recycle(_roundIn[unfed]);
        _roundIn.Clear();
        return IsLive;
    }

    /// <summary>One fragment into the trainer: its statistic deltas, its steps, then its episodes and metrics into the session.</summary>
    void Feed(ReceivedFragment fragment)
    {
        if (!Sync.AcceptFragment(fragment.Version, Version))
        {
            Dropped++;
            Recycle(fragment);
            return;
        }
        CountAgents(fragment);
        try
        {
            SyncedStatistics.MergeDeltas(Trainer.State, fragment.Deltas, _diagnostics);
            Trainer.AddSteps(fragment.Steps);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            _diagnostics.Error(Learner.BadFragment, $"worker {fragment.Worker}",
                $"A fragment of '{Behavior}' from worker {fragment.Worker} could not be trained on, so it was dropped: {e.Message}");
            Dropped++;
            Recycle(fragment);
            return;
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
    }

    /// <summary>The session's update on its runner (in the background on a learner); BeforeUpdate callbacks run here, on the main thread.</summary>
    void Update()
    {
        _inUpdate.AddRange(_fed);
        _fed.Clear();
        _updating = true;
        Round.UpdateRunning = true;
        Session.UpdateNow();
        if (!Session.IsUpdating) Completed();
    }

    /// <summary>
    /// The update ended (its after-update steps ran in the session's poll): synced values change here, then the new
    /// weights go to every worker, as the grant of the next round.
    /// </summary>
    void Completed()
    {
        _updating = false;
        Round.UpdateRunning = false;
        int version = IsLive ? Trainer.UpdateCount : Version;
        if (version == Version)
        {
            _fed.InsertRange(0, _inUpdate);
            _inUpdate.Clear();
            return;
        }
        foreach (var fragment in _inUpdate) Recycle(fragment);
        _inUpdate.Clear();
        Version = version;
        Round.LearnerVersion = version;
        _learner.Boundary();
        if (!IsRollouts) return;
        _granted++;
        foreach (var link in _links)
        {
            if (link.FirstRound < 0)
            {
                link.FirstRound = _granted;
                if (_granted == Round.Round) Round.Expect(link.Worker);
            }
            SendWeights(link);
        }
    }

    /// <summary>The newest weights, encoded once per version (on the main thread, never during an update).</summary>
    void SendWeights(HostLink link)
    {
        if (_encodedVersion != Version || !ReferenceEquals(_encodedFrom, _trainer))
        {
            _weights.Encode(Trainer);
            _encodedVersion = Version;
            _encodedFrom = _trainer;
        }
        link.Peer.SendEncoded(_weights.Frame);
        link.SentVersion = Version;
    }

    /// <summary>
    /// The worker's agents as its fragment says, and the sum over every linked worker as the trainer's active agents, so the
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

    void ReportDiagnostics()
    {
        for (; _reported < _diagnostics.All.Count; _reported++) RLLog.Report(_diagnostics.All[_reported]);
    }
}
