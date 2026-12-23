using System;
using GodotRL.State;

namespace GodotRL.Matches;

/// <summary>How a side did in a match, against all others or against one of them.</summary>
public enum SideResult { Lost = 0, Draw = 1, Won = 2 }

/// <summary>The latest results, at most <paramref name="size"/> of them: how many were won, drawn and lost.</summary>
public sealed class ResultWindow(int size) : IStateful
{
    readonly int[] _results = new int[size];
    readonly int[] _counts = new int[Enum.GetValues<SideResult>().Length];
    int _next;

    public int Count { get; private set; }

    public int Of(SideResult result) => _counts[(int)result];

    public void Add(SideResult result)
    {
        if (Count == _results.Length) _counts[_results[_next]]--;
        else Count++;
        _results[_next] = (int)result;
        _counts[(int)result]++;
        _next = (_next + 1) % _results.Length;
    }

    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        var oldestFirst = new int[Count];
        for (int i = 0; i < Count; i++) oldestFirst[i] = _results[(_next - Count + i + _results.Length) % _results.Length];
        w.Ints("results", oldestFirst);
    }

    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        (Count, _next) = (0, 0);
        Array.Clear(_counts);
        foreach (int result in r.Ints("results")) Add((SideResult)result);
    }
}
