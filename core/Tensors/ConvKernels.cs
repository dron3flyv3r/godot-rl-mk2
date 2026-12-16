using System;
using System.Numerics;

namespace GodotRL.Tensors;

/// <summary>
/// Convolution and max-pool loops over batch-first, channels-last data. Training unfolds windows (im2col) and
/// multiplies; inference convolves directly into its output with no scratch, summing each output in the same
/// (ky, kx, c) order with fused multiply-adds, so both give the same values. Everything runs on the calling thread
/// in a fixed order: deterministic.
/// </summary>
internal static class ConvKernels
{
    /// <summary>Window rows (or columns) of an output cell that fall inside the input: [k0, k1).</summary>
    static (int K0, int K1) Inside(int start, int kernel, int input) => (Math.Max(0, -start), Math.Min(kernel, input - start));

    /// <summary>
    /// Unfolds every window into a row of <paramref name="columns"/> <c>[B·OH·OW, kh·kw·C]</c>, ordered (ky, kx, c) like
    /// the weight's rows. Padding cells are left as they are: pass zeroed memory.
    /// </summary>
    public static void Im2Col(ReadOnlySpan<float> x, Span<float> columns, ConvGeometry g, int batch)
    {
        int c = g.Channels, k = g.PatchSize, kw = g.KernelWidth, row = 0;
        for (int b = 0; b < batch; b++)
            for (int oy = 0; oy < g.OutHeight; oy++)
            {
                int y0 = oy * g.StrideHeight - g.PadTop;
                var (ky0, ky1) = Inside(y0, g.KernelHeight, g.InHeight);
                for (int ox = 0; ox < g.OutWidth; ox++, row++)
                {
                    int x0 = ox * g.StrideWidth - g.PadLeft;
                    var (kx0, kx1) = Inside(x0, kw, g.InWidth);
                    if (kx1 <= kx0) continue;
                    int run = (kx1 - kx0) * c;
                    for (int ky = ky0; ky < ky1; ky++)
                        x.Slice(((b * g.InHeight + y0 + ky) * g.InWidth + x0 + kx0) * c, run)
                         .CopyTo(columns.Slice(row * k + (ky * kw + kx0) * c, run));
                }
            }
    }

    /// <summary>The adjoint of <see cref="Im2Col"/>: adds each row of <paramref name="columns"/> back into <paramref name="dx"/>.</summary>
    public static void Col2Im(ReadOnlySpan<float> columns, Span<float> dx, ConvGeometry g, int batch)
    {
        int c = g.Channels, k = g.PatchSize, kw = g.KernelWidth, row = 0;
        for (int b = 0; b < batch; b++)
            for (int oy = 0; oy < g.OutHeight; oy++)
            {
                int y0 = oy * g.StrideHeight - g.PadTop;
                var (ky0, ky1) = Inside(y0, g.KernelHeight, g.InHeight);
                for (int ox = 0; ox < g.OutWidth; ox++, row++)
                {
                    int x0 = ox * g.StrideWidth - g.PadLeft;
                    var (kx0, kx1) = Inside(x0, kw, g.InWidth);
                    if (kx1 <= kx0) continue;
                    int run = (kx1 - kx0) * c;
                    for (int ky = ky0; ky < ky1; ky++)
                    {
                        var into = dx.Slice(((b * g.InHeight + y0 + ky) * g.InWidth + x0 + kx0) * c, run);
                        Kernels.Binary<AddOp>(into, columns.Slice(row * k + (ky * kw + kx0) * c, run), into);
                    }
                }
            }
    }

    /// <summary>Adds <paramref name="row"/> to each of the <paramref name="rows"/> rows of <paramref name="o"/> (the bias).</summary>
    public static void AddToRows(Span<float> o, ReadOnlySpan<float> row, int rows)
    {
        for (int r = 0; r < rows; r++)
        {
            var into = o.Slice(r * row.Length, row.Length);
            Kernels.Binary<AddOp>(into, row, into);
        }
    }

