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
public sealed class LinearLayer : LayerModule<LinearSettings>
{
    public static readonly ParamSpec Weight = ParamSpec.Weight("weight");
    public static readonly ParamSpec Bias = ParamSpec.Bias("bias");

    readonly Tensor _weight;
    readonly Tensor? _bias;

    public LinearLayer(LinearSettings settings, ShapeList inputs) : base(settings)
    {
        Expect(inputs, 1);
        if (settings.Units < 1) throw Problem($"Needs at least one unit; got {settings.Units}.");
        if (settings.Activation is { Family: not OpFamily.Map } activation)
            throw Problem($"'{activation.Id}' is not an elementwise op.");
        InFeatures = Flat(inputs[0]);
        _weight = Param(Weight, InFeatures, settings.Units);
        _bias = settings.Bias ? Param(Bias, settings.Units) : null;
    }

    public LinearLayer(int inFeatures, int units, OpKind? activation = null, bool bias = true)
        : this(new LinearSettings(units, activation, bias), ShapeList.Of(inFeatures)) { }

    public int InFeatures { get; }
    public int Units => Settings.Units;

    /// <summary><c>[batch, in]</c> → <c>[batch, units]</c>; a single <c>[in]</c> row gives <c>[units]</c>.</summary>
    protected override Tensor Compute(LayerInputs x, in ForwardContext ctx)
    {
        var input = x[0];
        bool single = input.Rank == 1;
        if (single) input = input.Reshape(1, input.Size);
        var y = input.MatMul(_weight);
        if (_bias is not null) y += _bias;
        if (Settings.Activation is { } activation) y = y.Map(activation);
        return single ? y.Reshape(Settings.Units) : y;
    }

    public static string Summary(LinearSettings settings) =>
        $"{settings.Units} units" + (settings.Activation is { } a ? ", " + a.Label : "") + (settings.Bias ? "" : ", no bias");

    /// <summary>The C# inference fast path; checked against the module by the layer conformance kit.</summary>
    public static IInferenceKernel Kernel(LinearSettings settings, KernelContext context) => LinearKernel.Create(settings, context);
}
