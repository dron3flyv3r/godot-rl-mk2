using System;

namespace GodotRL.Tensors;

public static partial class Ops
{
    /// <summary>The backward rules: each writes its inputs' gradients from the output's, in tensor ops (autograd is off).</summary>
    static class Grad
    {
        // Map
        public static void Identity(in BackwardContext c, Span<Tensor?> g) => g[0] = c.Grad;
        public static void Relu(in BackwardContext c, Span<Tensor?> g) => g[0] = c.Grad * c.Inputs[0].Map(Step);
        public static void Tanh(in BackwardContext c, Span<Tensor?> g) => g[0] = Tensor.Binary(TanhGrad, c.Grad, c.Output);
        public static void Sigmoid(in BackwardContext c, Span<Tensor?> g) => g[0] = c.Grad * (c.Output * (1f - c.Output));
        public static void Gelu(in BackwardContext c, Span<Tensor?> g) => g[0] = c.Grad * c.Inputs[0].Map(GeluGrad);

        public static void Silu(in BackwardContext c, Span<Tensor?> g)
        {
            var x = c.Inputs[0];
            var s = x.Sigmoid();
            g[0] = c.Grad * (s + x * s * (1f - s));
        }

        public static void Exp(in BackwardContext c, Span<Tensor?> g) => g[0] = c.Grad * c.Output;
        public static void Log(in BackwardContext c, Span<Tensor?> g) => g[0] = c.Grad / c.Inputs[0];
        public static void Sqrt(in BackwardContext c, Span<Tensor?> g) => g[0] = c.Grad / (c.Output * 2f);
        public static void Square(in BackwardContext c, Span<Tensor?> g) => g[0] = c.Grad * c.Inputs[0] * 2f;
        public static void Abs(in BackwardContext c, Span<Tensor?> g) => g[0] = c.Grad * c.Inputs[0].Map(Sign);
        public static void Affine(in BackwardContext c, Span<Tensor?> g) => g[0] = c.Grad * c.Args.Scale;

        public static void Pow(in BackwardContext c, Span<Tensor?> g)
        {
            float exponent = c.Args.Value;
            g[0] = c.Grad * c.Inputs[0].Pow(exponent - 1f) * exponent;
        }

        public static void Clamp(in BackwardContext c, Span<Tensor?> g) => g[0] = c.Grad * c.Inputs[0].Map(ClampMask, c.Args);

        // Binary: each gradient is summed back down to its input's shape
        public static void Add(in BackwardContext c, Span<Tensor?> g)
        {
            g[0] = ForInput(c, 0, c.Grad);
            g[1] = ForInput(c, 1, c.Grad);
        }

        public static void Sub(in BackwardContext c, Span<Tensor?> g)
        {
            g[0] = ForInput(c, 0, c.Grad);
            if (Wants(c, 1)) g[1] = ForInput(c, 1, -c.Grad);
        }

        public static void Mul(in BackwardContext c, Span<Tensor?> g)
        {
            Tensor a = c.Inputs[0], b = c.Inputs[1];
            if (Wants(c, 0)) g[0] = ForInput(c, 0, c.Grad * b);
            if (Wants(c, 1)) g[1] = ForInput(c, 1, c.Grad * a);
        }

        public static void Div(in BackwardContext c, Span<Tensor?> g)
        {
            Tensor a = c.Inputs[0], b = c.Inputs[1];
            if (Wants(c, 0)) g[0] = ForInput(c, 0, c.Grad / b);
            if (Wants(c, 1)) g[1] = ForInput(c, 1, -(c.Grad * a) / (b * b));
        }

        /// <summary>On ties the gradient goes to the first input.</summary>
        public static void Minimum(in BackwardContext c, Span<Tensor?> g) => Select(c, g, LessEqual, Greater);

        /// <summary>On ties the gradient goes to the first input.</summary>
        public static void Maximum(in BackwardContext c, Span<Tensor?> g) => Select(c, g, GreaterEqual, Less);

        static void Select(in BackwardContext c, Span<Tensor?> g, OpKind firstWins, OpKind secondWins)
        {
            Tensor a = c.Inputs[0], b = c.Inputs[1];
            if (Wants(c, 0)) g[0] = ForInput(c, 0, c.Grad * Tensor.Binary(firstWins, a, b));
            if (Wants(c, 1)) g[1] = ForInput(c, 1, c.Grad * Tensor.Binary(secondWins, a, b));
        }

        static bool Wants(in BackwardContext c, int input) => c.Inputs[input].RequiresGrad;

        static Tensor? ForInput(in BackwardContext c, int input, Tensor grad) =>
            Wants(c, input) ? Tensor.ReduceToShape(grad, c.Inputs[input].ShapeArray) : null;

        // Reduce
        public static void Sum(in BackwardContext c, Span<Tensor?> g)
        {
            var x = c.Inputs[0];
            g[0] = c.Grad.BroadcastTo(x.Shape);
        }

        public static void SumAxis(in BackwardContext c, Span<Tensor?> g) =>
            g[0] = Tensor.ExpandAxis(c.Grad, c.Inputs[0].ShapeArray, c.Args.AxisIndex);

