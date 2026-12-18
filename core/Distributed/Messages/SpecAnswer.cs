using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Messages;

/// <summary>
/// The learner's answer to a <see cref="Spec"/>: the handle every later message of that behavior carries, or a refusal
/// with the signature diagnostics as <see cref="Reason"/> (the worker exits with code 3).
/// </summary>
public readonly record struct SpecAnswer(ushort Request, bool Accepted, ushort Handle, string Reason) : IWireMessage<SpecAnswer>
{
    public static byte Id => 11;

    public static SpecAnswer Read(ref WireReader reader) => new(reader.ReadU16(), reader.ReadBool(), reader.ReadU16(), reader.ReadString());

    public void Write(WireBuffer buffer)
    {
        buffer.WriteU16(Request);
        buffer.WriteBool(Accepted);
        buffer.WriteU16(Handle);
        buffer.WriteString(Reason);
    }
}
