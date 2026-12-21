using System;
using GodotRL.NN.Layers;
using GodotRL.Tensors;

namespace GodotRL.NN.Tracing;

/// <summary>
/// A value in a network while it is traced: the graph input or node that makes it, never numbers. Layers and the
/// operators record nodes on the running trace (<see cref="TraceRecorder.Active"/>), which must be the one that made
/// the value. Its methods are the elementwise and binary ops of the op catalog, named after them as torch names them
/// (<c>x.Abs()</c>, <c>x.Clamp(0, 1)</c>, <c>x.Maximum(y)</c>); a test keeps one per op. Using one as a condition is
/// <c>network.data_branch</c>.
/// </summary>
public sealed class Symbol
{
    internal Symbol(TraceRecorder recorder, string node, Shape? shape)
    {
        Recorder = recorder;
        Node = node;
        Shape = shape;
    }

    /// <summary>The id of the graph input or node that makes this value.</summary>
    public string Node { get; }
    /// <summary>The per-row shape, found as the node is recorded; null when its layer rejects its inputs (the analysis says why).</summary>
    public Shape? Shape { get; }
    /// <summary>The trace that made the value.</summary>
    internal TraceRecorder Recorder { get; }

    public static Symbol operator +(Symbol a, Symbol b) => Binary(Ops.Add, a, b);
    public static Symbol operator -(Symbol a, Symbol b) => Binary(Ops.Sub, a, b);
    public static Symbol operator *(Symbol a, Symbol b) => Binary(Ops.Mul, a, b);
    public static Symbol operator /(Symbol a, Symbol b) => Binary(Ops.Div, a, b);

    public static bool operator true(Symbol value) => throw TraceRecorder.DataBranch(value);
    public static bool operator false(Symbol value) => throw TraceRecorder.DataBranch(value);

    /// <summary>One <c>map</c> node: <paramref name="op"/> applied to every value.</summary>
    public Symbol Map(OpKind op) => TraceRecorder.Active.Map(op, this);

    /// <summary>One <c>map</c> node with its arguments (a clamp's bounds): <c>settings.Op</c> applied to every value.</summary>
    public Symbol Map(MapSettings settings) => TraceRecorder.Active.Map(settings, this);

    /// <summary>One <c>binary</c> node: <paramref name="op"/> of this value and <paramref name="other"/>, broadcasting.</summary>
    public Symbol Binary(OpKind op, Symbol other) => Binary(op, this, other);

    public Symbol Identity() => Map(Ops.Identity);
    public Symbol Relu() => Map(Ops.Relu);
    public Symbol Tanh() => Map(Ops.Tanh);
    public Symbol Sigmoid() => Map(Ops.Sigmoid);
    public Symbol Gelu() => Map(Ops.Gelu);
    public Symbol Silu() => Map(Ops.Silu);
    public Symbol Exp() => Map(Ops.Exp);
    public Symbol Log() => Map(Ops.Log);
    public Symbol Sqrt() => Map(Ops.Sqrt);
    public Symbol Square() => Map(Ops.Square);
    public Symbol Abs() => Map(Ops.Abs);
    /// <summary>Each value times <paramref name="scale"/> plus <paramref name="shift"/>: <c>Affine(-1, 0)</c> negates.</summary>
    public Symbol Affine(float scale, float shift) => Map(new MapSettings(Ops.Affine) { Scale = scale, Shift = shift });
    /// <summary>Each value to the power <paramref name="exponent"/>.</summary>
    public Symbol Pow(float exponent) => Map(new MapSettings(Ops.Pow) { Exponent = exponent });
    /// <summary>Each value limited to [<paramref name="low"/>, <paramref name="high"/>]; <c>Clamp(0)</c> is <c>max(x, 0)</c>.</summary>
    public Symbol Clamp(float low = float.NegativeInfinity, float high = float.PositiveInfinity) => Map(new MapSettings(Ops.Clamp, low, high));

    public Symbol Add(Symbol other) => Binary(Ops.Add, this, other);
    public Symbol Sub(Symbol other) => Binary(Ops.Sub, this, other);
    public Symbol Mul(Symbol other) => Binary(Ops.Mul, this, other);
    public Symbol Div(Symbol other) => Binary(Ops.Div, this, other);
    /// <summary>The smaller of this value and <paramref name="other"/>, value by value.</summary>
    public Symbol Minimum(Symbol other) => Binary(Ops.Minimum, this, other);
    /// <summary>The larger of this value and <paramref name="other"/>, value by value.</summary>
    public Symbol Maximum(Symbol other) => Binary(Ops.Maximum, this, other);

    /// <summary>One <c>flatten</c> node: each row as one flat vector (a grid before a join with the vector).</summary>
    public Symbol Flatten() => TraceRecorder.Active.Op(TraceRecorder.FlattenName, new FlattenSettings(), [this]);

    /// <summary>One <c>concat</c> node joining the parts along their last axis.</summary>
    public static Symbol Concat(params ReadOnlySpan<Symbol> parts)
    {
        if (parts.Length == 0) throw new ArgumentException("Concat needs at least one part.", nameof(parts));
        return TraceRecorder.Active.Concat(parts);
    }

    static Symbol Binary(OpKind op, Symbol a, Symbol b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return TraceRecorder.Active.Binary(op, a, b);
    }

    public override string ToString() => Node;
}
