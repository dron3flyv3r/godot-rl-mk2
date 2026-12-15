using System;
using GodotRL.Diagnostics;
using GodotRL.Tensors;

namespace GodotRL.State;

/// <summary>
/// Reads a state blob. Never throws on content: a missing key records <c>state.missing</c>, a size
/// mismatch <c>state.size_mismatch</c>; the tree that started the read throws once at the end.
/// </summary>
public sealed class StateReader
{
    public static readonly DiagnosticCode Missing = new("state.missing");
    public static readonly DiagnosticCode SizeMismatch = new("state.size_mismatch");
    public static readonly DiagnosticCode Unknown = new("state.unknown");
    public static readonly DiagnosticCode BadName = new("state.bad_name");

    StateReader() { }

    public static StateReader FromBytes(ReadOnlyMemory<byte> blob, DiagnosticList diagnostics) => throw new NotImplementedException();

    public DiagnosticList Diagnostics => throw new NotImplementedException();
    public StateReader Child(string name) => throw new NotImplementedException();
    public bool Has(string key) => throw new NotImplementedException();
    public ReadOnlySpan<float> Floats(string key) => throw new NotImplementedException();
    public void Floats(string key, Span<float> into) => throw new NotImplementedException();
    public ReadOnlySpan<double> Doubles(string key) => throw new NotImplementedException();
    public ReadOnlySpan<int> Ints(string key) => throw new NotImplementedException();
    public ReadOnlySpan<byte> Bytes(string key) => throw new NotImplementedException();
    public void Tensor(string key, Tensor into) => throw new NotImplementedException();
    public long Long(string key) => throw new NotImplementedException();
    public double Double(string key) => throw new NotImplementedException();
    public string Text(string key) => throw new NotImplementedException();
}
