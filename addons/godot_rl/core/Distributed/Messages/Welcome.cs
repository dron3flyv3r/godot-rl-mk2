using System;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Messages;

/// <summary>
/// The learner accepts a worker: the run's id, the worker's seed, how many game copies it runs, and every synced value as
/// it stands (a late or respawned worker starts in the current lesson). <see cref="Synced"/> is encoded by
/// <c>SyncedValues</c>.
/// </summary>
public readonly record struct Welcome(string RunId, long Seed, int Copies, ReadOnlyMemory<byte> Synced) : IWireMessage<Welcome>
{
    public static byte Id => 3;

    public static Welcome Read(ref WireReader reader) => new(reader.ReadString(), reader.ReadI64(), reader.ReadI32(), reader.ReadBlob());

    public void Write(WireBuffer buffer)
    {
        buffer.WriteString(RunId);
        buffer.WriteI64(Seed);
        buffer.WriteI32(Copies);
        buffer.WriteBlob(Synced.Span);
    }
}
