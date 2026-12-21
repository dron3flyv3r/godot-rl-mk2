using System;
using GodotRL.Tensors;

namespace GodotRL.NN.Tracing;

/// <summary>
/// A value in a network while it is traced: the graph input or node that makes it, never numbers. Layers and the
/// operators record nodes on <see cref="Recorder"/>. Using one as a condition is <c>network.data_branch</c>.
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
    /// <summary>The per-row shape, when the recorder knows it (it always does for an input); null before analysis.</summary>
    public Shape? Shape { get; }
    internal TraceRecorder Recorder { get; }

    public static Symbol operator +(Symbol a, Symbol b) => Binary(Ops.Add, a, b);
    public static Symbol operator -(Symbol a, Symbol b) => Binary(Ops.Sub, a, b);
    public static Symbol operator *(Symbol a, Symbol b) => Binary(Ops.Mul, a, b);
    public static Symbol operator /(Symbol a, Symbol b) => Binary(Ops.Div, a, b);

    public static bool operator true(Symbol value) => throw TraceRecorder.DataBranch(value);
    public static bool operator false(Symbol value) => throw TraceRecorder.DataBranch(value);

    /// <summary>One <c>map</c> node: <paramref name="op"/> applied to every value.</summary>
    public Symbol Map(OpKind op) => Recorder.Map(op, this);
    public Symbol Relu() => Map(Ops.Relu);
    public Symbol Tanh() => Map(Ops.Tanh);
    public Symbol Sigmoid() => Map(Ops.Sigmoid);

    /// <summary>One <c>concat</c> node joining the parts along their last axis.</summary>
    public static Symbol Concat(params ReadOnlySpan<Symbol> parts)
    {
        if (parts.Length == 0) throw new ArgumentException("Concat needs at least one part.", nameof(parts));
        return parts[0].Recorder.Concat(parts);
    }

    static Symbol Binary(OpKind op, Symbol a, Symbol b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return a.Recorder.Binary(op, a, b);
    }

    public override string ToString() => Node;
}
