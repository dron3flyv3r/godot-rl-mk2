using System;
using System.Collections.Generic;
using GodotRL.NN.Tracing;

namespace GodotRL.NN.Networks;

/// <summary>Modules called in order, each on the last one's output; its children are <c>layers.0</c>, <c>layers.1</c>, ….</summary>
/// <example><code>_eyes = new(new Conv2D(16, 3, 3, strideHeight: 2, strideWidth: 2), Act.Relu, new Flatten());</code></example>
public sealed class Sequential : SymbolModule
{
    public Sequential(params SymbolModule[] layers)
    {
        ArgumentNullException.ThrowIfNull(layers);
        if (Array.IndexOf(layers, null) >= 0) throw new ArgumentException("A sequence has no empty entries.", nameof(layers));
        Layers = layers;
    }

    public IReadOnlyList<SymbolModule> Layers { get; }

    protected override Symbol Compute(Symbol x)
    {
        foreach (var layer in Layers) x = layer.Forward(x);
        return x;
    }
}
