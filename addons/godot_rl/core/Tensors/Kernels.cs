using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using GodotRL.Devices;

namespace GodotRL.Tensors;

// Element-wise operations as static-abstract "op" structs. The JIT specializes and inlines each
// Kernels.Binary<TOp> / Kernels.Map<TOp> instantiation, so there is no delegate call per element.

internal interface IBinaryOp
{
    static abstract float Apply(float a, float b);
    static abstract Vector<float> Apply(Vector<float> a, Vector<float> b);
}

internal interface IUnaryOp
{
    static abstract float Apply(float x);
}

internal readonly struct AddOp : IBinaryOp
{
    public static float Apply(float a, float b) => a + b;
    public static Vector<float> Apply(Vector<float> a, Vector<float> b) => a + b;
}

internal readonly struct SubOp : IBinaryOp
{
    public static float Apply(float a, float b) => a - b;
    public static Vector<float> Apply(Vector<float> a, Vector<float> b) => a - b;
}

internal readonly struct MulOp : IBinaryOp
{
    public static float Apply(float a, float b) => a * b;
    public static Vector<float> Apply(Vector<float> a, Vector<float> b) => a * b;
}

internal readonly struct DivOp : IBinaryOp
{
    public static float Apply(float a, float b) => a / b;
    public static Vector<float> Apply(Vector<float> a, Vector<float> b) => a / b;
}

internal readonly struct MinOp : IBinaryOp
{
    public static float Apply(float a, float b) => MathF.Min(a, b);
    public static Vector<float> Apply(Vector<float> a, Vector<float> b) => Vector.Min(a, b);
}

internal readonly struct MaxOp : IBinaryOp
{
    public static float Apply(float a, float b) => MathF.Max(a, b);
    public static Vector<float> Apply(Vector<float> a, Vector<float> b) => Vector.Max(a, b);
}

/// <summary>1 where a &lt;= b, else 0.</summary>
internal readonly struct LessEqualOp : IBinaryOp
{
    public static float Apply(float a, float b) => a <= b ? 1f : 0f;
    public static Vector<float> Apply(Vector<float> a, Vector<float> b) =>
        Vector.ConditionalSelect(Vector.LessThanOrEqual(a, b), Vector<float>.One, Vector<float>.Zero);
}

/// <summary>1 where a &lt; b, else 0.</summary>
internal readonly struct LessOp : IBinaryOp
{
    public static float Apply(float a, float b) => a < b ? 1f : 0f;
    public static Vector<float> Apply(Vector<float> a, Vector<float> b) =>
        Vector.ConditionalSelect(Vector.LessThan(a, b), Vector<float>.One, Vector<float>.Zero);
}

/// <summary>1 where a &gt;= b, else 0.</summary>
internal readonly struct GreaterEqualOp : IBinaryOp
{
    public static float Apply(float a, float b) => a >= b ? 1f : 0f;
    public static Vector<float> Apply(Vector<float> a, Vector<float> b) =>
        Vector.ConditionalSelect(Vector.GreaterThanOrEqual(a, b), Vector<float>.One, Vector<float>.Zero);
}

/// <summary>1 where a &gt; b, else 0.</summary>
internal readonly struct GreaterOp : IBinaryOp
{
    public static float Apply(float a, float b) => a > b ? 1f : 0f;
    public static Vector<float> Apply(Vector<float> a, Vector<float> b) =>
        Vector.ConditionalSelect(Vector.GreaterThan(a, b), Vector<float>.One, Vector<float>.Zero);
}

internal readonly struct NegOp : IUnaryOp { public static float Apply(float x) => -x; }
internal readonly struct ExpOp : IUnaryOp { public static float Apply(float x) => MathF.Exp(x); }
internal readonly struct LogOp : IUnaryOp { public static float Apply(float x) => MathF.Log(x); }
internal readonly struct SqrtOp : IUnaryOp { public static float Apply(float x) => MathF.Sqrt(x); }
/// <summary>Scalar tanh with the same formula as <see cref="Kernels.Tanh"/> (its tail elements use this).</summary>
internal readonly struct TanhOp : IUnaryOp
{
    public static float Apply(float x)
    {
        float t = MathF.Exp(-2f * MathF.Abs(x));
        float r = (1f - t) / (1f + t);
        return x < 0f ? -r : r;
    }
}
internal readonly struct AbsOp : IUnaryOp { public static float Apply(float x) => MathF.Abs(x); }
internal readonly struct SquareOp : IUnaryOp { public static float Apply(float x) => x * x; }
internal readonly struct ReluOp : IUnaryOp { public static float Apply(float x) => x > 0f ? x : 0f; }

