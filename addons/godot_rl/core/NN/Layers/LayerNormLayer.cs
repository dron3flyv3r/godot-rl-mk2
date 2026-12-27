using System;
using GodotRL.Config;
using GodotRL.Inference;
using GodotRL.Inference.Kernels;
using GodotRL.Tensors;

namespace GodotRL.NN.Layers;

public sealed record LayerNormSettings(
    [property: Hyper(Min = 0, SoftMax = 0.01, Log = true, Help = "Added to the variance before its square root.")] float Epsilon = 1e-5f) : LayerSettings;

/// <summary>
/// Normalizes each group of last-axis values to mean 0 and variance 1, then scales by <c>gamma</c> and shifts by
/// <c>beta</c> (one each per last-axis value). The output has the input's shape.
/// </summary>
[Layer("layer_norm", Name = "LayerNorm", Category = LayerCategory.Dense, KeepsUnits = true, Export = LayerExport.Node)]
public sealed class LayerNormLayer : LayerModule<LayerNormSettings>
{
    public static readonly ParamSpec Gamma = ParamSpec.Scale("gamma");
    public static readonly ParamSpec Beta = ParamSpec.Shift("beta");

    readonly Tensor _gamma, _beta;
    readonly int[] _rowShape;

    public LayerNormLayer(LayerNormSettings settings, ShapeList inputs) : base(settings)
    {
        Expect(inputs, 1);
        if (inputs[0].Rank == 0 || !inputs[0].IsFixed) throw Problem($"Takes an input with a last axis of fixed size; got {inputs[0]}.");
        if (!(settings.Epsilon > 0f)) throw Problem($"Epsilon must be above 0; got {settings.Epsilon}.");
        _rowShape = inputs[0].ToArray();
        Width = _rowShape[^1];
        _gamma = Param(Gamma, Width);
        _beta = Param(Beta, Width);
    }

    /// <summary>Values normalized together: the input's last axis.</summary>
    public int Width { get; }

    protected override Tensor Compute(LayerInputs x, in ForwardContext ctx)
    {
        var input = x[0];
        var groups = input.Reshape(-1, Width);
        var centered = groups - groups.Mean(1, keepDim: true);
        var variance = centered.Square().Mean(1, keepDim: true);
        var y = centered / (variance + Settings.Epsilon).Sqrt() * _gamma + _beta;
        Span<int> shape = stackalloc int[_rowShape.Length + 1];
        shape[0] = input.SizeOf(0);
        _rowShape.CopyTo(shape[1..]);
        return y.Reshape(shape);
    }

    public static string Summary(LayerNormSettings settings) =>
        "ε " + settings.Epsilon.ToString("g3", System.Globalization.CultureInfo.InvariantCulture);

    public static IInferenceKernel Kernel(LayerNormSettings settings, KernelContext context) => LayerNormKernel.Create(settings, context);
}
