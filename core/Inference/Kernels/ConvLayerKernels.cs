using System;
using GodotRL.NN;
using GodotRL.Tensors;

namespace GodotRL.Inference.Kernels;

/// <summary>A convolution (2-D, or 1-D as one row) straight into the output, the training forward pass's arithmetic.</summary>
public static class ConvKernel
{
    public static IInferenceKernel Create(ConvGeometry geometry, ParamSpec weight, ParamSpec? bias, OpKind? activation, KernelContext context)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(weight);
        ArgumentNullException.ThrowIfNull(context);
        var w = context.Weights(weight, geometry.PatchSize * geometry.Filters);
        var b = bias is null ? ReadOnlyMemory<float>.Empty : context.Weights(bias, geometry.Filters);
        return new Kernel(geometry, w, b, activation);
    }

    sealed class Kernel(ConvGeometry geometry, ReadOnlyMemory<float> weight, ReadOnlyMemory<float> bias, OpKind? activation) : IInferenceKernel
    {
        public int OutputSize => geometry.OutputSize;

        public void Run(ReadOnlySpan<float> input, Span<float> output, int rows)
        {
            var y = output[..(rows * geometry.OutputSize)];
            ConvKernels.Direct(input[..(rows * geometry.InputSize)], weight.Span, bias.Span, y, geometry, rows);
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

        public void Run(ReadOnlySpan<float> input, Span<float> output, int rows) =>
            ConvKernels.MaxPool(input[..(rows * geometry.InputSize)], output[..(rows * geometry.OutputSize)], [], geometry, rows);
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
