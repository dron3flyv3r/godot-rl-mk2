using System;
using System.Numerics;
using GodotRL.Tensors;

namespace GodotRL.Devices;

/// <summary>Storage of the <see cref="CpuDevice"/>: an ordinary array.</summary>
internal sealed class CpuStorage(Device device, float[] array) : Storage(device, array.Length)
{
    public float[] Array { get; } = array;
}

/// <summary>
/// The built-in device: SIMD kernels on the host, fused Adam. Deterministic: same seed, same bits, for any
/// <see cref="MaxThreads"/>. Partial: a built-in fused family (conv, LSTM) adds its capability interface in a new file.
/// </summary>
public sealed partial class CpuDevice : Device, IFusedAdam
{
    public static CpuDevice Instance { get; } = new();

    CpuDevice() { }

    /// <summary>Upper bound on worker threads for large kernels; 1 runs everything on the calling thread.</summary>
    public static int MaxThreads
    {
        get => CpuThreads.MaxThreads;
        set => CpuThreads.MaxThreads = value;
    }

    public override DeviceInfo Info => new("CPU", "cpu", CpuThreads.MaxThreads);

    internal static float[] A(Storage s) => ((CpuStorage)s).Array;

    protected internal override Storage Allocate(int length) =>
        new CpuStorage(this, length == 0 ? System.Array.Empty<float>() : new float[length]);

    protected internal override void Upload(ReadOnlySpan<float> source, Storage destination) => source.CopyTo(A(destination));
    protected internal override void Download(Storage source, Span<float> destination) => A(source).CopyTo(destination);

    protected internal override void Fill(Storage destination, float value)
    {
        if (value == 0f && !float.IsNegative(value)) System.Array.Clear(A(destination));
        else System.Array.Fill(A(destination), value);
    }

    protected internal override void Copy(Storage source, Storage destination) => A(source).CopyTo(A(destination), 0);

    protected internal override bool TryGetHostSpan(Storage storage, out Span<float> span)
    {
        span = A(storage);
        return true;
    }

    protected internal override void Map(OpKind op, Storage x, Storage o, in OpArgs args)
    {
        var kernel = op.CpuMap ?? throw NoKernel(op);
        ElementWork.Map(kernel, A(x), A(o), args);
    }

    protected internal override void Binary(OpKind op, Storage a, ReadOnlySpan<int> aShape, Storage b, ReadOnlySpan<int> bShape,
                                            Storage o, ReadOnlySpan<int> oShape)
    {
        var kernel = op.CpuBinary ?? throw NoKernel(op);
        BroadcastBinary.Run(kernel, A(a), aShape, A(b), bShape, A(o), oShape);
    }

    protected internal override void Broadcast(Storage x, ReadOnlySpan<int> xShape, Storage o, ReadOnlySpan<int> outShape)
    {
        float[] xd = A(x), od = A(o);
        if (od.Length == 0) return;
        if (xShape.SequenceEqual(outShape)) xd.CopyTo(od, 0);
        else if (xd.Length == 1) System.Array.Fill(od, xd[0]);
        else if (ShapeUtil.IsSuffix(xShape, outShape))
        {
            for (int s = 0; s < od.Length; s += xd.Length) xd.CopyTo(od, s);
        }
        else if (ShapeUtil.IsRowScalar(xShape, outShape))
        {
            int cols = outShape[^1];
            for (int r = 0; r < xd.Length; r++) od.AsSpan(r * cols, cols).Fill(xd[r]);
        }
        else
        {
            var walk = new BroadcastWalk(xShape, outShape);
            for (int i = 0; i < od.Length; i++)
            {
                od[i] = xd[walk.Offset];
                walk.Next();
            }
        }
    }

    protected internal override void SumAll(Storage x, Storage o) => A(o)[0] = Kernels.Sum(A(x));

    protected internal override void SumAxis(Storage x, int outer, int n, int inner, Storage o)
    {
        float[] xd = A(x), od = A(o);
        if (inner == 1)
        {
            for (int a = 0; a < outer; a++) od[a] = Kernels.Sum(xd.AsSpan(a * n, n));
            return;
        }
        System.Array.Clear(od);
        for (int a = 0; a < outer; a++)
        {
            var into = od.AsSpan(a * inner, inner);
            for (int k = 0; k < n; k++) Kernels.Binary<AddOp>(into, xd.AsSpan((a * n + k) * inner, inner), into);
        }
    }

