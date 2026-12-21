using System;
using System.Buffers.Binary;

namespace GodotRL.State;

/// <summary>Little-endian reads over a byte array that report a short read instead of throwing.</summary>
internal struct SectionReader(ReadOnlyMemory<byte> bytes)
{
    int _at;

    public bool Bytes(int count, out ReadOnlyMemory<byte> section)
    {
        if (count < 0 || _at + count > bytes.Length)
        {
            section = default;
            return false;
        }
        section = bytes.Slice(_at, count);
        _at += count;
        return true;
    }

    public bool UInt16(out ushort value)
    {
        bool ok = Bytes(2, out var b);
        value = ok ? BinaryPrimitives.ReadUInt16LittleEndian(b.Span) : (ushort)0;
        return ok;
    }

    public bool UInt32(out uint value)
    {
        bool ok = Bytes(4, out var b);
        value = ok ? BinaryPrimitives.ReadUInt32LittleEndian(b.Span) : 0;
        return ok;
    }

    public bool Int32(out int value)
    {
        bool ok = Bytes(4, out var b);
        value = ok ? BinaryPrimitives.ReadInt32LittleEndian(b.Span) : 0;
        return ok;
    }
}
