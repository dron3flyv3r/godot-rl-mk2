using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using GodotRL.Bridge;
using GodotRL.Diagnostics;
using GodotRL.SelfPlay;

namespace GodotRL.Academy;

/// <summary>
/// Which side of a match is which line-up, from the agents that are there. A side is known by its behaviors that play older
/// versions; one without such a behavior by all of them, and it always plays its newest version. Agents that do not train
/// are not counted.
/// </summary>
internal sealed class SideFinder(Func<string, bool> playsOlderVersions)
{
    readonly Dictionary<long, string> _names = new();
    readonly List<MatchSide> _sides = new();
    readonly List<string> _behaviors = new();
    LineUp[] _lineUps = [];

    /// <summary>The line-ups of the run, which <see cref="MatchSide.LineUp"/> is an index into.</summary>
    public IReadOnlyList<LineUp> LineUps => _lineUps;

    public bool KeepsVersions(LineUp lineUp) => lineUp.Behaviors.Any(playsOlderVersions);

    /// <summary>The behaviors that train, by the id of their resource.</summary>
    public void Know(IReadOnlyList<BehaviorPlan> plans)
    {
        foreach (var plan in plans) _names[unchecked((long)plan.Behavior.Resource.GetInstanceId())] = plan.Name;
    }

    /// <summary>The behavior no longer trains, so its agents play outside self-play.</summary>
    public void Forget(string behavior)
    {
        foreach (var (id, name) in _names)
            if (name == behavior) _names.Remove(id);
    }

    /// <summary>Fixes the run's line-ups: those of these environments' sides, in an order every process agrees on.</summary>
    public void Fix(IEnumerable<IReadOnlyList<SideMember>> environments)
    {
        var found = new HashSet<LineUp>();
        foreach (var members in environments)
        foreach (long side in members.Select(member => member.Side).Distinct())
        {
            Collect([.. members], side);
            if (_behaviors.Count > 0) found.Add(new LineUp(_behaviors));
        }
        _lineUps = [.. found.OrderBy(lineUp => lineUp.ToString(), StringComparer.Ordinal)];
    }

    /// <summary>
    /// The sides of a match, in the order of their first agent. Valid until the next call. Warns once of each combination the run
    /// did not start with, when it meets a side in self-play or belongs in self-play itself.
    /// </summary>
    public ReadOnlySpan<MatchSide> Of(ReadOnlySpan<SideMember> members)
    {
        _sides.Clear();
        bool concernsSelfPlay = false;
        foreach (var member in members)
        {
            if (!_names.ContainsKey(member.Behavior) || Has(member.Side)) continue;
            Collect(members, member.Side);
            int lineUp = Find();
            concernsSelfPlay |= playsOlderVersions(_behaviors[0]);
            _sides.Add(new MatchSide(member.Side, lineUp, StartsIn(members, member.Side)));
        }
        if (concernsSelfPlay && _sides.Count >= 2) WarnOfUnknownSides(members);
        return CollectionsMarshal.AsSpan(_sides);
    }

    void WarnOfUnknownSides(ReadOnlySpan<SideMember> members)
    {
        foreach (var side in _sides)
        {
            if (side.IsInSelfPlay) continue;
            Collect(members, side.Id);
            string behaviors = string.Join(" + ", _behaviors);
            RLLog.WarnOnce(SelfPlayRun.UnknownSide, $"No side was {behaviors} when training began.", behaviors);
        }
    }

    static bool StartsIn(ReadOnlySpan<SideMember> members, long side)
    {
        foreach (var member in members)
            if (member.Side == side && member.Starts) return true;
        return false;
    }

    bool Has(long side)
    {
        foreach (var known in _sides)
            if (known.Id == side) return true;
        return false;
    }

    /// <summary>Into <see cref="_behaviors"/>: what the side is known by.</summary>
    void Collect(ReadOnlySpan<SideMember> members, long side)
    {
        _behaviors.Clear();
        Collect(members, side, older: true);
        if (_behaviors.Count == 0) Collect(members, side, older: false);
    }

    void Collect(ReadOnlySpan<SideMember> members, long side, bool older)
    {
        foreach (var member in members)
            if (member.Side == side && _names.TryGetValue(member.Behavior, out string? name) && playsOlderVersions(name) == older && !_behaviors.Contains(name))
                _behaviors.Add(name);
    }

    int Find()
    {
        for (int i = 0; i < _lineUps.Length; i++)
        {
            if (_lineUps[i].Behaviors.Count != _behaviors.Count) continue;
            bool same = true;
            foreach (string behavior in _behaviors) same &= _lineUps[i].Has(behavior);
            if (same) return i;
        }
        return MatchSide.NotInSelfPlay;
    }
}
