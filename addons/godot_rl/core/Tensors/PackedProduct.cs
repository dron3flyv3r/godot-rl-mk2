using System;
using System.Runtime.InteropServices;
using GodotRL.Devices;

namespace GodotRL.Tensors;

/// <summary>
/// Rows of <c>C[M,N] = op(A) · B[K,N]</c> for products too large for the cache: B in panels, K in blocks of
/// <see cref="DepthBlock"/>, each block of A's rows packed beside them. The sums carry on through C from one block of K to
/// the next, so each value is the same chain of fused multiply-adds as <see cref="PlainProduct"/>'s.
/// </summary>
internal readonly struct PackedProduct(float[] a, float[] panels, float[] c, int m, int k, int n, bool transA) : IRangeWork
{
    /// <summary>Rows one thread takes at a time, and the rows of A packed together: a multiple of <see cref="MicroKernel.Rows"/>.</summary>
    const int RowBlock = 32;

    /// <summary>Terms of K per pass: one panel of B stays in the first-level cache.</summary>
    const int DepthBlock = 256;

    /// <summary>Below this many values B sits in the cache as it is, and packing only costs.</summary>
    const int LargeMatrix = 1 << 18;

    /// <summary>Packing B pays when it is large and enough rows read it.</summary>
    public static bool Pays(int m, int k, int n) => m >= RowBlock / 2 && n >= MicroKernel.Width && (long)k * n >= LargeMatrix;

    public static void Multiply(float[] a, float[] b, float[] c, int m, int k, int n, bool transA)
    {
        using var packed = new RentedFloats(Panels.Size(k, n));
        CpuThreads.For(Panels.Count(n), 1, (long)k * n, new Packing(b, k, n, packed.Array));
        CpuThreads.For(m, RowBlock, (long)m * k * n, new PackedProduct(a, packed.Array, c, m, k, n, transA));
    }

    readonly struct Packing(float[] b, int k, int n, float[] panels) : IRangeWork
    {
        public void Run(int start, int end) => Panels.Pack(b, k, n, panels, start, end);
    }

    public void Run(int start, int end)
    {
        using var strips = new RentedFloats(RowBlock * DepthBlock);
        for (int row = start; row < end; row += RowBlock)
            for (int depth = 0; depth < k; depth += DepthBlock)
                Block(row, Math.Min(RowBlock, end - row), depth, Math.Min(DepthBlock, k - depth), strips.Array);
    }

    void Block(int row, int rows, int depth, int terms, Span<float> strips)
    {
        const int e = MicroKernel.Rows;
        int width = MicroKernel.Width;
        for (int r = 0; r < rows; r += e) PackStrip(row + r, Math.Min(e, rows - r), depth, terms, strips.Slice(r * terms, e * terms));
        for (int j = 0, panel = 0; j < n; j += width, panel++)
        {
            var block = panels.AsSpan((panel * k + depth) * width, terms * width);
            for (int r = 0; r < rows; r += e)
                Tile(strips.Slice(r * terms, e * terms), block, terms, c.AsSpan((row + r) * n + j),
                     Math.Min(e, rows - r), Math.Min(width, n - j), carryOn: depth > 0);
        }
    }

    /// <summary>Four rows of op(A), interleaved; missing rows are 0.</summary>
    void PackStrip(int row, int rows, int depth, int terms, Span<float> strip)
    {
        const int e = MicroKernel.Rows;
        if (rows < e) strip.Clear();
        if (transA)
            for (int t = 0; t < terms; t++) a.AsSpan((depth + t) * m + row, rows).CopyTo(strip[(t * e)..]);
        else
            for (int r = 0; r < rows; r++)
            {
                var values = a.AsSpan((row + r) * k + depth, terms);
                for (int t = 0; t < values.Length; t++) strip[t * e + r] = values[t];
            }
    }

    void Tile(ReadOnlySpan<float> strip, ReadOnlySpan<float> panel, int terms, Span<float> into, int rows, int columns, bool carryOn)
    {
        int width = MicroKernel.Width;
        var walk = new MicroWalk { RowStride = 1, Step = MicroKernel.Rows, PanelStep = width, Terms = terms };
        ref float x = ref MemoryMarshal.GetReference(strip);
        ref float b = ref MemoryMarshal.GetReference(panel);
        if (rows == MicroKernel.Rows && columns == width)
        {
            MicroKernel.FourRows(ref x, ref b, ref MemoryMarshal.GetReference(into), n, walk, carryOn, PanelRow.Nothing);
            return;
        }
        Span<float> tile = stackalloc float[MicroKernel.Rows * width];
        if (carryOn)
            for (int r = 0; r < rows; r++) into.Slice(r * n, columns).CopyTo(tile[(r * width)..]);
        MicroKernel.FourRows(ref x, ref b, ref MemoryMarshal.GetReference(tile), width, walk, carryOn, PanelRow.Nothing);
        for (int r = 0; r < rows; r++) tile.Slice(r * width, columns).CopyTo(into[(r * n)..]);
    }
}
