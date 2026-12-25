using System;
using System.Numerics;
using GodotRL.Devices;

namespace GodotRL.Tensors;

/// <summary>Max pool with valid padding over batch-first, channels-last data, and its gradient. Images are independent.</summary>
internal static class PoolKernels
{
    /// <summary>Images one thread takes at a time.</summary>
    const int ImageBlock = 4;

    /// <summary>A comparison costs about what a multiply-add does; following a stored position, far more.</summary>
    const int ScatterCost = 16;

    /// <summary>
    /// <c>y [B, OH, OW, C]</c>, and each maximum's window position <c>ky · kw + kx</c> (as a float, so it can live in
    /// tensor storage).
    /// </summary>
    public static void Forward(float[] x, float[] y, float[] positions, ConvGeometry g, int batch) =>
        CpuThreads.For(batch, ImageBlock, (long)batch * g.OutputSize * g.KernelHeight * g.KernelWidth, new ForwardImages(x, y, positions, g));

    /// <summary>Adds each output gradient to the input cell its maximum came from (windows may overlap).</summary>
    public static void AddBackward(float[] grad, float[] positions, float[] dx, ConvGeometry g, int batch) =>
        CpuThreads.For(batch, ImageBlock, (long)batch * g.OutputSize * ScatterCost, new BackwardImages(grad, positions, dx, g));

    readonly struct ForwardImages(float[] x, float[] y, float[] positions, ConvGeometry g) : IRangeWork
    {
        public void Run(int start, int end)
        {
            for (int b = start; b < end; b++)
                Image(x.AsSpan(b * g.InputSize, g.InputSize), y.AsSpan(b * g.OutputSize, g.OutputSize),
                      positions.AsSpan(b * g.OutputSize, g.OutputSize), g);
        }
    }

    readonly struct BackwardImages(float[] grad, float[] positions, float[] dx, ConvGeometry g) : IRangeWork
    {
        public void Run(int start, int end)
        {
            for (int b = start; b < end; b++)
                AddImageBackward(grad.AsSpan(b * g.OutputSize, g.OutputSize), positions.AsSpan(b * g.OutputSize, g.OutputSize),
                                 dx.AsSpan(b * g.InputSize, g.InputSize), g);
        }
    }

    /// <summary>
    /// One image. Ties go to the first position in (ky, kx) order; a NaN is kept only in the first cell. An empty
    /// <paramref name="positions"/>: not wanted.
    /// </summary>
    public static void Image(ReadOnlySpan<float> x, Span<float> y, Span<float> positions, ConvGeometry g)
    {
        int c = g.Channels;
        for (int oy = 0, at = 0; oy < g.OutHeight; oy++)
            for (int ox = 0; ox < g.OutWidth; ox++, at += c)
            {
                var window = x[((oy * g.StrideHeight * g.InWidth + ox * g.StrideWidth) * c)..];
                var best = y.Slice(at, c);
                var kept = positions.IsEmpty ? positions : positions.Slice(at, c);
                window[..c].CopyTo(best);
                kept.Clear();
                for (int position = 1; position < g.KernelHeight * g.KernelWidth; position++)
                {
                    int cell = position / g.KernelWidth * g.InWidth + position % g.KernelWidth;
                    KeepLarger(window.Slice(cell * c, c), position, best, kept);
                }
            }
    }

    static void KeepLarger(ReadOnlySpan<float> cell, float position, Span<float> best, Span<float> positions)
    {
        int w = Vector<float>.Count, i = 0;
        for (; i <= cell.Length - w; i += w)
        {
            var (value, current) = (new Vector<float>(cell[i..]), new Vector<float>(best[i..]));
            var larger = Vector.GreaterThan(value, current);
            Vector.ConditionalSelect(larger, value, current).CopyTo(best[i..]);
            if (!positions.IsEmpty)
                Vector.ConditionalSelect(larger, new Vector<float>(position), new Vector<float>(positions[i..])).CopyTo(positions[i..]);
        }
        for (; i < cell.Length; i++)
        {
            if (!(cell[i] > best[i])) continue;
            best[i] = cell[i];
            if (!positions.IsEmpty) positions[i] = position;
        }
    }

    static void AddImageBackward(ReadOnlySpan<float> grad, ReadOnlySpan<float> positions, Span<float> dx, ConvGeometry g)
    {
        int c = g.Channels;
        for (int oy = 0, at = 0; oy < g.OutHeight; oy++)
            for (int ox = 0; ox < g.OutWidth; ox++)
            {
                int window = oy * g.StrideHeight * g.InWidth + ox * g.StrideWidth;
                for (int ci = 0; ci < c; ci++, at++)
                {
                    int position = (int)positions[at];
                    int cell = window + position / g.KernelWidth * g.InWidth + position % g.KernelWidth;
                    dx[cell * c + ci] += grad[at];
                }
            }
    }
}
