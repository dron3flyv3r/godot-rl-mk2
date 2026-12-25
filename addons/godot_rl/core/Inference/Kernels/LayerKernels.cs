using System;
using System.Runtime.InteropServices;
using GodotRL.NN.Layers;
using GodotRL.Tensors;

namespace GodotRL.Inference.Kernels;

/// <summary><c>y = act(x·W + b)</c>, W <c>[in, out]</c>. The weights are packed once, when the kernel is made.</summary>
public static class LinearKernel
{
    public static IInferenceKernel Create(LinearSettings settings, KernelContext context)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(context);
        int inputs = context.InputSize;
        var weight = context.Weights(LinearLayer.Weight, inputs * settings.Units);
        var bias = settings.Bias ? context.Weights(LinearLayer.Bias, settings.Units) : ReadOnlyMemory<float>.Empty;
        var packedWeight = new float[Panels.Size(inputs, settings.Units)];
        var packedBias = new float[Panels.Size(1, settings.Units)];
        Panels.Pack(weight.Span, inputs, settings.Units, packedWeight);
        Panels.PackAdded(bias.Span, settings.Units, packedBias);
        return new Kernel(inputs, settings.Units, packedWeight, packedBias, settings.Activation);
    }

    /// <summary>The training GEMM's arithmetic: each output a fused multiply-add chain over the inputs in order, then the bias.</summary>
    sealed class Kernel(int inputs, int units, float[] weight, float[] bias, OpKind? activation) : IInferenceKernel
    {
        readonly MicroWalk _walk = new() { RowStride = inputs, Step = 1, PanelStep = MicroKernel.Width, Terms = inputs };

        public int OutputSize => units;

        public void Run(ReadOnlySpan<float> input, Span<float> output, int rows)
        {
            var y = output[..(rows * units)];
            for (int r = 0; r < rows; r++) Row(input.Slice(r * inputs, inputs), y.Slice(r * units, units));
            if (activation is { } act) act.CpuMap!(y, y, default);
        }

        void Row(ReadOnlySpan<float> x, Span<float> y)
        {
            int width = MicroKernel.Width;
            Span<float> partial = stackalloc float[width];
            for (int panel = 0, first = 0; first < units; panel++, first += width)
            {
                bool isWhole = first + width <= units;
                var into = isWhole ? y[first..] : partial;
                MicroKernel.OneRow(ref MemoryMarshal.GetReference(x), ref weight[panel * inputs * width],
                                   ref MemoryMarshal.GetReference(into), _walk, accumulate: false, PanelRow.Read(bias.AsSpan(first, width)));
                if (!isWhole) partial[..(units - first)].CopyTo(y[first..]);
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
