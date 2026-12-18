using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Messages;

/// <summary>
/// The other side will not go on: why, as a <see cref="RefuseReason"/> byte, and in words. The sender closes the channel
/// after it. <b>Frozen</b>: id 2 and this layout never change. An unknown reason byte reads as <see cref="RefuseReason.Other"/>.
/// </summary>
public readonly record struct Refused(RefuseReason Reason, string Text) : IWireMessage<Refused>
{
    public static byte Id => 2;

    public static Refused Read(ref WireReader reader)
    {
        byte reason = reader.ReadU8();
        return new(reason <= (byte)RefuseReason.Other ? (RefuseReason)reason : RefuseReason.Other, reader.ReadString());
    }

    public void Write(WireBuffer buffer)
    {
        buffer.WriteU8((byte)Reason);
        buffer.WriteString(Text);
    }
}
