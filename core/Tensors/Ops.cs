using System.Collections.Frozen;

namespace GodotRL.Tensors;

/// <summary>
/// The built-in ops, one entry each. Every tensor method, the CPU device, the exporter and both
/// inference runtimes dispatch through these entries.
/// </summary>
public static partial class Ops
{
    // Map family
    public static readonly OpKind Identity = OpKind.Map("identity", "Identity", Cpu.Identity, Grad.Identity, OpTraits.Activation);
    public static readonly OpKind Relu = OpKind.Map("relu", "ReLU", Cpu.Relu, Grad.Relu, OpTraits.Activation);
    public static readonly OpKind Tanh = OpKind.Map("tanh", "Tanh", Cpu.Tanh, Grad.Tanh, OpTraits.Activation);
    public static readonly OpKind Sigmoid = OpKind.Map("sigmoid", "Sigmoid", Cpu.Sigmoid, Grad.Sigmoid, OpTraits.Activation);
    public static readonly OpKind Gelu = OpKind.Map("gelu", "GELU", Cpu.Gelu, Grad.Gelu, OpTraits.Activation);
    public static readonly OpKind Silu = OpKind.Map("silu", "SiLU", Cpu.Silu, Grad.Silu, OpTraits.Activation);
    public static readonly OpKind Exp = OpKind.Map("exp", "Exp", Cpu.Exp, Grad.Exp);
    public static readonly OpKind Log = OpKind.Map("log", "Log", Cpu.Log, Grad.Log);
    public static readonly OpKind Sqrt = OpKind.Map("sqrt", "Square root", Cpu.Sqrt, Grad.Sqrt);
    public static readonly OpKind Square = OpKind.Map("square", "Square", Cpu.Square, Grad.Square);
    public static readonly OpKind Abs = OpKind.Map("abs", "Absolute value", Cpu.Abs, Grad.Abs);
    /// <summary><c>x · scale + shift</c> (<see cref="OpArgs.Affine"/>): negation, scalar add, scalar multiply.</summary>
    public static readonly OpKind Affine = OpKind.Map("affine", "Affine", Cpu.Affine, Grad.Affine);
    /// <summary><c>x ^ exponent</c> (<see cref="OpArgs.Scalar"/>).</summary>
    public static readonly OpKind Pow = OpKind.Map("pow", "Power", Cpu.Pow, Grad.Pow);
    /// <summary>Clamp to <see cref="OpArgs.Range"/>; the gradient passes inside the range only.</summary>
    public static readonly OpKind Clamp = OpKind.Map("clamp", "Clamp", Cpu.Clamp, Grad.Clamp);
    internal static readonly OpKind Step = OpKind.Map("step", "Step", Cpu.Step, null, OpTraits.NotDifferentiable);
    internal static readonly OpKind Sign = OpKind.Map("sign", "Sign", Cpu.Sign, null, OpTraits.NotDifferentiable);
    internal static readonly OpKind GeluGrad = OpKind.Map("gelu_grad", "GELU'", Cpu.GeluGrad, null, OpTraits.NotDifferentiable);
    /// <summary>1 inside <see cref="OpArgs.Range"/>, else 0: the gradient mask of <see cref="Clamp"/>.</summary>
    internal static readonly OpKind ClampMask = OpKind.Map("clamp_mask", "Clamp mask", Cpu.ClampMask, null, OpTraits.NotDifferentiable);

