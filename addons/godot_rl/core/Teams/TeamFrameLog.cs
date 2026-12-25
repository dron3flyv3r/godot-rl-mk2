using System;
using System.Collections.Generic;
using GodotRL.Data;
using GodotRL.State;

namespace GodotRL.Teams;

/// <summary>
/// The acting side's team frames of one behavior, beside its <see cref="StepLog"/>: frames are added as the game runs and
/// cut out together with the steps that name them (<see cref="Cut"/>). A frame an open step or a running team still needs is
/// in the cut and stays here too, so both halves can be learned from.
/// </summary>
public sealed class TeamFrameLog : IStateful
{
    readonly List<TeamChain> _running = new();
    readonly Stack<TeamChain> _spare = new();
    int[] _kept = [];
    int[] _targets = [];
    int[] _movedTo = [];

    public TeamFrameLog(TeamSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        Spec = spec;
        Frames = StepTable.Stored(spec.Frames, 64);
    }

    public TeamSpec Spec { get; }
    public StepTable Frames { get; }

    internal int Add(int tick)
    {
        int row = Frames.Count;
        Frames.Count = row + 1;
        Frames.At(TeamSpec.Tick, row) = tick;
        Frames.At(TeamSpec.Next, row) = TeamColumns.None;
        return row;
    }

    /// <summary>A team begins, in this log, with <paramref name="first"/>.</summary>
    internal TeamChain Follow(int first)
    {
        var chain = _spare.TryPop(out var spare) ? spare : new TeamChain();
        chain.Last = first;
        _running.Add(chain);
        return chain;
    }

    internal void Forget(TeamChain chain)
    {
        if (_running.Remove(chain)) _spare.Push(chain);
    }

    /// <summary>
    /// Every frame into <paramref name="into"/>, at the row it has here. What <paramref name="open"/> steps and running teams
    /// name moves to the front and is renumbered in both.
    /// </summary>
    internal void Cut(StepTable into, StepTable open)
    {
        ArgumentNullException.ThrowIfNull(into);
        ArgumentNullException.ThrowIfNull(open);
        into.Clear();
        into.Append(Frames);
        Grow(ref _movedTo, Frames.Count);
        Array.Fill(_movedTo, TeamColumns.None, 0, Frames.Count);
        var opened = open.Column(TeamColumns.Frame);
        foreach (int frame in opened) _movedTo[frame] = 0;
        foreach (var chain in _running) _movedTo[chain.Last] = 0;

        Grow(ref _kept, Frames.Count);
        Grow(ref _targets, Frames.Count);
        int kept = 0;
        for (int row = 0; row < Frames.Count; row++)
        {
            if (_movedTo[row] == TeamColumns.None) continue;
            _kept[kept] = row;
            _targets[kept] = kept;
            _movedTo[row] = kept++;
        }
        Frames.CopyRows(Frames, _kept.AsSpan(0, kept), _targets.AsSpan(0, kept));
        Frames.Count = kept;
        Frames.Column(TeamSpec.Next).Fill(TeamColumns.None);
        Frames.Column(TeamSpec.Over).Clear();
        foreach (ref int frame in opened) frame = _movedTo[frame];
        foreach (var chain in _running) chain.Last = _movedTo[chain.Last];
    }

    /// <summary>The frames only: a game that goes on after a load starts its episodes, and so its teams, anew.</summary>
    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        Frames.Write(w.Child("frames"));
    }

    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        var saved = StepTable.Read(r.Child("frames"));
        saved.RequireSameLayout(Frames.Spec);
        Frames.Clear();
        Frames.Append(saved);
        _running.Clear();
    }

    static void Grow(ref int[] buffer, int size)
    {
        if (buffer.Length < size) buffer = new int[Math.Max(size, buffer.Length * 2)];
    }
}

/// <summary>One running team in one behavior's log.</summary>
internal sealed class TeamChain
{
    /// <summary>The team's newest frame there.</summary>
    public int Last { get; set; }
    /// <summary>The last tick a member of the log's own behavior played.</summary>
    public int OwnTick { get; set; }
}
