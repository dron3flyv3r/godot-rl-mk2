using System;
using System.Collections.Generic;
using GodotRL.Data;
using GodotRL.Distributed.Frames;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Wire;
using GodotRL.Keys;
using GodotRL.State;
using GodotRL.Training;

namespace GodotRL.Teams;

/// <summary>
/// The team frames of one trainer, for an algorithm that asked for them (<c>setup.Team()</c>). They travel beside the
/// steps: recorded where agents act (<see cref="Log"/>), cut with the log's steps, sent with a worker's fragment, and
/// joined in <see cref="Frames"/> for the update, where the steps' <see cref="TeamColumns"/> are its rows.
/// </summary>
public sealed class TeamRecord : IStepAttachment, IStateful
{
    public static readonly FragmentBlockKey Block = new("team_frames");

    readonly int? _ticksPerDecision;
    readonly byte[] _layout;
    readonly StepTable _taken;
    readonly Queue<StepTable> _waiting = new();
    readonly Stack<StepTable> _spare = new();
    StepTable? _received;

    internal TeamRecord(TeamSpec spec, StepSpec steps, int? ticksPerDecision = 1)
    {
        _ticksPerDecision = ticksPerDecision;
        TeamColumns.AddTo(steps);
        Log = new TeamFrameLog(spec);
        Frames = StepTable.Stored(spec.Frames, 64);
        _taken = StepTable.Stored(spec.Frames, 64);
        _layout = StepColumns.LayoutBytes(spec.Frames);
    }

    public TeamSpec Spec => Log.Spec;
    /// <summary>
    /// How many decisions lie between two frames that are <paramref name="ticks"/> apart, for the discount. When the game asks for
    /// decisions, time says nothing, so each frame counts as one, also when it was a teammate's decision.
    /// </summary>
    public float DecisionsIn(int ticks) => _ticksPerDecision is { } period ? ticks / (float)period : 1f;
    /// <summary>The frames of the update's steps.</summary>
    public StepTable Frames { get; }
    /// <summary>Where the scene's <see cref="TeamBoard"/> writes.</summary>
    public TeamFrameLog Log { get; }

    FragmentBlockKey IStepAttachment.Block => Block;

    /// <summary>The frames of the steps just cut out of the log; <paramref name="open"/> are the steps left in it.</summary>
    internal void Cut(StepTable open) => Log.Cut(_taken, open);

    /// <summary>The cut steps are the first of the update.</summary>
    internal void BeginJoin()
    {
        Frames.Clear();
        Frames.Append(_taken);
    }

    /// <summary>A waiting fragment's steps follow, from row <paramref name="first"/> of <paramref name="steps"/> on: their frames too.</summary>
    internal void Join(StepTable steps, int first)
    {
        var frames = _waiting.Dequeue();
        int shift = Frames.Count;
        Frames.Append(frames);
        Shift(Frames.Column(TeamSpec.Next)[shift..], shift);
        Shift(steps.Column(TeamColumns.Frame)[first..], shift);
        Shift(steps.Column(TeamColumns.NextFrame)[first..], shift);
        frames.Clear();
        _spare.Push(frames);
    }

    public void WriteTaken(WireBuffer buffer) => StepColumns.Write(buffer, _taken);

    public void Receive(ReadOnlySpan<byte> block)
    {
        _received ??= _spare.TryPop(out var spare) ? spare : StepTable.Stored(Spec.Frames, 64);
        StepColumns.Read(block, _layout, _received);
    }

    /// <summary>The fragment whose frames were received last was added.</summary>
    internal void Added(StepTable steps)
    {
        var frames = _received ?? throw new WireFormatException("The steps came without their team frames.");
        CheckRows(steps.Column(TeamColumns.Frame), frames.Count, least: 0);
        CheckRows(steps.Column(TeamColumns.NextFrame), frames.Count, least: TeamColumns.None);
        CheckRows(steps.Column(TeamColumns.Slot), Spec.OwnRole.Slots, least: 0);
        CheckRows(steps.Column(TeamColumns.NextSlot), Spec.OwnRole.Slots, least: TeamColumns.None);
        var next = frames.Column(TeamSpec.Next);
        for (int row = 0; row < next.Length; row++)
            if (next[row] != TeamColumns.None && (next[row] <= row || next[row] >= frames.Count))
                throw new WireFormatException($"Team frame {row} of {frames.Count} is followed by {next[row]}.");
        _waiting.Enqueue(frames);
        _received = null;
    }

    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        Log.Save(w.Child("log"));
        w.Long("waiting", _waiting.Count);
        int i = 0;
        foreach (var frames in _waiting) frames.Write(w.Child("waiting_" + i++));
    }

    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        Log.Load(r.Child("log"));
        _waiting.Clear();
        long count = r.Long("waiting");
        for (int i = 0; i < count; i++) _waiting.Enqueue(StepTable.Read(r.Child("waiting_" + i)));
    }

    static void Shift(Span<int> frames, int by)
    {
        foreach (ref int frame in frames)
            if (frame != TeamColumns.None) frame += by;
    }

    static void CheckRows(ReadOnlySpan<int> places, int count, int least)
    {
        foreach (int place in places)
            if (place < least || place >= count) throw new WireFormatException($"A step names the team frame or slot {place} of {count}.");
    }
}
