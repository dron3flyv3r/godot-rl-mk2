using System;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Messages;

/// <summary>
/// A worker asks to train a behavior: its own request number (echoed in <see cref="SpecAnswer"/>), the behavior's name
/// (the only time the name crosses) and its <c>PolicySignature</c> as <c>SignatureBytes</c>.
/// </summary>
public readonly record struct Spec(ushort Request, string Behavior, ReadOnlyMemory<byte> Signature) : IWireMessage<Spec>
{
    public static byte Id => 4;

    public static Spec Read(ref WireReader reader) => new(reader.ReadU16(), reader.ReadString(), reader.ReadBlob());

    public void Write(WireBuffer buffer)
    {
        buffer.WriteU16(Request);
        buffer.WriteString(Behavior);
        buffer.WriteBlob(Signature.Span);
    }
}
