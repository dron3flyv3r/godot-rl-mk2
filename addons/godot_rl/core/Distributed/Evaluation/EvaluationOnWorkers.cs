using System;
using System.Collections.Generic;
using GodotRL.Distributed.Wire;
using GodotRL.State;
using GodotRL.Training;

namespace GodotRL.Distributed.Evaluation;

/// <summary>
/// A learner's evaluation (<see cref="IEvaluationRunner"/> for one behavior's session): each evaluation is split over
/// the live workers in id order (<see cref="EvaluationSplit"/>), requested on <see cref="EvaluationChannels.Requests"/>
/// at the version boundary, and merged from their reports in worker-id order once every asked worker answered or was
/// lost, so the result never depends on arrival order. A report names the version it played, so a late one of a
/// cancelled evaluation is ignored; evaluations complete in version order. The learner's preview is never used (a
/// headless learner has none). In one process the process itself is the one player (worker id 0), through the same
/// channels, so a scene that plays evaluations works unchanged.
/// </summary>
public sealed class EvaluationOnWorkers : IEvaluationRunner, IDisposable
{
    static readonly int[] LocalPlayer = [0];

    readonly ModuleRouter _router;
    readonly BehaviorHandle _behavior;
    readonly Action<EvaluationResult> _completed;
    readonly EvaluationCap _cap;
    readonly SortedDictionary<int, PendingEvaluation> _pending = new();
    readonly WireBuffer _buffer = new();
    readonly IDisposable _subscription;

    /// <summary>
    /// <paramref name="behavior"/> is the session's handle in this run (<c>IUpdateRoute.HandleOf</c>);
    /// <paramref name="completed"/> gets each merged result (<c>TrainingSession.OnEvaluated</c>);
    /// <paramref name="cap"/> (null: none) goes to every player with its request.
    /// </summary>
    public EvaluationOnWorkers(ModuleRouter router, BehaviorHandle behavior, Action<EvaluationResult> completed, EvaluationCap? cap = null)
    {
        ArgumentNullException.ThrowIfNull(router);
        ArgumentNullException.ThrowIfNull(completed);
        if (router.Role == ProcessRole.Worker)
            throw new ArgumentException("A worker plays evaluations (EvaluationRequests); the learner asks for them.", nameof(router));
        _router = router;
        _behavior = behavior;
        _completed = completed;
        _cap = cap ?? EvaluationCap.None;
        _subscription = router.On(EvaluationChannels.Reports, OnReport);
    }

    /// <summary>Evaluations asked for and not yet merged.</summary>
    public int Pending => _pending.Count;

    /// <summary>Asks every live player for its share; without players the result is empty at once (the session warns).</summary>
    public void Start(PolicySnapshot snapshot, int episodes)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var players = Players;
        var evaluation = new PendingEvaluation(snapshot.Version);
        for (int i = 0; i < players.Count; i++)
        {
            int share = EvaluationSplit.Share(episodes, players.Count, i);
            if (share == 0) continue;
            evaluation.Ask(players[i]);
            _buffer.Clear();
            new EvaluationRequest(_behavior, snapshot.Version, share, _cap).Write(_buffer);
            _router.Send(EvaluationChannels.Requests, _buffer.Written, to: players[i]);
        }
        _pending[snapshot.Version] = evaluation;
        Complete();
    }

    public void Cancel() => _pending.Clear();

    /// <summary>
    /// Drops workers that left the run from every pending evaluation (their episodes are not played), then completes what
    /// it can. The session calls it at each of its polls (<see cref="IEvaluationRunner.Poll"/>); a report calls it too.
    /// </summary>
    public void Poll()
    {
        if (_router.Role == ProcessRole.Learner)
            foreach (var evaluation in _pending.Values) evaluation.KeepOnly(_router.Workers);
        Complete();
    }

    public void Dispose()
    {
        _subscription.Dispose();
        _pending.Clear();
    }

    IReadOnlyList<int> Players => _router.Role == ProcessRole.Learner ? _router.Workers : LocalPlayer;

    void OnReport(ModuleMessage message)
    {
        var report = EvaluationReport.Read(message.Payload);
        if (report.Behavior != _behavior || !_pending.TryGetValue(report.PolicyVersion, out var evaluation)) return;
        evaluation.Answer(message.From, report);
        Poll();
    }

    /// <summary>Hands over finished evaluations, oldest version first; a newer one waits for every older one.</summary>
    void Complete()
    {
        while (Oldest() is { } oldest && oldest.Evaluation.IsComplete)
        {
            _pending.Remove(oldest.Version);
            _completed(oldest.Evaluation.Merge());
        }
    }

    (int Version, PendingEvaluation Evaluation)? Oldest()
    {
        foreach (var (version, evaluation) in _pending) return (version, evaluation);
        return null;
    }

    /// <summary>One evaluation: the players asked (by worker id) and what each reported.</summary>
    sealed class PendingEvaluation(int version)
    {
        readonly SortedDictionary<int, EvaluationReport?> _byPlayer = new();
        readonly List<int> _gone = new();

        public bool IsComplete
        {
            get
            {
                foreach (var report in _byPlayer.Values)
                    if (report is null) return false;
                return true;
            }
        }

        public void Ask(int player) => _byPlayer[player] = null;

        public void Answer(int player, in EvaluationReport report)
        {
            if (_byPlayer.ContainsKey(player)) _byPlayer[player] = report;
        }

        /// <summary>Forgets every asked player that is not in <paramref name="live"/> and has not answered.</summary>
        public void KeepOnly(IReadOnlyList<int> live)
        {
            _gone.Clear();
            foreach (var (player, report) in _byPlayer)
                if (report is null && !Contains(live, player)) _gone.Add(player);
            foreach (int player in _gone) _byPlayer.Remove(player);
        }

        /// <summary>The reports' sums added in worker-id order, then averaged; empty when nobody played.</summary>
        public EvaluationResult Merge()
        {
            int episodes = 0, truncated = 0;
            double rewards = 0, lengths = 0;
            foreach (var report in _byPlayer.Values)
            {
                episodes += report!.Value.Episodes;
                truncated += report.Value.Truncated;
                rewards += report.Value.RewardSum;
                lengths += report.Value.LengthSum;
            }
            return episodes == 0
                ? new EvaluationResult(0, 0, 0, version)
                : new EvaluationResult(episodes, (float)(rewards / episodes), (float)(lengths / episodes), version, truncated);
        }

        static bool Contains(IReadOnlyList<int> ids, int id)
        {
            for (int i = 0; i < ids.Count; i++)
                if (ids[i] == id) return true;
            return false;
        }
    }
}
