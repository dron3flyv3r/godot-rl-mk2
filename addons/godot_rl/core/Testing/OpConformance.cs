using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Devices;
using GodotRL.Seeding;
using GodotRL.Tensors;

namespace GodotRL.Testing;

/// <summary>Where a case draws an input's values, so finite differences never straddle a kink or leave a domain.</summary>
public enum InputDomain : byte
{
    /// <summary>Uniform in [-1.5, 1.5].</summary>
    Smooth,
    /// <summary>Uniform in [0.5, 2] (log, sqrt, pow, divisors).</summary>
    Positive,
    /// <summary>Distinct values 0.1 apart, offset 0.05 from zero and from every multiple of 0.1 (relu, abs, clamp, max).</summary>
    Grid,
    /// <summary>Distinct values 0.1 apart on the multiples of 0.1: never within 0.05 of a <see cref="Grid"/> value.</summary>
    ShiftedGrid,
}

/// <summary>
/// One op under test: input shapes and domains, how to run the op on tensors, and a double-precision reference
/// over the flat input values.
/// </summary>
public sealed record OpCase(
    OpKind Op,
    int[][] InputShapes,
    InputDomain[] Domains,
    Func<Tensor[], Tensor> Run,
    Func<float[][], double[]> Reference);

/// <summary>A conformance check that failed; the message names the op, the input and the element.</summary>
public sealed class ConformanceFailure(string message) : Exception(message);

/// <summary>Conformance kit for ops: forward against a reference, backward against finite differences, device parity.</summary>
public static class OpConformance
{
    /// <summary>The step of the central differences.</summary>
    const float Step = 1e-2f;

    /// <summary>
    /// Checks a built-in op against its reference case: the forward pass within <see cref="Tolerance.Inference"/>,
    /// the gradient of every input against finite differences within <paramref name="tolerance"/>.
    /// </summary>
    public static void Check(OpKind op, Tolerance tolerance) =>
        Check(BuiltinCases.For(op) ?? throw new ConformanceFailure(
            $"'{op.Id}' has no reference case: write an OpCase for it and call Check(OpCase, Tolerance)."), tolerance);

    /// <summary>Checks <paramref name="c"/> on <see cref="Device.Current"/>.</summary>
    public static void Check(OpCase c, Tolerance tolerance)
    {
        ArgumentNullException.ThrowIfNull(c);
        var rng = new Rng(0x5EED);
        var values = new float[c.InputShapes.Length][];
        for (int i = 0; i < values.Length; i++) values[i] = Draw(c.Domains[i], ShapeUtil.Size(c.InputShapes[i]), rng);

        CheckForward(c, values);
        if (c.Op.Backward is not null) CheckGradients(c, values, tolerance, rng);
    }

    /// <summary>The built-in reference case of <paramref name="op"/>, or null.</summary>
    public static OpCase? CaseFor(OpKind op) => BuiltinCases.For(op);

    static void CheckForward(OpCase c, float[][] values)
    {
        using var _ = Autograd.NoGrad();
        var output = c.Run(Inputs(c, values, requireGrad: false)).ToArray();
        var expected = c.Reference(values);
        if (output.Length != expected.Length)
            throw new ConformanceFailure($"'{c.Op.Id}': {output.Length} outputs, the reference has {expected.Length}.");
        var tolerance = Tolerance.Inference;
        for (int k = 0; k < output.Length; k++)
            if (!tolerance.Close(output[k], (float)expected[k]))
                throw new ConformanceFailure($"'{c.Op.Id}' forward: output {k} is {output[k]}, the reference {expected[k]}.");
    }