    protected internal override void MaxAxis(Storage x, int outer, int n, int inner, Storage o, Storage arg)
    {
        float[] xd = A(x), od = A(o), argd = A(arg);
        for (int a = 0; a < outer; a++)
            for (int i = 0; i < inner; i++)
            {
                float best = xd[a * n * inner + i];
                int bestK = 0;
                for (int k = 1; k < n; k++)
                {
                    float v = xd[(a * n + k) * inner + i];
                    if (v > best)
                    {
                        best = v;
                        bestK = k;
                    }
                }
                od[a * inner + i] = best;
                argd[a * inner + i] = bestK;
            }
    }

    protected internal override void MaxAxisBackward(Storage g, Storage arg, int outer, int n, int inner, Storage o)
    {
        float[] gd = A(g), argd = A(arg), od = A(o);
        for (int a = 0; a < outer; a++)
            for (int i = 0; i < inner; i++)
                od[(a * n + (int)argd[a * inner + i]) * inner + i] = gd[a * inner + i];
    }

    protected internal override double SumSquares(Storage x, double total)
    {
        foreach (float v in A(x)) total += (double)v * v;
        return total;
    }

    protected internal override void LogSoftmax(Storage x, int rows, int cols, Storage o)
    {
        float[] xd = A(x), od = A(o);
        for (int r = 0; r < rows; r++)
        {
            var row = xd.AsSpan(r * cols, cols);
            float max = row[0];
            for (int c = 1; c < cols; c++) max = MathF.Max(max, row[c]);
            double sum = 0;
            for (int c = 0; c < cols; c++) sum += Math.Exp(row[c] - max);
            float logSum = (float)Math.Log(sum);
            for (int c = 0; c < cols; c++) od[r * cols + c] = (row[c] - max) - logSum;
        }
    }

    protected internal override void LogSoftmaxBackward(Storage g, Storage y, int rows, int cols, Storage o)
    {
        float[] gd = A(g), yd = A(y), od = A(o);
        for (int r = 0; r < rows; r++)
        {
            float gSum = Kernels.Sum(gd.AsSpan(r * cols, cols));
            for (int c = 0; c < cols; c++)
            {
                int i = r * cols + c;
                od[i] = gd[i] - MathF.Exp(yd[i]) * gSum;
            }
        }
    }

    protected internal override void ReduceToShape(Storage g, ReadOnlySpan<int> gShape, Storage o, ReadOnlySpan<int> outShape)
    {
        float[] gd = A(g), od = A(o);
        System.Array.Clear(od);
        if (od.Length == 1) od[0] = Kernels.Sum(gd);
        else if (ShapeUtil.IsSuffix(outShape, gShape))
        {
            for (int s = 0; s < gd.Length; s += od.Length) Kernels.Binary<AddOp>(od, gd.AsSpan(s, od.Length), od);
        }
        else if (ShapeUtil.IsRowScalar(outShape, gShape))
        {
            int cols = gShape[^1];
            for (int r = 0; r < od.Length; r++) od[r] = Kernels.Sum(gd.AsSpan(r * cols, cols));
        }
        else
        {
            var walk = new BroadcastWalk(outShape, gShape);
            for (int i = 0; i < gd.Length; i++)
            {
                od[walk.Offset] += gd[i];
                walk.Next();
            }
        }
    }

    protected internal override void MatMul(Storage a, Storage b, Storage c, int m, int k, int n, bool transposeA, bool transposeB)
    {
        float[] ad = A(a), bd = A(b), cd = A(c);
        if (transposeA && transposeB)
        {
            var plain = A(Scratch(m * k));
            for (int p = 0; p < k; p++)
                for (int i = 0; i < m; i++) plain[i * k + p] = ad[p * m + i];
            MatMulKernels.MatMulTransB(plain, bd, cd, m, k, n);
        }
        else if (transposeA) MatMulKernels.MatMulTransA(ad, bd, cd, m, k, n);
        else if (transposeB) MatMulKernels.MatMulTransB(ad, bd, cd, m, k, n);
        else MatMulKernels.MatMul(ad, bd, cd, m, k, n);
    }

