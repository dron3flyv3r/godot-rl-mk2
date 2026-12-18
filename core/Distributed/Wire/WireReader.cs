using System;
using System.Buffers.Binary;
using System.Text;

namespace GodotRL.Distributed.Wire;

/// <summary>
/// Reads a message's payload in order, little-endian. Every read is bounded: reading past the end throws
/// <see cref="WireFormatException"/>. Blobs are slices of the received frame (no copy), valid until the channel's next
/// receive.
/// </summary>
public struct WireReader
{
    readonly ReadOnlyMemory<byte> _data;
    int _at;

    public WireReader(ReadOnlyMemory<byte> data)
    {
        _data = data;
        _at = 0;
    }

    public readonly int Remaining => _data.Length - _at;

    public byte ReadU8() => Take(1)[0];
    public bool ReadBool() => ReadU8() switch
    {
        0 => false,
        1 => true,
        var other => throw new WireFormatException($"A wire bool is 0 or 1, not {other}."),
    };
    public ushort ReadU16() => BinaryPrimitives.ReadUInt16LittleEndian(Take(2));
    public int ReadI32() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));
    public uint ReadU32() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));
    public long ReadI64() => BinaryPrimitives.ReadInt64LittleEndian(Take(8));
    public float ReadF32() => BinaryPrimitives.ReadSingleLittleEndian(Take(4));
    public double ReadF64() => BinaryPrimitives.ReadDoubleLittleEndian(Take(8));

    public string ReadString() => Encoding.UTF8.GetString(Take(ReadU16()));

    public ReadOnlyMemory<byte> ReadBlob()
    {
        uint count = ReadU32();
        if (count > Remaining) throw new WireFormatException($"A blob of {count} bytes runs past the message ({Remaining} left).");
        var blob = _data.Slice(_at, (int)count);
        _at += (int)count;
        return blob;
    }

    /// <summary>A byte-sized enum value, checked against its last member (<paramref name="last"/>).</summary>
    public byte ReadTag(byte last, string what)
    {
        byte value = ReadU8();
        if (value > last) throw new WireFormatException($"{value} is not a {what}.");
        return value;
    }

    /// <summary>A message is read whole: bytes left over mean the two sides disagree on its layout.</summary>
    public readonly void ExpectEnd()
    {
        if (Remaining != 0) throw new WireFormatException($"{Remaining} bytes are left after the message.");
    }

    ReadOnlySpan<byte> Take(int count)
    {
        if (count > Remaining) throw new WireFormatException($"The message ends {count - Remaining} bytes early.");
        var span = _data.Span.Slice(_at, count);
        _at += count;
        return span;
    }
}