    static void CheckGradients(OpCase c, float[][] values, Tolerance tolerance, Rng rng)
    {
        var inputs = Inputs(c, values, requireGrad: true);
        var output = c.Run(inputs);
        var weights = new float[output.Size];
        for (int k = 0; k < weights.Length; k++) weights[k] = rng.NextFloat() * 2f - 1f;
        (output * Tensor.From(output.Device, weights, output.Shape)).Sum().Backward();

        for (int i = 0; i < values.Length; i++)
        {
            var analytic = inputs[i].Grad?.ToArray() ?? new float[values[i].Length];
            for (int j = 0; j < values[i].Length; j++)
            {
                float kept = values[i][j];
                values[i][j] = kept + Step;
                double up = Loss(c, values, weights);
                values[i][j] = kept - Step;
                double down = Loss(c, values, weights);
                values[i][j] = kept;
                float numeric = (float)((up - down) / (2.0 * Step));
                if (!tolerance.Close(analytic[j], numeric))
                    throw new ConformanceFailure(
                        $"'{c.Op.Id}' gradient of input {i}, element {j}: backward gives {analytic[j]}, finite differences {numeric}.");
            }
        }
    }

    static double Loss(OpCase c, float[][] values, float[] weights)
    {
        using var _ = Autograd.NoGrad();
        var output = c.Run(Inputs(c, values, requireGrad: false)).Read();
        double loss = 0;
        for (int k = 0; k < output.Length; k++) loss += (double)weights[k] * output[k];
        return loss;
    }

    static Tensor[] Inputs(OpCase c, float[][] values, bool requireGrad)
    {
        var inputs = new Tensor[values.Length];
        for (int i = 0; i < inputs.Length; i++)
        {
            inputs[i] = Tensor.From(values[i], c.InputShapes[i]);
            inputs[i].RequiresGrad = requireGrad;
        }
        return inputs;
    }

    internal static float[] Draw(InputDomain domain, int count, Rng rng)
    {
        var values = new float[count];
        switch (domain)
        {
            case InputDomain.Smooth:
                for (int k = 0; k < count; k++) values[k] = rng.NextFloat() * 3f - 1.5f;
                break;
            case InputDomain.Positive:
                for (int k = 0; k < count; k++) values[k] = 0.5f + rng.NextFloat() * 1.5f;
                break;
            default:
                var order = new int[count];
                for (int k = 0; k < count; k++) order[k] = k;
                rng.Shuffle(order);
                float offset = domain == InputDomain.Grid ? 0.05f : 0f;
                for (int k = 0; k < count; k++) values[k] = (order[k] - count / 2) * 0.1f + offset;
                break;
        }
        return values;
    }
}

/// <summary>Reference cases of a family of built-in ops, found by <see cref="BuiltinCases"/> (no list to add them to).</summary>
internal interface IBuiltinOpCases
{
    IEnumerable<OpCase> Cases();
}

/// <summary>The reference case of every op in <see cref="Ops"/>.</summary>
internal static class BuiltinCases
{
    static readonly int[] Matrix = [3, 4];
    static readonly Dictionary<OpKind, OpCase> Cases = Build();

    public static OpCase? For(OpKind op) => Cases.GetValueOrDefault(op);

