using System;
using System.Collections.Generic;
using System.Text.Json;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.NN.Layers;
using GodotRL.Tensors;

namespace GodotRL.NN.Graphs;

/// <summary>Role of an emitted node; the editor's simple view is a projection by tags.</summary>
public enum NodeRole : byte { Encoder, Torso, Memory, Head, Join }

/// <summary>Role, branch and stream of a node the template compiler emitted. Not part of the network hash.</summary>
public readonly record struct NodeTag(NodeRole Role, BranchGroup Branch, string? Stream);

/// <summary>One input of a graph: what it reads and its per-sample shape.</summary>
public sealed record GraphInput(string Id, InputSource Source, string Name, Shape Shape);

/// <summary>One layer node: id (the weight path prefix), layer type, settings and input node ids.</summary>
public sealed record GraphNode(string Id, LayerType Layer, LayerSettings Settings, IReadOnlyList<string> Inputs, NodeTag? Tag = null);

/// <summary>Which node provides a head.</summary>
public sealed record GraphOutput(Head Head, string Node);

/// <summary>
/// A network as data: inputs, layer nodes in topological order, outputs by head. Its canonical JSON is the
/// stored form, the <c>graph</c> section of a .rlmodel, and the source of the network hash.
/// </summary>
public sealed class NetworkGraph
{
    public static readonly DiagnosticCode MissingHead = new("network.missing_head");
    public static readonly DiagnosticCode BadNode = new("network.bad_node");
    public const int GraphVersion = 1;

    public NetworkGraph(IReadOnlyList<GraphInput> inputs, IReadOnlyList<GraphNode> nodes, IReadOnlyList<GraphOutput> outputs)
    {
        Inputs = inputs;
        Nodes = nodes;
        Outputs = outputs;
    }

    public IReadOnlyList<GraphInput> Inputs { get; }
    public IReadOnlyList<GraphNode> Nodes { get; }
    public IReadOnlyList<GraphOutput> Outputs { get; }

    public GraphOutput? FindOutput(Head head) => throw new NotImplementedException();

    /// <summary>Shapes and parameter counts per node; every declared head present.</summary>
    public void Analyze(IReadOnlyList<Head> heads, DiagnosticList diagnostics) => throw new NotImplementedException();

    /// <summary>Hash of the canonical JSON without tags: the network part of a policy signature.</summary>
    public string Hash() => throw new NotImplementedException();
    public string Summary() => throw new NotImplementedException();

    /// <summary>Canonical JSON. <paramref name="weights"/>, when given, writes each parameter's block reference.</summary>
    public void WriteJson(Utf8JsonWriter w, IReadOnlyDictionary<string, (int Offset, int Count)>? weights = null) => throw new NotImplementedException();
    /// <summary>File boundary: layer ids resolve through the layer catalog here.</summary>
    public static NetworkGraph ReadJson(JsonElement json, DiagnosticList diagnostics) => throw new NotImplementedException();
}
