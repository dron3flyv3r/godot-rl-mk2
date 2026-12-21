using System;
using GodotRL.NN.Graphs;
using GodotRL.NN.Layers;
using GodotRL.NN.Tracing;
using GodotRL.Tensors;

namespace GodotRL.NN.Networks;

/// <summary>
/// One layer in a network script: its settings (output sizes only; input sizes are found when the graph is analyzed),
/// and where it was made. The typed layer classes (<c>Linear</c>, <c>Conv2D</c>, …) are generated from the layer
/// catalog, one per <see cref="LayerType"/> (<see cref="NetworkLayer{TSettings}"/>).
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

    protected sealed override Symbol Compute(Symbol x) => Call(x);

    /// <summary>Records this layer's node on the running trace, reading <paramref name="inputs"/> (none for a constant).</summary>
    public Symbol Call(params ReadOnlySpan<Symbol> inputs) => TraceRecorder.Active.Layer(this, Settings, inputs);

    /// <summary>
    /// The source location a <c>[CallerFilePath]</c>/<c>[CallerLineNumber]</c> pair names, the file as the project names it
    /// (<see cref="SourcePaths"/>); null when the caller gave none.
    /// </summary>
    public static SourceLocation? SourceAt(string file, int line) =>
        string.IsNullOrEmpty(file) ? null : new SourceLocation(SourcePaths.Of(file), line);
}
