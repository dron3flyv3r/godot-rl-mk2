using System;
using System.Numerics;

namespace GodotRL.Tensors;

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

    /// <summary><see cref="Map{TOp}"/> with vectors: the same bits.</summary>
    public static void VectorMap<TOp>(ReadOnlySpan<float> x, Span<float> o) where TOp : struct, IVectorUnaryOp
    {
        int n = o.Length, i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            int w = Vector<float>.Count;
            for (; i <= n - w; i += w) TOp.Apply(new Vector<float>(x.Slice(i))).CopyTo(o.Slice(i));
        }
        for (; i < n; i++) o[i] = TOp.Apply(x[i]);
    }

    /// <summary>1 where min &lt;= x &lt;= max, else 0 (also for a NaN).</summary>
    public static void InRange(ReadOnlySpan<float> x, float min, float max, Span<float> o)
    {
        int n = o.Length, i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            int w = Vector<float>.Count;
            Vector<float> low = new(min), high = new(max);
            for (; i <= n - w; i += w)
            {
                var v = new Vector<float>(x.Slice(i));
                var inside = Vector.BitwiseAnd(Vector.GreaterThanOrEqual(v, low), Vector.LessThanOrEqual(v, high));
                Vector.ConditionalSelect(inside, Vector<float>.One, Vector<float>.Zero).CopyTo(o.Slice(i));
            }
        }
        for (; i < n; i++) o[i] = x[i] >= min && x[i] <= max ? 1f : 0f;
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
}
