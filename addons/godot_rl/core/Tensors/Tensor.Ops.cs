using System;
using System.Collections.Generic;
using GodotRL.Devices;
using GodotRL.Diagnostics;

namespace GodotRL.Tensors;

public sealed partial class Tensor
{
    // Generic entries: any OpKind, built-in or outside
    public Tensor Map(OpKind op, in OpArgs args = default)
    {
        if (op.Family != OpFamily.Map) throw new ArgumentException($"{op.Label} is not a map op.", nameof(op));
        var device = Device;
        if (!device.Supports(op)) return op.Composite?.Invoke(this) ?? throw MissingOp(device, op);
        var o = NewStorage(device, Size);
        device.Map(op, Storage, o, args);
        return Result(o, _shape, op, args, this);
    }

    public static Tensor Binary(OpKind op, Tensor a, Tensor b)
    {
        if (op.Family != OpFamily.Binary) throw new ArgumentException($"{op.Label} is not a binary op.", nameof(op));
        var device = SameDevice(a, b, op.Label);
        if (!device.Supports(op)) throw MissingOp(device, op);
        if (a.Shape.SequenceEqual(b.Shape))
        {
            var same = NewStorage(device, a.Size);
            if (same.Length > 0) device.Binary(op, a.Storage, a._shape, b.Storage, b._shape, same, a._shape);
            return Result(same, a._shape, op, default, a, b);
        }
        Span<int> shape = stackalloc int[Math.Max(a.Rank, b.Rank)];
        ShapeUtil.Broadcast(a._shape, b._shape, shape);
        var o = NewStorage(device, ShapeUtil.Size(shape));
        if (o.Length > 0) device.Binary(op, a.Storage, a._shape, b.Storage, b._shape, o, shape);
        return PairResultOf(o, shape, op, default, a, b);
    }

    /// <summary>
    /// Runs a Function-family op natively on the inputs' device (<see cref="Device.TryRun"/>) and records it. Null when
    /// the device declines: the caller then composes the op from other ops.
    /// </summary>
    public static Tensor? TryRun(OpKind op, ReadOnlySpan<Tensor> inputs, ReadOnlySpan<int> outputShape, in OpArgs args)
    {
        if (op.Family != OpFamily.Function) throw new ArgumentException($"{op.Label} is not a function op.", nameof(op));
        if (inputs.Length == 0 || inputs.Length > StorageList.Capacity)
            throw new ArgumentException($"A function op takes 1 to {StorageList.Capacity} inputs.", nameof(inputs));
        var device = inputs[0].Device;
        var storages = new StorageList();
        for (int i = 0; i < inputs.Length; i++)
        {
            SameDevice(inputs[0], inputs[i], op.Label);
            storages[i] = inputs[i].Storage;
        }
        var o = NewStorage(device, ShapeUtil.Size(outputShape));
        if (!device.TryRun(op, ((ReadOnlySpan<Storage>)storages)[..inputs.Length], o, args)) return null;
        return outputShape.SequenceEqual(inputs[0]._shape)
            ? Result(o, inputs[0]._shape, op, args, inputs)
            : ManyResultOf(o, outputShape, op, args, inputs);
    }

    [System.Runtime.CompilerServices.InlineArray(Capacity)]
    struct StorageList
    {
        public const int Capacity = 8;
        Storage _element;
    }

    static DiagnosticException MissingOp(Device device, OpKind op) =>
        DiagnosticException.Of(Device.MissingOp, op.Id, $"{device} has no kernel for {op.Label} and the op has no composite.");

    // Map
    public Tensor Neg() => Affine(-1f, 0f);
    public Tensor Exp() => Map(Ops.Exp);
    public Tensor Log() => Map(Ops.Log);
    public Tensor Sqrt() => Map(Ops.Sqrt);
    public Tensor Square() => Map(Ops.Square);
    public Tensor Abs() => Map(Ops.Abs);
    public Tensor Tanh() => Map(Ops.Tanh);
    public Tensor Sigmoid() => Map(Ops.Sigmoid);
    public Tensor Relu() => Map(Ops.Relu);
    public Tensor Gelu() => Map(Ops.Gelu);
    public Tensor Silu() => Map(Ops.Silu);
    public Tensor Pow(float exponent) => Map(Ops.Pow, OpArgs.Scalar(exponent));

