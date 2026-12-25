using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using GodotRL.Devices;

namespace GodotRL.Tensors;

/// <summary>
/// Rows of <c>C[M,N] = A[M,K] · B[N,K]ᵀ</c>: dot products of rows, 4 × 2 of them at a time. Every value is summed alone,
/// so the order in which they are visited changes no bit.
/// </summary>
internal readonly struct TransposedProduct(float[] a, float[] b, float[] c, int k, int n) : IRangeWork
{
    /// <summary>Values of B kept in the cache while the rows of A pass over them.</summary>
    const int CachedValues = 1 << 15;

    public void Run(int r0, int r1)
    {
        int block = Math.Max(2, CachedValues / Math.Max(1, k) & ~1);
        for (int j = 0; j < n; j += block) Rows(r0, r1, j, Math.Min(n, j + block));
    }

    /// <summary>Output rows [r0, r1), columns [j0, j1).</summary>
    void Rows(int r0, int r1, int j0, int j1)
    {
        int w = Vector<float>.Count;
        int kv = Vector.IsHardwareAccelerated ? k - k % w : 0;   // vectorized part of each dot product
        ref float aRef = ref MemoryMarshal.GetArrayDataReference(a);
        ref float bRef = ref MemoryMarshal.GetArrayDataReference(b);
        int i = r0;
        for (; i + 4 <= r1; i += 4)
        {
            int a0 = i * k, a1 = a0 + k, a2 = a1 + k, a3 = a2 + k;
            int j = j0;
            for (; j + 2 <= j1; j += 2)
            {
                int b0 = j * k, b1 = b0 + k;
                Vector<float> s00 = default, s01 = default, s10 = default, s11 = default,
                              s20 = default, s21 = default, s30 = default, s31 = default;
                for (int p = 0; p < kv; p += w)
                {
                    var y0 = Vector.LoadUnsafe(ref bRef, (nuint)(b0 + p));
                    var y1 = Vector.LoadUnsafe(ref bRef, (nuint)(b1 + p));
                    var x = Vector.LoadUnsafe(ref aRef, (nuint)(a0 + p));
                    s00 = Vector.FusedMultiplyAdd(x, y0, s00); s01 = Vector.FusedMultiplyAdd(x, y1, s01);
                    x = Vector.LoadUnsafe(ref aRef, (nuint)(a1 + p));
                    s10 = Vector.FusedMultiplyAdd(x, y0, s10); s11 = Vector.FusedMultiplyAdd(x, y1, s11);
                    x = Vector.LoadUnsafe(ref aRef, (nuint)(a2 + p));
                    s20 = Vector.FusedMultiplyAdd(x, y0, s20); s21 = Vector.FusedMultiplyAdd(x, y1, s21);
                    x = Vector.LoadUnsafe(ref aRef, (nuint)(a3 + p));
                    s30 = Vector.FusedMultiplyAdd(x, y0, s30); s31 = Vector.FusedMultiplyAdd(x, y1, s31);
                }
                c[i * n + j] = DotTail(a, b, a0, b0, kv, k, Vector.Sum(s00));
                c[i * n + j + 1] = DotTail(a, b, a0, b1, kv, k, Vector.Sum(s01));
                c[(i + 1) * n + j] = DotTail(a, b, a1, b0, kv, k, Vector.Sum(s10));
                c[(i + 1) * n + j + 1] = DotTail(a, b, a1, b1, kv, k, Vector.Sum(s11));
                c[(i + 2) * n + j] = DotTail(a, b, a2, b0, kv, k, Vector.Sum(s20));
                c[(i + 2) * n + j + 1] = DotTail(a, b, a2, b1, kv, k, Vector.Sum(s21));
                c[(i + 3) * n + j] = DotTail(a, b, a3, b0, kv, k, Vector.Sum(s30));
                c[(i + 3) * n + j + 1] = DotTail(a, b, a3, b1, kv, k, Vector.Sum(s31));
            }
            for (; j < j1; j++)
                for (int r = 0; r < 4; r++) c[(i + r) * n + j] = DotRow(a, b, (i + r) * k, j * k, kv, k, w);
        }
        for (; i < r1; i++)
            for (int j = j0; j < j1; j++) c[i * n + j] = DotRow(a, b, i * k, j * k, kv, k, w);
    }

    static float DotRow(float[] a, float[] b, int ao, int bo, int kv, int k, int w)
    {
        Vector<float> s = default;
        for (int p = 0; p < kv; p += w) s = Vector.FusedMultiplyAdd(new Vector<float>(a, ao + p), new Vector<float>(b, bo + p), s);
        return DotTail(a, b, ao, bo, kv, k, Vector.Sum(s));
    }

    static float DotTail(float[] a, float[] b, int ao, int bo, int from, int k, float sum)
    {
        for (int p = from; p < k; p++) sum = MathF.FusedMultiplyAdd(a[ao + p], b[bo + p], sum);
        return sum;
    }
}
