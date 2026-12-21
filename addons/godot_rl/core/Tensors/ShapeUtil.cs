using System;
using System.Text;

namespace GodotRL.Tensors;

/// <summary>Shape arithmetic shared by tensor operations. Shapes are never changed after creation.</summary>
internal static class ShapeUtil
{
    public static int Size(ReadOnlySpan<int> shape)
    {
        int size = 1;
        foreach (int d in shape)
        {
            if (d < 0) throw new ArgumentException($"Negative dimension in shape {Format(shape)}.");
            size = checked(size * d);
        }
        return size;
    }

    public static int NormalizeAxis(int axis, int rank)
    {
        int a = axis < 0 ? axis + rank : axis;
        if (a < 0 || a >= rank) throw new ArgumentOutOfRangeException(nameof(axis), $"Axis {axis} is out of range for a rank-{rank} tensor.");
        return a;
    }

    public static string Format(ReadOnlySpan<int> shape)
    {
        var sb = new StringBuilder("[");
        for (int i = 0; i < shape.Length; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append(shape[i]);
        }
        return sb.Append(']').ToString();
    }

    /// <summary>NumPy broadcasting: shapes are right-aligned; each pair of dims must match or one must be 1.</summary>
    public static int[] Broadcast(ReadOnlySpan<int> a, ReadOnlySpan<int> b)
    {
        var result = new int[Math.Max(a.Length, b.Length)];
        Broadcast(a, b, result);
        return result;
    }

    /// <summary><see cref="Broadcast(ReadOnlySpan{int}, ReadOnlySpan{int})"/> into <paramref name="result"/> (max rank long).</summary>
    public static void Broadcast(ReadOnlySpan<int> a, ReadOnlySpan<int> b, Span<int> result)
    {
        int rank = result.Length;
        for (int i = 0; i < rank; i++)
        {
            int da = i < rank - a.Length ? 1 : a[i - (rank - a.Length)];
            int db = i < rank - b.Length ? 1 : b[i - (rank - b.Length)];
            if (da != db && da != 1 && db != 1)
                throw new ArgumentException($"Shapes {Format(a)} and {Format(b)} cannot be broadcast together.");
            result[i] = da == 1 ? db : da;
        }
    }

    /// <summary>True when <paramref name="small"/>, without leading 1s, equals the trailing dims of <paramref name="big"/>.</summary>
    public static bool IsSuffix(ReadOnlySpan<int> small, ReadOnlySpan<int> big)
    {
        int start = 0;
        while (start < small.Length && small[start] == 1) start++;
        int len = small.Length - start;
        if (len > big.Length) return false;
        for (int i = 0; i < len; i++)
            if (small[start + i] != big[big.Length - len + i]) return false;
        return true;
    }

    /// <summary>True when <paramref name="small"/> equals <paramref name="big"/> except that its last dim is 1.</summary>
    public static bool IsRowScalar(ReadOnlySpan<int> small, ReadOnlySpan<int> big)
    {
        if (big.Length == 0 || small.Length != big.Length || small[^1] != 1) return false;
        for (int i = 0; i < big.Length - 1; i++)
            if (small[i] != big[i]) return false;
        return true;
    }

    /// <summary>Splits a shape around <paramref name="axis"/> into (outer, axis length, inner) element counts.</summary>
    public static (int Outer, int N, int Inner) Split(ReadOnlySpan<int> shape, int axis)
    {
        int outer = 1, inner = 1;
        for (int i = 0; i < axis; i++) outer *= shape[i];
        for (int i = axis + 1; i < shape.Length; i++) inner *= shape[i];
        return (outer, shape[axis], inner);
    }

    /// <summary>The shape after reducing <paramref name="axis"/>, written to <paramref name="into"/>; returns its rank.</summary>
    public static int ReduceShape(ReadOnlySpan<int> shape, int axis, bool keepDim, Span<int> into)
    {
        if (keepDim)
        {
            shape.CopyTo(into);
            into[axis] = 1;
            return shape.Length;
        }
        for (int i = 0, j = 0; i < shape.Length; i++)
            if (i != axis) into[j++] = shape[i];
        return shape.Length - 1;
    }
}
