using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using GodotRL.NN.Tracing;
using GodotRL.Tensors;

namespace GodotRL.NN.Networks;

/// <summary>
/// Linear layers of the given widths, each followed by <see cref="Activation"/>: one node per hidden layer
/// (<c>layers.0</c>, <c>layers.1</c>, …), the activation inside each linear's settings. Its default activation is ReLU.
/// </summary>
/// <example><code>_torso = new([128, 128]);</code></example>
public sealed class Mlp : SymbolModule
{
    public Mlp(IReadOnlyList<int> widths, OpKind? activation = null,
               [CallerFilePath] string callerFile = "", [CallerLineNumber] int callerLine = 0)
    {
        ArgumentNullException.ThrowIfNull(widths);
        Activation = activation ?? Ops.Relu;
        Layers = widths.Select(units => new Linear(units, Activation, callerFile: callerFile, callerLine: callerLine)).ToArray();
    }

    public OpKind Activation { get; }
    public IReadOnlyList<Linear> Layers { get; }

    protected override Symbol Compute(Symbol x)
    {
        foreach (var layer in Layers) x = layer.Forward(x);
        return x;
    }
}
