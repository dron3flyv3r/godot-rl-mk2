using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.NN.Graphs;
using GodotRL.NN.Layers;
using GodotRL.NN.Networks;
using GodotRL.Tensors;

namespace GodotRL.NN.Tracing;

/// <summary>
/// Records one stream of a trace: graph inputs, then one <see cref="GraphNode"/> per layer call or operator, in call
/// order, each with its <see cref="NodeInfo"/>. Node ids are the stream and the module path with '.' as '_'
/// (<c>actor_torso_layers_0</c>), the weight path prefix.
/// </summary>
public sealed class TraceRecorder
{
    internal const string Owner = "part A (the C# tracer)";

    public TraceRecorder(string stream) => Stream = stream;

    public string Stream { get; }
    public IReadOnlyList<GraphInput> Inputs => throw NotBuilt();
    public IReadOnlyList<GraphNode> Nodes => throw NotBuilt();

    /// <summary>A graph input (an observation key, or the action), shared by every stream that reads it.</summary>
    public Symbol Input(GraphInput input) => throw NotBuilt();

    /// <summary>One node of a layer the network script made, at the layer's module path.</summary>
    public Symbol Layer(NetworkModule owner, LayerSettings settings, ReadOnlySpan<Symbol> inputs) => throw NotBuilt();

    /// <summary>One node the plugin adds (a head), at <paramref name="path"/>.</summary>
    public Symbol Added(string path, LayerSettings settings, ReadOnlySpan<Symbol> inputs, GraphPart part) => throw NotBuilt();

    public Symbol Map(OpKind op, Symbol input) => throw NotBuilt();
    public Symbol Binary(OpKind op, Symbol a, Symbol b) => throw NotBuilt();
    public Symbol Concat(ReadOnlySpan<Symbol> parts) => throw NotBuilt();

    /// <summary>The source line a node gets while a module's call runs (GDScript passes its stack; C# its caller).</summary>
    public IDisposable Calling(NetworkModule module) => throw NotBuilt();

    internal static DiagnosticException DataBranch(Symbol value) => DiagnosticException.Of(TraceCodes.DataBranch, value.Node,
        $"The value of '{value.Node}' was used as a condition; a network is traced before it has values.");

    internal static NotImplementedException NotBuilt() => new($"Not built yet: {Owner}.");
}
