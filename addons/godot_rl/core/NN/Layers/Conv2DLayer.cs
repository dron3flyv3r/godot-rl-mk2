using System;
using GodotRL.Config;
using GodotRL.Inference;
using GodotRL.Inference.Kernels;
using GodotRL.Tensors;

namespace GodotRL.NN.Layers;

public sealed record Conv2DSettings(
    [property: Hyper(Min = 1, SoftMax = 256, Help = "Output channels.")] int Filters,
    [property: Hyper(Min = 1, SoftMax = 9, Help = "Window rows.")] int KernelHeight,
    [property: Hyper(Min = 1, SoftMax = 9, Help = "Window columns.")] int KernelWidth,
    [property: Hyper(Min = 1, SoftMax = 4, Help = "Rows between windows.")] int StrideHeight = 1,
    [property: Hyper(Min = 1, SoftMax = 4, Help = "Columns between windows.")] int StrideWidth = 1,
    [property: Hyper(Help = "Valid: windows inside the grid. Same: zero border, ceil(size / stride) outputs.")] ConvPadding Padding = ConvPadding.Valid,
    OpKind? Activation = null,
    [property: Hyper(Help = "Add a learned offset per filter.")] bool Bias = true) : LayerSettings;

/// <summary>
/// <c>y = act(conv(x, W) + b)</c> over a channels-last grid <c>[height, width, channels]</c> → <c>[out_h, out_w, filters]</c>;
/// W laid out <c>[kh, kw, channels, filters]</c> (the model file and GDScript depend on it).
/// </summary>
[Layer("conv2d", Name = "Conv2D", Category = LayerCategory.Convolution, Export = LayerExport.Node)]
public sealed class Conv2DLayer : LayerModule<Conv2DSettings>, IWindowLayer
{
    public static readonly ParamSpec Weight = ParamSpec.Weight("weight");
    public static readonly ParamSpec Bias = ParamSpec.Bias("bias");

    readonly Tensor _weight;
    readonly Tensor? _bias;

    public Conv2DLayer(Conv2DSettings settings, ShapeList inputs) : base(settings)
    {
        Expect(inputs, 1);
        RequireActivation(settings.Activation);
        Geometry = GeometryOf(settings, inputs[0]);
        _weight = Param(Weight, settings.KernelHeight, settings.KernelWidth, Geometry.Channels, settings.Filters);
        _bias = settings.Bias ? Param(Bias, settings.Filters) : null;
    }

    public ConvGeometry Geometry { get; }

    protected override Tensor Compute(LayerInputs x, in ForwardContext ctx)
    {
        var y = x[0].Conv2D(_weight, _bias, Geometry);
        return Settings.Activation is { } activation ? y.Map(activation) : y;
    }

    /// <summary>The geometry of a <c>[height, width, channels]</c> input; <c>layer.bad_input</c> for any other.</summary>
    public static ConvGeometry GeometryOf(Conv2DSettings settings, Shape input)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(input);
        if (input.Rank != 3 || !input.IsFixed) throw Problem($"Takes a [height, width, channels] input; got {input}.");
        try
        {
            return ConvGeometry.Conv(input[0], input[1], input[2], settings.KernelHeight, settings.KernelWidth,
                                     settings.StrideHeight, settings.StrideWidth, settings.Filters, settings.Padding);
        }
        catch (ArgumentException e)
        {
            throw Problem(e.Message);
        }
    }

    internal static void RequireActivation(OpKind? activation)
    {
        if (activation is { Family: not OpFamily.Map }) throw Problem($"'{activation.Id}' is not an elementwise op.");
    }

    public static string Summary(Conv2DSettings settings) =>
        $"{settings.Filters} filters {settings.KernelHeight}×{settings.KernelWidth}"
        + (settings.StrideHeight != 1 || settings.StrideWidth != 1 ? $", stride {settings.StrideHeight}×{settings.StrideWidth}" : "")
        + (settings.Padding == ConvPadding.Same ? ", same" : "")
        + (settings.Activation is { } a ? ", " + a.Label : "") + (settings.Bias ? "" : ", no bias");

    public static IInferenceKernel Kernel(Conv2DSettings settings, KernelContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ConvKernel.Create(GeometryOf(settings, context.Inputs[0]), Weight, settings.Bias ? Bias : null, settings.Activation, context);
    }
}
