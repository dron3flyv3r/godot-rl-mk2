using System;
using System.Numerics;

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

/// <summary>A unary op whose vector form gives the scalar form's bits for every input, NaN and -0 included.</summary>
internal interface IVectorUnaryOp : IUnaryOp
{
    static abstract Vector<float> Apply(Vector<float> x);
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

internal readonly struct ExpOp : IUnaryOp { public static float Apply(float x) => MathF.Exp(x); }
internal readonly struct LogOp : IUnaryOp { public static float Apply(float x) => MathF.Log(x); }

internal readonly struct SqrtOp : IVectorUnaryOp
{
    public static float Apply(float x) => MathF.Sqrt(x);
    public static Vector<float> Apply(Vector<float> x) => Vector.SquareRoot(x);
}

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

internal readonly struct AbsOp : IVectorUnaryOp
{
    public static float Apply(float x) => MathF.Abs(x);
    public static Vector<float> Apply(Vector<float> x) => Vector.Abs(x);
}

/// <summary>x where x &gt; 0, else 0: a NaN and -0 give 0.</summary>
internal readonly struct ReluOp : IVectorUnaryOp
{
    public static float Apply(float x) => x > 0f ? x : 0f;
    public static Vector<float> Apply(Vector<float> x) =>
        Vector.ConditionalSelect(Vector.GreaterThan(x, Vector<float>.Zero), x, Vector<float>.Zero);
}

/// <summary>Derivative of ReLU: 1 where x &gt; 0, else 0.</summary>
internal readonly struct StepOp : IVectorUnaryOp
{
    public static float Apply(float x) => x > 0f ? 1f : 0f;
    public static Vector<float> Apply(Vector<float> x) =>
        Vector.ConditionalSelect(Vector.GreaterThan(x, Vector<float>.Zero), Vector<float>.One, Vector<float>.Zero);
}

internal readonly struct SignOp : IVectorUnaryOp
{
    public static float Apply(float x) => x > 0f ? 1f : x < 0f ? -1f : 0f;
    public static Vector<float> Apply(Vector<float> x) =>
        Vector.ConditionalSelect(Vector.GreaterThan(x, Vector<float>.Zero), Vector<float>.One,
            Vector.ConditionalSelect(Vector.LessThan(x, Vector<float>.Zero), new Vector<float>(-1f), Vector<float>.Zero));
}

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
