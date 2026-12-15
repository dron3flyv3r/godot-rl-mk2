using System;
using GodotRL.Config;
using GodotRL.Inference;
using GodotRL.Inference.Kernels;
using GodotRL.Tensors;

namespace GodotRL.NN.Layers;

public sealed record LinearSettings(
    [property: Hyper(Min = 1, SoftMax = 4096, Help = "Output features.")] int Units,
    OpKind? Activation = null,
    [property: Hyper(Help = "Add a learned offset.")] bool Bias = true) : LayerSettings;

/// <summary><c>y = act(x·W + b)</c> with W laid out <c>[in, out]</c> (the model file and GDScript depend on it).</summary>
[Layer("linear", Name = "Linear", Category = LayerCategory.Dense, Export = LayerExport.Node)]
public sealed class Linear : LayerModule<LinearSettings>
{
    public static readonly ParamSpec Weight = ParamSpec.Weight("weight");
    public static readonly ParamSpec Bias = ParamSpec.Bias("bias");

    public Linear(LinearSettings settings, ShapeList inputs) : base(settings) => throw new NotImplementedException();

    public Linear(int inFeatures, int units, OpKind? activation = null, bool bias = true)
        : this(new LinearSettings(units, activation, bias), ShapeList.Of(inFeatures)) { }

    protected override Tensor Compute(LayerInputs x, in ForwardContext ctx) => throw new NotImplementedException();

    /// <summary>The C# inference fast path; checked against the module by the layer conformance kit.</summary>
    public static IInferenceKernel Kernel(LinearSettings settings, KernelContext context) => LinearKernel.Create(settings, context);
}