    protected internal override void Transpose(Storage x, int rows, int cols, Storage o)
    {
        float[] xd = A(x), od = A(o);
        for (int i = 0; i < rows; i++)
            for (int j = 0; j < cols; j++)
                od[j * rows + i] = xd[i * cols + j];
    }

    protected internal override void CopyBlock(Storage source, Storage destination, int rows, int count, int sourceStride,
                                               int sourceOffset, int destinationStride, int destinationOffset, bool accumulate)
    {
        float[] sd = A(source), dd = A(destination);
        for (int r = 0; r < rows; r++)
        {
            var from = sd.AsSpan(sourceOffset + r * sourceStride, count);
            var to = dd.AsSpan(destinationOffset + r * destinationStride, count);
            if (accumulate) Kernels.Binary<AddOp>(to, from, to);
            else from.CopyTo(to);
        }
    }

    protected internal override void Gather(Storage x, ReadOnlySpan<int> indices, int cols, Storage o)
    {
        float[] xd = A(x), od = A(o);
        for (int i = 0; i < indices.Length; i++) od[i] = xd[i * cols + indices[i]];
    }

    protected internal override void GatherBackward(Storage g, ReadOnlySpan<int> indices, int cols, Storage o)
    {
        float[] gd = A(g), od = A(o);
        for (int i = 0; i < indices.Length; i++) od[i * cols + indices[i]] = gd[i];
    }

    public void AdamStep(Tensor parameter, Tensor grad, Tensor m, Tensor v, in AdamStepArgs args) =>
        FusedAdam.Step(A(StorageOf(parameter)), A(StorageOf(grad)), A(StorageOf(m)), A(StorageOf(v)), args, Vector.IsHardwareAccelerated);

    static NotSupportedException NoKernel(OpKind op) => new($"The CPU has no kernel for {op.Label} ({op.Id}).");
}

/// <summary>The fused Adam loop. The SIMD body runs the scalar loop's operations in its order, so both give the same bits.</summary>
internal static class FusedAdam
{
    public static void Step(float[] w, float[] g, float[] m, float[] v, in AdamStepArgs a, bool simd)
    {
        float bias1 = a.BiasCorrection1, bias2 = a.BiasCorrection2;
        int j = 0;
        if (simd && a.WeightDecay == 0f)
        {
            int width = Vector<float>.Count;
            Vector<float> b1 = new(a.Beta1), c1 = new(1f - a.Beta1), b2 = new(a.Beta2), c2 = new(1f - a.Beta2);
            Vector<float> d1 = new(bias1), d2 = new(bias2), lr = new(a.LearningRate), eps = new(a.Epsilon);
            for (; j <= w.Length - width; j += width)
            {
                var gj = new Vector<float>(g, j);
                var mj = b1 * new Vector<float>(m, j) + c1 * gj;
                var vj = b2 * new Vector<float>(v, j) + c2 * gj * gj;
                mj.CopyTo(m, j);
                vj.CopyTo(v, j);
                var mHat = mj / d1;
                var vHat = vj / d2;
                (new Vector<float>(w, j) - lr * mHat / (Vector.SquareRoot(vHat) + eps)).CopyTo(w, j);
            }
        }
        for (; j < w.Length; j++)
        {
            float gj = g[j];
            if (a.WeightDecay != 0f && !a.Decoupled) gj += a.WeightDecay * w[j];
            m[j] = a.Beta1 * m[j] + (1f - a.Beta1) * gj;
            v[j] = a.Beta2 * v[j] + (1f - a.Beta2) * gj * gj;
            float mHat = m[j] / bias1;
            float vHat = v[j] / bias2;
            if (a.Decoupled && a.WeightDecay != 0f) w[j] -= a.LearningRate * a.WeightDecay * w[j];
            w[j] -= a.LearningRate * mHat / (MathF.Sqrt(vHat) + a.Epsilon);
        }
    }
}
