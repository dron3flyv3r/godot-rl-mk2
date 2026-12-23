using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.SelfPlay;
using GodotRL.State;

namespace GodotRL.Matches;

/// <summary>
/// How the matches of a run end, per side, with or without self-play. Only sides the newest policy played are judged; in a match of
/// more than two sides each opponent is compared on its own.
/// </summary>
public sealed class MatchTally : IStateful
{
    const int RecentLengths = 100;

    readonly SortedDictionary<string, SideTally> _sides = new(StringComparer.Ordinal);
    readonly Queue<float> _lengths = new();

    /// <summary>All matches of the run, also those that have left the windows.</summary>
    public long Count { get; private set; }
    /// <summary>The mean game time of the latest matches; null before one ended.</summary>
    public float? MeanSeconds => _lengths.Count == 0 ? null : _lengths.Average();
    /// <summary>The listed opponents its results are of, in the order their casts count them.</summary>
    string[] _listed = [];

    public IEnumerable<string> Sides => _sides.Keys;

    public SideTally? Of(string side) => _sides.GetValueOrDefault(side);

    /// <summary>Counts a finished match. One with a single side is no match.</summary>
    public void Add(float seconds, IReadOnlyList<FinishedSide> sides)
    {
        ArgumentNullException.ThrowIfNull(sides);
        if (sides.Count < 2) return;
        Count++;
        _lengths.Enqueue(seconds);
        if (_lengths.Count > RecentLengths) _lengths.Dequeue();
        int best = sides.Min(side => side.Rank);
        bool isDraw = sides.All(side => side.Rank == best);
        for (int i = 0; i < sides.Count; i++)
        {
            var side = sides[i];
            if (!side.Cast.IsLive || side.Name == FinishedSide.Latecomer) continue;
            if (!_sides.TryGetValue(side.Name, out var tally)) _sides[side.Name] = tally = new SideTally();
            tally.Matches.Add(isDraw ? SideResult.Draw : side.Rank == best ? SideResult.Won : SideResult.Lost);
            for (int other = 0; other < sides.Count; other++)
                if (other != i) tally.Met(new Opponent(sides[other].Name, sides[other].Cast), Compare(side.Rank, sides[other].Rank));
        }
    }

    /// <summary>How often the newest policies, on whichever side they met it, had <paramref name="result"/> against one opponent.</summary>
    public int Against(Opponent opponent, SideResult result) => _sides.Values.Sum(side => side.Against(opponent)?.Of(result) ?? 0);

    /// <summary>Drops the opponents nobody meets again.</summary>
    public void Keep(Predicate<Opponent> isStillMet)
    {
        ArgumentNullException.ThrowIfNull(isStillMet);
        foreach (var side in _sides.Values) side.Keep(isStillMet);
    }

    /// <summary>The run's listed opponents, by an identity of each. Results so far move along with theirs; those of one that is gone are dropped.</summary>
    public void List(IReadOnlyList<string> opponents)
    {
        ArgumentNullException.ThrowIfNull(opponents);
        string[] listed = [.. opponents];
        foreach (var side in _sides.Values)
            side.Renumber(CastKind.Fixed, id => id >= 0 && id < _listed.Length ? PlaceOf(_listed[id], listed) : id);
        _listed = listed;
    }

    static int? PlaceOf(string opponent, string[] listed) => Array.IndexOf(listed, opponent) is >= 0 and var place ? place : null;

    static SideResult Compare(int rank, int other) => rank == other ? SideResult.Draw : rank < other ? SideResult.Won : SideResult.Lost;

    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.Long("count", Count);
        w.Floats("lengths", _lengths.ToArray());
        w.Long("sides", _sides.Count);
        w.Long("listed", _listed.Length);
        for (int i = 0; i < _listed.Length; i++) w.Text($"listed_{i}", _listed[i]);
        int at = 0;
        foreach (var (name, side) in _sides)
        {
            var child = w.Child($"side_{at++}");
            child.Text("name", name);
            side.Save(child);
        }
    }

    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        _sides.Clear();
        _lengths.Clear();
        Count = r.Long("count");
        foreach (float seconds in r.Floats("lengths")) _lengths.Enqueue(seconds);
        _listed = new string[r.Long("listed")];
        for (int i = 0; i < _listed.Length; i++) _listed[i] = r.Text($"listed_{i}");
        for (int i = 0, count = (int)r.Long("sides"); i < count; i++)
        {
            var child = r.Child($"side_{i}");
            (_sides[child.Text("name")] = new SideTally()).Load(child);
        }
    }
}
