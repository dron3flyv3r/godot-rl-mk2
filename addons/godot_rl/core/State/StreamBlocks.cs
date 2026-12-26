using System;
using System.IO;

namespace GodotRL.State;

/// <summary>Blocks written to a stream as they come, so state of any size saves without a copy in memory.</summary>
internal sealed class StreamBlocks(Stream stream) : BlockSink
{
    static ReadOnlySpan<byte> Padding => new byte[StateBlob.Alignment];

    long _written;

    protected override void Store(BlockEntry entry, ReadOnlySpan<byte> bytes)
    {
        stream.Write(Padding[..(int)(entry.Offset - _written)]);
        stream.Write(bytes);
        _written = entry.Offset + bytes.Length;
    }

    /// <summary>The index behind the last block; its length in bytes.</summary>
    public int WriteIndex()
    {
        byte[] index = Index.ToJson();
        stream.Write(index);
        return index.Length;
    }
}
