using System;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Messages;

/// <summary>
/// A worker's steps for one behavior: the policy version they were taken with, the fragment's number (the worker's
/// count of fragments of this behavior, from 0; the learner maps it to its round), the agents the worker runs of this
/// behavior (its trainer's active agents, which the learner adds up for the step floor), the step columns, the statistic
/// deltas, the scene's reports (ended episodes and game metrics), and typed extension blocks
/// (<see cref="FragmentBlocks"/>), so later features (team columns, match results) add data without a protocol bump.
/// Each blob's layout belongs to its writer.
/// </summary>
public readonly record struct Fragment(ushort Handle, int PolicyVersion, int Round, int Agents, ReadOnlyMemory<byte> Steps,
    ReadOnlyMemory<byte> StatisticDeltas, ReadOnlyMemory<byte> Episodes, ReadOnlyMemory<byte> Blocks) : IWireMessage<Fragment>
{
    public static byte Id => 6;

    public static Fragment Read(ref WireReader reader) =>
        new(reader.ReadU16(), reader.ReadI32(), reader.ReadI32(), reader.ReadI32(), reader.ReadBlob(), reader.ReadBlob(), reader.ReadBlob(), reader.ReadBlob());

    public void Write(WireBuffer buffer)
    {
        buffer.WriteU16(Handle);
        buffer.WriteI32(PolicyVersion);
        buffer.WriteI32(Round);
        buffer.WriteI32(Agents);
        buffer.WriteBlob(Steps.Span);
        buffer.WriteBlob(StatisticDeltas.Span);
        buffer.WriteBlob(Episodes.Span);
        buffer.WriteBlob(Blocks.Span);
    }
}
