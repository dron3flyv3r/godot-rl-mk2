using System;

namespace GodotRL.Tensors;

/// <summary>
/// The per-sample geometry of a 2-D convolution or max pool over a channels-last grid <c>[H, W, C]</c>; a 1-D
/// convolution is the same with <c>H = 1</c> and a one-row kernel. Made once by a layer (its input shape is known
/// when it is built) and handed to every call as the op's arguments (<see cref="OpArgs.Of{T}"/>), so recording a
/// convolution allocates nothing. For a pool, <see cref="Filters"/> equals <see cref="Channels"/> and padding is valid.
/// </summary>
public sealed class ConvGeometry
{
    Windows _windows = new(-1, []);

    /// <summary>One cached batch size's window rows, swapped whole so a reader never sees half of a change.</summary>
    sealed record Windows(int Batch, int[] Rows);

    ConvGeometry(int inHeight, int inWidth, int channels, int kernelHeight, int kernelWidth, int strideHeight, int strideWidth,
                 int filters, ConvPadding padding)
    {
        InHeight = inHeight;
        InWidth = inWidth;
        Channels = channels;
        KernelHeight = kernelHeight;
        KernelWidth = kernelWidth;
        StrideHeight = strideHeight;
        StrideWidth = strideWidth;
        Filters = filters;
        OutHeight = OutputLength(inHeight, kernelHeight, strideHeight, padding);
        OutWidth = OutputLength(inWidth, kernelWidth, strideWidth, padding);
        PadTop = PadBefore(inHeight, kernelHeight, strideHeight, OutHeight, padding);
        PadLeft = PadBefore(inWidth, kernelWidth, strideWidth, OutWidth, padding);
        Pads = PadTop > 0 || PadLeft > 0
               || (OutHeight - 1) * strideHeight + kernelHeight - PadTop > inHeight
               || (OutWidth - 1) * strideWidth + kernelWidth - PadLeft > inWidth;
    }

    public int InHeight { get; }
    public int InWidth { get; }
    public int Channels { get; }
    public int KernelHeight { get; }
    public int KernelWidth { get; }
    public int StrideHeight { get; }
    public int StrideWidth { get; }
    public int Filters { get; }
    public int OutHeight { get; }
    public int OutWidth { get; }
    /// <summary>Zero rows above the input (same padding).</summary>
    public int PadTop { get; }
    /// <summary>Zero columns left of the input (same padding).</summary>
    public int PadLeft { get; }

    /// <summary>Some window reaches into the zero padding.</summary>
    public bool Pads { get; }

    /// <summary>Values in one kernel window, <c>kh · kw · C</c>: the rows of the weight seen as a matrix.</summary>
    public int PatchSize => KernelHeight * KernelWidth * Channels;
    public int InputSize => InHeight * InWidth * Channels;
    public int OutputSize => OutHeight * OutWidth * Filters;

    /// <summary>Multiply-adds of one pass over <paramref name="batch"/> images (forward, or either gradient).</summary>
    internal long Work(int batch) => (long)batch * OutputSize * PatchSize;

    /// <summary>
    /// A convolution of an <c>[inHeight, inWidth, channels]</c> grid. Throws <see cref="ArgumentException"/> when a
    /// size is not positive or the kernel does not fit the input with valid padding.
    /// </summary>
    public static ConvGeometry Conv(int inHeight, int inWidth, int channels, int kernelHeight, int kernelWidth,
                                    int strideHeight, int strideWidth, int filters, ConvPadding padding)
    {
        RequireGrid(inHeight, inWidth, channels);
        if (kernelHeight < 1 || kernelWidth < 1) throw new ArgumentException($"The kernel {kernelHeight}×{kernelWidth} must be at least 1×1.");
        if (strideHeight < 1 || strideWidth < 1) throw new ArgumentException($"The stride {strideHeight}×{strideWidth} must be at least 1.");
        if (filters < 1) throw new ArgumentException($"A convolution needs at least one filter; got {filters}.");
        if (padding == ConvPadding.Valid && (kernelHeight > inHeight || kernelWidth > inWidth))
            throw new ArgumentException($"The kernel {kernelHeight}×{kernelWidth} is larger than the input {inHeight}×{inWidth} " +
                                        "with valid padding: use same padding or a smaller kernel.");
        return new ConvGeometry(inHeight, inWidth, channels, kernelHeight, kernelWidth, strideHeight, strideWidth, filters, padding);
    }

    /// <summary>A max pool (valid padding) of a <c>[inHeight, inWidth, channels]</c> grid.</summary>
    public static ConvGeometry Pool(int inHeight, int inWidth, int channels, int poolHeight, int poolWidth, int strideHeight, int strideWidth)
    {
        RequireGrid(inHeight, inWidth, channels);
        if (poolHeight < 1 || poolWidth < 1) throw new ArgumentException($"The pool {poolHeight}×{poolWidth} must be at least 1×1.");
        if (strideHeight < 1 || strideWidth < 1) throw new ArgumentException($"The stride {strideHeight}×{strideWidth} must be at least 1.");
        if (poolHeight > inHeight || poolWidth > inWidth)
            throw new ArgumentException($"The pool {poolHeight}×{poolWidth} is larger than the input {inHeight}×{inWidth}.");
        return new ConvGeometry(inHeight, inWidth, channels, poolHeight, poolWidth, strideHeight, strideWidth, channels, ConvPadding.Valid);
    }

    static void RequireGrid(int height, int width, int channels)
    {
        if (height < 1 || width < 1 || channels < 1)
            throw new ArgumentException($"The input {height}×{width}×{channels} needs a positive height, width and channel count.");
    }

    static int OutputLength(int input, int kernel, int stride, ConvPadding padding) =>
        padding == ConvPadding.Same ? (input + stride - 1) / stride : (input - kernel) / stride + 1;

    static int PadBefore(int input, int kernel, int stride, int output, ConvPadding padding) =>
        padding == ConvPadding.Same ? Math.Max((output - 1) * stride + kernel - input, 0) / 2 : 0;

    /// <summary>
    /// For each output cell and window position (ky, kx), in that order, the input cell it reads: <c>(b·H + y)·W + x</c>,
    /// or <c>batch·H·W</c> (one past the last cell, a zero row) in the padding. The composite convolution and pool take
    /// these rows of the input seen as <c>[cells, C]</c>. Cached for the last batch size; a new batch size makes a new
    /// array, so a recorded op keeps the one it used.
    /// </summary>
    internal int[] WindowRows(int batch)
    {
        var cached = _windows;
        if (cached.Batch == batch) return cached.Rows;
        int window = KernelHeight * KernelWidth, padding = batch * InHeight * InWidth;
        var rows = new int[batch * OutHeight * OutWidth * window];
        int at = 0;
        for (int b = 0; b < batch; b++)
            for (int oy = 0; oy < OutHeight; oy++)
                for (int ox = 0; ox < OutWidth; ox++)
                    for (int ky = 0; ky < KernelHeight; ky++)
                        for (int kx = 0; kx < KernelWidth; kx++)
                        {
                            int y = oy * StrideHeight - PadTop + ky, x = ox * StrideWidth - PadLeft + kx;
                            rows[at++] = y < 0 || y >= InHeight || x < 0 || x >= InWidth ? padding : (b * InHeight + y) * InWidth + x;
                        }
        _windows = new Windows(batch, rows);
        return rows;
    }
}
