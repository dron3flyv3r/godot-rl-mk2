using System;
using GodotRL.Diagnostics;
using GodotRL.State;

namespace GodotRL.Distributed.Frames;

/// <summary>
/// The statistics a trainer merges across processes (every <see cref="ISyncedStatistic"/> in its state tree, such as the
/// observation normalizer) as state blobs, one child per statistic under its state path. A worker writes its deltas into
/// each fragment; the learner merges them in worker-id order and sends the full state back with the weights, so
/// inference on every worker normalizes as the learner does. Empty when the trainer has none.
/// </summary>
internal static class SyncedStatistics
{
    /// <summary>What changed since the last call (or load), then forgotten.</summary>
    public static byte[] TakeDeltas(StateTree state)
    {
        ArgumentNullException.ThrowIfNull(state);
        StateWriter? writer = null;
        foreach (var (path, statistic) in state.Synced) statistic.WriteDelta(At(writer ??= new StateWriter(), path));
        return writer?.ToBytes() ?? [];
    }

    public static void MergeDeltas(StateTree state, ReadOnlyMemory<byte> deltas, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (deltas.IsEmpty) return;
        var reader = StateReader.FromBytes(deltas, diagnostics);
        foreach (var (path, statistic) in state.Synced) statistic.MergeDelta(At(reader, path));
    }

    /// <summary>The full state of each statistic that is also <see cref="IStateful"/>.</summary>
    public static byte[] WriteFull(StateTree state)
    {
        ArgumentNullException.ThrowIfNull(state);
        StateWriter? writer = null;
        foreach (var (path, statistic) in state.Synced)
            if (statistic is IStateful stateful) stateful.Save(At(writer ??= new StateWriter(), path));
        return writer?.ToBytes() ?? [];
    }

    /// <summary>Loads a <see cref="WriteFull"/> blob; a statistic's deltas restart from it.</summary>
    public static void LoadFull(StateTree state, ReadOnlyMemory<byte> full, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (full.IsEmpty) return;
        var reader = StateReader.FromBytes(full, diagnostics);
        foreach (var (path, statistic) in state.Synced)
            if (statistic is IStateful stateful) stateful.Load(At(reader, path));
    }

    static StateWriter At(StateWriter writer, string path)
    {
        foreach (var part in path.Split('/')) writer = writer.Child(part);
        return writer;
    }

    static StateReader At(StateReader reader, string path)
    {
        foreach (var part in path.Split('/')) reader = reader.Child(part);
        return reader;
    }
}
