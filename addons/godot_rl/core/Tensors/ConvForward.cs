using System;
using System.Runtime.InteropServices;
using GodotRL.Devices;

namespace GodotRL.Tensors;

/// <summary>
/// The convolution <c>x [B, H, W, C]</c> → <c>y [B, OH, OW, F]</c>, read straight from the image. Each output is one chain
/// of fused multiply-adds over the window's cells (ky, kx, c) from 0, then the bias; padding cells are skipped. Training
/// and inference both run <see cref="Image"/>, so they give the same bits.
/// </summary>
internal static class ConvForward
{
    /// <summary>Images one thread takes at a time.</summary>
    const int ImageBlock = 4;

    /// <summary>A whole batch, over threads by image. <paramref name="bias"/> null: none.</summary>
    public static void Batch(float[] x, float[] weight, float[]? bias, float[] y, ConvGeometry g, int batch)
    {
        using var panels = new RentedFloats(Panels.Size(g.PatchSize, g.Filters));
        using var added = new RentedFloats(Panels.Size(1, g.Filters));
        Panels.Pack(weight, g.PatchSize, g.Filters, panels.Array);
        Panels.PackAdded(bias, g.Filters, added.Array);
        CpuThreads.For(batch, ImageBlock, g.Work(batch), new Images(x, panels.Array, added.Array, y, g));
    }

    readonly struct Images(float[] x, float[] weight, float[] bias, float[] y, ConvGeometry g) : IRangeWork
    {
        public void Run(int start, int end)
        {
            for (int b = start; b < end; b++)
                Image(x.AsSpan(b * g.InputSize, g.InputSize), weight, bias, y.AsSpan(b * g.OutputSize, g.OutputSize), g);
        }
    }

    /// <summary>
    /// One image. <paramref name="weight"/> is packed by <see cref="Panels.Pack(ReadOnlySpan{float}, int, int, Span{float})"/>
    /// as <c>[kh·kw·C, F]</c>, <paramref name="bias"/> by <see cref="Panels.PackAdded"/>. No scratch memory.
    /// </summary>
    public static void Image(ReadOnlySpan<float> x, ReadOnlySpan<float> weight, ReadOnlySpan<float> bias, Span<float> y, ConvGeometry g)
    {
        int width = MicroKernel.Width, panelSize = g.PatchSize * width;
        var (insideFrom, insideTo) = WindowsInside(g);
        for (int oy = 0; oy < g.OutHeight; oy++)
        {
            var row = new WindowRow(x, y.Slice(oy * g.OutWidth * g.Filters, g.OutWidth * g.Filters), g, oy);
            for (int panel = 0, first = 0; first < g.Filters; panel++, first += width)
            {
                var filters = weight.Slice(panel * panelSize, panelSize);
                var added = PanelRow.Read(bias[first..]);
                for (int ox = 0; ox < insideFrom; ox++) row.OneWindow(ox, first, filters, added);
                InsideWindows(row, insideFrom, insideTo, first, filters, added);
                for (int ox = insideTo; ox < g.OutWidth; ox++) row.OneWindow(ox, first, filters, added);
            }
        }
    }

    /// <summary>Four at a time. The last four may overlap the ones before: they are written twice, with the same bits.</summary>
    static void InsideWindows(in WindowRow row, int from, int to, int firstFilter, ReadOnlySpan<float> filters, in PanelRow added)
    {
        if (to - from < MicroKernel.Rows)
        {
            for (int ox = from; ox < to; ox++) row.OneWindow(ox, firstFilter, filters, added);
            return;
        }
        for (int ox = from; ox < to; ox += MicroKernel.Rows)
            row.FourWindows(Math.Min(ox, to - MicroKernel.Rows), firstFilter, filters, added);
    }

    /// <summary>The windows of an output row that touch no padding to their left or right: [From, To).</summary>
    static (int From, int To) WindowsInside(ConvGeometry g)
    {
        int from = Math.Min(g.OutWidth, (g.PadLeft + g.StrideWidth - 1) / g.StrideWidth);
        int lastStart = g.InWidth - g.KernelWidth + g.PadLeft;
        int to = lastStart < 0 ? 0 : Math.Min(g.OutWidth, lastStart / g.StrideWidth + 1);
        return (from, Math.Max(from, to));
    }

