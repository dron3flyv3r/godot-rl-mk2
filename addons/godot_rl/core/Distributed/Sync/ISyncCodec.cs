using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Sync;

/// <summary>How one kind of synced value is written to and read from the wire. Built-ins: <see cref="SyncCodecs"/>.</summary>
public interface ISyncCodec<T>
{
    void Write(WireBuffer buffer, T value);
    T Read(ref WireReader reader);
}
