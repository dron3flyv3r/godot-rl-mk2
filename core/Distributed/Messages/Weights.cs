using System;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Messages;

/// <summary>
/// The learner's policy for one behavior: its version (the update count), a <c>PolicySnapshot</c> as bytes, and the
/// full state of every synced statistic (so inference on workers normalizes as the learner does). In a synchronous run
/// each one grants the worker one round; an empty snapshot is a grant alone: one more round with the version it holds.
/// </summary>
public readonly record struct Weights(ushort Handle, int Version, ReadOnlyMemory<byte> Snapshot, ReadOnlyMemory<byte> Statistics)
    : IWireMessage<Weights>
{
    public static byte Id => 5;

    public static Weights Read(ref WireReader reader) => new(reader.ReadU16(), reader.ReadI32(), reader.ReadBlob(), reader.ReadBlob());

    public void Write(WireBuffer buffer)
    {
        buffer.WriteU16(Handle);
        buffer.WriteI32(Version);
        buffer.WriteBlob(Snapshot.Span);
        buffer.WriteBlob(Statistics.Span);
    }
}
