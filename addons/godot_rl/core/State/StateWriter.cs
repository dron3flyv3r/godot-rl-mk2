using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using GodotRL.Tensors;

namespace GodotRL.State;

/// <summary>
/// Scoped binary writer of a state blob. Keys and child names are snake_case segments (digits and '.'
/// allowed); a full path is <c>child/child/key</c>.
/// </summary>
public sealed class StateWriter
{
    readonly Blocks _blocks;
    readonly string _prefix;

    public StateWriter(StateContents contents = StateContents.Everything) : this(new Blocks(), "", contents) { }

    StateWriter(Blocks blocks, string prefix, StateContents contents)
    {
        Contents = contents;
        _blocks = blocks;
        _prefix = prefix;
    }

    /// <summary>What the parts that save themselves here should leave out.</summary>
    public StateContents Contents { get; }

    public StateWriter Child(string name)
    {
        StateBlob.CheckName(name);
        return new StateWriter(_blocks, _prefix + name + "/", Contents);
    }

    public void Floats(string key, ReadOnlySpan<float> values) => Add(key, BlockType.F32, values.Length, MemoryMarshal.AsBytes(values));
    public void Doubles(string key, ReadOnlySpan<double> values) => Add(key, BlockType.F64, values.Length, MemoryMarshal.AsBytes(values));
    public void Ints(string key, ReadOnlySpan<int> values) => Add(key, BlockType.I32, values.Length, MemoryMarshal.AsBytes(values));
    public void Bytes(string key, ReadOnlySpan<byte> bytes) => Add(key, BlockType.U8, bytes.Length, bytes);
    /// <summary>Reads the tensor's device storage once.</summary>
    public void Tensor(string key, Tensor values) => Floats(key, values.Read());
    public void Long(string key, long value) => Add(key, BlockType.I64, 1, MemoryMarshal.AsBytes([value]));
    public void Double(string key, double value) => Add(key, BlockType.F64, 1, MemoryMarshal.AsBytes([value]));

    public void Text(string key, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        Add(key, BlockType.Text, bytes.Length, bytes);
    }

    void Add(string key, BlockType type, int count, ReadOnlySpan<byte> bytes)
    {
        StateBlob.CheckName(key);
        StateBlob.RequireLittleEndian();
        _blocks.Add(_prefix + key, type, count, bytes);
    }

    /// <summary>The blob: u32 header length, JSON block index, then 8-byte aligned little-endian blocks.</summary>
    public byte[] ToBytes() => _blocks.ToBytes();

    sealed class Blocks
    {
        readonly List<(string Path, BlockType Type, int Count, byte[] Bytes)> _items = new();
        readonly HashSet<string> _paths = new(StringComparer.Ordinal);

        public void Add(string path, BlockType type, int count, ReadOnlySpan<byte> bytes)
        {
            if (!_paths.Add(path))
                throw Diagnostics.DiagnosticException.Of(StateTree.Duplicate, path, $"'{path}' is written twice.");
            _items.Add((path, type, count, bytes.ToArray()));
        }

        public byte[] ToBytes()
        {
            var header = new MemoryStream();
            using (var json = new Utf8JsonWriter(header))
            {
                json.WriteStartObject();
                json.WriteStartArray("blocks");
                foreach (var (path, type, count, _) in _items)
                {
                    json.WriteStartObject();
                    json.WriteString("path", path);
                    json.WriteString("type", StateBlob.Name(type));
                    json.WriteNumber("count", count);
                    json.WriteEndObject();
                }
                json.WriteEndArray();
                json.WriteEndObject();
            }
            var blob = new MemoryStream();
            var length = new byte[4];
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(length, (uint)header.Length);
            blob.Write(length);
            header.WriteTo(blob);
            long payloadStart = blob.Length;
            foreach (var (_, _, _, bytes) in _items)
            {
                while ((blob.Length - payloadStart) % StateBlob.Alignment != 0) blob.WriteByte(0);
                blob.Write(bytes);
            }
            return blob.ToArray();
        }
    }
}
