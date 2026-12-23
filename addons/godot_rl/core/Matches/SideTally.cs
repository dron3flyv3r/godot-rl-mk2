using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.SelfPlay;
using GodotRL.State;

namespace GodotRL.Matches;

/// <summary>An opponent of a side: the side it played as and who played it.</summary>
public readonly record struct Opponent(string Side, Cast Cast);

/// <summary>What the newest policy of one side achieved: in whole matches, and against each kind of opponent and each single one.</summary>
public sealed class SideTally : IStateful
{
    public const int RecentMatches = 500, RecentAgainstOne = 100;

    readonly SortedDictionary<CastKind, ResultWindow> _byKind = new();
    readonly Dictionary<Opponent, ResultWindow> _byOpponent = new();

    /// <summary>Its place in whole matches.</summary>
    public ResultWindow Matches { get; } = new(RecentMatches);

    /// <summary>Against every opponent of a kind; null before it met one.</summary>
    public ResultWindow? Against(CastKind kind) => _byKind.GetValueOrDefault(kind);

    /// <summary>Against one saved version or listed opponent; null before they met.</summary>
    public ResultWindow? Against(Opponent opponent) => _byOpponent.GetValueOrDefault(opponent);

    internal void Met(Opponent opponent, SideResult result)
    {
        if (!_byKind.TryGetValue(opponent.Cast.Kind, out var kind)) _byKind[opponent.Cast.Kind] = kind = new ResultWindow(RecentMatches);
        kind.Add(result);
        if (opponent.Cast.IsLive) return;
        if (!_byOpponent.TryGetValue(opponent, out var one)) _byOpponent[opponent] = one = new ResultWindow(RecentAgainstOne);
        one.Add(result);
    }

    internal void Keep(Predicate<Opponent> isStillMet)
    {
        foreach (var opponent in _byOpponent.Keys)
            if (!isStillMet(opponent)) _byOpponent.Remove(opponent);
    }

    /// <summary>Gives the opponents of <paramref name="kind"/> their new ids; one that gets none is dropped.</summary>
    internal void Renumber(CastKind kind, Func<int, int?> next)
    {
        var moved = _byOpponent.Where(met => met.Key.Cast.Kind == kind).ToArray();
        foreach (var (opponent, _) in moved) _byOpponent.Remove(opponent);
        foreach (var (opponent, window) in moved)
            if (next(opponent.Cast.Id) is { } id) _byOpponent[opponent with { Cast = new Cast(kind, id) }] = window;
    }

    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        Matches.Save(w.Child("matches"));
        w.Ints("kinds", [.. _byKind.Keys.Select(kind => (int)kind)]);
        foreach (var (kind, window) in _byKind) window.Save(w.Child($"kind_{(int)kind}"));
        w.Long("opponents", _byOpponent.Count);
        int at = 0;
        foreach (var (opponent, window) in _byOpponent)
        {
            var child = w.Child($"opponent_{at++}");
            child.Text("side", opponent.Side);
            child.Ints("cast", [(int)opponent.Cast.Kind, opponent.Cast.Id]);
            window.Save(child);
        }
    }

    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        _byKind.Clear();
        _byOpponent.Clear();
        Matches.Load(r.Child("matches"));
        foreach (int kind in r.Ints("kinds"))
            (_byKind[(CastKind)kind] = new ResultWindow(RecentMatches)).Load(r.Child($"kind_{kind}"));
        for (int i = 0, count = (int)r.Long("opponents"); i < count; i++)
        {
            var child = r.Child($"opponent_{i}");
            var cast = child.Ints("cast");
            var opponent = new Opponent(child.Text("side"), new Cast((CastKind)cast[0], cast[1]));
            (_byOpponent[opponent] = new ResultWindow(RecentAgainstOne)).Load(child);
        }
    }
}
