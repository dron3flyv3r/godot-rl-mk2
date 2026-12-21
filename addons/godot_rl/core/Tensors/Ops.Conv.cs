using System;
using GodotRL.Devices;

namespace GodotRL.Tensors;

public static partial class Ops
{
    // Convolution family (arguments: the layer's ConvGeometry, OpArgs.Of). Recorded only on an IFusedConv device;
    // elsewhere a convolution is its composite (window rows, matrix product, max), which records those ops instead.
    /// <summary><c>x [B, H, W, C]</c>, weight <c>[kh, kw, C, F]</c>, optional bias <c>[F]</c> → <c>[B, OH, OW, F]</c>.</summary>
    public static readonly OpKind Conv2D = OpKind.Builtin("conv2d", "2-D convolution", OpFamily.Convolution, ConvGrad.Conv2D);
    /// <summary><c>x [B, H, W, C]</c> → <c>[B, OH, OW, C]</c>, the maximum of each window (valid padding).</summary>
    public static readonly OpKind MaxPool2D = OpKind.Builtin("max_pool2d", "2-D max pool", OpFamily.Convolution, ConvGrad.MaxPool2D);

    static class ConvGrad
    {
        public static void Conv2D(in BackwardContext c, Span<Tensor?> g)
        {
            Tensor x = c.Inputs[0], weight = c.Inputs[1];
            var geometry = c.Args.Payload<ConvGeometry>();
            var device = (IFusedConv)x.Device;
            if (x.RequiresGrad) g[0] = device.Conv2DInputGrad(c.Grad, weight, geometry).Reshape(x.Shape);
            if (weight.RequiresGrad) g[1] = device.Conv2DWeightGrad(x, c.Grad, geometry).Reshape(weight.Shape);
            if (c.Inputs.Length > 2 && c.Inputs[2] is { RequiresGrad: true } bias)
                g[2] = c.Grad.Reshape(-1, geometry.Filters).Sum(0).Reshape(bias.Shape);
        }

        public static void MaxPool2D(in BackwardContext c, Span<Tensor?> g) =>
            g[0] = ((IFusedConv)c.Inputs[0].Device).MaxPool2DGrad(c.Grad, c.Saved!, c.Args.Payload<ConvGeometry>()).Reshape(c.Inputs[0].Shape);
    }
}
