using System;
using GodotRL.Tensors;

namespace GodotRL.Tracing;

/// <summary>Where an <see cref="OpLowering"/> writes primitive nodes when a model is traced for export.</summary>
public sealed class LoweringContext
{
    internal LoweringContext() { }
    public LoweredValue Input(Tensor tensor) => throw new NotImplementedException();
    public LoweredValue Node(OpKind op, in OpArgs args, params ReadOnlySpan<LoweredValue> inputs) => throw new NotImplementedException();
}

/// <summary>Handle of one node written into a <see cref="LoweringContext"/>.</summary>
public readonly struct LoweredValue
{
    internal LoweredValue(int node) => Node = node;
    internal int Node { get; }
}
