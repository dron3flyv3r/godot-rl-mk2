using System.Text.Json;
using Godot;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.NN.Graphs;
using GodotRL.NN.Layers;
using GodotRL.Tensors;

namespace GodotRL;

/// <summary>
/// What the editor's network view shows about a graph beyond the graph itself: each node's layer name, output shape,
/// parameter count and state size, found by the core's own analysis (<see cref="NetworkGraph.Reports"/>), and the
/// network hash. The view reads stored graphs (a <c>.rlmodel</c> header) and traced ones the same way. Loaded by the
/// editor's GDScript by its script path (<see cref="Bridge"/>), like <see cref="ConfigInspection"/>.
/// </summary>
public partial class NetworkInspection : RefCounted
{
    /// <summary>How the editor reaches this type: its script and its method.</summary>
    [GdMirror("res://addons/godot_rl/editor/network/network_inspection.gd", Member = "Bridge")]
    public static class Bridge
    {
        public const string Script = "res://addons/godot_rl/training/Inspector/NetworkInspection.cs";
        public const string Method = nameof(Analyze);
    }

    /// <summary>The answer's keys.</summary>
    [GdMirror("res://addons/godot_rl/editor/network/network_inspection.gd", Member = "Keys")]
    public static class Keys
    {
        public const string Nodes = "nodes";
        public const string Layer = "layer";
        public const string Summary = "summary";
        public const string Shape = "shape";
        public const string Parameters = "parameters";
        public const string State = "state";
        public const string Hash = "hash";
        public const string Problems = "problems";
        /// <summary>A dimension without a fixed size.</summary>
        public const int VariableDim = -1;
    }

    /// <summary>
    /// <c>{nodes: {id: {layer, summary, shape, parameters, state}}, hash, problems}</c> for the canonical graph JSON
    /// <paramref name="graphJson"/>. A node the analysis could not size has no <c>shape</c>; problems are the
    /// <c>RLDiagnostic.from_dict</c> forms.
    /// </summary>
    public Godot.Collections.Dictionary Analyze(string graphJson)
    {
        var diagnostics = new DiagnosticList();
        var answer = new Godot.Collections.Dictionary { [Keys.Nodes] = new Godot.Collections.Dictionary(), [Keys.Hash] = "" };
        var graph = Read(graphJson, diagnostics);
        if (graph is not null)
        {
            var reports = graph.Reports(diagnostics);
            var nodes = new Godot.Collections.Dictionary();
            foreach (var node in graph.Nodes)
                nodes[node.Id] = Describe(node, reports.TryGetValue(node.Id, out var report) ? report : null);
            answer[Keys.Nodes] = nodes;
            answer[Keys.Hash] = graph.Hash();
        }
        answer[Keys.Problems] = EditorProblems.Of(diagnostics);
        return answer;
    }

    static NetworkGraph? Read(string graphJson, DiagnosticList diagnostics)
    {
        try
        {
            using var document = JsonDocument.Parse(graphJson);
            var graph = NetworkGraph.ReadJson(document.RootElement, diagnostics);
            return diagnostics.HasErrors ? null : graph;
        }
        catch (JsonException e)
        {
            diagnostics.Error(NetworkGraph.BadNode, "graph", "The graph is not JSON: " + e.Message);
            return null;
        }
    }

    static Godot.Collections.Dictionary Describe(NN.Graphs.GraphNode node, LayerReport? report)
    {
        var described = new Godot.Collections.Dictionary
        {
            [Keys.Layer] = node.Layer.Label,
            [Keys.Summary] = report?.Summary ?? node.Layer.Summary(node.Settings),
            [Keys.Parameters] = report?.ParameterCount ?? 0,
            [Keys.State] = report?.StateSize ?? 0,
        };
        if (report?.Output is { } output) described[Keys.Shape] = DimsOf(output);
        return described;
    }

    static int[] DimsOf(Shape shape)
    {
        var dims = new int[shape.Rank];
        for (int i = 0; i < dims.Length; i++) dims[i] = shape.Dims[i].IsFixed ? shape.Dims[i].Size : Keys.VariableDim;
        return dims;
    }
}
