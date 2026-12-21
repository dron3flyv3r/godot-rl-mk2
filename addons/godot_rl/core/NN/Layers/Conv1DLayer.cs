using System;
using GodotRL.Config;
using GodotRL.Inference;
using GodotRL.Inference.Kernels;
using GodotRL.Tensors;

namespace GodotRL.NN.Layers;

public sealed record Conv1DSettings(
    [property: Hyper(Min = 1, SoftMax = 256, Help = "Output channels.")] int Filters,
    [property: Hyper(Min = 1, SoftMax = 9, Help = "Window length.")] int Kernel,
    [property: Hyper(Min = 1, SoftMax = 4, Help = "Steps between windows.")] int Stride = 1,
    [property: Hyper(Help = "Valid: windows inside the sequence. Same: zero ends, ceil(length / stride) outputs.")] ConvPadding Padding = ConvPadding.Valid,
    OpKind? Activation = null,
    [property: Hyper(Help = "Add a learned offset per filter.")] bool Bias = true) : LayerSettings;

/// <summary>
/// <c>y = act(conv(x, W) + b)</c> along a channels-last sequence <c>[length, channels]</c> → <c>[out_length, filters]</c>;
/// W laid out <c>[kernel, channels, filters]</c>. Runs as a one-row 2-D convolution.
/// </summary>
[Layer("conv1d", Name = "Conv1D", Category = LayerCategory.Convolution, Export = LayerExport.Node)]
public sealed class Conv1DLayer : LayerModule<Conv1DSettings>
{
    public static readonly ParamSpec Weight = ParamSpec.Weight("weight");
    public static readonly ParamSpec Bias = ParamSpec.Bias("bias");

    readonly Tensor _weight;
    readonly Tensor? _bias;

    public Conv1DLayer(Conv1DSettings settings, ShapeList inputs) : base(settings)
    {
        Expect(inputs, 1);
        Conv2DLayer.RequireActivation(settings.Activation);
        Geometry = GeometryOf(settings, inputs[0]);
        _weight = Param(Weight, settings.Kernel, Geometry.Channels, settings.Filters);
        _bias = settings.Bias ? Param(Bias, settings.Filters) : null;
    }

    public ConvGeometry Geometry { get; }

    protected override Tensor Compute(LayerInputs x, in ForwardContext ctx)
    {
        var input = x[0];
        var y = input.Conv2D(_weight, _bias, Geometry).Reshape(input.SizeOf(0), Geometry.OutWidth, Geometry.Filters);
        return Settings.Activation is { } activation ? y.Map(activation) : y;
    }

    /// <summary>The geometry of a <c>[length, channels]</c> input; <c>layer.bad_input</c> for any other.</summary>
    public static ConvGeometry GeometryOf(Conv1DSettings settings, Shape input)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(input);
        if (input.Rank != 2 || !input.IsFixed) throw Problem($"Takes a [length, channels] input; got {input}.");
        try
        {
            return ConvGeometry.Conv(1, input[0], input[1], 1, settings.Kernel, 1, settings.Stride, settings.Filters, settings.Padding);
        }
        catch (ArgumentException e)
        {
            throw Problem(e.Message);
        }
    }

    public static string Summary(Conv1DSettings settings) =>
        $"{settings.Filters} filters of {settings.Kernel}" + (settings.Stride != 1 ? $", stride {settings.Stride}" : "")
        + (settings.Padding == ConvPadding.Same ? ", same" : "")
        + (settings.Activation is { } a ? ", " + a.Label : "") + (settings.Bias ? "" : ", no bias");

    public static IInferenceKernel Kernel(Conv1DSettings settings, KernelContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ConvKernel.Create(GeometryOf(settings, context.Inputs[0]), Weight, settings.Bias ? Bias : null, settings.Activation, context);
    }
}
