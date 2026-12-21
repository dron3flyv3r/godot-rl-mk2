using System;

namespace GodotRL.Tensors;

public static partial class Ops
{
    /// <summary>The CPU kernels of the Map and Binary ops: one call per tensor, SIMD inside.</summary>
    static class Cpu
    {
        public static void Identity(ReadOnlySpan<float> x, Span<float> o, in OpArgs _) => x.CopyTo(o);
        public static void Relu(ReadOnlySpan<float> x, Span<float> o, in OpArgs _) => Kernels.Map<ReluOp>(x, o);
        public static void Tanh(ReadOnlySpan<float> x, Span<float> o, in OpArgs _) => Kernels.Tanh(x, o);
        public static void Sigmoid(ReadOnlySpan<float> x, Span<float> o, in OpArgs _) => Kernels.Map<SigmoidOp>(x, o);
        public static void Gelu(ReadOnlySpan<float> x, Span<float> o, in OpArgs _) => Kernels.Map<GeluOp>(x, o);
        public static void Silu(ReadOnlySpan<float> x, Span<float> o, in OpArgs _) => Kernels.Map<SiluOp>(x, o);
        public static void Exp(ReadOnlySpan<float> x, Span<float> o, in OpArgs _) => Kernels.Map<ExpOp>(x, o);
        public static void Log(ReadOnlySpan<float> x, Span<float> o, in OpArgs _) => Kernels.Map<LogOp>(x, o);
        public static void Sqrt(ReadOnlySpan<float> x, Span<float> o, in OpArgs _) => Kernels.Map<SqrtOp>(x, o);
        public static void Square(ReadOnlySpan<float> x, Span<float> o, in OpArgs _) => Kernels.Binary<MulOp>(x, x, o);
        public static void Abs(ReadOnlySpan<float> x, Span<float> o, in OpArgs _) => Kernels.Map<AbsOp>(x, o);
        public static void Step(ReadOnlySpan<float> x, Span<float> o, in OpArgs _) => Kernels.Map<StepOp>(x, o);
        public static void Sign(ReadOnlySpan<float> x, Span<float> o, in OpArgs _) => Kernels.Map<SignOp>(x, o);
        public static void GeluGrad(ReadOnlySpan<float> x, Span<float> o, in OpArgs _) => Kernels.Map<GeluGradOp>(x, o);

        public static void Affine(ReadOnlySpan<float> x, Span<float> o, in OpArgs args)
        {
            float scale = args.Scale, shift = args.Shift;
            if (scale == 1f) Kernels.ScalarRight<AddOp>(x, shift, o);
            else if (shift == 0f) Kernels.ScalarRight<MulOp>(x, scale, o);
            else
            {
                Kernels.ScalarRight<MulOp>(x, scale, o);
                Kernels.ScalarRight<AddOp>(o, shift, o);
            }
        }

        public static void Pow(ReadOnlySpan<float> x, Span<float> o, in OpArgs args)
        {
            float exponent = args.Value;
            for (int i = 0; i < o.Length; i++) o[i] = MathF.Pow(x[i], exponent);
        }

        public static void Clamp(ReadOnlySpan<float> x, Span<float> o, in OpArgs args)
        {
            Kernels.ScalarRight<MaxOp>(x, args.Min, o);
            Kernels.ScalarRight<MinOp>(o, args.Max, o);
        }

        public static void ClampMask(ReadOnlySpan<float> x, Span<float> o, in OpArgs args)
        {
            float min = args.Min, max = args.Max;
            for (int i = 0; i < o.Length; i++) o[i] = x[i] >= min && x[i] <= max ? 1f : 0f;
        }

        public static void Add(ReadOnlySpan<float> a, ReadOnlySpan<float> b, Span<float> o) => Kernels.Binary<AddOp>(a, b, o);
        public static void Sub(ReadOnlySpan<float> a, ReadOnlySpan<float> b, Span<float> o) => Kernels.Binary<SubOp>(a, b, o);
        public static void Mul(ReadOnlySpan<float> a, ReadOnlySpan<float> b, Span<float> o) => Kernels.Binary<MulOp>(a, b, o);
        public static void Div(ReadOnlySpan<float> a, ReadOnlySpan<float> b, Span<float> o) => Kernels.Binary<DivOp>(a, b, o);
        public static void Minimum(ReadOnlySpan<float> a, ReadOnlySpan<float> b, Span<float> o) => Kernels.Binary<MinOp>(a, b, o);
        public static void Maximum(ReadOnlySpan<float> a, ReadOnlySpan<float> b, Span<float> o) => Kernels.Binary<MaxOp>(a, b, o);
        public static void Less(ReadOnlySpan<float> a, ReadOnlySpan<float> b, Span<float> o) => Kernels.Binary<LessOp>(a, b, o);
        public static void LessEqual(ReadOnlySpan<float> a, ReadOnlySpan<float> b, Span<float> o) => Kernels.Binary<LessEqualOp>(a, b, o);
        public static void Greater(ReadOnlySpan<float> a, ReadOnlySpan<float> b, Span<float> o) => Kernels.Binary<GreaterOp>(a, b, o);
        public static void GreaterEqual(ReadOnlySpan<float> a, ReadOnlySpan<float> b, Span<float> o) => Kernels.Binary<GreaterEqualOp>(a, b, o);
        public static void TanhGrad(ReadOnlySpan<float> g, ReadOnlySpan<float> y, Span<float> o) => Kernels.TanhGrad(g, y, o);
    }
}
