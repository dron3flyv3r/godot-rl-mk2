using System;

namespace GodotRL.Tensors;

/// <summary>
/// The built-in ops, one entry each. Every tensor method, the CPU device, the exporter and both
/// inference runtimes dispatch through these entries.
/// </summary>
public static partial class Ops
{
    // Map family
    public static readonly OpKind Identity = OpKind.Map("identity", "Identity", PendingMap, PendingBackward, OpTraits.Activation);
    public static readonly OpKind Relu = OpKind.Map("relu", "ReLU", PendingMap, PendingBackward, OpTraits.Activation);
    public static readonly OpKind Tanh = OpKind.Map("tanh", "Tanh", PendingMap, PendingBackward, OpTraits.Activation);
    public static readonly OpKind Sigmoid = OpKind.Map("sigmoid", "Sigmoid", PendingMap, PendingBackward, OpTraits.Activation);
    public static readonly OpKind Gelu = OpKind.Map("gelu", "GELU", PendingMap, PendingBackward, OpTraits.Activation);
    public static readonly OpKind Silu = OpKind.Map("silu", "SiLU", PendingMap, PendingBackward, OpTraits.Activation);
    public static readonly OpKind Exp = OpKind.Map("exp", "Exp", PendingMap, PendingBackward);
    public static readonly OpKind Log = OpKind.Map("log", "Log", PendingMap, PendingBackward);
    public static readonly OpKind Sqrt = OpKind.Map("sqrt", "Square root", PendingMap, PendingBackward);
    public static readonly OpKind Square = OpKind.Map("square", "Square", PendingMap, PendingBackward);
    public static readonly OpKind Abs = OpKind.Map("abs", "Absolute value", PendingMap, PendingBackward);
    /// <summary><c>x · scale + shift</c> (<see cref="OpArgs.Affine"/>): negation, scalar add, scalar multiply.</summary>
    public static readonly OpKind Affine = OpKind.Map("affine", "Affine", PendingMap, PendingBackward);
    /// <summary><c>x ^ exponent</c> (<see cref="OpArgs.Scalar"/>).</summary>
    public static readonly OpKind Pow = OpKind.Map("pow", "Power", PendingMap, PendingBackward);
    /// <summary>Clamp to <see cref="OpArgs.Range"/>; the gradient passes inside the range only.</summary>
    public static readonly OpKind Clamp = OpKind.Map("clamp", "Clamp", PendingMap, PendingBackward);
    internal static readonly OpKind Step = OpKind.Map("step", "Step", PendingMap, null, OpTraits.NotDifferentiable);
    internal static readonly OpKind GeluGrad = OpKind.Map("gelu_grad", "GELU'", PendingMap, null, OpTraits.NotDifferentiable);

    // Binary family (broadcasting)
    public static readonly OpKind Add = OpKind.Binary("add", "Add", PendingBinary, PendingBackward);
    public static readonly OpKind Sub = OpKind.Binary("sub", "Subtract", PendingBinary, PendingBackward);
    public static readonly OpKind Mul = OpKind.Binary("mul", "Multiply", PendingBinary, PendingBackward);
    public static readonly OpKind Div = OpKind.Binary("div", "Divide", PendingBinary, PendingBackward);
    public static readonly OpKind Minimum = OpKind.Binary("minimum", "Minimum", PendingBinary, PendingBackward);
    public static readonly OpKind Maximum = OpKind.Binary("maximum", "Maximum", PendingBinary, PendingBackward);

    // Reduce family
    public static readonly OpKind Sum = OpKind.Builtin("sum", "Sum", OpFamily.Reduce, PendingBackward, OpTraits.MixesRows);
    public static readonly OpKind SumAxis = OpKind.Builtin("sum_axis", "Sum over an axis", OpFamily.Reduce, PendingBackward);
    public static readonly OpKind MaxAxis = OpKind.Builtin("max_axis", "Max over an axis", OpFamily.Reduce, PendingBackward);
    public static readonly OpKind LogSoftmax = OpKind.Builtin("log_softmax", "Log-softmax", OpFamily.Reduce, PendingBackward);

    // Shape family
    public static readonly OpKind Reshape = OpKind.Builtin("reshape", "Reshape", OpFamily.Shape, PendingBackward);
    public static readonly OpKind Transpose = OpKind.Builtin("transpose", "Transpose", OpFamily.Shape, PendingBackward, OpTraits.MixesRows);
    public static readonly OpKind BroadcastTo = OpKind.Builtin("broadcast_to", "Broadcast", OpFamily.Shape, PendingBackward);
    public static readonly OpKind Concat = OpKind.Builtin("concat", "Concatenate", OpFamily.Shape, PendingBackward);
    public static readonly OpKind SliceLast = OpKind.Builtin("slice_last", "Slice", OpFamily.Shape, PendingBackward);
    public static readonly OpKind GatherColumns = OpKind.Builtin("gather_columns", "Gather columns", OpFamily.Shape, PendingBackward);
    public static readonly OpKind TakeRows = OpKind.Builtin("take_rows", "Take rows", OpFamily.Shape, PendingBackward, OpTraits.MixesRows);
    public static readonly OpKind ToDevice = OpKind.Builtin("to_device", "To device", OpFamily.Internal, PendingBackward);

    // Linear family
    public static readonly OpKind MatMul = OpKind.Builtin("matmul", "Matrix multiply", OpFamily.Linear, PendingBackward);

    static void PendingMap(ReadOnlySpan<float> x, Span<float> o, in OpArgs args) => throw new NotImplementedException();
    static void PendingBinary(ReadOnlySpan<float> a, ReadOnlySpan<float> b, Span<float> o) => throw new NotImplementedException();
    static void PendingBackward(in BackwardContext c, Span<Tensor?> inputGrads) => throw new NotImplementedException();
}