    /// <summary>The windows of one output row; the kernel rows that fall in the padding above or below are left out.</summary>
    readonly ref struct WindowRow
    {
        readonly ReadOnlySpan<float> _x;
        readonly Span<float> _y;
        readonly ConvGeometry _g;
        readonly int _imageRow, _kernelRow, _kernelRows;

        public WindowRow(ReadOnlySpan<float> x, Span<float> y, ConvGeometry g, int oy)
        {
            int top = oy * g.StrideHeight - g.PadTop;
            var (from, to) = Inside(top, g.KernelHeight, g.InHeight);
            _x = x;
            _y = y;
            _g = g;
            _imageRow = top + from;
            _kernelRow = from;
            _kernelRows = to - from;
        }

        /// <summary>The windows <paramref name="ox"/> to ox + 3, none of them in the padding at the sides.</summary>
        public void FourWindows(int ox, int firstFilter, ReadOnlySpan<float> filters, in PanelRow added)
        {
            int f = _g.Filters, width = MicroKernel.Width;
            var walk = Walk(0, _g.KernelWidth, out int cell, out int panelRow, ox);
            ref float a = ref MemoryMarshal.GetReference(_x[cell..]);
            ref float b = ref MemoryMarshal.GetReference(filters[(panelRow * width)..]);
            if (firstFilter + width <= f)
            {
                var into = _y.Slice(ox * f + firstFilter, 3 * f + width);
                MicroKernel.FourRows(ref a, ref b, ref MemoryMarshal.GetReference(into), f, walk, accumulate: false, added);
                return;
            }
            Span<float> tile = stackalloc float[MicroKernel.Rows * width];
            MicroKernel.FourRows(ref a, ref b, ref MemoryMarshal.GetReference(tile), width, walk, accumulate: false, added);
            for (int e = 0; e < MicroKernel.Rows; e++)
                tile.Slice(e * width, f - firstFilter).CopyTo(_y[((ox + e) * f + firstFilter)..]);
        }

        /// <summary>One window, which may reach into the padding.</summary>
        public void OneWindow(int ox, int firstFilter, ReadOnlySpan<float> filters, in PanelRow added)
        {
            int width = MicroKernel.Width;
            var (from, to) = Inside(ox * _g.StrideWidth - _g.PadLeft, _g.KernelWidth, _g.InWidth);
            var walk = Walk(from, to, out int cell, out int panelRow, ox);
            Span<float> tile = stackalloc float[width];
            MicroKernel.OneRow(ref MemoryMarshal.GetReference(_x[cell..]), ref MemoryMarshal.GetReference(filters[(panelRow * width)..]),
                               ref MemoryMarshal.GetReference(tile), walk, accumulate: false, added);
            tile[..Math.Min(width, _g.Filters - firstFilter)].CopyTo(_y[(ox * _g.Filters + firstFilter)..]);
        }

        /// <summary>The walk over the kernel columns [from, to) of the window at <paramref name="ox"/>, and where it starts.</summary>
        MicroWalk Walk(int from, int to, out int cell, out int panelRow, int ox)
        {
            int c = _g.Channels, terms = (to - from) * c, left = ox * _g.StrideWidth - _g.PadLeft + from;
            cell = (_imageRow * _g.InWidth + left) * c;
            panelRow = (_kernelRow * _g.KernelWidth + from) * c;
            return new MicroWalk
            {
                RowStride = _g.StrideWidth * c,
                Step = 1,
                PanelStep = MicroKernel.Width,
                Terms = terms,
                Runs = _kernelRows,
                RunSkip = _g.InWidth * c - terms,
                PanelRunSkip = (_g.KernelWidth * c - terms) * MicroKernel.Width,
            };
        }

        /// <summary>The kernel positions of a window starting at <paramref name="start"/> that fall inside the input: [From, To).</summary>
        static (int From, int To) Inside(int start, int kernel, int input) => (Math.Max(0, -start), Math.Min(kernel, input - start));
    }
}
