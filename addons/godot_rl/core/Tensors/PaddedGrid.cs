using System;

namespace GodotRL.Tensors;

/// <summary>
/// The size of one image with its zero padding written out, so that every window lies inside it. The gradients of a
/// padded convolution run on such a copy; without padding the image itself has this size.
/// </summary>
internal readonly struct PaddedGrid
{
    readonly ConvGeometry _g;

    public PaddedGrid(ConvGeometry g)
    {
        _g = g;
        Height = g.Pads ? Math.Max(g.PadTop + g.InHeight, (g.OutHeight - 1) * g.StrideHeight + g.KernelHeight) : g.InHeight;
        Width = g.Pads ? Math.Max(g.PadLeft + g.InWidth, (g.OutWidth - 1) * g.StrideWidth + g.KernelWidth) : g.InWidth;
    }

    public int Height { get; }
    public int Width { get; }
    /// <summary>Values in one row of cells.</summary>
    public int Line => Width * _g.Channels;
    public int Size => Height * Line;

    /// <summary>Writes the image into the middle of the grid; the border stays as it is.</summary>
    public void Write(ReadOnlySpan<float> image, Span<float> grid)
    {
        for (int y = 0; y < _g.InHeight; y++) image.Slice(y * ImageLine, ImageLine).CopyTo(grid[Start(y)..]);
    }

    /// <summary>Reads the image back out of the middle of the grid.</summary>
    public void Read(ReadOnlySpan<float> grid, Span<float> image)
    {
        for (int y = 0; y < _g.InHeight; y++) grid.Slice(Start(y), ImageLine).CopyTo(image[(y * ImageLine)..]);
    }

    int ImageLine => _g.InWidth * _g.Channels;
    int Start(int y) => (y + _g.PadTop) * Line + _g.PadLeft * _g.Channels;
}
