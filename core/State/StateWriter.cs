using System;
using GodotRL.Tensors;

namespace GodotRL.State;

/// <summary>
/// Scoped binary writer of a state blob. Keys and child names are snake_case segments (digits and '.'
/// allowed); a full path is <c>child/child/key</c>.
/// </summary>
public sealed class StateWriter
{
    public StateWriter() { }

    public StateWriter Child(string name) => throw new NotImplementedException();
    public void Floats(string key, ReadOnlySpan<float> values) => throw new NotImplementedException();
    public void Doubles(string key, ReadOnlySpan<double> values) => throw new NotImplementedException();
    public void Ints(string key, ReadOnlySpan<int> values) => throw new NotImplementedException();
    public void Bytes(string key, ReadOnlySpan<byte> bytes) => throw new NotImplementedException();
    public void Tensor(string key, Tensor values) => throw new NotImplementedException();
    public void Long(string key, long value) => throw new NotImplementedException();
    public void Double(string key, double value) => throw new NotImplementedException();
    public void Text(string key, string value) => throw new NotImplementedException();

    /// <summary>The blob: u32 header length, JSON block index, then 8-byte aligned little-endian blocks.</summary>
    public byte[] ToBytes() => throw new NotImplementedException();
}
