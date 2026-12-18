using System;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Messages;

/// <summary>
/// The extension blocks of a <see cref="Fragment"/>: a u16 count, then per block its key's name (wire string) and its
/// bytes (blob). A reader that does not know a block skips it, so a newer worker's blocks never break an older learner.
/// </summary>
public static class FragmentBlocks
{
    /// <summary>Writes the count; follow it with exactly <paramref name="count"/> <see cref="Write"/> calls.</summary>
    public static void Begin(WireBuffer buffer, int count)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, ushort.MaxValue);
        buffer.WriteU16((ushort)count);
    }

    public static void Write(WireBuffer buffer, FragmentBlockKey key, ReadOnlySpan<byte> block)
    {
        buffer.WriteString(key.Name);
        buffer.WriteBlob(block);
    }

    /// <summary>The block named by <paramref name="key"/> in <paramref name="blocks"/>; false when it holds none (or is empty).</summary>
    public static bool TryFind(ReadOnlyMemory<byte> blocks, FragmentBlockKey key, out ReadOnlyMemory<byte> block)
    {
        block = default;
        if (blocks.IsEmpty) return false;
        var reader = new WireReader(blocks);
        int count = reader.ReadU16();
        for (int i = 0; i < count; i++)
        {
            string name = reader.ReadString();
            var bytes = reader.ReadBlob();
            if (name != key.Name) continue;
            block = bytes;
            return true;
        }
        reader.ExpectEnd();
        return false;
    }
}
