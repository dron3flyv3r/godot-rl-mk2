using System;
using System.Runtime.InteropServices;
using System.Text;
using GodotRL.Tensors;

namespace GodotRL.State;

/// <summary>
/// Scoped binary writer of a state blob. Keys and child names are snake_case segments (digits and '.'
/// allowed); a full path is <c>child/child/key</c>.
/// </summary>
public sealed class StateWriter
{
    readonly BlockSink _blocks;
    readonly string _prefix;

    public StateWriter(StateContents contents = StateContents.Everything) : this(new MemoryBlocks(), contents) { }

    /// <summary>Writes each value to <paramref name="blocks"/> as it is saved.</summary>
    internal StateWriter(BlockSink blocks, StateContents contents) : this(blocks, "", contents) { }

    StateWriter(BlockSink blocks, string prefix, StateContents contents)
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
    public byte[] ToBytes() => _blocks is MemoryBlocks memory
        ? memory.ToBytes()
        : throw new InvalidOperationException("This state goes straight to a file.");
}
