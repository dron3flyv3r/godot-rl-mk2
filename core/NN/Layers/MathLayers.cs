using System;
using GodotRL.Config;
using GodotRL.Inference;
using GodotRL.Inference.Kernels;
using GodotRL.Tensors;

namespace GodotRL.NN.Layers;

/// <summary>An elementwise op (an activation, or clamp to [Low, High]).</summary>
public sealed record MapSettings(OpKind Op,
    [property: Hyper(Help = "Lower bound (clamp).")] float Low = float.NegativeInfinity,
    [property: Hyper(Help = "Upper bound (clamp).")] float High = float.PositiveInfinity) : LayerSettings;

[Layer("map", Name = "Map", Category = LayerCategory.Math, Export = LayerExport.Node)]
public sealed class MapLayer(MapSettings settings, ShapeList inputs) : LayerModule<MapSettings>(settings)
{
    public ShapeList Inputs { get; } = inputs;
    protected override Tensor Compute(LayerInputs x, in ForwardContext ctx) => throw new NotImplementedException();
    public static IInferenceKernel Kernel(MapSettings settings, KernelContext context) => MapKernel.Create(settings, context);
}

/// <summary>A broadcasting binary op of two inputs (add, sub, mul, div, minimum, maximum).</summary>
public sealed record BinarySettings(OpKind Op) : LayerSettings;

[Layer("binary", Name = "Binary", Category = LayerCategory.Math, Inputs = 2, Export = LayerExport.Node)]
public sealed class BinaryLayer(BinarySettings settings, ShapeList inputs) : LayerModule<BinarySettings>(settings)
{
    public ShapeList Inputs { get; } = inputs;
    protected override Tensor Compute(LayerInputs x, in ForwardContext ctx) => throw new NotImplementedException();
    public static IInferenceKernel Kernel(BinarySettings settings, KernelContext context) => BinaryKernel.Create(settings, context);
}

/// <summary>A stored vector: normalizer statistics (a buffer) or a learned state-independent log std (trained).</summary>
public sealed record ConstantSettings(
    [property: Hyper(Min = 1, Help = "Values.")] int Size,
    [property: Hyper(Help = "Train the values.")] bool Trainable = false) : LayerSettings;

[Layer("constant", Name = "Constant", Category = LayerCategory.Math, Inputs = 0, Export = LayerExport.Node)]
public sealed class ConstantLayer : LayerModule<ConstantSettings>
{
    public static readonly ParamSpec Value = ParamSpec.Other("value");
    public static readonly ParamSpec FixedValue = ParamSpec.Buffer("value");

    public ConstantLayer(ConstantSettings settings, ShapeList inputs) : base(settings) => throw new NotImplementedException();
    protected override Tensor Compute(LayerInputs x, in ForwardContext ctx) => throw new NotImplementedException();
    public static IInferenceKernel Kernel(ConstantSettings settings, KernelContext context) => ConstantKernel.Create(settings, context);
}

/// <summary>Joins inputs along the last axis.</summary>
public sealed record ConcatSettings : LayerSettings;

[Layer("concat", Name = "Concatenate", Category = LayerCategory.Shape, MinInputs = 1, MaxInputs = 64, Export = LayerExport.Node)]
public sealed class ConcatLayer(ConcatSettings settings, ShapeList inputs) : LayerModule<ConcatSettings>(settings)
{
    public ShapeList Inputs { get; } = inputs;
    protected override Tensor Compute(LayerInputs x, in ForwardContext ctx) => throw new NotImplementedException();
    public static IInferenceKernel Kernel(ConcatSettings settings, KernelContext context) => ConcatKernel.Create(settings, context);
}
