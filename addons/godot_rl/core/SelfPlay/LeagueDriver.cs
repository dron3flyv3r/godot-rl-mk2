using System;
using System.Collections.Generic;
using GodotRL.Distributed;
using GodotRL.Distributed.Sync;
using GodotRL.Models;

namespace GodotRL.SelfPlay;

/// <summary>
/// Runs a <see cref="League"/> where training happens: takes one report of each worker per round, in worker order, so a fixed seed
/// repeats whatever arrives first (all that came, when nothing trains in rounds), and saves a line-up once one of its behaviors has taken enough steps.
/// </summary>
public sealed class LeagueDriver : IDisposable
{
    readonly League _league;
    readonly SyncedValues _synced;
    readonly ModuleRouter _messages;
    readonly long _snapshotEvery;
    /// <summary>In worker order.</summary>
    readonly List<(int Worker, Queue<ReadOnlyMemory<byte>> Reports)> _reports = new();
    readonly SnapshotInProgress[] _snapshots;
    readonly IDisposable _subscription;
    readonly Action<IReadOnlyList<PlayedSide>> _apply;
    bool _changed;

    public League League => _league;

    /// <summary>A version was saved, so the oldest may be gone.</summary>
    public event Action? VersionSaved;

    /// <param name="league">Opened (<see cref="League.Open"/>).</param>
    public LeagueDriver(League league, SelfPlayRules rules, ModuleRouter messages, SyncedValues synced)
    {
        ArgumentNullException.ThrowIfNull(league);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(messages);
        (_league, _messages, _synced, _snapshotEvery) = (league, messages, synced, rules.SnapshotEverySteps);
        _apply = match => _changed |= _league.Apply(match);
        _snapshots = new SnapshotInProgress[league.Count];
        for (int i = 0; i < _snapshots.Length; i++)
            _snapshots[i] = new SnapshotInProgress(league.LineUpAt(i), league.SavedAt(i));
        _subscription = messages.On(SelfPlayKeys.Results, Receive);
        messages.RoundArrived += ApplyRound;
        messages.StreamArrived += ApplyAll;
        league.PublishAll(synced);
    }

    void Receive(ModuleMessage message)
    {
        int at = 0;
        while (at < _reports.Count && _reports[at].Worker < message.From) at++;
        if (at == _reports.Count || _reports[at].Worker != message.From) _reports.Insert(at, (message.From, new Queue<ReadOnlyMemory<byte>>()));
        _reports[at].Reports.Enqueue(message.Payload);
    }

    /// <summary>The odds follow with the next update (<see cref="Updated"/>), not with every match.</summary>
    void ApplyRound() => ApplyOneOfEach();

    void ApplyAll()
    {
        while (ApplyOneOfEach()) { }
    }

    bool ApplyOneOfEach()
    {
        bool any = false;
        foreach (var (_, queue) in _reports)
        {
            if (!queue.TryDequeue(out var report)) continue;
            MatchReport.Read(report, _apply);
            any = true;
        }
        return any;
    }

    /// <summary>
    /// An update of <paramref name="behavior"/> ended. Every line-up it plays in that is due takes its model now, and is complete
    /// once each of its behaviors gave one.
    /// </summary>
    public void Updated(string behavior, long steps, Func<ModelFile> export)
    {
        ArgumentNullException.ThrowIfNull(export);
        ModelFile? model = null;
        for (int i = 0; i < _snapshots.Length; i++)
        {
            var snapshot = _snapshots[i];
            if (!_league.KeepsVersions(i) || !snapshot.Wants(behavior, steps, _snapshotEvery)) continue;
            snapshot.Give(behavior, model ??= export(), steps);
            if (snapshot.Take() is not { } models) continue;
            _league.Add(i, models, snapshot.Steps, _synced);
            _changed = true;
            VersionSaved?.Invoke();
        }
        if (_changed) _league.PublishOdds(_synced);
        _changed = false;
    }

    /// <summary>The steps until the line-up is due to be saved; 0 for one that keeps no versions.</summary>
    public long StepsToNext(int lineUp) => _league.KeepsVersions(lineUp) ? _snapshots[lineUp].StepsToNext(_snapshotEvery) : 0;

    /// <summary>The rating of the newest policy of <paramref name="behavior"/>: the mean over the line-ups it plays in; null when it plays in none.</summary>
    public float? RatingOf(string behavior)
    {
        var (sum, count) = (0f, 0);
        for (int i = 0; i < _league.Count; i++)
        {
            if (!_league.LineUpAt(i).Has(behavior)) continue;
            sum += _league.LiveRating(i);
            count++;
        }
        return count == 0 ? null : sum / count;
    }

    public void Dispose()
    {
        _subscription.Dispose();
        _messages.RoundArrived -= ApplyRound;
        _messages.StreamArrived -= ApplyAll;
    }

    /// <summary>A line-up being saved: due once one behavior has come far enough since its last version, complete once all gave their model.</summary>
    sealed class SnapshotInProgress(LineUp lineUp, IReadOnlyList<long> savedAt)
    {
        readonly ModelFile?[] _models = new ModelFile?[lineUp.Behaviors.Count];
        readonly long[] _steps = new long[lineUp.Behaviors.Count];
        /// <summary>The most steps a behavior has taken since its last version.</summary>
        long _progress;
        bool _isDue;

        /// <summary>The steps of the behaviors that gave their model.</summary>
        public IReadOnlyList<long> Steps => _steps;

        public bool Wants(string behavior, long steps, long every)
        {
            int at = IndexOf(behavior);
            if (at < 0) return false;
            _progress = Math.Max(_progress, steps - savedAt[at]);
            _isDue |= steps - savedAt[at] >= every;
            return _isDue && _models[at] is null;
        }

        public long StepsToNext(long every) => Math.Max(0, every - _progress);

        public void Give(string behavior, ModelFile model, long steps)
        {
            int at = IndexOf(behavior);
            (_models[at], _steps[at]) = (model, steps);
        }

        public ModelFile[]? Take()
        {
            var models = new ModelFile[_models.Length];
            for (int i = 0; i < models.Length; i++)
            {
                if (_models[i] is not { } model) return null;
                models[i] = model;
            }
            Array.Clear(_models);
            (_isDue, _progress) = (false, 0);
            return models;
        }

        int IndexOf(string behavior)
        {
            for (int i = 0; i < lineUp.Behaviors.Count; i++)
                if (lineUp.Behaviors[i] == behavior) return i;
            return -1;
        }
    }
}
