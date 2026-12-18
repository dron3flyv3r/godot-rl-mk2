using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Messages;

/// <summary>
/// Sent every second both ways; no heartbeat for <c>LearnerOptions.HeartbeatTimeout</c> loses the peer. A worker's says
/// what it is doing, its speed, the newest policy version it holds and how many of its game copies are alive; the
/// learner's carries only its version.
/// </summary>
public readonly record struct Heartbeat(WorkerPhase Phase, float StepsPerSecond, int Version, int CopiesAlive) : IWireMessage<Heartbeat>
{
    public static byte Id => 7;

    public static Heartbeat Read(ref WireReader reader) =>
        new((WorkerPhase)reader.ReadTag((byte)WorkerPhase.Stopped, nameof(WorkerPhase)), reader.ReadF32(), reader.ReadI32(), reader.ReadI32());

    public void Write(WireBuffer buffer)
    {
        buffer.WriteU8((byte)Phase);
        buffer.WriteF32(StepsPerSecond);
        buffer.WriteI32(Version);
        buffer.WriteI32(CopiesAlive);
    }
}
