using System;
using GodotRL.Keys;
using GodotRL.NN.Layers;
using GodotRL.Tensors;

namespace GodotRL.NN.Graphs;

/// <summary>The outputs of one graph forward pass, by head. Reused between calls.</summary>
public sealed class GraphOutputs
{
    internal GraphOutputs() { }
    public Tensor this[Head head] => throw new NotImplementedException();
    public bool TryGet(Head head, out Tensor? value) => throw new NotImplementedException();
}

/// <summary>
/// A <see cref="NetworkGraph"/> built into modules (one child per node, keyed by node id, so weight paths
/// are <c>node_id.param</c>). Inputs in graph input order.
/// </summary>
public sealed class GraphNetwork : Module<LayerInputs, GraphOutputs>
{
    public GraphNetwork(NetworkGraph graph) => throw new NotImplementedException();

    public NetworkGraph Graph => throw new NotImplementedException();

    protected override GraphOutputs Compute(LayerInputs inputs, in ForwardContext ctx) => throw new NotImplementedException();
}
