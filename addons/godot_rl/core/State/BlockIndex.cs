using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace GodotRL.State;

/// <summary>
/// Which blocks saved state holds and where they lie: one after the other, each from a multiple of <see cref="StateBlob.Alignment"/>.
/// Saved as JSON without the places, which follow from the order and the sizes.
/// </summary>
internal sealed class BlockIndex
{
    readonly List<BlockEntry> _entries = new();

    public IReadOnlyList<BlockEntry> Entries => _entries;
    /// <summary>Bytes from the first block to the end of the last.</summary>
    public long Size { get; private set; }

    /// <summary>The next block, placed after the last one.</summary>
    public BlockEntry Add(string path, BlockType type, int count)
    {
        long offset = (Size + StateBlob.Alignment - 1) / StateBlob.Alignment * StateBlob.Alignment;
        var entry = new BlockEntry(path, type, count, offset);
        _entries.Add(entry);
        Size = offset + entry.Length;
        return entry;
    }

    public byte[] ToJson()
    {
        var bytes = new MemoryStream();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartObject();
            json.WriteStartArray("blocks");
            foreach (var entry in _entries)
            {
                json.WriteStartObject();
                json.WriteString("path", entry.Path);
                json.WriteString("type", StateBlob.Name(entry.Type));
                json.WriteNumber("count", entry.Count);
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteEndObject();
        }
        return bytes.ToArray();
    }

    /// <summary>The index in <paramref name="bytes"/>; what is wrong with it goes to <paramref name="problem"/>.</summary>
    public static bool TryParse(ReadOnlyMemory<byte> bytes, out BlockIndex index, out string problem)
    {
        index = new BlockIndex();
        problem = "";
        try
        {
            using var json = JsonDocument.Parse(bytes);
            foreach (var block in json.RootElement.GetProperty("blocks").EnumerateArray())
            {
                string path = block.GetProperty("path").GetString() ?? "";
                int count = block.GetProperty("count").GetInt32();
                if (!StateBlob.TryParse(block.GetProperty("type").GetString() ?? "", out var type)) problem = $"'{path}' has an unknown block type.";
                else if (count < 0 || (long)count * StateBlob.ElementSize(type) > Array.MaxLength) problem = $"'{path}' has an impossible size.";
                if (problem.Length > 0) return false;
                index.Add(path, type, count);
            }
            return true;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            problem = "The state header is not readable: " + e.Message;
            return false;
        }
    }
}
