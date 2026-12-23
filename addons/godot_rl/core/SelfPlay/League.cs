using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Sync;
using GodotRL.Models;
using GodotRL.State;

namespace GodotRL.SelfPlay;

/// <summary>
/// The run's opponents where training happens: a pool and a live rating per line-up, moved by the matches reported. It publishes
/// what the processes that play need (<see cref="SelfPlayKeys"/>), and is saved with the run.
/// </summary>
public sealed class League : IStateful
{
    public static readonly DiagnosticCode OtherSides = new("self_play.other_sides", Severity.Error,
        "The saved run played with other sides than the scene has now.",
        "Resume with the teams and behaviors the run was trained with, or start a new run.");

    Division[] _divisions = [];
    SelfPlayRules _rules = new();

    /// <summary>The scene's sides are known: a new run starts every line-up at the initial rating, a resumed one goes on with what it loaded.</summary>
    public void Open(IReadOnlyList<LineUp> lineUps, SelfPlayRules rules)
    {
        ArgumentNullException.ThrowIfNull(lineUps);
        ArgumentNullException.ThrowIfNull(rules);
        _rules = rules;
        if (_divisions.Length == 0)
        {
            _divisions = new Division[lineUps.Count];
            for (int i = 0; i < _divisions.Length; i++) _divisions[i] = new Division(new OpponentPool(lineUps[i], rules.PoolSize), rules.Rating.Initial);
        }
        else CheckSides(lineUps);
        foreach (var division in _divisions) division.Pool.Resize(rules.PoolSize);
    }

    void CheckSides(IReadOnlyList<LineUp> lineUps)
    {
        if (lineUps.SequenceEqual(_divisions.Select(d => d.Pool.LineUp))) return;
        string saved = string.Join(", ", _divisions.Select(d => d.Pool.LineUp)), now = string.Join(", ", lineUps);
        throw DiagnosticException.Of(OtherSides, now, $"The saved run played with the sides {saved}; the scene now has {now}.");
    }

    public int Count => _divisions.Length;
    public LineUp LineUpAt(int lineUp) => _divisions[lineUp].Pool.LineUp;
    public OpponentPool PoolOf(int lineUp) => _divisions[lineUp].Pool;
    public float LiveRating(int lineUp) => _divisions[lineUp].LiveRating;
    public bool KeepsVersions(int lineUp) => _rules.KeepsVersions(LineUpAt(lineUp));
    /// <summary>The steps each behavior had taken when the line-up was saved last, in the line-up's order; 0 before.</summary>
    public IReadOnlyList<long> SavedAt(int lineUp) => _divisions[lineUp].SavedAt;

    /// <summary>Moves the ratings by one match; false when it counts for nothing. A match against a line-up that has left the pool, or with fewer than two sides, does not count.</summary>
    public bool Apply(IReadOnlyList<PlayedSide> match)
    {
        ArgumentNullException.ThrowIfNull(match);
        if (match.Count < 2) return false;
        var sides = new RatedSide[match.Count];
        for (int i = 0; i < sides.Length; i++)
        {
            if (RatingOf(match[i]) is not { } rating) return false;
            sides[i] = new RatedSide(rating, match[i].Rank);
        }
        var changes = new float[sides.Length];
        _rules.Rating.Changes(sides, changes);
        for (int i = 0; i < sides.Length; i++) Change(match[i], changes[i]);
        return true;
    }

