using System;
using GodotRL.NN;
using GodotRL.Tensors;

namespace GodotRL.Inference.Kernels;

/// <summary>
/// A convolution (2-D, or 1-D as one row) straight into the output, with the training forward pass's code. The weights are
/// packed once, when the kernel is made.
/// </summary>
public static class ConvKernel
{
    public static IInferenceKernel Create(ConvGeometry geometry, ParamSpec weight, ParamSpec? bias, OpKind? activation, KernelContext context)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(weight);
        ArgumentNullException.ThrowIfNull(context);
        var w = context.Weights(weight, geometry.PatchSize * geometry.Filters);
        var b = bias is null ? ReadOnlyMemory<float>.Empty : context.Weights(bias, geometry.Filters);
        var packedWeight = new float[Panels.Size(geometry.PatchSize, geometry.Filters)];
        var packedBias = new float[Panels.Size(1, geometry.Filters)];
        Panels.Pack(w.Span, geometry.PatchSize, geometry.Filters, packedWeight);
        Panels.PackAdded(b.Span, geometry.Filters, packedBias);
        return new Kernel(geometry, packedWeight, packedBias, activation);
    }

    sealed class Kernel(ConvGeometry geometry, float[] weight, float[] bias, OpKind? activation) : IInferenceKernel
    {
        public int OutputSize => geometry.OutputSize;

        public void Run(ReadOnlySpan<float> input, Span<float> output, int rows)
        {
            var y = output[..(rows * geometry.OutputSize)];
            for (int r = 0; r < rows; r++)
                ConvForward.Image(input.Slice(r * geometry.InputSize, geometry.InputSize), weight, bias,
                                  y.Slice(r * geometry.OutputSize, geometry.OutputSize), geometry);
            if (activation is { } act) act.CpuMap!(y, y, default);
        }
    }
}

/// <summary>A max pool: each window's maximum per channel.</summary>
public static class PoolKernel
{
    public static IInferenceKernel Create(ConvGeometry geometry) => new Kernel(geometry ?? throw new ArgumentNullException(nameof(geometry)));

    sealed class Kernel(ConvGeometry geometry) : IInferenceKernel
    {
        public int OutputSize => geometry.OutputSize;

        public void Run(ReadOnlySpan<float> input, Span<float> output, int rows)
        {
            for (int r = 0; r < rows; r++)
                PoolKernels.Image(input.Slice(r * geometry.InputSize, geometry.InputSize),
                                  output.Slice(r * geometry.OutputSize, geometry.OutputSize), [], geometry);
        }
    }
}

/// <summary>The input's values unchanged (a reshape: rows are already flat here).</summary>
public static class CopyKernel
{
    public static IInferenceKernel Create(int size) => new Kernel(size);

    sealed class Kernel(int size) : IInferenceKernel
    {
        public int OutputSize => size;
        public void Run(ReadOnlySpan<float> input, Span<float> output, int rows) => input[..(rows * size)].CopyTo(output);
    }
}
