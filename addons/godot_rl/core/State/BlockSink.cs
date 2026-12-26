using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;

namespace GodotRL.State;

/// <summary>Where a <see cref="StateWriter"/> and its children put their blocks.</summary>
internal abstract class BlockSink
{
    readonly HashSet<string> _paths = new(StringComparer.Ordinal);

    protected BlockIndex Index { get; } = new();

    public void Add(string path, BlockType type, int count, ReadOnlySpan<byte> bytes)
    {
        if (!_paths.Add(path)) throw DiagnosticException.Of(StateTree.Duplicate, path, $"'{path}' is written twice.");
        Store(Index.Add(path, type, count), bytes);
    }

    protected abstract void Store(BlockEntry entry, ReadOnlySpan<byte> bytes);
}
