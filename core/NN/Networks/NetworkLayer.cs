using System;
using GodotRL.NN.Graphs;
using GodotRL.NN.Layers;
using GodotRL.NN.Tracing;
using GodotRL.Tensors;

namespace GodotRL.NN.Networks;

/// <summary>
/// One layer in a network script: its settings (output sizes only; input sizes are found when the graph is analyzed),
/// and where it was made. The typed layer classes (<c>Linear</c>, <c>Conv2D</c>, …) are generated from the layer
/// catalog, one per <see cref="LayerType"/>.
/// </summary>
public abstract class NetworkLayer : SymbolModule
{
    protected NetworkLayer(LayerSettings settings, SourceLocation? source)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Settings = settings;
        Source = source;
    }

    public LayerSettings Settings { get; }
    /// <summary>The line that made the layer: what the viewer and an error point at.</summary>
    public SourceLocation? Source { get; }
    /// <summary>An input shape to check against; a mismatch is <c>layer.bad_input</c>. Never needed for the network to work.</summary>
    public Shape? ExpectedInput { get; init; }

    public override Symbol Forward(Symbol x) => Call(x);

    /// <summary>Records this layer's node, reading <paramref name="inputs"/>.</summary>
    public Symbol Call(params ReadOnlySpan<Symbol> inputs)
    {
        if (inputs.Length == 0) throw new ArgumentException("A layer call needs its inputs.", nameof(inputs));
        return inputs[0].Recorder.Layer(this, Settings, inputs);
    }
}
