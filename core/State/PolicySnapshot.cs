using System;
using GodotRL.Models;

namespace GodotRL.State;

/// <summary>Signature, version and weights: what workers, evaluation and self-play receive. Serializable.</summary>
public sealed class PolicySnapshot
{
    public PolicySnapshot(PolicySignature signature, int version, ReadOnlyMemory<byte> weights)
    {
        Signature = signature;
        Version = version;
        Weights = weights;
    }

    public PolicySignature Signature { get; }
    /// <summary>The learner's update count.</summary>
    public int Version { get; }
    /// <summary>State blob of the policy subtree (plain float blocks, never device tensors).</summary>
    public ReadOnlyMemory<byte> Weights { get; }

    public byte[] ToBytes() => throw new NotImplementedException();
    public static PolicySnapshot FromBytes(ReadOnlySpan<byte> bytes) => throw new NotImplementedException();
}
