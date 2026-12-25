using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using GodotRL.Devices;

namespace GodotRL.Tensors;

/// <summary>
/// Rows of <c>C[M,N] = op(A) · B[K,N]</c> read straight from A and B: for products small enough to sit in the cache. op(A)
/// is A <c>[M,K]</c>, or, with <paramref name="transA"/>, the transpose of A <c>[K,M]</c>. Each value is one chain of fused
/// multiply-adds over K, like <see cref="PackedProduct"/>'s.
/// </summary>
internal readonly struct PlainProduct(float[] a, float[] b, float[] c, int m, int k, int n, bool transA) : IRangeWork
{
    public void Run(int r0, int r1)
    {
        int w = Vector<float>.Count;
        int strideI = transA ? 1 : k, strideP = transA ? m : 1;   // a[i·strideI + p·strideP]
        ref float aRef = ref MemoryMarshal.GetArrayDataReference(a);
        ref float bRef = ref MemoryMarshal.GetArrayDataReference(b);
        ref float cRef = ref MemoryMarshal.GetArrayDataReference(c);
        var walk = new MicroWalk { RowStride = strideI, Step = strideP, PanelStep = n, Terms = k };
        int i = r0;
        for (; i + 4 <= r1; i += 4)
        {
            int a0 = i * strideI, a1 = a0 + strideI, a2 = a1 + strideI, a3 = a2 + strideI;
            int j = 0;
            if (Vector.IsHardwareAccelerated)
            {
                for (; j + 2 * w <= n; j += 2 * w)
                    MicroKernel.FourRows(ref Unsafe.Add(ref aRef, a0), ref Unsafe.Add(ref bRef, j), ref Unsafe.Add(ref cRef, i * n + j), n,
                                         walk, accumulate: false, PanelRow.Nothing);
                for (; j + w <= n; j += w)
                {
                    Vector<float> c0 = default, c1 = default, c2 = default, c3 = default;
                    for (int p = 0, ap = 0, bp = j; p < k; p++, ap += strideP, bp += n)
                    {
                        var b0 = Vector.LoadUnsafe(ref bRef, (nuint)bp);
                        c0 = Vector.FusedMultiplyAdd(new Vector<float>(Unsafe.Add(ref aRef, a0 + ap)), b0, c0);
                        c1 = Vector.FusedMultiplyAdd(new Vector<float>(Unsafe.Add(ref aRef, a1 + ap)), b0, c1);
                        c2 = Vector.FusedMultiplyAdd(new Vector<float>(Unsafe.Add(ref aRef, a2 + ap)), b0, c2);
                        c3 = Vector.FusedMultiplyAdd(new Vector<float>(Unsafe.Add(ref aRef, a3 + ap)), b0, c3);
                    }
                    int o = i * n + j;
                    c0.StoreUnsafe(ref cRef, (nuint)o); c1.StoreUnsafe(ref cRef, (nuint)(o + n));
                    c2.StoreUnsafe(ref cRef, (nuint)(o + 2 * n)); c3.StoreUnsafe(ref cRef, (nuint)(o + 3 * n));
                }
            }
            for (; j < n; j++)
            {
                float s0 = 0f, s1 = 0f, s2 = 0f, s3 = 0f;
                for (int p = 0, ap = 0, bp = j; p < k; p++, ap += strideP, bp += n)
                {
                    float bv = b[bp];
                    s0 = MathF.FusedMultiplyAdd(a[a0 + ap], bv, s0);
                    s1 = MathF.FusedMultiplyAdd(a[a1 + ap], bv, s1);
                    s2 = MathF.FusedMultiplyAdd(a[a2 + ap], bv, s2);
                    s3 = MathF.FusedMultiplyAdd(a[a3 + ap], bv, s3);
                }
                c[i * n + j] = s0; c[(i + 1) * n + j] = s1; c[(i + 2) * n + j] = s2; c[(i + 3) * n + j] = s3;
            }
        }
        for (; i < r1; i++)
        {
            int a0 = i * strideI;
            int j = 0;
            if (Vector.IsHardwareAccelerated)
                for (; j + w <= n; j += w)
                {
                    Vector<float> c0 = default;
                    for (int p = 0, ap = 0, bp = j; p < k; p++, ap += strideP, bp += n)
                        c0 = Vector.FusedMultiplyAdd(new Vector<float>(Unsafe.Add(ref aRef, a0 + ap)), Vector.LoadUnsafe(ref bRef, (nuint)bp), c0);
                    c0.StoreUnsafe(ref cRef, (nuint)(i * n + j));
                }
            for (; j < n; j++)
            {
                float s0 = 0f;
                for (int p = 0, ap = 0, bp = j; p < k; p++, ap += strideP, bp += n) s0 = MathF.FusedMultiplyAdd(a[a0 + ap], b[bp], s0);
                c[i * n + j] = s0;
            }
        }
    }}