    public Tensor Clamp(float min, float max)
    {
        if (min > max) throw new ArgumentException($"Clamp: min {min} is above max {max}.");
        return Map(Ops.Clamp, OpArgs.Range(min, max));
    }

    public Tensor Affine(float scale, float shift) => Map(Ops.Affine, OpArgs.Affine(scale, shift));

    // Binary (broadcasting)
    public Tensor Minimum(Tensor other) => Binary(Ops.Minimum, this, other);
    public Tensor Maximum(Tensor other) => Binary(Ops.Maximum, this, other);
    public static Tensor operator +(Tensor a, Tensor b) => Binary(Ops.Add, a, b);
    public static Tensor operator -(Tensor a, Tensor b) => Binary(Ops.Sub, a, b);
    public static Tensor operator *(Tensor a, Tensor b) => Binary(Ops.Mul, a, b);
    public static Tensor operator /(Tensor a, Tensor b) => Binary(Ops.Div, a, b);
    public static Tensor operator +(Tensor a, float s) => a.Affine(1f, s);
    public static Tensor operator +(float s, Tensor a) => a.Affine(1f, s);
    public static Tensor operator -(Tensor a, float s) => a.Affine(1f, -s);
    public static Tensor operator -(float s, Tensor a) => a.Affine(-1f, s);
    public static Tensor operator *(Tensor a, float s) => a.Affine(s, 0f);
    public static Tensor operator *(float s, Tensor a) => a.Affine(s, 0f);
    public static Tensor operator /(Tensor a, float s) => a.Affine(1f / s, 0f);
    public static Tensor operator /(float s, Tensor a) => a.Pow(-1f) * s;
    public static Tensor operator -(Tensor a) => a.Affine(-1f, 0f);

    // Reduce
    public Tensor Sum()
    {
        var device = Device;
        var o = NewStorage(device, 1);
        device.SumAll(Storage, o);
        return Result(o, Array.Empty<int>(), Ops.Sum, default, this);
    }

    public Tensor Sum(int axis, bool keepDim = false)
    {
        axis = ShapeUtil.NormalizeAxis(axis, Rank);
        var (outer, n, inner) = ShapeUtil.Split(_shape, axis);
        var device = Device;
        var o = NewStorage(device, outer * inner);
        device.SumAxis(Storage, outer, n, inner, o);
        Span<int> shape = stackalloc int[Rank];
        int rank = ShapeUtil.ReduceShape(_shape, axis, keepDim, shape);
        return ResultOf(o, shape[..rank], Ops.SumAxis, OpArgs.Axis(axis, keepDim), this);
    }

    public Tensor Mean() => Sum() * (1f / Size);
    public Tensor Mean(int axis, bool keepDim = false) => Sum(axis, keepDim) * (1f / SizeOf(axis));

    /// <summary>Maximum along an axis; the gradient goes to the first maximum.</summary>
    public Tensor Max(int axis, bool keepDim = false)
    {
        axis = ShapeUtil.NormalizeAxis(axis, Rank);
        var (outer, n, inner) = ShapeUtil.Split(_shape, axis);
        if (n == 0) throw new InvalidOperationException("Max over an empty axis.");
        var device = Device;
        var o = NewStorage(device, outer * inner);
        var arg = NewStorage(device, outer * inner);
        device.MaxAxis(Storage, outer, n, inner, o, arg);
        Span<int> shape = stackalloc int[Rank];
        shape[0] = outer * inner;
        var positions = Wrap(arg, (ReadOnlySpan<int>)shape[..1]);
        int rank = ShapeUtil.ReduceShape(_shape, axis, keepDim, shape);
        return ResultKeepingOf(o, shape[..rank], Ops.MaxAxis, OpArgs.Axis(axis, keepDim), this, positions);
    }

