using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;

namespace GodotRL.State;

/// <summary>Blocks kept in memory until they become one array.</summary>
internal sealed class MemoryBlocks : BlockSink
{
    readonly List<byte[]> _blocks = new();

    protected override void Store(BlockEntry entry, ReadOnlySpan<byte> bytes) => _blocks.Add(bytes.ToArray());

    /// <summary>u32 index length, the index, then the blocks.</summary>
    public byte[] ToBytes()
    {
        byte[] index = Index.ToJson();
        int first = sizeof(uint) + index.Length;
        long size = first + Index.Size;
        if (size > Array.MaxLength) throw new IOException($"The state is {size:N0} bytes, more than one array holds.");
        var blob = new byte[size];
        BinaryPrimitives.WriteUInt32LittleEndian(blob, (uint)index.Length);
        index.CopyTo(blob, sizeof(uint));
        for (int i = 0; i < _blocks.Count; i++) _blocks[i].CopyTo(blob, first + Index.Entries[i].Offset);
        return blob;
    }
}