        public static void MaxAxis(in BackwardContext c, Span<Tensor?> g)
        {
            var x = c.Inputs[0];
            var (outer, n, inner) = ShapeUtil.Split(x.Shape, c.Args.AxisIndex);
            var device = x.Device;
            var o = Tensor.NewStorage(device, x.Size);
            device.MaxAxisBackward(c.Grad.Storage, c.Saved!.Storage, outer, n, inner, o);
            g[0] = Tensor.Wrap(o, x.ShapeArray);
        }

        public static void LogSoftmax(in BackwardContext c, Span<Tensor?> g)
        {
            var y = c.Output;
            int cols = y.Shape[^1];
            var device = y.Device;
            var o = Tensor.NewStorage(device, y.Size);
            device.LogSoftmaxBackward(c.Grad.Storage, y.Storage, y.Size / cols, cols, o);
            g[0] = Tensor.Wrap(o, y.ShapeArray);
        }

        // Shape
        public static void Reshape(in BackwardContext c, Span<Tensor?> g) => g[0] = c.Grad.Reshape(c.Inputs[0].Shape);
        public static void Transpose(in BackwardContext c, Span<Tensor?> g) => g[0] = c.Grad.Transpose();
        public static void BroadcastTo(in BackwardContext c, Span<Tensor?> g) => g[0] = Tensor.ReduceToShape(c.Grad, c.Inputs[0].ShapeArray);

        public static void Concat(in BackwardContext c, Span<Tensor?> g)
        {
            int start = 0;
            for (int i = 0; i < c.Inputs.Length; i++)
            {
                int cols = c.Inputs[i].Shape[^1];
                if (c.Inputs[i].RequiresGrad) g[i] = c.Grad.SliceLast(start, cols);
                start += cols;
            }
        }

        public static void SliceLast(in BackwardContext c, Span<Tensor?> g)
        {
            var x = c.Inputs[0];
            int cols = x.Shape[^1], start = c.Args.Start, count = c.Args.Count;
            var device = x.Device;
            var o = Tensor.NewStorage(device, x.Size);
            if (count > 0) device.CopyBlock(c.Grad.Storage, o, x.Size / cols, count, count, 0, cols, start, accumulate: false);
            g[0] = Tensor.Wrap(o, x.ShapeArray);
        }

        public static void GatherColumns(in BackwardContext c, Span<Tensor?> g)
        {
            var x = c.Inputs[0];
            int cols = x.Shape[^1], total = c.Grad.Shape[^1], rows = x.Size / Math.Max(cols, 1), at = 0;
            var device = x.Device;
            var o = Tensor.NewStorage(device, x.Size);
            foreach (var (offset, count) in c.Args.Ranges)
            {
                if (count > 0) device.CopyBlock(c.Grad.Storage, o, rows, count, total, at, cols, offset, accumulate: true);
                at += count;
            }
            g[0] = Tensor.Wrap(o, x.ShapeArray);
        }

        public static void Gather(in BackwardContext c, Span<Tensor?> g)
        {
            var x = c.Inputs[0];
            var device = x.Device;
            var o = Tensor.NewStorage(device, x.Size);
            device.GatherBackward(c.Grad.Storage, c.Args.Indices, x.Shape[1], o);
            g[0] = Tensor.Wrap(o, x.ShapeArray);
        }

        public static void TakeRows(in BackwardContext c, Span<Tensor?> g)
        {
            var x = c.Inputs[0];
            var rows = c.Args.Indices;
            int width = x.Shape[0] == 0 ? 0 : x.Size / x.Shape[0];
            var device = x.Device;
            var o = Tensor.NewStorage(device, x.Size);
            for (int i = 0; i < rows.Length && width > 0; i++)
                device.CopyBlock(c.Grad.Storage, o, 1, width, 0, i * width, 0, rows[i] * width, accumulate: true);
            g[0] = Tensor.Wrap(o, x.ShapeArray);
        }

        public static void ToDevice(in BackwardContext c, Span<Tensor?> g) => g[0] = c.Grad.To(c.Inputs[0].Device);

        // Linear
        public static void MatMul(in BackwardContext c, Span<Tensor?> g)
        {
            Tensor a = c.Inputs[0], b = c.Inputs[1], grad = c.Grad;
            int m = a.Shape[0], k = a.Shape[1], n = b.Shape[1];
            var device = a.Device;
            if (a.RequiresGrad)
            {
                var o = Tensor.NewStorage(device, m * k);
                device.MatMul(grad.Storage, b.Storage, o, m, n, k, transposeA: false, transposeB: true);
                g[0] = Tensor.Wrap(o, a.ShapeArray);
            }
            if (b.RequiresGrad)
            {
                var o = Tensor.NewStorage(device, k * n);
                device.MatMul(a.Storage, grad.Storage, o, k, m, n, transposeA: true, transposeB: false);
                g[1] = Tensor.Wrap(o, b.ShapeArray);
            }
        }
    }
}
