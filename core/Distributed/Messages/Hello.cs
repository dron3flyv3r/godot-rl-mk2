using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Messages;

/// <summary>
/// A worker's first message: the protocol it speaks, its build id (<see cref="BuildId"/>), the run's token and its worker
/// id. <b>Frozen</b>: id 1 and this layout never change, so any two versions can refuse each other cleanly.
/// </summary>
public readonly record struct Hello(ushort Protocol, string BuildId, string Token, int Worker) : IWireMessage<Hello>
{
    public static byte Id => 1;

    public static Hello Read(ref WireReader reader) => new(reader.ReadU16(), reader.ReadString(), reader.ReadString(), reader.ReadI32());

    public void Write(WireBuffer buffer)
    {
        buffer.WriteU16(Protocol);
        buffer.WriteString(BuildId);
        buffer.WriteString(Token);
        buffer.WriteI32(Worker);
    }
}
