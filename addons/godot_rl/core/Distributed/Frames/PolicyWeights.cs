using System;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Wire;
using GodotRL.State;
using GodotRL.Training;

namespace GodotRL.Distributed.Frames;

/// <summary>
/// A trainer's policy as one encoded <see cref="Weights"/> message: its snapshot and the full state of its synced
/// statistics. Encoded once per version on the learner's main thread (never during an update) and sent as is to every
/// worker. A <see cref="Weights"/> with an empty snapshot is a grant: "go on with the version you hold".
/// </summary>
internal sealed class PolicyWeights
{
    readonly WireBuffer _frame = new();

    public ushort Handle { get; }
    /// <summary>The version encoded; -1 before the first <see cref="Encode"/>.</summary>
    public int Version { get; private set; } = -1;
    /// <summary>The whole message (id first), ready to send.</summary>
    public ReadOnlySpan<byte> Frame => _frame.Written;

    public PolicyWeights(ushort handle) => Handle = handle;

    public void Encode(ITrainer trainer)
    {
        ArgumentNullException.ThrowIfNull(trainer);
        var snapshot = trainer.Snapshot();
        Version = snapshot.Version;
        var message = new Weights(Handle, Version, snapshot.ToBytes(), SyncedStatistics.WriteFull(trainer.State));
        WireMessages.Encode(message, _frame);
    }

    /// <summary>A grant of one more round with <paramref name="version"/>, which the worker already holds.</summary>
    public static Weights Grant(ushort handle, int version) => new(handle, version, ReadOnlyMemory<byte>.Empty, ReadOnlyMemory<byte>.Empty);

    /// <summary>Loads a received message's snapshot and statistics into a worker's trainer; a grant loads nothing.</summary>
    public static void Load(ITrainer trainer, ReadOnlyMemory<byte> snapshot, ReadOnlyMemory<byte> statistics, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(trainer);
        if (snapshot.IsEmpty) return;
        trainer.Load(PolicySnapshot.FromBytes(snapshot.Span));
        SyncedStatistics.LoadFull(trainer.State, statistics, diagnostics);
    }
}
