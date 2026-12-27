using System;
using GodotRL.Config;
using GodotRL.Inference;
using GodotRL.Inference.Kernels;
using GodotRL.Tensors;

namespace GodotRL.NN.Layers;

/// <summary>
/// An elementwise op: an activation, clamp to [Low, High], <c>x · Scale + Shift</c> (affine) or <c>x ^ Exponent</c> (pow).
/// Each op reads only its own fields.
/// </summary>
public sealed record MapSettings(OpKind Op,
    [property: Hyper(Help = "Lower bound (clamp).")] float Low = float.NegativeInfinity,
    [property: Hyper(Help = "Upper bound (clamp).")] float High = float.PositiveInfinity) : LayerSettings
{
    [Hyper(Help = "Multiplier (affine).")] public float Scale { get; init; } = 1f;
    [Hyper(Help = "Offset (affine).")] public float Shift { get; init; }
    [Hyper(Help = "Exponent (pow).")] public float Exponent { get; init; } = 1f;

    /// <summary>The op's arguments from these settings.</summary>
    public OpArgs Args =>
        Op == Ops.Clamp ? OpArgs.Range(Low, High)
        : Op == Ops.Affine ? OpArgs.Affine(Scale, Shift)
        : Op == Ops.Pow ? OpArgs.Scalar(Exponent)
        : default;
}

[Layer("map", Name = "Map", Category = LayerCategory.Math, KeepsUnits = true, Export = LayerExport.Node)]
public sealed class MapLayer : LayerModule<MapSettings>
{
    public MapLayer(MapSettings settings, ShapeList inputs) : base(settings)
    {
        Expect(inputs, 1);
        if (settings.Op is not { Family: OpFamily.Map }) throw Problem($"'{settings.Op?.Id}' is not an elementwise op.");
        Inputs = inputs;
    }

    public ShapeList Inputs { get; }
    protected override Tensor Compute(LayerInputs x, in ForwardContext ctx) => x[0].Map(Settings.Op, Settings.Args);
    public static string Summary(MapSettings settings) => settings.Op.Label;
    public static IInferenceKernel Kernel(MapSettings settings, KernelContext context) => MapKernel.Create(settings, context);
}

/// <summary>
/// A broadcasting binary op of two inputs (add, sub, mul, div, minimum, maximum). A flat input <c>[r, n]</c> (r = 1 or the
/// rows: a constant) also matches an input whose rows hold n values in more axes (<c>[rows, h, w, c]</c>, h·w·c = n), as
/// both runtimes see every row flat: a normalizer's statistics apply to a grid observation.
/// </summary>
public sealed record BinarySettings(OpKind Op) : LayerSettings;

[Layer("binary", Name = "Binary", Category = LayerCategory.Math, Inputs = 2, KeepsUnits = true, Export = LayerExport.Node)]
public sealed class BinaryLayer : LayerModule<BinarySettings>
{
    public BinaryLayer(BinarySettings settings, ShapeList inputs) : base(settings)
    {
        Expect(inputs, 2);
        if (settings.Op is not { Family: OpFamily.Binary }) throw Problem($"'{settings.Op?.Id}' is not a binary op.");
        Inputs = inputs;
    }

    public ShapeList Inputs { get; }
    protected override Tensor Compute(LayerInputs x, in ForwardContext ctx) =>
        Tensor.Binary(Settings.Op, ShapedLike(x[0], x[1]), ShapedLike(x[1], x[0]));

    public static string Summary(BinarySettings settings) => settings.Op.Label;

    /// <summary><paramref name="flat"/> in <paramref name="other"/>'s row shape when its rows hold as many values.</summary>
    static Tensor ShapedLike(Tensor flat, Tensor other)
    {
        if (flat.Rank != 2 || other.Rank <= 2 || other.SizeOf(0) == 0 || other.Size / other.SizeOf(0) != flat.SizeOf(1)) return flat;
        Span<int> shape = stackalloc int[other.Rank];
        other.Shape.CopyTo(shape);
        shape[0] = flat.SizeOf(0);
        return flat.Reshape(shape);
    }
    public static IInferenceKernel Kernel(BinarySettings settings, KernelContext context) => BinaryKernel.Create(settings, context);
}

/// <summary>A stored vector: normalizer statistics (a buffer) or a learned state-independent log std (trained).</summary>
public sealed record ConstantSettings(
    [property: Hyper(Min = 1, Help = "Values.")] int Size,
    [property: Hyper(Help = "Train the values.")] bool Trainable = false) : LayerSettings;

/// <summary>Outputs its values as one row <c>[1, size]</c>, which broadcasts against any batch.</summary>
[Layer("constant", Name = "Constant", Category = LayerCategory.Math, Inputs = 0, Export = LayerExport.Node)]
public sealed class ConstantLayer : LayerModule<ConstantSettings>
{
    public static readonly ParamSpec Value = ParamSpec.Other("value");
    public static readonly ParamSpec FixedValue = ParamSpec.Buffer("value");

    readonly Tensor _value;

    public ConstantLayer(ConstantSettings settings, ShapeList inputs) : base(settings)
    {
        Expect(inputs, 0);
        if (settings.Size < 1) throw Problem($"Needs at least one value; got {settings.Size}.");
        _value = settings.Trainable ? Param(Value, settings.Size) : Buffer(FixedValue, settings.Size);
    }

    protected override Tensor Compute(LayerInputs x, in ForwardContext ctx) => _value.Reshape(1, Settings.Size);
    public static string Summary(ConstantSettings settings) => $"{settings.Size} values" + (settings.Trainable ? ", trained" : "");
    public static IInferenceKernel Kernel(ConstantSettings settings, KernelContext context) => ConstantKernel.Create(settings, context);
}

/// <summary>Joins inputs along the last axis.</summary>
public sealed record ConcatSettings : LayerSettings;

[Layer("concat", Name = "Concatenate", Category = LayerCategory.Shape, MinInputs = 1, MaxInputs = 64, Export = LayerExport.Node)]
public sealed class ConcatLayer : LayerModule<ConcatSettings>
{
    public ConcatLayer(ConcatSettings settings, ShapeList inputs) : base(settings)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (inputs.Count == 0) throw Problem("Takes at least one input.");
        for (int i = 1; i < inputs.Count; i++)
        {
            if (inputs[i].Rank != inputs[0].Rank) throw Problem($"Input {i} is {inputs[i]}, input 0 is {inputs[0]}: ranks differ.");
            for (int axis = 0; axis < inputs[0].Rank - 1; axis++)
                if (inputs[i][axis] != inputs[0][axis]) throw Problem($"Input {i} is {inputs[i]}, input 0 is {inputs[0]}: only the last axis may differ.");
        }
        Inputs = inputs;
        _parts = new Tensor[inputs.Count];
    }

    readonly Tensor[] _parts;

    public ShapeList Inputs { get; }

    protected override Tensor Compute(LayerInputs x, in ForwardContext ctx)
    {
        if (x.Count == 1) return x[0];
        if (x.Count != _parts.Length) throw Problem($"Built for {_parts.Length} inputs; got {x.Count}.");
        for (int i = 0; i < _parts.Length; i++) _parts[i] = x[i];
        return Tensor.Concat(_parts);
    }

    public static IInferenceKernel Kernel(ConcatSettings settings, KernelContext context) => ConcatKernel.Create(settings, context);
}
