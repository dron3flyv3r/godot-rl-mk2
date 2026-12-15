using System;

namespace GodotRL.Tensors;

/// <summary>
/// A custom differentiable op from outside the op table: forward with autograd off, backward in tensor
/// ops, recorded under its <see cref="OpAttribute"/> id. Exports as its forward ops.
/// </summary>
public abstract class TensorFunction
{
    public Tensor Apply(params ReadOnlySpan<Tensor> inputs) => throw new NotImplementedException();
    protected abstract Tensor Forward(FunctionContext ctx, ReadOnlySpan<Tensor> inputs);
    protected abstract void Backward(FunctionContext ctx, Tensor grad, Span<Tensor?> inputGrads);
}

/// <summary><c>[Op("lab.my_op")]</c> on a <see cref="TensorFunction"/>: its stable id.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class OpAttribute(string id) : Attribute
{
    public string Id { get; } = id;
    public string? Label { get; init; }
}

/// <summary>Saves tensors between a <see cref="TensorFunction"/>'s forward and backward.</summary>
public sealed class FunctionContext
{
    internal FunctionContext() { }
    /// <summary>True under a trace: take the plain tensor-op path so the trace records it.</summary>
    public bool Tracing => throw new NotImplementedException();
    public void Save(params ReadOnlySpan<Tensor> tensors) => throw new NotImplementedException();
    /// <summary>
    /// Host values of any tensor, leaf or not (autograd is off inside <c>Forward</c>), so a function can run its own
    /// managed kernel; downloads from a non-host device. Not under <see cref="Tracing"/>.
    /// </summary>
    public ReadOnlySpan<float> Read(Tensor tensor) => throw new NotImplementedException();
    /// <summary>A new leaf for the function's output, filled by the caller's kernel.</summary>
    public Tensor Output(params ReadOnlySpan<int> shape) => throw new NotImplementedException();
    public Tensor Saved(int index) => throw new NotImplementedException();
}
