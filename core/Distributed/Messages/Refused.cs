using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Messages;

/// <summary>
/// The other side will not go on: why, as a <see cref="RefuseReason"/> byte, and in words. The sender closes the channel
/// after it. <b>Frozen</b>: id 2 and this layout never change. A reason byte this side does not know (one a later version
/// added) reads as <see cref="RefuseReason.Other"/>.
/// </summary>
public readonly record struct Refused(RefuseReason Reason, string Text) : IWireMessage<Refused>
{
    public static byte Id => 2;

    public static Refused Read(ref WireReader reader)
    {
        var reason = (RefuseReason)reader.ReadU8();
        return new(System.Enum.IsDefined(reason) ? reason : RefuseReason.Other, reader.ReadString());
    }

    public void Write(WireBuffer buffer)
    {
        buffer.WriteU8((byte)Reason);
        buffer.WriteString(Text);
    }
}
