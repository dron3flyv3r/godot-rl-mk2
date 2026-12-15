using System;
using System.Collections.Generic;

namespace GodotRL.Tensors;

public sealed partial class Tensor
{
    // Generic entries: any OpKind, built-in or outside
    public Tensor Map(OpKind op, in OpArgs args = default) => throw new NotImplementedException();
    public static Tensor Binary(OpKind op, Tensor a, Tensor b) => throw new NotImplementedException();

    // Map
    public Tensor Neg() => throw new NotImplementedException();
    public Tensor Exp() => throw new NotImplementedException();
    public Tensor Log() => throw new NotImplementedException();
    public Tensor Sqrt() => throw new NotImplementedException();
    public Tensor Square() => throw new NotImplementedException();
    public Tensor Abs() => throw new NotImplementedException();
    public Tensor Tanh() => throw new NotImplementedException();
    public Tensor Sigmoid() => throw new NotImplementedException();
    public Tensor Relu() => throw new NotImplementedException();
    public Tensor Gelu() => throw new NotImplementedException();
    public Tensor Silu() => throw new NotImplementedException();
    public Tensor Pow(float exponent) => throw new NotImplementedException();
    public Tensor Clamp(float min, float max) => throw new NotImplementedException();
    public Tensor Affine(float scale, float shift) => throw new NotImplementedException();

    // Binary (broadcasting)
    public Tensor Minimum(Tensor other) => throw new NotImplementedException();
    public Tensor Maximum(Tensor other) => throw new NotImplementedException();
    public static Tensor operator +(Tensor a, Tensor b) => throw new NotImplementedException();
    public static Tensor operator -(Tensor a, Tensor b) => throw new NotImplementedException();
    public static Tensor operator *(Tensor a, Tensor b) => throw new NotImplementedException();
    public static Tensor operator /(Tensor a, Tensor b) => throw new NotImplementedException();
    public static Tensor operator +(Tensor a, float s) => throw new NotImplementedException();
    public static Tensor operator +(float s, Tensor a) => throw new NotImplementedException();
    public static Tensor operator -(Tensor a, float s) => throw new NotImplementedException();
    public static Tensor operator -(float s, Tensor a) => throw new NotImplementedException();
    public static Tensor operator *(Tensor a, float s) => throw new NotImplementedException();
    public static Tensor operator *(float s, Tensor a) => throw new NotImplementedException();
    public static Tensor operator /(Tensor a, float s) => throw new NotImplementedException();
    public static Tensor operator -(Tensor a) => throw new NotImplementedException();

    // Reduce
    public Tensor Sum() => throw new NotImplementedException();
    public Tensor Sum(int axis, bool keepDim = false) => throw new NotImplementedException();
    public Tensor Mean() => throw new NotImplementedException();
    public Tensor Mean(int axis, bool keepDim = false) => throw new NotImplementedException();
    /// <summary>Maximum along an axis; the gradient goes to the first maximum.</summary>
    public Tensor Max(int axis, bool keepDim = false) => throw new NotImplementedException();
    /// <summary>Over the last axis: <c>(x − max) − log Σ exp(x − max)</c>, the sum in double.</summary>
    public Tensor LogSoftmax() => throw new NotImplementedException();
    public Tensor Softmax() => throw new NotImplementedException();

    // Shape
    public Tensor Reshape(params ReadOnlySpan<int> shape) => throw new NotImplementedException();
    public Tensor Transpose() => throw new NotImplementedException();
    public Tensor BroadcastTo(params ReadOnlySpan<int> shape) => throw new NotImplementedException();
    public Tensor SliceLast(int start, int count) => throw new NotImplementedException();
    public Tensor GatherColumns((int Offset, int Count)[] ranges) => throw new NotImplementedException();
    public Tensor TakeRows(int[] rows) => throw new NotImplementedException();
    /// <summary>Concatenates along the last axis.</summary>
    public static Tensor Concat(IReadOnlyList<Tensor> parts) => throw new NotImplementedException();

    // Linear
    public Tensor MatMul(Tensor other) => throw new NotImplementedException();
}
