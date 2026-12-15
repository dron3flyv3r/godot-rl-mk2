using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using GodotRL.Devices;
using GodotRL.Seeding;

namespace GodotRL.Tensors;

/// <summary>
/// A dense, contiguous, row-major float32 tensor on one device. Ops never change their inputs; only
/// leaves are written. Gradients are recorded per op through its <see cref="OpKind"/>.
/// </summary>
public sealed partial class Tensor
{
    Tensor() { }

    // Creation (on Device.Current unless a device is given)
    public static Tensor Zeros(params ReadOnlySpan<int> shape) => throw new NotImplementedException();
    public static Tensor Zeros(Device device, params ReadOnlySpan<int> shape) => throw new NotImplementedException();
    public static Tensor Full(float value, params ReadOnlySpan<int> shape) => throw new NotImplementedException();
    public static Tensor Scalar(float value) => throw new NotImplementedException();
    /// <summary>Copies <paramref name="values"/>.</summary>
    public static Tensor From(ReadOnlySpan<float> values, params ReadOnlySpan<int> shape) => throw new NotImplementedException();
    public static Tensor From(Device device, ReadOnlySpan<float> values, params ReadOnlySpan<int> shape) => throw new NotImplementedException();
    public static Tensor Randn(Rng rng, params ReadOnlySpan<int> shape) => throw new NotImplementedException();
    public static Tensor Uniform(Rng rng, float low, float high, params ReadOnlySpan<int> shape) => throw new NotImplementedException();

    // Shape and identity
    public ReadOnlySpan<int> Shape => throw new NotImplementedException();
    public int Rank => throw new NotImplementedException();
    public int Size => throw new NotImplementedException();
    /// <summary>The size of one axis; negative axes count from the end.</summary>
    public int SizeOf(int axis) => throw new NotImplementedException();
    public Device Device => throw new NotImplementedException();

    // Autograd
    /// <summary>Settable on leaves only.</summary>
    public bool RequiresGrad { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
    public Tensor? Grad => throw new NotImplementedException();
    public bool IsLeaf => throw new NotImplementedException();
    /// <summary>The op that made this tensor; null for leaves.</summary>
    public OpRecord? Op => throw new NotImplementedException();
    /// <summary>Implicit gradient 1 only for a size-1 tensor. Gradients accumulate across calls.</summary>
    public void Backward(Tensor? gradient = null) => throw new NotImplementedException();
    public void ZeroGrad() => throw new NotImplementedException();
    public Tensor Detach() => throw new NotImplementedException();

    // Reading and writing (leaves only; inside TensorFunction.Forward use FunctionContext.Read for any tensor)
    public ReadOnlySpan<float> Read() => throw new NotImplementedException();
    public void CopyTo(Span<float> destination) => throw new NotImplementedException();
    public float[] ToArray() => throw new NotImplementedException();
    public float Item() => throw new NotImplementedException();
    [IndexerName("At")]
    public float this[params ReadOnlySpan<int> index] => throw new NotImplementedException();
    public void Write(ReadOnlySpan<float> values) => throw new NotImplementedException();
    public void CopyFrom(Tensor source) => throw new NotImplementedException();
    /// <summary>A writable view of a leaf's values; on a non-host device it downloads first and uploads on dispose.</summary>
    public TensorWriter OpenWrite() => throw new NotImplementedException();
    public Tensor Copy() => throw new NotImplementedException();

    // Devices
    /// <summary>A recorded copy on <paramref name="device"/>: gradients flow back.</summary>
    public Tensor To(Device device) => throw new NotImplementedException();
    /// <summary>Moves this tensor object (and its gradient) in place; parameters stay referenced by optimizers.</summary>
    public void MoveTo(Device device) => throw new NotImplementedException();

    public override string ToString() => "Tensor";
}

/// <summary>A writable span over a leaf tensor; disposing it publishes the values to the device.</summary>
public ref struct TensorWriter
{
    public Span<float> Values => throw new NotImplementedException();
    public void Dispose() { }
}
