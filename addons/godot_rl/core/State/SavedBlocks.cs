using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using GodotRL.Diagnostics;

namespace GodotRL.State;

/// <summary>What every <see cref="StateReader"/> of one saved state shares: its blocks by path, which of them were read, and the problems found.</summary>
internal sealed class SavedBlocks
{
    readonly BlockSource _source;
    readonly Dictionary<string, BlockEntry> _entries = new(StringComparer.Ordinal);
    readonly HashSet<string> _unread = new(StringComparer.Ordinal);

    /// <summary><paramref name="keys"/> gives today's name of a saved path.</summary>
    public SavedBlocks(BlockIndex index, BlockSource source, DiagnosticList diagnostics, Func<string, string>? keys)
    {
        StateBlob.RequireLittleEndian();
        _source = source;
        Diagnostics = diagnostics;
        foreach (var entry in index.Entries)
        {
            string path = keys?.Invoke(entry.Path) ?? entry.Path;
            _entries[path] = entry;
            _unread.Add(path);
        }
    }

    public int Depth;
    public DiagnosticList Diagnostics { get; }
    public IReadOnlyCollection<string> Paths => _entries.Keys;
    public IReadOnlyCollection<string> Unread => _unread;

    public bool Has(string path) => _entries.ContainsKey(path);

    public ReadOnlySpan<byte> Read(string path, BlockType type)
    {
        if (!_entries.TryGetValue(path, out var entry))
        {
            Diagnostics.Error(StateReader.Missing, path, "Not in the saved state.");
            return default;
        }
        _unread.Remove(path);
        if (entry.Type == type) return _source.Read(entry);
        Diagnostics.Error(StateReader.SizeMismatch, path, $"Saved as {StateBlob.Name(entry.Type)}, read as {StateBlob.Name(type)}.");
        return default;
    }

    /// <summary>The blob of <see cref="MemoryBlocks.ToBytes"/>; a damaged one holds nothing and says why in <paramref name="diagnostics"/>.</summary>
    public static SavedBlocks Parse(ReadOnlyMemory<byte> blob, DiagnosticList diagnostics, Func<string, string>? keys)
    {
        if (TryParse(blob, out var index, out var blocks, out string problem)) return new(index, new MemorySource(blocks), diagnostics, keys);
        diagnostics.Error(StateReader.SizeMismatch, "", problem);
        return new(new BlockIndex(), new MemorySource(default), diagnostics, keys);
    }

    static bool TryParse(ReadOnlyMemory<byte> blob, out BlockIndex index, out ReadOnlyMemory<byte> blocks, out string problem)
    {
        index = new BlockIndex();
        blocks = default;
        problem = "The state blob is shorter than its header length.";
        if (blob.Length < sizeof(uint)) return false;
        uint length = BinaryPrimitives.ReadUInt32LittleEndian(blob.Span);
        blob = blob[sizeof(uint)..];
        problem = "The state header runs past the end.";
        if (length > blob.Length) return false;
        if (!BlockIndex.TryParse(blob[..(int)length], out index, out problem)) return false;
        blocks = blob[(int)length..];
        problem = "The saved values run past the end.";
        return index.Size <= blocks.Length;
    }
}
