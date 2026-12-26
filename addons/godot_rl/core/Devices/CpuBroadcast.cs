using System;
using GodotRL.Tensors;

namespace GodotRL.Devices;

/// <summary>A binary kernel over broadcast operands: the common layouts in whole-span calls, the rest element by element.</summary>
internal static class BroadcastBinary
{
    const int TileFloats = 256;

    public static void Run(CpuBinary kernel, float[] a, ReadOnlySpan<int> aShape, float[] b, ReadOnlySpan<int> bShape,
                           float[] o, ReadOnlySpan<int> outShape)
    {
        if (o.Length == 0) return;
        if (aShape.SequenceEqual(bShape))
        {
            ElementWork.Binary(kernel, a, b, o);
            return;
        }
        bool aIsOut = aShape.SequenceEqual(outShape), bIsOut = bShape.SequenceEqual(outShape);
        Span<float> tile = stackalloc float[TileFloats];
        if (aIsOut && ShapeUtil.IsSuffix(bShape, outShape))
        {
            var repeated = Repeat(b, tile, out int step);
            for (int s = 0; s < o.Length; s += step)
            {
                int n = Math.Min(step, o.Length - s);
                kernel(a.AsSpan(s, n), repeated[..n], o.AsSpan(s, n));
            }
            return;
        }
        if (bIsOut && ShapeUtil.IsSuffix(aShape, outShape))
        {
            var repeated = Repeat(a, tile, out int step);
            for (int s = 0; s < o.Length; s += step)
            {
                int n = Math.Min(step, o.Length - s);
                kernel(repeated[..n], b.AsSpan(s, n), o.AsSpan(s, n));
            }
            return;
        }
        int cols = outShape.Length == 0 ? 1 : outShape[^1];
        if (cols <= TileFloats && aIsOut && ShapeUtil.IsRowScalar(bShape, outShape))
        {
            var row = tile[..cols];
            for (int r = 0; r < b.Length; r++)
            {
                row.Fill(b[r]);
                kernel(a.AsSpan(r * cols, cols), row, o.AsSpan(r * cols, cols));
            }
            return;
        }
        if (cols <= TileFloats && bIsOut && ShapeUtil.IsRowScalar(aShape, outShape))
        {
            var row = tile[..cols];
            for (int r = 0; r < a.Length; r++)
            {
                row.Fill(a[r]);
                kernel(row, b.AsSpan(r * cols, cols), o.AsSpan(r * cols, cols));
            }
            return;
        }
        ElementByElement(kernel, a, aShape, b, bShape, o, outShape);
    }

    /// <summary>
    /// The repeating operand laid out end to end as often as fits the tile (a whole number of copies), or itself when
    /// one copy does not fit.
    /// </summary>
    static ReadOnlySpan<float> Repeat(float[] values, Span<float> tile, out int step)
    {
        int n = values.Length;
        if (n > tile.Length / 2)
        {
            step = n;
            return values;
        }
        int copies = tile.Length / n;
        for (int c = 0; c < copies; c++) values.CopyTo(tile[(c * n)..]);
        step = copies * n;
        return tile[..step];
    }

    static void ElementByElement(CpuBinary kernel, float[] a, ReadOnlySpan<int> aShape, float[] b, ReadOnlySpan<int> bShape,
                                 float[] o, ReadOnlySpan<int> outShape)
    {
        Span<float> left = stackalloc float[1], right = stackalloc float[1], result = stackalloc float[1];
        var aWalk = new BroadcastWalk(aShape, outShape);
        var bWalk = new BroadcastWalk(bShape, outShape);
        for (int i = 0; i < o.Length; i++)
        {
            left[0] = a[aWalk.Offset];
            right[0] = b[bWalk.Offset];
            kernel(left, right, result);
            o[i] = result[0];
            aWalk.Next();
            bWalk.Next();
        }
    }
}

/// <summary>
/// Walks the offsets of a tensor of shape <c>source</c> while iterating a broadcast shape in row-major order
/// (broadcast axes have stride 0). An odometer over at most 8 axes, on the stack.
/// </summary>
internal ref struct BroadcastWalk
{
    const int MaxRank = 8;
    readonly ReadOnlySpan<int> _shape;
    Strides _strides;
    Strides _index;

    public BroadcastWalk(ReadOnlySpan<int> source, ReadOnlySpan<int> shape)
    {
        if (shape.Length > MaxRank) throw new NotSupportedException($"Broadcasting supports at most {MaxRank} axes.");
        _shape = shape;
        int stride = 1;
        for (int i = shape.Length - 1; i >= 0; i--)
        {
            int si = i - (shape.Length - source.Length);
            int d = si >= 0 ? source[si] : 1;
            _strides[i] = d == 1 ? 0 : stride;
            stride *= d;
        }
        Offset = 0;
    }

    public int Offset { get; private set; }

    public void Next()
    {
        for (int d = _shape.Length - 1; d >= 0; d--)
        {
            _index[d]++;
            Offset += _strides[d];
            if (_index[d] < _shape[d]) return;
            Offset -= _strides[d] * _shape[d];
            _index[d] = 0;
        }
    }

    [System.Runtime.CompilerServices.InlineArray(MaxRank)]
    struct Strides
    {
        int _element;
    }
}
