using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Messages;

/// <summary>The learner ends the run for this worker; it exits with code 0.</summary>
public readonly record struct Stop(StopReason Reason, string Text) : IWireMessage<Stop>
{
    public static byte Id => 9;

    public static Stop Read(ref WireReader reader) => new((StopReason)reader.ReadTag((byte)StopReason.Calibrated, nameof(StopReason)), reader.ReadString());

    public void Write(WireBuffer buffer)
    {
        buffer.WriteU8((byte)Reason);
        buffer.WriteString(Text);
    }
}
