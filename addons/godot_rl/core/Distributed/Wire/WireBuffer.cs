using System;
using System.Buffers.Binary;
using System.Text;

namespace GodotRL.Distributed.Wire;

/// <summary>
/// A reusable, growing byte buffer that messages are written into, little-endian. <see cref="Clear"/> keeps the
/// storage, so encoding allocates nothing once the buffer has grown to its largest message.
/// </summary>
public sealed class WireBuffer
{
    byte[] _bytes;

    public WireBuffer(int capacity = 256) => _bytes = new byte[Math.Max(16, capacity)];

    public int Length { get; private set; }
    public ReadOnlySpan<byte> Written => _bytes.AsSpan(0, Length);
    public ReadOnlyMemory<byte> WrittenMemory => _bytes.AsMemory(0, Length);

    public void Clear() => Length = 0;

    public void WriteU8(byte value) => Take(1)[0] = value;
    public void WriteBool(bool value) => WriteU8(value ? (byte)1 : (byte)0);
    public void WriteU16(ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(Take(2), value);
    public void WriteI32(int value) => BinaryPrimitives.WriteInt32LittleEndian(Take(4), value);
    public void WriteU32(uint value) => BinaryPrimitives.WriteUInt32LittleEndian(Take(4), value);
    public void WriteI64(long value) => BinaryPrimitives.WriteInt64LittleEndian(Take(8), value);
    public void WriteF32(float value) => BinaryPrimitives.WriteSingleLittleEndian(Take(4), value);
    public void WriteF64(double value) => BinaryPrimitives.WriteDoubleLittleEndian(Take(8), value);

    /// <summary>u16 byte count, then UTF-8.</summary>
    public void WriteString(string value)
    {
        int count = Encoding.UTF8.GetByteCount(value);
        if (count > ushort.MaxValue) throw new ArgumentException($"A wire string holds at most {ushort.MaxValue} bytes.", nameof(value));
        WriteU16((ushort)count);
        Encoding.UTF8.GetBytes(value, Take(count));
    }

    /// <summary>u32 byte count, then the bytes.</summary>
    public void WriteBlob(ReadOnlySpan<byte> value)
    {
        WriteU32((uint)value.Length);
        value.CopyTo(Take(value.Length));
    }

    /// <summary>Raw bytes, no count (the caller's layout says how many).</summary>
    public void WriteRaw(ReadOnlySpan<byte> value) => value.CopyTo(Take(value.Length));

    /// <summary>
    /// Reserves a u32 count to be filled by <see cref="EndBlob"/>, so a blob can be written in place (step columns
    /// straight into the frame) without a copy.
    /// </summary>
    public int BeginBlob()
    {
        int at = Length;
        Take(4);
        return at;
    }

    public void EndBlob(int begun) =>
        BinaryPrimitives.WriteUInt32LittleEndian(_bytes.AsSpan(begun, 4), (uint)(Length - begun - 4));

    /// <summary>Space for <paramref name="count"/> more bytes, written by the caller.</summary>
    public Span<byte> Take(int count)
    {
        if (Length + count > _bytes.Length) Array.Resize(ref _bytes, Math.Max(_bytes.Length * 2, Length + count));
        var span = _bytes.AsSpan(Length, count);
        Length += count;
        return span;
    }
}
