using System;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Messages;

/// <summary>
/// One synced value changed on the learner: its key's name, its version, and its value as its codec wrote it. Sent just
/// before the <see cref="Weights"/> that starts the next rollout, so it applies at a version boundary.
/// </summary>
public readonly record struct Synced(string Key, int Version, ReadOnlyMemory<byte> Value) : IWireMessage<Synced>
{
    public static byte Id => 8;

    public static Synced Read(ref WireReader reader) => new(reader.ReadString(), reader.ReadI32(), reader.ReadBlob());

    public void Write(WireBuffer buffer)
    {
        buffer.WriteString(Key);
        buffer.WriteI32(Version);
        buffer.WriteBlob(Value.Span);
    }
}
