using System;

namespace GodotRL.State;

/// <summary>Where a <see cref="StateReader"/> gets its blocks from.</summary>
internal abstract class BlockSource
{
    /// <summary>The bytes of a block; the caller may keep them.</summary>
    public abstract ReadOnlySpan<byte> Read(BlockEntry entry);
}