    /// <summary>Over the last axis: <c>(x − max) − log Σ exp(x − max)</c>, the sum in double.</summary>
    public Tensor LogSoftmax()
    {
        if (Rank == 0) throw new InvalidOperationException("LogSoftmax needs at least one axis.");
        int cols = _shape[^1];
        if (cols == 0) throw new InvalidOperationException("LogSoftmax over an empty axis.");
        var device = Device;
        var o = NewStorage(device, Size);
        device.LogSoftmax(Storage, Size / cols, cols, o);
        return Result(o, _shape, Ops.LogSoftmax, default, this);
    }

    public Tensor Softmax() => LogSoftmax().Exp();

    // Shape
    /// <summary>The same values in a new shape (one axis may be -1); shares storage.</summary>
    public Tensor Reshape(params ReadOnlySpan<int> shape)
    {
        Span<int> s = stackalloc int[shape.Length];
        shape.CopyTo(s);
        int infer = -1, known = 1;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == -1)
            {
                if (infer >= 0) throw new ArgumentException("Reshape: only one axis can be -1.");
                infer = i;
            }
            else if (s[i] < 0) throw new ArgumentException($"Reshape: invalid axis size {s[i]}.");
            else known *= s[i];
        }
        if (infer >= 0)
        {
            if (known == 0 || Size % known != 0)
                throw new ArgumentException($"Reshape: cannot infer -1 for {Size} values into {ShapeUtil.Format(shape)}.");
            s[infer] = Size / known;
        }
        if (ShapeUtil.Size(s) != Size)
            throw new ArgumentException($"Reshape: {ShapeUtil.Format(_shape)} ({Size} values) cannot become {ShapeUtil.Format(s)}.");
        return ResultOf(Storage, s, Ops.Reshape, default, this);
    }

    public Tensor Transpose()
    {
        RequireRank(2, "Transpose");
        int r = _shape[0], c = _shape[1];
        var device = Device;
        var o = NewStorage(device, Size);
        device.Transpose(Storage, r, c, o);
        return ResultOf(o, stackalloc int[] { c, r }, Ops.Transpose, default, this);
    }

    public Tensor BroadcastTo(params ReadOnlySpan<int> shape)
    {
        Span<int> broadcast = stackalloc int[Math.Max(Rank, shape.Length)];
        ShapeUtil.Broadcast(_shape, shape, broadcast);
        if (!broadcast.SequenceEqual(shape))
            throw new ArgumentException($"BroadcastTo: {ShapeUtil.Format(_shape)} cannot be broadcast to {ShapeUtil.Format(shape)}.");
        var device = Device;
        var o = NewStorage(device, ShapeUtil.Size(shape));
        if (o.Length > 0) device.Broadcast(Storage, _shape, o, shape);
        return ResultOf(o, shape, Ops.BroadcastTo, default, this);
    }

    /// <summary>Columns [start, start + count) of the last axis.</summary>
    public Tensor SliceLast(int start, int count)
    {
        if (Rank == 0) throw new InvalidOperationException("SliceLast needs at least one axis.");
        int cols = _shape[^1];
        if (start < 0 || count < 0 || start + count > cols)
            throw new ArgumentOutOfRangeException(nameof(start), $"SliceLast: [{start}, {start + count}) is outside 0..{cols}.");
        int rows = Size / Math.Max(cols, 1);
        var device = Device;
        var o = NewStorage(device, rows * count);
        if (count > 0) device.CopyBlock(Storage, o, rows, count, cols, start, count, 0, accumulate: false);
        Span<int> outShape = stackalloc int[Rank];
        _shape.CopyTo(outShape);
        outShape[^1] = count;
        return ResultOf(o, outShape, Ops.SliceLast, OpArgs.Slice(start, count), this);
    }

    /// <summary>Column ranges of the last axis, joined in order. Keeps <paramref name="ranges"/> for the backward pass: do not change it.</summary>
    public Tensor GatherColumns((int Offset, int Count)[] ranges)
    {
        if (Rank == 0) throw new InvalidOperationException("GatherColumns needs at least one axis.");
        int cols = _shape[^1], total = 0;
        foreach (var (offset, count) in ranges)
        {
            if (offset < 0 || count < 0 || offset + count > cols)
                throw new ArgumentOutOfRangeException(nameof(ranges), $"GatherColumns: [{offset}, {offset + count}) is outside 0..{cols}.");
            total += count;
        }
        int rows = Size / Math.Max(cols, 1);
        var device = Device;
        var o = NewStorage(device, rows * total);
        int at = 0;
        foreach (var (offset, count) in ranges)
        {
            if (count > 0) device.CopyBlock(Storage, o, rows, count, cols, offset, total, at, accumulate: false);
            at += count;
        }
        Span<int> outShape = stackalloc int[Rank];
        _shape.CopyTo(outShape);
        outShape[^1] = total;
        return ResultOf(o, outShape, Ops.GatherColumns, OpArgs.Columns(ranges), this);
    }

    /// <summary>One column per row: <c>[rows, cols]</c> with one index per row → <c>[rows]</c>. Keeps <paramref name="indices"/>: do not change it.</summary>
    public Tensor Gather(int[] indices)
    {
        RequireRank(2, "Gather");
        int rows = _shape[0], cols = _shape[1];
        if (indices.Length != rows) throw new ArgumentException($"Gather: {rows} indices are needed, not {indices.Length}.");
        foreach (int index in indices)
            if ((uint)index >= (uint)cols) throw new IndexOutOfRangeException($"Gather: index {index} is outside 0..{cols - 1}.");
        var device = Device;
        var o = NewStorage(device, rows);
        device.Gather(Storage, indices, cols, o);
        return ResultOf(o, stackalloc int[] { rows }, Ops.Gather, OpArgs.Rows(indices), this);
    }

    /// <summary>
    /// <see cref="Gather(int[])"/> by indices stored as values (discrete actions in a step table): one per row,
    /// <c>[rows]</c> or <c>[rows, 1]</c>, rounded. Inside an arena scope the index array is rented from it.
    /// </summary>
    public Tensor Gather(Tensor indices)
    {
        ArgumentNullException.ThrowIfNull(indices);
        RequireRank(2, "Gather");
        int rows = _shape[0];
        bool oneColumn = indices.Rank == 1 || (indices.Rank == 2 && indices.SizeOf(1) == 1);
        if (!oneColumn || indices.Size != rows)
            throw new ArgumentException($"Gather: {rows} indices are needed, [{rows}] or [{rows}, 1]; got {ShapeUtil.Format(indices._shape)}.", nameof(indices));
        var values = indices.Read();
        var choices = TensorArena.Current is { } arena ? arena.RentIndices(rows) : new int[rows];
        for (int r = 0; r < rows; r++) choices[r] = (int)MathF.Round(values[r]);
        return Gather(choices);
    }

    /// <summary>Rows of the first axis in this order (a row may repeat). Keeps <paramref name="rows"/>: do not change it.</summary>
    public Tensor TakeRows(int[] rows)
    {
        if (Rank == 0) throw new InvalidOperationException("TakeRows needs at least one axis.");
        int n = _shape[0], width = n == 0 ? 0 : Size / n;
        foreach (int r in rows)
            if ((uint)r >= (uint)n) throw new IndexOutOfRangeException($"TakeRows: row {r} is outside 0..{n - 1}.");
        var device = Device;
        var o = NewStorage(device, rows.Length * width);
        for (int i = 0; i < rows.Length && width > 0; i++)
            device.CopyBlock(Storage, o, 1, width, 0, rows[i] * width, 0, i * width, accumulate: false);
        Span<int> outShape = stackalloc int[Rank];
        _shape.CopyTo(outShape);
        outShape[0] = rows.Length;
        return ResultOf(o, outShape, Ops.TakeRows, OpArgs.Rows(rows), this);
    }

    /// <summary>Concatenates along the last axis.</summary>
    public static Tensor Concat(IReadOnlyList<Tensor> parts)
    {
        if (parts.Count == 0) throw new ArgumentException("Concat needs at least one tensor.");
        var first = parts[0];
        if (first.Rank == 0) throw new ArgumentException("Concat needs tensors with at least one axis.");
        int rows = first.Size / Math.Max(first._shape[^1], 1), totalCols = 0;
        for (int i = 0; i < parts.Count; i++)
        {
            var p = parts[i];
            if (p.Rank != first.Rank) throw new ArgumentException("Concat: every tensor must have the same rank.");
            for (int d = 0; d < first.Rank - 1; d++)
                if (p._shape[d] != first._shape[d])
                    throw new ArgumentException($"Concat: shapes {ShapeUtil.Format(first._shape)} and {ShapeUtil.Format(p._shape)} differ outside the last axis.");
            SameDevice(first, p, "Concat");
            totalCols += p._shape[^1];
        }
        var device = first.Device;
        var o = NewStorage(device, rows * totalCols);
        int offset = 0;
        for (int i = 0; i < parts.Count; i++)
        {
            var p = parts[i];
            int c = p._shape[^1];
            if (c > 0) device.CopyBlock(p.Storage, o, rows, c, c, 0, totalCols, offset, accumulate: false);
            offset += c;
        }
        Span<int> outShape = stackalloc int[first.Rank];
        first._shape.CopyTo(outShape);
        outShape[^1] = totalCols;
        var inputs = parts as Tensor[] ?? [.. parts];
        return ManyResultOf(o, outShape, Ops.Concat, default, inputs);
    }

    // Linear
    /// <summary><c>[m, k] · [k, n] → [m, n]</c>.</summary>
    public Tensor MatMul(Tensor other)
    {
        RequireRank(2, "MatMul");
        other.RequireRank(2, "MatMul");
        int m = _shape[0], k = _shape[1], n = other._shape[1];
        if (other._shape[0] != k)
            throw new ArgumentException($"MatMul: shapes {ShapeUtil.Format(_shape)} and {ShapeUtil.Format(other._shape)} do not line up.");
        var device = SameDevice(this, other, "MatMul");
        var o = NewStorage(device, m * n);
        device.MatMul(Storage, other.Storage, o, m, k, n, transposeA: false, transposeB: false);
        return PairResultOf(o, stackalloc int[] { m, n }, Ops.MatMul, default, this, other);
    }

    void RequireRank(int rank, string op)
    {
        if (Rank != rank) throw new ArgumentException($"{op} needs a rank-{rank} tensor; the shape is {ShapeUtil.Format(_shape)}.");
    }

    // Helpers for backward rules (run under NoGrad)
    /// <summary>Sums a broadcast gradient back down to <paramref name="target"/>.</summary>
    internal static Tensor ReduceToShape(Tensor g, int[] target)
    {
        if (g.Shape.SequenceEqual(target)) return g;
        var device = g.Device;
        var o = NewStorage(device, ShapeUtil.Size(target));
        device.ReduceToShape(g.Storage, g._shape, o, target);
        return Wrap(o, target);
    }

    /// <summary>Repeats <paramref name="g"/>, reduced over <paramref name="axis"/>, back to <paramref name="shape"/>.</summary>
    internal static Tensor ExpandAxis(Tensor g, int[] shape, int axis)
    {
        Span<int> kept = stackalloc int[shape.Length];
        shape.CopyTo(kept);
        kept[axis] = 1;
        var o = NewStorage(g.Device, ShapeUtil.Size(shape));
        g.Device.Broadcast(g.Storage, kept, o, shape);
        return Wrap(o, shape);
    }
}
