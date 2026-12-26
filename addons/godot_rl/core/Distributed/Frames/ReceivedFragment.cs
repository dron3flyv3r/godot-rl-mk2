using System;
using GodotRL.Data;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Frames;

/// <summary>
/// One worker's fragment as the learner keeps it until it is trained on: the worker, the learner's round it belongs to,
/// the policy version it was taken with, the agents the worker runs of this behavior, its steps (read into a table of the
/// behavior's layout) and its statistic deltas and scene reports (copied, since a received message is valid during its
/// dispatch only). Reused through a <see cref="ReusePool{T}"/>: its table and buffers keep their grown storage, so a
/// steady stream of fragments allocates nothing.
/// </summary>
internal sealed class ReceivedFragment
{
    readonly WireBuffer _deltas = new();
    readonly WireBuffer _reports = new();
    readonly WireBuffer _blocks = new();

    public ReceivedFragment(StepSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        Steps = StepTable.Stored(spec, 64);
    }

    public int Worker { get; private set; }
    public int Round { get; private set; }
    public int Version { get; private set; }
    /// <summary>The worker's agents of this behavior that count for the step floor.</summary>
    public int Agents { get; private set; }
    /// <summary>It holds the worker's whole share of an update.</summary>
    public bool Full { get; private set; }
    public StepTable Steps { get; }
    public ReadOnlyMemory<byte> Deltas => _deltas.WrittenMemory;
    public ReadOnlyMemory<byte> Reports => _reports.WrittenMemory;
    /// <summary>What came beside the steps (<see cref="Messages.FragmentBlocks"/>).</summary>
    public ReadOnlyMemory<byte> Blocks => _blocks.WrittenMemory;

    /// <summary>The facts of a received fragment and copies of its blobs; its steps are read into <see cref="Steps"/> apart.</summary>
    public void Fill(int worker, int round, int version, int agents, bool full, ReadOnlySpan<byte> deltas, ReadOnlySpan<byte> reports,
        ReadOnlySpan<byte> blocks)
    {
        Worker = worker;
        Round = round;
        Version = version;
        Agents = agents;
        Full = full;
        _deltas.Clear();
        _deltas.WriteRaw(deltas);
        _reports.Clear();
        _reports.WriteRaw(reports);
        _blocks.Clear();
        _blocks.WriteRaw(blocks);
    }
}
