using System;
using System.Numerics;
using GodotRL.NN.Layers;
using GodotRL.Tensors;

namespace GodotRL.Inference.Kernels;

/// <summary>The LSTM step, row by row: the training arithmetic (two matrix products, their sum, the bias, the cell).</summary>
public static class LstmKernel
{
    public static IInferenceKernel Create(LstmSettings settings, KernelContext context)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(context);
        int inputs = context.InputSize, units = settings.Units;
        return new Kernel(inputs, units,
            context.Weights(LstmLayer.InputWeight, inputs * 4 * units),
            context.Weights(LstmLayer.StateWeight, units * 4 * units),
            context.Weights(LstmLayer.Bias, 4 * units));
    }

    sealed class Kernel(int inputs, int units, ReadOnlyMemory<float> inputWeight, ReadOnlyMemory<float> stateWeight,
                        ReadOnlyMemory<float> bias) : IRecurrentKernel
    {
        readonly float[] _gates = new float[4 * units];
        readonly float[] _fromState = new float[4 * units];

        public int OutputSize => units;
        public int StateSize => 2 * units;
        public void Reset(Span<float> state) => state.Clear();

        public void Run(ReadOnlySpan<float> input, Span<float> output, int rows) =>
            throw new InvalidOperationException("A memory kernel runs with its state.");

        public void Run(ReadOnlySpan<float> input, ReadOnlySpan<float> state, Span<float> nextState, Span<float> output, int rows)
        {
            for (int r = 0; r < rows; r++)
            {
                var h = state.Slice(r * 2 * units, units);
                var c = state.Slice(r * 2 * units + units, units);
                RowProduct.Into(input.Slice(r * inputs, inputs), inputWeight.Span, _gates);
                RowProduct.Into(h, stateWeight.Span, _fromState);
                Ops.Add.CpuBinary!(_gates, _fromState, _gates);
                Ops.Add.CpuBinary!(_gates, bias.Span, _gates);
                var next = nextState.Slice(r * 2 * units, 2 * units);
                for (int j = 0; j < units; j++)
                {
                    float i = SigmoidOp.Apply(_gates[j]), f = SigmoidOp.Apply(_gates[units + j]);
                    float g = TanhOp.Apply(_gates[2 * units + j]), o = SigmoidOp.Apply(_gates[3 * units + j]);
                    float cell = f * c[j] + i * g;
                    next[units + j] = cell;
                    next[j] = output[r * units + j] = o * TanhOp.Apply(cell);
                }
            }
        }
    }
}

/// <summary>The GRU step, row by row: input gates, state gates, the cell.</summary>
public static class GruKernel
{
    public static IInferenceKernel Create(GruSettings settings, KernelContext context)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(context);
        int inputs = context.InputSize, units = settings.Units;
        return new Kernel(inputs, units,
            context.Weights(GruLayer.InputWeight, inputs * 3 * units),
            context.Weights(GruLayer.StateWeight, units * 3 * units),
            context.Weights(GruLayer.InputBias, 3 * units),
            context.Weights(GruLayer.StateBias, 3 * units));
    }

    sealed class Kernel(int inputs, int units, ReadOnlyMemory<float> inputWeight, ReadOnlyMemory<float> stateWeight,
                        ReadOnlyMemory<float> inputBias, ReadOnlyMemory<float> stateBias) : IRecurrentKernel
    {
        readonly float[] _fromInput = new float[3 * units];
        readonly float[] _fromState = new float[3 * units];

        public int OutputSize => units;
        public int StateSize => units;
        public void Reset(Span<float> state) => state.Clear();

        public void Run(ReadOnlySpan<float> input, Span<float> output, int rows) =>
            throw new InvalidOperationException("A memory kernel runs with its state.");

        public void Run(ReadOnlySpan<float> input, ReadOnlySpan<float> state, Span<float> nextState, Span<float> output, int rows)
        {
            for (int r = 0; r < rows; r++)
            {
                var h = state.Slice(r * units, units);
                RowProduct.Into(input.Slice(r * inputs, inputs), inputWeight.Span, _fromInput);
                Ops.Add.CpuBinary!(_fromInput, inputBias.Span, _fromInput);
                RowProduct.Into(h, stateWeight.Span, _fromState);
                Ops.Add.CpuBinary!(_fromState, stateBias.Span, _fromState);
                var next = nextState.Slice(r * units, units);
                for (int j = 0; j < units; j++)
                {
                    float reset = SigmoidOp.Apply(_fromInput[j] + _fromState[j]);
                    float z = SigmoidOp.Apply(_fromInput[units + j] + _fromState[units + j]);
                    float n = TanhOp.Apply(_fromInput[2 * units + j] + reset * _fromState[2 * units + j]);
                    next[j] = output[r * units + j] = n + z * (h[j] - n);
                }
            }
        }
    }
}

/// <summary><c>y = x · W</c> for one row, W <c>[x.Length, y.Length]</c>: each output a fused multiply-add chain from 0, as the training GEMM sums.</summary>
internal static class RowProduct
{
    public static void Into(ReadOnlySpan<float> x, ReadOnlySpan<float> w, Span<float> y)
    {
        int n = y.Length, width = Vector<float>.Count, j = 0;
        if (Vector.IsHardwareAccelerated)
            for (; j + width <= n; j += width)
            {
                var sum = Vector<float>.Zero;
                for (int p = 0; p < x.Length; p++)
                    sum = Vector.FusedMultiplyAdd(new Vector<float>(x[p]), new Vector<float>(w.Slice(p * n + j, width)), sum);
                sum.CopyTo(y[j..]);
            }
        for (; j < n; j++)
        {
            float sum = 0f;
            for (int p = 0; p < x.Length; p++) sum = MathF.FusedMultiplyAdd(x[p], w[p * n + j], sum);
            y[j] = sum;
        }
    }
}