    // Binary family (broadcasting)
    public static readonly OpKind Add = OpKind.Binary("add", "Add", Cpu.Add, Grad.Add);
    public static readonly OpKind Sub = OpKind.Binary("sub", "Subtract", Cpu.Sub, Grad.Sub);
    public static readonly OpKind Mul = OpKind.Binary("mul", "Multiply", Cpu.Mul, Grad.Mul);
    public static readonly OpKind Div = OpKind.Binary("div", "Divide", Cpu.Div, Grad.Div);
    public static readonly OpKind Minimum = OpKind.Binary("minimum", "Minimum", Cpu.Minimum, Grad.Minimum);
    public static readonly OpKind Maximum = OpKind.Binary("maximum", "Maximum", Cpu.Maximum, Grad.Maximum);
    internal static readonly OpKind Less = OpKind.Binary("less", "Less", Cpu.Less, null);
    internal static readonly OpKind LessEqual = OpKind.Binary("less_equal", "Less or equal", Cpu.LessEqual, null);
    internal static readonly OpKind Greater = OpKind.Binary("greater", "Greater", Cpu.Greater, null);
    internal static readonly OpKind GreaterEqual = OpKind.Binary("greater_equal", "Greater or equal", Cpu.GreaterEqual, null);
    /// <summary><c>g · (1 − y²)</c>: the gradient of tanh from its output.</summary>
    internal static readonly OpKind TanhGrad = OpKind.Binary("tanh_grad", "Tanh'", Cpu.TanhGrad, null);

    // Reduce family
    public static readonly OpKind Sum = OpKind.Builtin("sum", "Sum", OpFamily.Reduce, Grad.Sum, OpTraits.MixesRows);
    public static readonly OpKind SumAxis = OpKind.Builtin("sum_axis", "Sum over an axis", OpFamily.Reduce, Grad.SumAxis);
    public static readonly OpKind MaxAxis = OpKind.Builtin("max_axis", "Max over an axis", OpFamily.Reduce, Grad.MaxAxis);
    public static readonly OpKind LogSoftmax = OpKind.Builtin("log_softmax", "Log-softmax", OpFamily.Reduce, Grad.LogSoftmax);

    // Shape family
    public static readonly OpKind Reshape = OpKind.Builtin("reshape", "Reshape", OpFamily.Shape, Grad.Reshape);
    public static readonly OpKind Transpose = OpKind.Builtin("transpose", "Transpose", OpFamily.Shape, Grad.Transpose, OpTraits.MixesRows);
    public static readonly OpKind BroadcastTo = OpKind.Builtin("broadcast_to", "Broadcast", OpFamily.Shape, Grad.BroadcastTo);
    public static readonly OpKind Concat = OpKind.Builtin("concat", "Concatenate", OpFamily.Shape, Grad.Concat);
    public static readonly OpKind SliceLast = OpKind.Builtin("slice_last", "Slice", OpFamily.Shape, Grad.SliceLast);
    public static readonly OpKind GatherColumns = OpKind.Builtin("gather_columns", "Gather columns", OpFamily.Shape, Grad.GatherColumns);
    /// <summary>One column per row, by index (<see cref="OpArgs.Rows"/>): <c>[rows, cols] → [rows]</c>.</summary>
    public static readonly OpKind Gather = OpKind.Builtin("gather", "Gather", OpFamily.Shape, Grad.Gather);
    public static readonly OpKind TakeRows = OpKind.Builtin("take_rows", "Take rows", OpFamily.Shape, Grad.TakeRows, OpTraits.MixesRows);
    public static readonly OpKind ToDevice = OpKind.Builtin("to_device", "To device", OpFamily.Internal, Grad.ToDevice);

    // Linear family
    public static readonly OpKind MatMul = OpKind.Builtin("matmul", "Matrix multiply", OpFamily.Linear, Grad.MatMul);

    /// <summary>
    /// The Map and Binary ops the GDScript runtime has a kernel for (<c>MapFunction</c> and <c>BinaryKernel</c> in
    /// <c>runtime/inference/kernels/math_kernels.gd</c>). A model naming any other op runs on the C# runtime only.
    /// </summary>
    public static FrozenSet<OpKind> GdScriptKernels => GdScriptKernelSet;

    static readonly FrozenSet<OpKind> GdScriptKernelSet = new[]
    {
        Identity, Relu, Tanh, Sigmoid, Gelu, Silu, Exp, Log, Sqrt, Square, Abs, Affine, Pow, Clamp,
        Add, Sub, Mul, Div, Minimum, Maximum,
    }.ToFrozenSet();
}