/// <summary>Derivative of ReLU: 1 where x &gt; 0, else 0.</summary>
internal readonly struct StepOp : IUnaryOp { public static float Apply(float x) => x > 0f ? 1f : 0f; }

internal readonly struct SignOp : IUnaryOp { public static float Apply(float x) => x > 0f ? 1f : x < 0f ? -1f : 0f; }

internal readonly struct SigmoidOp : IUnaryOp
{
    // Split by sign so exp() never overflows.
    public static float Apply(float x)
    {
        if (x >= 0f) return 1f / (1f + MathF.Exp(-x));
        float e = MathF.Exp(x);
        return e / (1f + e);
    }
}

internal readonly struct SiluOp : IUnaryOp { public static float Apply(float x) => x * SigmoidOp.Apply(x); }

/// <summary>GELU, tanh approximation (as used by GPT-2 and PyTorch's approximate='tanh').</summary>
internal readonly struct GeluOp : IUnaryOp
{
    internal const float C = 0.7978845608f; // sqrt(2 / pi)
    internal const float K = 0.044715f;
    public static float Apply(float x) => 0.5f * x * (1f + MathF.Tanh(C * (x + K * x * x * x)));
}

internal readonly struct GeluGradOp : IUnaryOp
{
    public static float Apply(float x)
    {
        float t = MathF.Tanh(GeluOp.C * (x + GeluOp.K * x * x * x));
        return 0.5f * (1f + t) + 0.5f * x * (1f - t * t) * GeluOp.C * (1f + 3f * GeluOp.K * x * x);
    }
}

