using System;
using System.Collections.Generic;
using GodotRL.Distributed.Peers;

namespace GodotRL.Distributed;

/// <summary>
/// The learner's synchronous rounds: one round for every behavior that syncs by rollouts, since a worker holds its whole
/// scene while it waits. A worker ends its round when the first behavior has its share of an update and sends what each one
/// holds; once every worker's round is in, the behaviors with enough steps update side by side, the others keep their steps
/// (their policy did not change, so the steps stay on-policy), and one grant per behavior starts the next round.
/// <para>Round <c>r</c> is collected with the policies of <c>r − lag</c> rounds back. Each <c>Weights</c> a worker gets is
/// its grant for one round, so it collects exactly the rounds the learner waits for. Rounds wait for every worker of the
/// layout on its first start until it joins (or is lost), so the first rounds hold the same workers however late one starts.
/// Fragments are taken in worker order and updates complete in behavior order, never as they arrive, so a fixed seed and
/// layout repeat exactly.</para>
/// </summary>
internal sealed class RolloutRounds(Learner learner)
{
    readonly List<LearnerBehaviorHost> _hosts = new();
    readonly List<int> _awaited = new();
    bool _awaitedKnown;
    bool _started;
    bool _updating;
    int _first;
    int _granted;

    public int Round { get; private set; }
    /// <summary>A round of this run was trained on.</summary>
    public bool TrainedARound => _started && Round > _first;
    /// <summary>The workers on their first start that have not joined yet: every round expects them.</summary>
    public IReadOnlyList<int> Awaited => _awaited;

    /// <summary>A behavior that syncs by rounds still trains.</summary>
    public bool AnyLive
    {
        get
        {
            foreach (var host in _hosts)
                if (host.IsLive) return true;
            return false;
        }
    }

    public void Add(LearnerBehaviorHost host) => _hosts.Add(host);

    public void Poll()
    {
        bool live = false;
        foreach (var host in _hosts)
        {
            if (!host.IsLive) continue;
            host.EnsureStarted();
            live = true;
        }
        if (_updating)
        {
            if (!UpdatesEnded()) return;
            CompleteRound();
        }
        if (!live || !RoundIsIn()) return;
        learner.Messages.Poll();
        learner.Messages.ArriveRound();
        TrainRound();
    }

    /// <summary>A behavior enters the rounds; the first one says where they count from (a resumed run's update count).</summary>
    public void Enter(LearnerBehaviorHost host)
    {
        if (!_started)
        {
            _started = true;
            _first = Round = host.Version;
            _granted = Round + Lag();
        }
        AwaitFirstJoins();
        host.StartRound(Round);
    }

    /// <summary>
    /// A worker joins a behavior: from the round the worker collects now when it already takes part, else from the waiting
    /// round (before any was trained) or the newest one granted. When that round is not granted yet, its first grant comes
    /// with the next boundary.
    /// </summary>
    public void Join(LearnerBehaviorHost host, HostLink link)
    {
        if (_awaited.Remove(link.Worker))
            foreach (var other in _hosts) other.Unexpect(link.Worker);
        int first = CurrentRoundOf(link.Worker) ?? (TrainedARound ? Math.Max(Round, _granted) : Round);
        if (first > _granted) return;
        for (int round = first; round <= _granted; round++) host.Grant(link, round);
        host.ExpectFrom(link);
    }

    /// <summary>A worker was lost: no round waits for it. True when the current round did.</summary>
    public bool Drop(int worker)
    {
        bool expected = _awaited.Remove(worker);
        foreach (var host in _hosts) expected |= host.Drop(worker);
        return expected;
    }

    void AwaitFirstJoins()
    {
        if (_awaitedKnown) return;
        _awaitedKnown = true;
        _awaited.AddRange(learner.FirstStartWorkers());
    }

    /// <summary>The round <paramref name="worker"/> collects, from what it sent; null when it takes part in none.</summary>
    int? CurrentRoundOf(int worker)
    {
        foreach (var host in _hosts)
            if (host.NextRoundOf(worker) is { } round) return round;
        return null;
    }

    /// <summary>
    /// Every behavior that expects workers has their fragments; one nobody collects for holds up nothing, and one whose steps
    /// were refused needs no more of them.
    /// </summary>
    bool RoundIsIn()
    {
        bool any = false;
        foreach (var host in _hosts)
        {
            if (!host.IsLive) continue;
            if (host.IsRefused)
            {
                any = true;
                continue;
            }
            host.GatherRound();
            if (host.Round.Expected.Count == 0) continue;
            if (!host.HasRound) return false;
            any = true;
        }
        return any;
    }

    /// <summary>
    /// The round is in, and so is every module message its workers sent before their fragments (delivered just before, so a
    /// report that ends a behavior ends it at the same round in every rerun). A behavior whose steps were refused ends.
    /// Every fragment goes into its trainer, then the next round begins and the behaviors with enough steps
    /// update. A callback may end a session at any step, so each host checks whether it still lives.
    /// </summary>
    void TrainRound()
    {
        foreach (var host in _hosts) host.EndRefused();
        foreach (var host in _hosts) host.FeedRound();
        Round++;
        foreach (var host in _hosts)
            if (host.IsLive) host.StartRound(Round);
        _updating = true;
        foreach (var host in _hosts)
            if (host.IsLive && host.WantsUpdate) host.Update();
        if (UpdatesEnded()) CompleteRound();
    }

    bool UpdatesEnded()
    {
        foreach (var host in _hosts)
            if (!host.HasEndedUpdate) return false;
        return true;
    }

    /// <summary>The version boundary: updates complete, synced values change, then every behavior grants its workers the next round.</summary>
    void CompleteRound()
    {
        foreach (var host in _hosts) host.CompleteUpdate();
        foreach (var host in _hosts) host.Session.EndWithPartners();
        _updating = false;
        if (learner.IsStopping) return;
        learner.Boundary();
        for (int newest = Round + Lag(); _granted < newest;)
        {
            _granted++;
            foreach (var host in _hosts)
                if (host.IsLive) host.GrantAll(_granted);
        }
    }

    /// <summary>The strictest lag of the behaviors that train: they share the rounds, so none may run further ahead.</summary>
    int Lag()
    {
        int lag = int.MaxValue;
        foreach (var host in _hosts)
            if (host.IsLive) lag = Math.Min(lag, host.Sync.MaxPolicyLag);
        return lag == int.MaxValue ? 0 : lag;
    }
}
