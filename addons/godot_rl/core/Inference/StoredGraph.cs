using System;
using System.Collections.Generic;
using System.Text.Json;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.Models;
using GodotRL.NN.Graphs;

namespace GodotRL.Inference;

/// <summary>Kernel graphs of the networks model files hold: the graph's JSON names each node's weight blocks.</summary>
public static class StoredGraph
{
    /// <summary>
    /// The graph of a model header (<paramref name="graphJson"/>) with the file's <paramref name="weights"/>; null, with the
    /// reasons in <paramref name="diagnostics"/>, when it cannot run here.
    /// </summary>
    public static KernelGraph? Read(string graphJson, float[] weights, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(weights);
        ArgumentNullException.ThrowIfNull(diagnostics);
        var found = new DiagnosticList();
        try
        {
            using var document = JsonDocument.Parse(graphJson);
            var blocks = new Dictionary<string, (int Offset, int Count)>(StringComparer.Ordinal);
            var network = NetworkGraph.Read(HeaderJson.Object(document.RootElement, "graph"), blocks);
            var graph = Build(network, blocks, weights, found);
            if (network.FindOutput(Std.Heads.Policy) is null) found.Error(Policy.Mismatch, "graph.outputs", "The graph has no 'policy' output.");
            diagnostics.AddRange(found);
            return found.HasErrors ? null : graph;
        }
        catch (DiagnosticException e)
        {
            diagnostics.AddRange(e.Diagnostics);
            return null;
        }
    }

    /// <summary>Builds the kernels; a weight block no kernel reads is an error.</summary>
    internal static KernelGraph Build(NetworkGraph network, IReadOnlyDictionary<string, (int Offset, int Count)> blocks,
                                      ReadOnlyMemory<float> weights, DiagnosticList diagnostics)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        var graph = new KernelGraph(network, path =>
        {
            if (!blocks.TryGetValue(path, out var block)) return default;
            used.Add(path);
            return weights.Slice(block.Offset, block.Count);
        }, diagnostics);
        foreach (var path in blocks.Keys)
            if (!used.Contains(path)) diagnostics.Error(Policy.Mismatch, "graph.nodes." + path, "No kernel reads these weights.");
        return graph;
    }
}
