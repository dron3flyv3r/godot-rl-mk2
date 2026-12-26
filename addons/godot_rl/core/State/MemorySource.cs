using System;

namespace GodotRL.State;

/// <summary>Blocks in memory, read without a copy.</summary>
internal sealed class MemorySource(ReadOnlyMemory<byte> blocks) : BlockSource
{
    public override ReadOnlySpan<byte> Read(BlockEntry entry) => blocks.Span.Slice((int)entry.Offset, entry.Length);
}
