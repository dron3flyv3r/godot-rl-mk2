using GodotRL.Distributed.Sync;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Messages;

/// <summary>
/// The learner's answer to a <see cref="Spec"/>: the handle every later message of that behavior carries and the terms of
/// the behavior's sync strategy (the worker builds its side from them), or a refusal with the signature diagnostics as
/// <see cref="Reason"/> (the worker exits with code 3).
/// </summary>
public readonly record struct SpecAnswer(ushort Request, bool Accepted, ushort Handle, SyncTerms Sync, string Reason) : IWireMessage<SpecAnswer>
{
    public static byte Id => 11;

    public static SpecAnswer Refusal(ushort request, string reason) => new(request, false, 0, default, reason);

    public static SpecAnswer Read(ref WireReader reader) =>
        new(reader.ReadU16(), reader.ReadBool(), reader.ReadU16(), ReadTerms(ref reader), reader.ReadString());

    public void Write(WireBuffer buffer)
    {
        buffer.WriteU16(Request);
        buffer.WriteBool(Accepted);
        buffer.WriteU16(Handle);
        buffer.WriteU8((byte)Sync.Kind);
        buffer.WriteI32(Sync.MaxPolicyLag);
        buffer.WriteI32(Sync.FragmentSteps);
        buffer.WriteString(Reason);
    }

    static SyncTerms ReadTerms(ref WireReader reader)
    {
        var kind = (SyncKind)reader.ReadU8();
        if (!System.Enum.IsDefined(kind)) throw new WireFormatException($"Sync kind {(byte)kind} is not one this worker knows.");
        return new SyncTerms(kind, reader.ReadI32(), reader.ReadI32());
    }
}
