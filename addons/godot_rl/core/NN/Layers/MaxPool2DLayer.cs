using System;
using GodotRL.Config;
using GodotRL.Inference;
using GodotRL.Inference.Kernels;
using GodotRL.Tensors;

namespace GodotRL.NN.Layers;

public sealed record MaxPool2DSettings(
    [property: Hyper(Min = 1, SoftMax = 4, Help = "Window rows.")] int PoolHeight,
    [property: Hyper(Min = 1, SoftMax = 4, Help = "Window columns.")] int PoolWidth,
    [property: Hyper(Min = 0, SoftMax = 4, Help = "Rows between windows; 0 is the window's height.")] int StrideHeight = 0,
    [property: Hyper(Min = 0, SoftMax = 4, Help = "Columns between windows; 0 is the window's width.")] int StrideWidth = 0) : LayerSettings;

/// <summary>The maximum of each window, per channel, of a <c>[height, width, channels]</c> grid (no padding).</summary>
[Layer("max_pool2d", Name = "MaxPool2D", Category = LayerCategory.Convolution, KeepsUnits = true, Export = LayerExport.Node)]
public sealed class MaxPool2DLayer : LayerModule<MaxPool2DSettings>, IWindowLayer
{
    public MaxPool2DLayer(MaxPool2DSettings settings, ShapeList inputs) : base(settings)
    {
        Expect(inputs, 1);
        Geometry = GeometryOf(settings, inputs[0]);
    }

    public ConvGeometry Geometry { get; }

    protected override Tensor Compute(LayerInputs x, in ForwardContext ctx) => x[0].MaxPool2D(Geometry);

    /// <summary>The geometry of a <c>[height, width, channels]</c> input; <c>layer.bad_input</c> for any other.</summary>
    public static ConvGeometry GeometryOf(MaxPool2DSettings settings, Shape input)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(input);
        if (input.Rank != 3 || !input.IsFixed) throw Problem($"Takes a [height, width, channels] input; got {input}.");
        try
        {
            return ConvGeometry.Pool(input[0], input[1], input[2], settings.PoolHeight, settings.PoolWidth,
                                     settings.StrideHeight == 0 ? settings.PoolHeight : settings.StrideHeight,
                                     settings.StrideWidth == 0 ? settings.PoolWidth : settings.StrideWidth);
        }
        catch (ArgumentException e)
        {
            throw Problem(e.Message);
        }
    }

    public static string Summary(MaxPool2DSettings settings) =>
        $"{settings.PoolHeight}×{settings.PoolWidth}"
        + (settings.StrideHeight != 0 || settings.StrideWidth != 0 ? $", stride {settings.StrideHeight}×{settings.StrideWidth}" : "");

    public static IInferenceKernel Kernel(MaxPool2DSettings settings, KernelContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return PoolKernel.Create(GeometryOf(settings, context.Inputs[0]));
    }
}