    /// <summary>Saves the newest policies as an opponent, at the live rating.</summary>
    /// <param name="steps">The steps each behavior has taken, in the line-up's order: they need not learn equally fast.</param>
    public void Add(int lineUp, IReadOnlyList<ModelFile> models, IReadOnlyList<long> steps, SyncedValues synced)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(synced);
        var division = _divisions[lineUp];
        for (int i = 0; i < division.SavedAt.Length; i++) division.SavedAt[i] = steps[i];
        Publish(lineUp, division.Pool.Add(models, division.LiveRating, steps.Max()), synced);
    }

    /// <summary>The odds of every line-up as the ratings are now.</summary>
    public void PublishOdds(SyncedValues synced)
    {
        ArgumentNullException.ThrowIfNull(synced);
        for (int i = 0; i < _divisions.Length; i++) synced.Publish(SelfPlayKeys.Odds(i), OddsOf(i));
    }

    /// <summary>Everything the playing processes need: at the start of a run, and after a resume.</summary>
    public void PublishAll(SyncedValues synced)
    {
        for (int i = 0; i < _divisions.Length; i++)
            for (int entry = 0; entry < _divisions[i].Pool.Count; entry++) Publish(i, _divisions[i].Pool.SavedAt(entry), synced);
        PublishOdds(synced);
    }

    public OpponentOdds OddsOf(int lineUp)
    {
        if (!KeepsVersions(lineUp)) return OpponentOdds.LatestOnly;
        var (pool, others) = (_divisions[lineUp].Pool, new List<OpponentOdd>());
        if (!AddSaved(pool, _divisions[lineUp].LiveRating, others)) others.Add(new OpponentOdd(Cast.Live, 1f));
        for (int i = 0; i < _rules.Opponents.Count; i++)
        {
            var opponent = _rules.Opponents[i];
            if (opponent.Weight > 0f && opponent.CanPlay(pool.LineUp)) others.Add(new OpponentOdd(Cast.Fixed(i), opponent.Weight));
        }
        return new OpponentOdds(_rules.PlayLatestRatio, others);
    }

    /// <summary>
    /// The saved line-ups share a weight of 1, however many there are; false when there is none to meet, and the newest policy takes
    /// their place. So a fixed opponent's weight means the same all run long.
    /// </summary>
    bool AddSaved(OpponentPool pool, float liveRating, List<OpponentOdd> into)
    {
        if (pool.Count == 0) return false;
        var (entries, weights) = (new PoolEntry[pool.Count], new float[pool.Count]);
        for (int i = 0; i < entries.Length; i++) entries[i] = pool[i];
        _rules.Sampler.Weights(entries, liveRating, weights);
        float total = 0f;
        for (int i = 0; i < weights.Length; i++) total += weights[i] = float.IsFinite(weights[i]) ? MathF.Max(0f, weights[i]) : 0f;
        if (!(total > 0f) || !float.IsFinite(total)) return false;
        for (int i = 0; i < weights.Length; i++) into.Add(new OpponentOdd(Cast.Saved(entries[i].Id), weights[i] / total));
        return true;
    }

    void Publish(int lineUp, SavedLineUp saved, SyncedValues synced) =>
        synced.Publish(SelfPlayKeys.Slot(lineUp, _divisions[lineUp].Pool.SlotOf(saved.Id)), saved);

    float? RatingOf(in PlayedSide side)
    {
        if (side.LineUp >= _divisions.Length) return null;
        return side.Cast.Kind switch
        {
            CastKind.Live => _divisions[side.LineUp].LiveRating,
            CastKind.Saved => _divisions[side.LineUp].Pool.RatingOf(side.Cast.Id),
            _ => side.Cast.Id < _rules.Opponents.Count ? _rules.Opponents[side.Cast.Id].Rating : null,
        };
    }

    void Change(in PlayedSide side, float change)
    {
        var division = _divisions[side.LineUp];
        if (side.Cast.Kind == CastKind.Live) division.LiveRating += change;
        else if (side.Cast.Kind == CastKind.Saved) division.Pool.ChangeRating(side.Cast.Id, change);
    }

    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.Long("line_ups", _divisions.Length);
        for (int i = 0; i < _divisions.Length; i++)
        {
            var child = w.Child($"line_up_{i}");
            child.Text("behaviors", string.Join('\n', _divisions[i].Pool.LineUp.Behaviors));
            child.Floats("live_rating", [_divisions[i].LiveRating]);
            for (int b = 0; b < _divisions[i].SavedAt.Length; b++) child.Long($"saved_at_{b}", _divisions[i].SavedAt[b]);
            _divisions[i].Pool.Save(child.Child("pool"));
        }
    }

    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        _divisions = new Division[(int)r.Long("line_ups")];
        for (int i = 0; i < _divisions.Length; i++)
        {
            var child = r.Child($"line_up_{i}");
            var pool = new OpponentPool(new LineUp(child.Text("behaviors").Split('\n')), int.MaxValue);
            pool.Load(child.Child("pool"));
            _divisions[i] = new Division(pool, child.Floats("live_rating")[0]);
            for (int b = 0; b < _divisions[i].SavedAt.Length; b++) _divisions[i].SavedAt[b] = child.Long($"saved_at_{b}");
        }
    }

    sealed class Division(OpponentPool pool, float rating)
    {
        public OpponentPool Pool { get; } = pool;
        public float LiveRating { get; set; } = rating;
        public long[] SavedAt { get; } = new long[pool.LineUp.Behaviors.Count];
    }
}
