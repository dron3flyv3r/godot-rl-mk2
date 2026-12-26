using System;
using System.IO;

namespace GodotRL.State;

/// <summary>Blocks in an open file from byte <paramref name="first"/> on, each read when it is asked for, so only one is in memory at a time.</summary>
internal sealed class StreamSource(Stream stream, long first) : BlockSource
{
    public override ReadOnlySpan<byte> Read(BlockEntry entry)
    {
        var bytes = new byte[entry.Length];
        stream.Position = first + entry.Offset;
        stream.ReadExactly(bytes);
        return bytes;
    }
}
