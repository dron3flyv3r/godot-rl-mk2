using System;
using System.Runtime.InteropServices;
using GodotRL.Devices;

namespace GodotRL.Tensors;

/// <summary>
/// The gradient of a convolution's input <c>[B, H, W, C]</c> from the output's gradient: every window's cells get the sum
/// over the filters, and overlapping windows add up. Images are independent, so threads change no bit.
/// </summary>
internal static class ConvInputGradient
{
    /// <summary>Images one thread takes at a time.</summary>
    const int ImageBlock = 4;

    /// <summary>Adds the gradient to <paramref name="dx"/>, which must be zero where the convolution pads.</summary>
    public static void AddBatch(float[] grad, float[] weight, float[] dx, ConvGeometry g, int batch)
    {
        int rowSize = g.KernelWidth * g.Channels * g.Filters, panelSize = KernelRowPanels(g);
        using var panels = new RentedFloats(g.KernelHeight * panelSize);
        for (int ky = 0; ky < g.KernelHeight; ky++)
            Panels.PackTransposed(weight.AsSpan(ky * rowSize, rowSize), g.KernelWidth * g.Channels, g.Filters,
                                  panels.Array.AsSpan(ky * panelSize, panelSize));
        CpuThreads.For(batch, ImageBlock, g.Work(batch), new Images(grad, panels.Array, dx, g));
    }

    /// <summary>Values of one kernel row's weights, packed as <c>[F, kw·C]</c>.</summary>
    static int KernelRowPanels(ConvGeometry g) => Panels.Size(g.Filters, g.KernelWidth * g.Channels);

    readonly struct Images(float[] grad, float[] weight, float[] dx, ConvGeometry g) : IRangeWork
    {
        public void Run(int start, int end)
        {
            var padded = new PaddedGrid(g);
            using var rented = new RentedFloats(g.Pads ? padded.Size : 0);
            for (int b = start; b < end; b++)
            {
                var image = dx.AsSpan(b * g.InputSize, g.InputSize);
                var grid = g.Pads ? rented.Array.AsSpan(0, padded.Size) : image;
                if (g.Pads) grid.Clear();
                AddImage(grad.AsSpan(b * g.OutputSize, g.OutputSize), weight, grid, padded.Line, g);
                if (g.Pads) padded.Read(grid, image);
            }
        }
    }

    static void AddImage(ReadOnlySpan<float> grad, ReadOnlySpan<float> weight, Span<float> grid, int line, ConvGeometry g)
    {
        int width = MicroKernel.Width, f = g.Filters, run = g.KernelWidth * g.Channels, rowPanels = KernelRowPanels(g);
        for (int oy = 0; oy < g.OutHeight; oy++)
        {
            var windows = grad.Slice(oy * g.OutWidth * f, g.OutWidth * f);
            for (int ky = 0; ky < g.KernelHeight; ky++)
            {
                var cells = grid.Slice((oy * g.StrideHeight + ky) * line, line);
                for (int panel = 0, first = 0; first < run; panel++, first += width)
                    AddWindows(windows, weight.Slice(ky * rowPanels + panel * f * width, f * width),
                               cells[first..], Math.Min(width, run - first), g);
            }
        }
    }

    /// <summary>One output row's windows into <paramref name="count"/> neighbouring values of each window's kernel row.</summary>
    static void AddWindows(ReadOnlySpan<float> windows, ReadOnlySpan<float> weight, Span<float> cells, int count, ConvGeometry g)
    {
        int width = MicroKernel.Width, f = g.Filters, step = g.StrideWidth * g.Channels;
        var walk = new MicroWalk { RowStride = f, Step = 1, PanelStep = width, Terms = f };
        ref float b = ref MemoryMarshal.GetReference(weight);
        Span<float> tile = stackalloc float[MicroKernel.Rows * width];
        ref float sums = ref MemoryMarshal.GetReference(tile);
        for (int ox = 0; ox < g.OutWidth; ox += MicroKernel.Rows)
        {
            int rows = Math.Min(MicroKernel.Rows, g.OutWidth - ox), from = ox;
            if (g.OutWidth >= MicroKernel.Rows)
            {
                // The last four may overlap windows already added: compute them again, add only the new ones.
                from = Math.Min(ox, g.OutWidth - MicroKernel.Rows);
                MicroKernel.FourRows(ref MemoryMarshal.GetReference(windows[(from * f)..]), ref b, ref sums, width, walk,
                                     accumulate: false, PanelRow.Nothing);
            }
            else
                for (int e = 0; e < rows; e++)
                    MicroKernel.OneRow(ref MemoryMarshal.GetReference(windows[((ox + e) * f)..]), ref b, ref tile[e * width], walk,
                                       accumulate: false, PanelRow.Nothing);
            for (int e = ox - from; e < ox - from + rows; e++)
            {
                var into = cells.Slice((from + e) * step, count);
                Kernels.Binary<AddOp>(into, tile.Slice(e * width, count), into);
            }
        }
    }
}
