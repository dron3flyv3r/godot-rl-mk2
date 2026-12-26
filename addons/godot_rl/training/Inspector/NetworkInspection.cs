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
/// A tool class: the real editor says of any other that it cannot be made, as it does before the first C# build.
/// </summary>
[Tool]
public partial class NetworkInspection : RefCounted
{
    /// <summary>How the editor reaches this type: its script and its method.</summary>
    [GdMirror("res://addons/godot_rl/editor/network/network_inspection.gd", Member = "RLBridge")]
    public static class Bridge
    {
        public const string Script = "res://addons/godot_rl/training/Inspector/NetworkInspection.cs";
        public const string Method = nameof(Analyze);
        public const string Trace = nameof(NetworkInspection.Trace);
    }

    /// <summary>The answer's keys.</summary>
    [GdMirror("res://addons/godot_rl/editor/network/network_inspection.gd", Member = "RLKeys")]
    public static class Keys
    {
        public const string Nodes = "nodes";
        public const string Layer = "layer";
        public const string Summary = "summary";
        public const string Shape = "shape";
        public const string Parameters = "parameters";
        /// <summary>Each trainable parameter's shape, by its name in the layer, in the layer's order.</summary>
        public const string Weights = "weights";
        public const string State = "state";
        public const string Hash = "hash";
        public const string Problems = "problems";
        /// <summary>A dimension without a fixed size.</summary>
        public const int VariableDim = -1;
    }

    /// <summary>The answer of <see cref="Trace"/>, the form <c>NetworkReader.of_trace</c> reads.</summary>
    [GdMirror("res://addons/godot_rl/editor/network/network_reader.gd", Member = "RLTraceKeys")]
    public static class TraceKeys
    {
        public const string Graph = "graph";
        /// <summary>The network hash the run's model will have (its exported graph's, as <c>signature.network</c>).</summary>
        public const string Hash = "hash";
        public const string Script = "script";
        public const string Description = "description";
        public const string Renames = "renames";
        /// <summary>Where each observation key comes from (<see cref="DeclaredObservation.Sources"/>); no part of the graph or its hash.</summary>
        public const string Sources = "sources";
        public const string Actions = "actions";
        public const string From = "from";
        public const string To = "to";
        public const string Error = "error";
        public const string Code = "code";
        public const string Message = "message";
        public const string Path = "path";
        public const string File = "file";
        public const string Line = "line";
    }

    /// <summary>
    /// The network <paramref name="behavior"/> trains with, traced as a run would trace it from what the agents below
    /// <paramref name="root"/> declare, with <paramref name="algorithm"/> (the config in force, or null): the
    /// <see cref="TraceKeys"/> form; <c>{}</c> when no agent plays the behavior.
    /// </summary>
    public Godot.Collections.Dictionary Trace(Node root, Resource behavior, Resource? algorithm) =>
        BehaviorNetworkTrace.Of(root, behavior, algorithm);

    /// <summary>
    /// <c>{nodes: {id: {layer, summary, shape, parameters, weights, state}}, hash, problems}</c> for the canonical graph JSON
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
        if (report is { Parameters.Count: > 0 })
        {
            var weights = new Godot.Collections.Dictionary();
            foreach (var parameter in report.Parameters) weights[parameter.Name] = DimsOf(parameter.Shape);
            described[Keys.Weights] = weights;
        }
        return described;
    }

    static int[] DimsOf(Shape shape)
    {
        var dims = new int[shape.Rank];
        for (int i = 0; i < dims.Length; i++) dims[i] = shape.Dims[i].IsFixed ? shape.Dims[i].Size : Keys.VariableDim;
        return dims;
    }
}
