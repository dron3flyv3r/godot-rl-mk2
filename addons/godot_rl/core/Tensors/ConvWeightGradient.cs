using System;
using System.Runtime.InteropServices;
using GodotRL.Devices;

namespace GodotRL.Tensors;

/// <summary>
/// The gradient of a convolution's weight <c>[kh, kw, C, F]</c> from the input and the output's gradient. Every block of
/// <see cref="ImageBlock"/> images is summed on its own and the sums are added in block order, so the bits depend on the
/// block size and never on the threads.
/// </summary>
internal static class ConvWeightGradient
{
    /// <summary>Images in one partial sum. Part of the result: another size rounds differently.</summary>
    const int ImageBlock = 8;

    /// <summary>Partial sums held at once when several threads work: bounds the memory of a huge batch.</summary>
    const int BlocksAtOnce = 64;

    /// <summary>Adds the batch's gradient to <paramref name="dw"/>.</summary>
    public static void AddBatch(float[] x, float[] grad, float[] dw, ConvGeometry g, int batch)
    {
        int size = g.PatchSize * g.Filters, blocks = (batch + ImageBlock - 1) / ImageBlock;
        int atOnce = CpuThreads.ThreadsFor(blocks, g.Work(batch)) < 2 ? 1 : Math.Min(blocks, BlocksAtOnce);
        using var sums = new RentedFloats(atOnce * size);
        for (int first = 0; first < batch; first += atOnce * ImageBlock)
        {
            int images = Math.Min(atOnce * ImageBlock, batch - first);
            CpuThreads.For(images, ImageBlock, g.Work(images), new PartialSums(x, grad, sums.Array, g, first));
            for (int start = 0, block = 0; start < images; start += ImageBlock, block++)
                Kernels.Binary<AddOp>(dw.AsSpan(0, size), sums.Array.AsSpan(block * size, size), dw.AsSpan(0, size));
        }
    }

    /// <summary>One partial sum per block of images, counted from <paramref name="first"/>.</summary>
    readonly struct PartialSums(float[] x, float[] grad, float[] sums, ConvGeometry g, int first) : IRangeWork
    {
        public void Run(int start, int end)
        {
            var padded = new PaddedGrid(g);
            using var grid = new RentedFloats(g.Pads ? padded.Size : 0);
            using var lastPanel = new RentedFloats(g.OutHeight * g.OutWidth * MicroKernel.Width);
            if (g.Pads) grid.Array.AsSpan(0, padded.Size).Clear();
            for (int i = start; i < end; i++)
            {
                var sum = sums.AsSpan(i / ImageBlock * g.PatchSize * g.Filters, g.PatchSize * g.Filters);
                if (i % ImageBlock == 0) sum.Clear();
                var image = x.AsSpan((first + i) * g.InputSize, g.InputSize);
                if (g.Pads) padded.Write(image, grid.Array);
                AddImage(g.Pads ? grid.Array : image, padded.Line, grad.AsSpan((first + i) * g.OutputSize, g.OutputSize), sum, g, lastPanel.Array);
            }
        }
    }

    /// <summary>
    /// Adds one image's gradient: for each weight row (ky, kx, c), the chain over all windows (oy, ox) of the cell it
    /// reads times the window's output gradient.
    /// </summary>
    static void AddImage(ReadOnlySpan<float> x, int line, ReadOnlySpan<float> grad, Span<float> dw, ConvGeometry g, Span<float> lastPanel)
    {
        int width = MicroKernel.Width, f = g.Filters, run = g.KernelWidth * g.Channels, whole = f - f % width;
        if (whole < f) Panels.CopyColumns(grad[whole..], f, g.OutHeight * g.OutWidth, f - whole, lastPanel);
        for (int ky = 0; ky < g.KernelHeight; ky++)
            for (int first = 0; first < run; first += MicroKernel.Rows)
            {
                int rows = Math.Min(MicroKernel.Rows, run - first);
                var cells = x[(ky * line + first)..];
                var into = dw.Slice((ky * run + first) * f, rows * f);
                for (int j = 0; j < whole; j += width) AddRows(cells, line, grad[j..], f, into[j..], rows, width, g);
                if (whole < f) AddRows(cells, line, lastPanel, width, into[whole..], rows, f - whole, g);
            }
    }

    /// <summary><paramref name="rows"/> (at most four) neighbouring weight rows and one panel of filters.</summary>
    static void AddRows(ReadOnlySpan<float> cells, int line, ReadOnlySpan<float> grad, int gradStride, Span<float> dw,
                        int rows, int filters, ConvGeometry g)
    {
        int width = MicroKernel.Width, step = g.StrideWidth * g.Channels;
        var walk = new MicroWalk
        {
            RowStride = 1,
            Step = step,
            PanelStep = gradStride,
            Terms = g.OutWidth,
            Runs = g.OutHeight,
            RunSkip = g.StrideHeight * line - g.OutWidth * step,
        };
        ref float a = ref MemoryMarshal.GetReference(cells);
        ref float b = ref MemoryMarshal.GetReference(grad);
        if (rows == MicroKernel.Rows && filters == width)
        {
            MicroKernel.FourRows(ref a, ref b, ref MemoryMarshal.GetReference(dw), g.Filters, walk, accumulate: true, PanelRow.Nothing);
            return;
        }
        Span<float> tile = stackalloc float[MicroKernel.Rows * width];
        tile.Clear();
        for (int e = 0; e < rows; e++) dw.Slice(e * g.Filters, filters).CopyTo(tile[(e * width)..]);
        if (rows == MicroKernel.Rows)
            MicroKernel.FourRows(ref a, ref b, ref MemoryMarshal.GetReference(tile), width, walk, accumulate: true, PanelRow.Nothing);
        else
            for (int e = 0; e < rows; e++)
                MicroKernel.OneRow(ref MemoryMarshal.GetReference(cells[e..]), ref b, ref tile[e * width], walk, accumulate: true, PanelRow.Nothing);
        for (int e = 0; e < rows; e++) tile.Slice(e * width, filters).CopyTo(dw[(e * g.Filters)..]);
    }
}