    static Dictionary<OpKind, OpCase> Build()
    {
        var cases = new List<OpCase>
        {
            Map(Ops.Identity, InputDomain.Smooth, x => x),
            Map(Ops.Relu, InputDomain.Grid, x => Math.Max(x, 0)),
            Map(Ops.Tanh, InputDomain.Smooth, Math.Tanh),
            Map(Ops.Sigmoid, InputDomain.Smooth, x => 1 / (1 + Math.Exp(-x))),
            Map(Ops.Gelu, InputDomain.Smooth, x => 0.5 * x * (1 + Math.Tanh(Math.Sqrt(2 / Math.PI) * (x + 0.044715 * x * x * x)))),
            Map(Ops.Silu, InputDomain.Smooth, x => x / (1 + Math.Exp(-x))),
            Map(Ops.Exp, InputDomain.Smooth, Math.Exp),
            Map(Ops.Log, InputDomain.Positive, Math.Log),
            Map(Ops.Sqrt, InputDomain.Positive, Math.Sqrt),
            Map(Ops.Square, InputDomain.Smooth, x => x * x),
            Map(Ops.Abs, InputDomain.Grid, Math.Abs),
            Map(Ops.Affine, InputDomain.Smooth, x => x * 1.5 - 0.25, OpArgs.Affine(1.5f, -0.25f)),
            Map(Ops.Pow, InputDomain.Positive, x => Math.Pow(x, 2.5), OpArgs.Scalar(2.5f)),
            Map(Ops.Clamp, InputDomain.Grid, x => Math.Clamp(x, -0.5, 0.5), OpArgs.Range(-0.5f, 0.5f)),

            Binary(Ops.Add, [4], InputDomain.Smooth, (a, b) => a + b),
            Binary(Ops.Sub, [3, 1], InputDomain.Smooth, (a, b) => a - b),
            Binary(Ops.Mul, [4], InputDomain.Smooth, (a, b) => a * b),
            Binary(Ops.Div, [3, 1], InputDomain.Positive, (a, b) => a / b),
            Binary(Ops.Minimum, Matrix, InputDomain.ShiftedGrid, Math.Min, InputDomain.Grid),
            Binary(Ops.Maximum, Matrix, InputDomain.ShiftedGrid, Math.Max, InputDomain.Grid),

            One(Ops.Sum, Matrix, InputDomain.Smooth, t => t[0].Sum(), x => [Sum(x, 0, x.Length)]),
            One(Ops.SumAxis, Matrix, InputDomain.Smooth, t => t[0].Sum(0),
                x => Columns(x, 3, 4, (col, rows) => { double s = 0; foreach (var v in rows) s += v; return s; })),
            One(Ops.MaxAxis, Matrix, InputDomain.Grid, t => t[0].Max(1),
                x => Rows(x, 3, 4, row => { double m = double.NegativeInfinity; foreach (var v in row) m = Math.Max(m, v); return [m]; })),
            One(Ops.LogSoftmax, Matrix, InputDomain.Smooth, t => t[0].LogSoftmax(),
                x => Rows(x, 3, 4, row =>
                {
                    double max = double.NegativeInfinity, sum = 0;
                    foreach (var v in row) max = Math.Max(max, v);
                    foreach (var v in row) sum += Math.Exp(v - max);
                    var o = new double[row.Length];
                    for (int c = 0; c < o.Length; c++) o[c] = row[c] - max - Math.Log(sum);
                    return o;
                })),

            One(Ops.Reshape, Matrix, InputDomain.Smooth, t => t[0].Reshape(2, 6), Same),
            One(Ops.Transpose, Matrix, InputDomain.Smooth, t => t[0].Transpose(), x =>
            {
                var o = new double[12];
                for (int r = 0; r < 3; r++) for (int c = 0; c < 4; c++) o[c * 3 + r] = x[r * 4 + c];
                return o;
            }),
            One(Ops.BroadcastTo, [4], InputDomain.Smooth, t => t[0].BroadcastTo(3, 4), x =>
            {
                var o = new double[12];
                for (int k = 0; k < 12; k++) o[k] = x[k % 4];
                return o;
            }),
            new(Ops.Concat, [[3, 2], [3, 3]], [InputDomain.Smooth, InputDomain.Smooth], t => Tensor.Concat(t), x =>
            {
                var o = new double[15];
                for (int r = 0; r < 3; r++)
                {
                    for (int c = 0; c < 2; c++) o[r * 5 + c] = x[0][r * 2 + c];
                    for (int c = 0; c < 3; c++) o[r * 5 + 2 + c] = x[1][r * 3 + c];
                }
                return o;
            }),
            One(Ops.SliceLast, [3, 5], InputDomain.Smooth, t => t[0].SliceLast(1, 3), x => Pick(x, 3, 5, [1, 2, 3])),
            One(Ops.GatherColumns, [3, 6], InputDomain.Smooth, t => t[0].GatherColumns([(0, 2), (3, 2)]), x => Pick(x, 3, 6, [0, 1, 3, 4])),
            One(Ops.Gather, Matrix, InputDomain.Smooth, t => t[0].Gather([1, 3, 0]), x => [x[1], x[4 + 3], x[8 + 0]]),
            One(Ops.TakeRows, Matrix, InputDomain.Smooth, t => t[0].TakeRows([2, 0, 2]), x =>
            {
                var o = new double[12];
                int[] rows = [2, 0, 2];
                for (int r = 0; r < 3; r++) for (int c = 0; c < 4; c++) o[r * 4 + c] = x[rows[r] * 4 + c];
                return o;
            }),
            One(Ops.ToDevice, Matrix, InputDomain.Smooth, t => t[0].To(CpuDevice.Instance), Same),
            new(Ops.MatMul, [[3, 4], [4, 2]], [InputDomain.Smooth, InputDomain.Smooth], t => t[0].MatMul(t[1]), x =>
            {
                var o = new double[6];
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 2; c++)
                        for (int k = 0; k < 4; k++) o[r * 2 + c] += (double)x[0][r * 4 + k] * x[1][k * 2 + c];
                return o;
            }),
        };
        foreach (var source in CaseSources()) cases.AddRange(source.Cases());
        var byOp = new Dictionary<OpKind, OpCase>();
        foreach (var c in cases) byOp.Add(c.Op, c);
        return byOp;
    }

    /// <summary>Every <see cref="IBuiltinOpCases"/> class of the core, in name order: an op family's cases live next to it.</summary>
    static IEnumerable<IBuiltinOpCases> CaseSources() =>
        typeof(BuiltinCases).Assembly.GetTypes()
            .Where(t => typeof(IBuiltinOpCases).IsAssignableFrom(t) && t is { IsAbstract: false, IsInterface: false })
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .Select(t => (IBuiltinOpCases)Activator.CreateInstance(t, nonPublic: true)!);

    static OpCase Map(OpKind op, InputDomain domain, Func<double, double> reference, OpArgs args = default) =>
        new(op, [Matrix], [domain], t => t[0].Map(op, args), x =>
        {
            var o = new double[x[0].Length];
            for (int k = 0; k < o.Length; k++) o[k] = reference(x[0][k]);
            return o;
        });

    /// <summary><c>[3, 4] op b</c>, <paramref name="right"/> broadcast against the matrix.</summary>
    static OpCase Binary(OpKind op, int[] right, InputDomain rightDomain, Func<double, double, double> reference,
                         InputDomain leftDomain = InputDomain.Smooth) =>
        new(op, [Matrix, right], [leftDomain, rightDomain], t => Tensor.Binary(op, t[0], t[1]), x =>
        {
            var o = new double[12];
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 4; c++)
                {
                    double b = right.Length == 1 ? x[1][c] : right[1] == 1 ? x[1][r] : x[1][r * 4 + c];
                    o[r * 4 + c] = reference(x[0][r * 4 + c], b);
                }
            return o;
        });

    static OpCase One(OpKind op, int[] shape, InputDomain domain, Func<Tensor[], Tensor> run, Func<float[], double[]> reference) =>
        new(op, [shape], [domain], run, x => reference(x[0]));

    static double[] Same(float[] x)
    {
        var o = new double[x.Length];
        for (int k = 0; k < o.Length; k++) o[k] = x[k];
        return o;
    }

    static double Sum(float[] x, int start, int count)
    {
        double s = 0;
        for (int k = start; k < start + count; k++) s += x[k];
        return s;
    }

    static double[] Rows(float[] x, int rows, int cols, Func<double[], double[]> perRow)
    {
        var o = new List<double>();
        for (int r = 0; r < rows; r++)
        {
            var row = new double[cols];
            for (int c = 0; c < cols; c++) row[c] = x[r * cols + c];
            o.AddRange(perRow(row));
        }
        return o.ToArray();
    }

    static double[] Columns(float[] x, int rows, int cols, Func<int, double[], double> perColumn)
    {
        var o = new double[cols];
        for (int c = 0; c < cols; c++)
        {
            var column = new double[rows];
            for (int r = 0; r < rows; r++) column[r] = x[r * cols + c];
            o[c] = perColumn(c, column);
        }
        return o;
    }

    static double[] Pick(float[] x, int rows, int cols, int[] columns)
    {
        var o = new double[rows * columns.Length];
        for (int r = 0; r < rows; r++)
            for (int k = 0; k < columns.Length; k++) o[r * columns.Length + k] = x[r * cols + columns[k]];
        return o;
    }
}
