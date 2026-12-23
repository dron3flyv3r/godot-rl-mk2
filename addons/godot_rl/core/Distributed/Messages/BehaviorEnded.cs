using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Messages;

/// <summary>
/// One behavior ended on the learner while others train on. The <see cref="Weights"/> that follow are its last: the worker
/// loads them when their round begins, ends the behavior's session, and its agents play the final policy from there.
/// </summary>
public readonly record struct BehaviorEnded(ushort Handle, StopReason Reason, string Text) : IWireMessage<BehaviorEnded>
{
    public static byte Id => 12;

    public static BehaviorEnded Read(ref WireReader reader) =>
        new(reader.ReadU16(), (StopReason)reader.ReadTag((byte)StopReason.Calibrated, nameof(StopReason)), reader.ReadString());

    public void Write(WireBuffer buffer)
    {
        buffer.WriteU16(Handle);
        buffer.WriteU8((byte)Reason);
        buffer.WriteString(Text);
    }
}
