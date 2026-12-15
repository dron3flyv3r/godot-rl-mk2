using System;
using GodotRL.Keys;
using GodotRL.NN.Layers;
using GodotRL.Tensors;

namespace GodotRL.NN.Graphs;

/// <summary>
/// What one graph forward pass reads: the inputs in graph input order, and for a graph with memory nodes the
/// state [rows, StateSize] and episode starts [rows] (1 resets that row's state).
/// </summary>
public readonly record struct NetworkInputs(LayerInputs Inputs, Tensor? State = null, Tensor? EpisodeStart = null);

/// <summary>The outputs of one graph forward pass, by head, and the next state. Reused between calls.</summary>
public sealed class GraphOutputs
{
    internal GraphOutputs() { }
    public Tensor this[Head head] => throw new NotImplementedException();
    public bool TryGet(Head head, out Tensor? value) => throw new NotImplementedException();
    /// <summary>[rows, StateSize]; null when the graph has no memory nodes.</summary>
    public Tensor? State => throw new NotImplementedException();
}

/// <summary>
/// A <see cref="NetworkGraph"/> built into modules (one child per node, keyed by node id, so weight paths
/// are <c>node_id.param</c>). Inputs in graph input order. Memory nodes (<see cref="LayerType.IsRecurrent"/>,
/// built as <c>RecurrentLayerModule</c>s) each own a slice of the state, in node order.
/// </summary>
public sealed class GraphNetwork : Module<NetworkInputs, GraphOutputs>
{
    public GraphNetwork(NetworkGraph graph) => throw new NotImplementedException();

    public NetworkGraph Graph => throw new NotImplementedException();
    /// <summary>The sum of the memory nodes' state sizes; 0 without any.</summary>
    public int StateSize => throw new NotImplementedException();

    protected override GraphOutputs Compute(NetworkInputs inputs, in ForwardContext ctx) => throw new NotImplementedException();
}