    /// <summary>
    /// <c>y [B, OH, OW, F]</c> from <c>x [B, H, W, C]</c>, weight <c>[kh, kw, C, F]</c> and a bias (empty: none), with no
    /// scratch memory. Each output is an FMA chain over (ky, kx, c) from 0, then the bias: what im2col, the matrix
    /// product and the bias add compute (padding cells add only 0·w there).
    /// </summary>
    public static void Direct(ReadOnlySpan<float> x, ReadOnlySpan<float> weight, ReadOnlySpan<float> bias, Span<float> y,
                              ConvGeometry g, int batch)
    {
        int f = g.Filters, c = g.Channels, kw = g.KernelWidth, width = Vector<float>.Count;
        int vectorEnd = Vector.IsHardwareAccelerated ? f - f % width : 0;
        bool hasBias = !bias.IsEmpty;
        int at = 0;
        for (int b = 0; b < batch; b++)
            for (int oy = 0; oy < g.OutHeight; oy++)
            {
                int y0 = oy * g.StrideHeight - g.PadTop;
                var (ky0, ky1) = Inside(y0, g.KernelHeight, g.InHeight);
                for (int ox = 0; ox < g.OutWidth; ox++, at += f)
                {
                    int x0 = ox * g.StrideWidth - g.PadLeft;
                    var (kx0, kx1) = Inside(x0, kw, g.InWidth);
                    var output = y.Slice(at, f);
                    for (int j = 0; j < vectorEnd; j += width)
                    {
                        var sum = Vector<float>.Zero;
                        for (int ky = ky0; ky < ky1; ky++)
                            for (int kx = kx0; kx < kx1; kx++)
                            {
                                int xi = ((b * g.InHeight + y0 + ky) * g.InWidth + x0 + kx) * c;
                                int wi = (ky * kw + kx) * c * f + j;
                                for (int ci = 0; ci < c; ci++, wi += f)
                                    sum = Vector.FusedMultiplyAdd(new Vector<float>(x[xi + ci]), new Vector<float>(weight.Slice(wi)), sum);
                            }
                        if (hasBias) sum += new Vector<float>(bias.Slice(j));
                        sum.CopyTo(output.Slice(j));
                    }
                    for (int j = vectorEnd; j < f; j++)
                    {
                        float sum = 0f;
                        for (int ky = ky0; ky < ky1; ky++)
                            for (int kx = kx0; kx < kx1; kx++)
                            {
                                int xi = ((b * g.InHeight + y0 + ky) * g.InWidth + x0 + kx) * c;
                                int wi = (ky * kw + kx) * c * f + j;
                                for (int ci = 0; ci < c; ci++, wi += f) sum = MathF.FusedMultiplyAdd(x[xi + ci], weight[wi], sum);
                            }
                        output[j] = hasBias ? sum + bias[j] : sum;
                    }
                }
            }
    }

    /// <summary>
    /// Max pool, valid padding: <c>y [B, OH, OW, C]</c>. When <paramref name="positions"/> is not empty it receives each
    /// maximum's window position <c>ky · kw + kx</c> (as a float, so it can live in tensor storage). Ties go to the first
    /// position in (ky, kx) order.
    /// </summary>
    public static void MaxPool(ReadOnlySpan<float> x, Span<float> y, Span<float> positions, ConvGeometry g, int batch)
    {
        int c = g.Channels;
        bool keep = !positions.IsEmpty;
        int at = 0;
        for (int b = 0; b < batch; b++)
            for (int oy = 0; oy < g.OutHeight; oy++)
                for (int ox = 0; ox < g.OutWidth; ox++, at += c)
                {
                    int y0 = oy * g.StrideHeight, x0 = ox * g.StrideWidth;
                    var output = y.Slice(at, c);
                    x.Slice(((b * g.InHeight + y0) * g.InWidth + x0) * c, c).CopyTo(output);
                    if (keep) positions.Slice(at, c).Clear();
                    for (int ky = 0; ky < g.KernelHeight; ky++)
                        for (int kx = 0; kx < g.KernelWidth; kx++)
                        {
                            if (ky == 0 && kx == 0) continue;
                            var cell = x.Slice(((b * g.InHeight + y0 + ky) * g.InWidth + x0 + kx) * c, c);
                            float position = ky * g.KernelWidth + kx;
                            for (int ci = 0; ci < c; ci++)
                            {
                                if (!(cell[ci] > output[ci])) continue;
                                output[ci] = cell[ci];
                                if (keep) positions[at + ci] = position;
                            }
                        }
                }
    }

    /// <summary>Adds each output gradient to the input cell its maximum came from (windows may overlap).</summary>
    public static void MaxPoolBackward(ReadOnlySpan<float> grad, ReadOnlySpan<float> positions, Span<float> dx, ConvGeometry g, int batch)
    {
        int c = g.Channels, at = 0;
        for (int b = 0; b < batch; b++)
            for (int oy = 0; oy < g.OutHeight; oy++)
                for (int ox = 0; ox < g.OutWidth; ox++, at += c)
                    for (int ci = 0; ci < c; ci++)
                    {
                        int position = (int)positions[at + ci];
                        int ky = position / g.KernelWidth, kx = position % g.KernelWidth;
                        dx[((b * g.InHeight + oy * g.StrideHeight + ky) * g.InWidth + ox * g.StrideWidth + kx) * c + ci] += grad[at + ci];
                    }
    }
}
