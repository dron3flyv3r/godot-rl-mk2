using System;
using System.Numerics;
using GodotRL.NN.Layers;
using GodotRL.Tensors;

namespace GodotRL.Inference.Kernels;

/// <summary><c>y = act(x·W + b)</c>, W <c>[in, out]</c>; SIMD over rows.</summary>
public static class LinearKernel
{
    public static IInferenceKernel Create(LinearSettings settings, KernelContext context)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(context);
        int inputs = context.InputSize;
        var weight = context.Weights(LinearLayer.Weight, inputs * settings.Units);
        var bias = settings.Bias ? context.Weights(LinearLayer.Bias, settings.Units) : ReadOnlyMemory<float>.Empty;
        return new Kernel(inputs, settings.Units, weight, bias, settings.Activation);
    }

    /// <summary>The training GEMM's arithmetic: each output a fused multiply-add chain over the inputs in order, then the bias.</summary>
    sealed class Kernel(int inputs, int units, ReadOnlyMemory<float> weight, ReadOnlyMemory<float> bias, OpKind? activation) : IInferenceKernel
    {
        public int OutputSize => units;

        public void Run(ReadOnlySpan<float> input, Span<float> output, int rows)
        {
            var w = weight.Span;
            for (int r = 0; r < rows; r++)
                Row(input.Slice(r * inputs, inputs), w, output.Slice(r * units, units));
            if (!bias.IsEmpty)
                for (int r = 0; r < rows; r++)
                {
                    var y = output.Slice(r * units, units);
                    Ops.Add.CpuBinary!(y, bias.Span, y);
                }
            if (activation is { } act) act.CpuMap!(output[..(rows * units)], output[..(rows * units)], default);
        }

        void Row(ReadOnlySpan<float> x, ReadOnlySpan<float> w, Span<float> y)
        {
            int width = Vector<float>.Count;
            int j = 0;
            if (Vector.IsHardwareAccelerated)
                for (; j + width <= units; j += width)
                {
                    Vector<float> sum = default;
                    for (int p = 0; p < inputs; p++)
                        sum = Vector.FusedMultiplyAdd(new Vector<float>(x[p]), new Vector<float>(w.Slice(p * units + j, width)), sum);
                    sum.CopyTo(y[j..]);
                }
            for (; j < units; j++)
            {
                float sum = 0f;
                for (int p = 0; p < inputs; p++) sum = MathF.FusedMultiplyAdd(x[p], w[p * units + j], sum);
                y[j] = sum;
            }
        }
    }
}

/// <summary>An elementwise op (activation, clamp, affine) from the op table's CPU map.</summary>
public static class MapKernel
{
    public static IInferenceKernel Create(MapSettings settings, KernelContext context)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(context);
        var map = settings.Op.CpuMap ?? throw new ArgumentException($"'{settings.Op.Id}' has no CPU map.", nameof(settings));
        return new Kernel(context.InputSize, map, settings.Args);
    }

    sealed class Kernel(int size, CpuMap map, OpArgs args) : IInferenceKernel
    {
        public int OutputSize => size;
        public void Run(ReadOnlySpan<float> input, Span<float> output, int rows) => map(input[..(rows * size)], output[..(rows * size)], args);
    }
}

/// <summary>An elementwise binary op of two inputs (or an input and a constant).</summary>
public static class BinaryKernel
{
    public static IInferenceKernel Create(BinarySettings settings, KernelContext context)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(context);
        var binary = settings.Op.CpuBinary ?? throw new ArgumentException($"'{settings.Op.Id}' has no CPU kernel.", nameof(settings));
        int a = context.Inputs[0].Size, b = context.Inputs[1].Size;
        if (a != b && a != 1 && b != 1)
        {
            context.Diagnostics.Error(KernelGraph.NoKernel, context.Node.Id, $"Inputs of {a} and {b} values do not broadcast.");
            return new Kernel(binary, Math.Max(a, b), Math.Max(a, b), Math.Max(a, b), new float[Math.Max(a, b)]);
        }
        return new Kernel(binary, a, b, Math.Max(a, b), new float[Math.Max(a, b)]);
    }

    /// <summary>Row by row; an operand of width 1 is spread across the row first.</summary>
    sealed class Kernel(CpuBinary binary, int aWidth, int bWidth, int width, float[] spread) : IMultiInputKernel
    {
        public int OutputSize => width;

        public void Run(ReadOnlySpan<float> input, Span<float> output, int rows) =>
            throw new InvalidOperationException("A binary kernel reads two inputs.");

        public void Run(ReadOnlySpan<int> inputOffsets, ReadOnlySpan<float> scratch, Span<float> output, int rows)
        {
            for (int r = 0; r < rows; r++)
            {
                var a = Operand(scratch.Slice(inputOffsets[0] + r * aWidth, aWidth), aWidth);
                var b = Operand(scratch.Slice(inputOffsets[1] + r * bWidth, bWidth), bWidth);
                binary(a, b, output.Slice(r * width, width));
            }
        }

        ReadOnlySpan<float> Operand(ReadOnlySpan<float> row, int rowWidth)
        {
            if (rowWidth == width) return row;
            spread.AsSpan().Fill(row[0]);
            return spread;
        }
    }
}

/// <summary>A fixed or trained row, repeated for every input row (a Gaussian's log std).</summary>
public static class ConstantKernel
{
    public static IInferenceKernel Create(ConstantSettings settings, KernelContext context)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(context);
        var spec = settings.Trainable ? ConstantLayer.Value : ConstantLayer.FixedValue;
        return new Kernel(settings.Size, context.Weights(spec, settings.Size));
    }

    sealed class Kernel(int size, ReadOnlyMemory<float> value) : IInferenceKernel
    {
        public int OutputSize => size;

        public void Run(ReadOnlySpan<float> input, Span<float> output, int rows)
        {
            for (int r = 0; r < rows; r++) value.Span.CopyTo(output.Slice(r * size, size));
        }
    }
}

/// <summary>Joins inputs along the last axis.</summary>
public static class ConcatKernel
{
    public static IInferenceKernel Create(ConcatSettings settings, KernelContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var widths = new int[context.Inputs.Count];
        for (int i = 0; i < widths.Length; i++) widths[i] = context.Inputs[i].Size;
        return new Kernel(widths);
    }

    sealed class Kernel(int[] widths) : IMultiInputKernel
    {
        readonly int _width = Sum(widths);

        public int OutputSize => _width;

        static int Sum(int[] values)
        {
            int total = 0;
            foreach (int v in values) total += v;
            return total;
        }

        public void Run(ReadOnlySpan<float> input, Span<float> output, int rows) => input[..(rows * _width)].CopyTo(output);

        public void Run(ReadOnlySpan<int> inputOffsets, ReadOnlySpan<float> scratch, Span<float> output, int rows)
        {
            for (int r = 0; r < rows; r++)
            {
                int at = r * _width;
                for (int i = 0; i < widths.Length; i++)
                {
                    scratch.Slice(inputOffsets[i] + r * widths[i], widths[i]).CopyTo(output.Slice(at, widths[i]));
                    at += widths[i];
                }
            }
        }
    }
}
