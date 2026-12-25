using System.Numerics;
using System.Runtime.CompilerServices;

namespace GodotRL.Tensors;

/// <summary>
/// The multiply-add loop that dense products and convolutions share. For each output row <c>e</c> and the
/// <see cref="Width"/> values <c>j</c> of a panel: <c>c[e, j] = c₀ + Σ a[e, t] · b[t, j]</c>, one chain of fused
/// multiply-adds over the terms <c>t</c> in the order <see cref="MicroWalk"/> gives, whatever the row count. So every
/// path that walks the same terms gives the same bits.
/// </summary>
internal static class MicroKernel
{
    /// <summary>Output rows of one <see cref="FourRows"/> call.</summary>
    public const int Rows = 4;

    /// <summary>Values in one panel row: two vectors.</summary>
    public static int Width => 2 * Vector<float>.Count;

    /// <summary>
    /// Four rows at once, kept in registers for all terms. <paramref name="c"/> holds <see cref="Width"/> values per row,
    /// <paramref name="cStride"/> apart. The chain starts from what is in <paramref name="c"/> when
    /// <paramref name="accumulate"/>, else from 0; <paramref name="last"/> is added after the chain (a bias; -0 adds nothing).
    /// </summary>
    public static void FourRows(ref float a, ref float b, ref float c, int cStride, in MicroWalk walk, bool accumulate,
                                in PanelRow last)
    {
        nuint w = (nuint)Vector<float>.Count;
        nuint c1 = (nuint)cStride, c2 = 2 * c1, c3 = 3 * c1;
        nint a1 = walk.RowStride, a2 = 2 * a1, a3 = 3 * a1;
        nint aStep = walk.Step, bStep = walk.PanelStep, aSkip = walk.RunSkip, bSkip = walk.PanelRunSkip;
        Vector<float> s00 = default, s01 = default, s10 = default, s11 = default,
                      s20 = default, s21 = default, s30 = default, s31 = default;
        if (accumulate)
        {
            s00 = Vector.LoadUnsafe(ref c); s01 = Vector.LoadUnsafe(ref c, w);
            s10 = Vector.LoadUnsafe(ref c, c1); s11 = Vector.LoadUnsafe(ref c, c1 + w);
            s20 = Vector.LoadUnsafe(ref c, c2); s21 = Vector.LoadUnsafe(ref c, c2 + w);
            s30 = Vector.LoadUnsafe(ref c, c3); s31 = Vector.LoadUnsafe(ref c, c3 + w);
        }
        for (int run = walk.Runs; run > 0; run--)
        {
            for (int t = walk.Terms; t > 0; t--)
            {
                var b0 = Vector.LoadUnsafe(ref b);
                var b1 = Vector.LoadUnsafe(ref b, w);
                var x = new Vector<float>(a);
                s00 = Vector.FusedMultiplyAdd(x, b0, s00); s01 = Vector.FusedMultiplyAdd(x, b1, s01);
                x = new Vector<float>(Unsafe.Add(ref a, a1));
                s10 = Vector.FusedMultiplyAdd(x, b0, s10); s11 = Vector.FusedMultiplyAdd(x, b1, s11);
                x = new Vector<float>(Unsafe.Add(ref a, a2));
                s20 = Vector.FusedMultiplyAdd(x, b0, s20); s21 = Vector.FusedMultiplyAdd(x, b1, s21);
                x = new Vector<float>(Unsafe.Add(ref a, a3));
                s30 = Vector.FusedMultiplyAdd(x, b0, s30); s31 = Vector.FusedMultiplyAdd(x, b1, s31);
                a = ref Unsafe.Add(ref a, aStep);
                b = ref Unsafe.Add(ref b, bStep);
            }
            a = ref Unsafe.Add(ref a, aSkip);
            b = ref Unsafe.Add(ref b, bSkip);
        }
        var (e0, e1) = (last.First, last.Second);
        (s00 + e0).StoreUnsafe(ref c); (s01 + e1).StoreUnsafe(ref c, w);
        (s10 + e0).StoreUnsafe(ref c, c1); (s11 + e1).StoreUnsafe(ref c, c1 + w);
        (s20 + e0).StoreUnsafe(ref c, c2); (s21 + e1).StoreUnsafe(ref c, c2 + w);
        (s30 + e0).StoreUnsafe(ref c, c3); (s31 + e1).StoreUnsafe(ref c, c3 + w);
    }

    /// <summary>One row of <see cref="FourRows"/>, with the same bits.</summary>
    public static void OneRow(ref float a, ref float b, ref float c, in MicroWalk walk, bool accumulate, in PanelRow last)
    {
        nuint w = (nuint)Vector<float>.Count;
        nint aStep = walk.Step, bStep = walk.PanelStep, aSkip = walk.RunSkip, bSkip = walk.PanelRunSkip;
        Vector<float> s0 = default, s1 = default;
        if (accumulate)
        {
            s0 = Vector.LoadUnsafe(ref c);
            s1 = Vector.LoadUnsafe(ref c, w);
        }
        for (int run = walk.Runs; run > 0; run--)
        {
            for (int t = walk.Terms; t > 0; t--)
            {
                var x = new Vector<float>(a);
                s0 = Vector.FusedMultiplyAdd(x, Vector.LoadUnsafe(ref b), s0);
                s1 = Vector.FusedMultiplyAdd(x, Vector.LoadUnsafe(ref b, w), s1);
                a = ref Unsafe.Add(ref a, aStep);
                b = ref Unsafe.Add(ref b, bStep);
            }
            a = ref Unsafe.Add(ref a, aSkip);
            b = ref Unsafe.Add(ref b, bSkip);
        }
        (s0 + last.First).StoreUnsafe(ref c);
        (s1 + last.Second).StoreUnsafe(ref c, w);
    }
}
