using System;
using System.Buffers.Binary;
using GodotRL.Diagnostics;
using GodotRL.Models;

namespace GodotRL.State;

/// <summary>
/// Signature, version and weights: what workers, evaluation and self-play receive. Serializable:
/// <c>"GDRLSNAP"</c>, u16 format, u32 signature length + signature JSON, i32 version, u32 weights length + weights.
/// </summary>
public sealed class PolicySnapshot
{
    public const ushort FormatVersion = 1;
    public static readonly DiagnosticCode Format = new("snapshot.format", Severity.Error,
        "A saved policy snapshot cannot be read (not a snapshot, another format, or cut short).",
        "Use a snapshot made by this version of GodotRL, or start a new run.");

    static ReadOnlySpan<byte> Magic => "GDRLSNAP"u8;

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

    public byte[] ToBytes()
    {
        byte[] signature = SignatureBytes.Of(Signature);
        var bytes = new byte[Magic.Length + 2 + 4 + signature.Length + 4 + 4 + Weights.Length];
        var span = bytes.AsSpan();
        Magic.CopyTo(span);
        int at = Magic.Length;
        BinaryPrimitives.WriteUInt16LittleEndian(span[at..], FormatVersion);
        BinaryPrimitives.WriteUInt32LittleEndian(span[(at += 2)..], (uint)signature.Length);
        signature.CopyTo(span[(at += 4)..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[(at += signature.Length)..], Version);
        BinaryPrimitives.WriteUInt32LittleEndian(span[(at += 4)..], (uint)Weights.Length);
        Weights.Span.CopyTo(span[(at + 4)..]);
        return bytes;
    }

    /// <summary>Throws a <see cref="DiagnosticException"/> (<see cref="Format"/>) for bytes that are not a snapshot.</summary>
    public static PolicySnapshot FromBytes(ReadOnlySpan<byte> bytes)
    {
        var copy = bytes.ToArray();
        var reader = new SectionReader(copy);
        var diagnostics = new DiagnosticList();
        if (!reader.Bytes(Magic.Length, out var magic) || !magic.Span.SequenceEqual(Magic))
            throw DiagnosticException.Of(Format, "snapshot", "Not a GodotRL policy snapshot.");
        if (!reader.UInt16(out ushort format) || format != FormatVersion)
            throw DiagnosticException.Of(Format, "snapshot", $"Snapshot format {format} is not {FormatVersion}.");
        if (!reader.UInt32(out uint signatureLength) || !reader.Bytes((int)signatureLength, out var signatureJson)
            || !reader.Int32(out int version) || !reader.UInt32(out uint weightsLength) || !reader.Bytes((int)weightsLength, out var weights))
            throw DiagnosticException.Of(Format, "snapshot", "The snapshot is truncated.");
        if (!SignatureBytes.TryRead(signatureJson, diagnostics, out var signature)) throw new DiagnosticException(diagnostics);
        return new PolicySnapshot(signature, version, weights);
    }
}