/// <summary>SIMD loops over spans. All kernels are deterministic for a given machine.</summary>
internal static class Kernels
{
    public static void Binary<TOp>(ReadOnlySpan<float> a, ReadOnlySpan<float> b, Span<float> o) where TOp : struct, IBinaryOp
    {
        int n = o.Length, i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            int w = Vector<float>.Count;
            for (; i <= n - w; i += w)
                TOp.Apply(new Vector<float>(a.Slice(i)), new Vector<float>(b.Slice(i))).CopyTo(o.Slice(i));
        }
        for (; i < n; i++) o[i] = TOp.Apply(a[i], b[i]);
    }

    public static void ScalarRight<TOp>(ReadOnlySpan<float> a, float s, Span<float> o) where TOp : struct, IBinaryOp
    {
        int n = o.Length, i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            int w = Vector<float>.Count;
            var vs = new Vector<float>(s);
            for (; i <= n - w; i += w)
                TOp.Apply(new Vector<float>(a.Slice(i)), vs).CopyTo(o.Slice(i));
        }
        for (; i < n; i++) o[i] = TOp.Apply(a[i], s);
    }

    public static void ScalarLeft<TOp>(float s, ReadOnlySpan<float> b, Span<float> o) where TOp : struct, IBinaryOp
    {
        int n = o.Length, i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            int w = Vector<float>.Count;
            var vs = new Vector<float>(s);
            for (; i <= n - w; i += w)
                TOp.Apply(vs, new Vector<float>(b.Slice(i))).CopyTo(o.Slice(i));
        }
        for (; i < n; i++) o[i] = TOp.Apply(s, b[i]);
    }

    public static void Map<TOp>(ReadOnlySpan<float> x, Span<float> o) where TOp : struct, IUnaryOp
    {
        for (int i = 0; i < o.Length; i++) o[i] = TOp.Apply(x[i]);
    }

    public static float Sum(ReadOnlySpan<float> x)
    {
        int n = x.Length, i = 0;
        float total = 0f;
        if (Vector.IsHardwareAccelerated && n >= Vector<float>.Count)
        {
            int w = Vector<float>.Count;
            var acc = Vector<float>.Zero;
            for (; i <= n - w; i += w) acc += new Vector<float>(x.Slice(i));
            total = Vector.Sum(acc);
        }
        for (; i < n; i++) total += x[i];
        return total;
    }

    public static float Dot(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        int n = a.Length, i = 0;
        float total = 0f;
        if (Vector.IsHardwareAccelerated && n >= Vector<float>.Count)
        {
            int w = Vector<float>.Count;
            var acc = Vector<float>.Zero;
            for (; i <= n - w; i += w) acc += new Vector<float>(a.Slice(i)) * new Vector<float>(b.Slice(i));
            total = Vector.Sum(acc);
        }
        for (; i < n; i++) total += a[i] * b[i];
        return total;
    }

    /// <summary>y += alpha * x</summary>
    public static void Axpy(float alpha, ReadOnlySpan<float> x, Span<float> y)
    {
        int n = y.Length, i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            int w = Vector<float>.Count;
            var va = new Vector<float>(alpha);
            for (; i <= n - w; i += w)
                (new Vector<float>(y.Slice(i)) + va * new Vector<float>(x.Slice(i))).CopyTo(y.Slice(i));
        }
        for (; i < n; i++) y[i] += alpha * x[i];
    }

    // ---- Tanh ------------------------------------------------------------------------------------
    // tanh(x) = sign(x) · (1 − e^(−2|x|)) / (1 + e^(−2|x|)), with SIMD exp. Absolute error ~1e-7
    // (relative error grows near 0, where tanh(x) ≈ x is tiny anyway). Used by training and C#
    // inference; the GDScript runtime's tanh agrees within the conformance tolerance.

    public static void Tanh(ReadOnlySpan<float> x, Span<float> o)
    {
        int n = o.Length, i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            int w = Vector<float>.Count;
            var one = Vector<float>.One;
            var minusTwo = new Vector<float>(-2f);
            for (; i <= n - w; i += w)
            {
                var v = new Vector<float>(x.Slice(i));
                var t = Vector.Exp(minusTwo * Vector.Abs(v));
                var r = (one - t) / (one + t);
                Vector.ConditionalSelect(Vector.LessThan(v, Vector<float>.Zero), -r, r).CopyTo(o.Slice(i));
            }
        }
        for (; i < n; i++) o[i] = TanhOp.Apply(x[i]);
    }

    /// <summary>o = g · (1 − y²): the gradient of tanh from its output.</summary>
    public static void TanhGrad(ReadOnlySpan<float> g, ReadOnlySpan<float> y, Span<float> o)
    {
        int n = o.Length, i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            int w = Vector<float>.Count;
            for (; i <= n - w; i += w)
            {
                var vy = new Vector<float>(y.Slice(i));
                (new Vector<float>(g.Slice(i)) * (Vector<float>.One - vy * vy)).CopyTo(o.Slice(i));
            }
        }
        for (; i < n; i++) o[i] = g[i] * (1f - y[i] * y[i]);
    }

    // ---- Matrix multiplication -------------------------------------------------------------
    // A register-blocked kernel: 4 rows × 2 vectors of C stay in registers while k runs, so each
    // loaded B vector feeds 4 fused multiply-adds. Rows of the output are independent and each
    // element is summed in the same order whatever the thread count, so results are bit-identical
    // for any number of threads (not across CPUs with another vector width).

    /// <summary>C[M,N] = A[M,K] · B[K,N]</summary>
    public static void MatMul(float[] a, float[] b, float[] c, int m, int k, int n)
    {
        int chunks = CpuThreads.ChunksFor(m, (long)m * k * n, RowBlock);
        if (chunks < 2) Gemm(a, b, c, m, k, n, transA: false, 0, m);
        else InParallel(a, b, c, m, k, n, transA: false, chunks);
    }

    /// <summary>C[M,N] = A[K,M]ᵀ · B[K,N]</summary>
    public static void MatMulTransA(float[] a, float[] b, float[] c, int m, int k, int n)
    {
        int chunks = CpuThreads.ChunksFor(m, (long)m * k * n, RowBlock);
        if (chunks < 2) Gemm(a, b, c, m, k, n, transA: true, 0, m);
        else InParallel(a, b, c, m, k, n, transA: true, chunks);
    }

    /// <summary>C[M,N] = A[M,K] · B[N,K]ᵀ: dot products of rows, 4 × 2 of them at a time.</summary>
    public static void MatMulTransB(float[] a, float[] b, float[] c, int m, int k, int n)
    {
        int chunks = CpuThreads.ChunksFor(m, (long)m * k * n, RowBlock);
        if (chunks < 2) GemmTransB(a, b, c, k, n, 0, m);
        else TransBInParallel(a, b, c, m, k, n, chunks);
    }

    /// <summary>Rows per register block; thread ranges are multiples of it, so the sum order never depends on threads.</summary>
    const int RowBlock = 4;

    // Separate methods: a lambda's captured parameters would otherwise be allocated on every call, threaded or not.
    static void InParallel(float[] a, float[] b, float[] c, int m, int k, int n, bool transA, int chunks) =>
        CpuThreads.ForRanges(m, chunks, RowBlock, (r0, r1) => Gemm(a, b, c, m, k, n, transA, r0, r1));

    static void TransBInParallel(float[] a, float[] b, float[] c, int m, int k, int n, int chunks) =>
        CpuThreads.ForRanges(m, chunks, RowBlock, (r0, r1) => GemmTransB(a, b, c, k, n, r0, r1));

    static void GemmTransB(float[] a, float[] b, float[] c, int k, int n, int r0, int r1)
    {
        int w = Vector<float>.Count;
        int kv = Vector.IsHardwareAccelerated ? k - k % w : 0;   // vectorized part of each dot product
        ref float aRef = ref MemoryMarshal.GetArrayDataReference(a);
        ref float bRef = ref MemoryMarshal.GetArrayDataReference(b);
        int i = r0;
        for (; i + 4 <= r1; i += 4)
        {
            int a0 = i * k, a1 = a0 + k, a2 = a1 + k, a3 = a2 + k;
            int j = 0;
            for (; j + 2 <= n; j += 2)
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
            for (; j < n; j++)
                for (int r = 0; r < 4; r++) c[(i + r) * n + j] = DotRow(a, b, (i + r) * k, j * k, kv, k, w);
        }
        for (; i < r1; i++)
            for (int j = 0; j < n; j++) c[i * n + j] = DotRow(a, b, i * k, j * k, kv, k, w);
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

    /// <summary>Rows r0..r1 of C = op(A) · B, where op(A)[i,p] = transA ? A[p·M + i] : A[i·K + p].</summary>
    static void Gemm(float[] a, float[] b, float[] c, int m, int k, int n, bool transA, int r0, int r1)
    {
        int w = Vector<float>.Count;
        int strideI = transA ? 1 : k, strideP = transA ? m : 1;   // a[i·strideI + p·strideP]
        ref float aRef = ref MemoryMarshal.GetArrayDataReference(a);
        ref float bRef = ref MemoryMarshal.GetArrayDataReference(b);
        ref float cRef = ref MemoryMarshal.GetArrayDataReference(c);
        int i = r0;
        for (; i + 4 <= r1; i += 4)
        {
            int a0 = i * strideI, a1 = a0 + strideI, a2 = a1 + strideI, a3 = a2 + strideI;
            int j = 0;
            if (Vector.IsHardwareAccelerated)
            {
                for (; j + 2 * w <= n; j += 2 * w)
                {
                    Vector<float> c00 = default, c01 = default, c10 = default, c11 = default,
                                  c20 = default, c21 = default, c30 = default, c31 = default;
                    for (int p = 0, ap = 0, bp = j; p < k; p++, ap += strideP, bp += n)
                    {
                        var b0 = Vector.LoadUnsafe(ref bRef, (nuint)bp);
                        var b1 = Vector.LoadUnsafe(ref bRef, (nuint)(bp + w));
                        var x = new Vector<float>(Unsafe.Add(ref aRef, a0 + ap));
                        c00 = Vector.FusedMultiplyAdd(x, b0, c00); c01 = Vector.FusedMultiplyAdd(x, b1, c01);
                        x = new Vector<float>(Unsafe.Add(ref aRef, a1 + ap));
                        c10 = Vector.FusedMultiplyAdd(x, b0, c10); c11 = Vector.FusedMultiplyAdd(x, b1, c11);
                        x = new Vector<float>(Unsafe.Add(ref aRef, a2 + ap));
                        c20 = Vector.FusedMultiplyAdd(x, b0, c20); c21 = Vector.FusedMultiplyAdd(x, b1, c21);
                        x = new Vector<float>(Unsafe.Add(ref aRef, a3 + ap));
                        c30 = Vector.FusedMultiplyAdd(x, b0, c30); c31 = Vector.FusedMultiplyAdd(x, b1, c31);
                    }
                    int o = i * n + j;
                    c00.StoreUnsafe(ref cRef, (nuint)o); c01.StoreUnsafe(ref cRef, (nuint)(o + w)); o += n;
                    c10.StoreUnsafe(ref cRef, (nuint)o); c11.StoreUnsafe(ref cRef, (nuint)(o + w)); o += n;
                    c20.StoreUnsafe(ref cRef, (nuint)o); c21.StoreUnsafe(ref cRef, (nuint)(o + w)); o += n;
                    c30.StoreUnsafe(ref cRef, (nuint)o); c31.StoreUnsafe(ref cRef, (nuint)(o + w));
                }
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
    }
}
