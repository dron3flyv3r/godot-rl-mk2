using System;
using GodotRL.NN.Layers;

namespace GodotRL.Inference.Kernels;

/// <summary>Layer normalization of each group of last-axis values; mean and variance in double.</summary>
public static class LayerNormKernel
{
    public static IInferenceKernel Create(LayerNormSettings settings, KernelContext context)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(context);
        int width = context.Inputs[0][-1];
        return new Kernel(context.InputSize, width, context.Weights(LayerNormLayer.Gamma, width), context.Weights(LayerNormLayer.Beta, width), settings.Epsilon);
    }

    sealed class Kernel(int size, int width, ReadOnlyMemory<float> gamma, ReadOnlyMemory<float> beta, float epsilon) : IInferenceKernel
    {
        public int OutputSize => size;

        public void Run(ReadOnlySpan<float> input, Span<float> output, int rows)
        {
            ReadOnlySpan<float> g = gamma.Span, b = beta.Span;
            for (int start = 0; start < rows * size; start += width)
            {
                var x = input.Slice(start, width);
                var y = output.Slice(start, width);
                double mean = 0;
                foreach (float v in x) mean += v;
                mean /= width;
                double variance = 0;
                foreach (float v in x) variance += (v - mean) * (v - mean);
                variance /= width;
                double inverse = 1.0 / Math.Sqrt(variance + epsilon);
                for (int i = 0; i < width; i++) y[i] = (float)((x[i] - mean) * inverse * g[i] + b[i]);
            }
        }
    }
}
