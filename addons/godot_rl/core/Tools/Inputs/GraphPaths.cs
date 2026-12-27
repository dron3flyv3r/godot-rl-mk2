using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.NN.Graphs;

namespace GodotRL.Tools;

/// <summary>Which nodes of a graph pass a layer's units on, and where a node's grid comes from.</summary>
internal static class GraphPaths
{
    /// <summary>The node, and every activation, normalization or pool its values go through before a layer mixes them.</summary>
    public static IReadOnlyList<string> WithUnitsOf(NetworkGraph graph, string node)
    {
        var found = new List<string> { node };
        foreach (var next in graph.Nodes)
            if (next.Layer.KeepsUnits && SourceOf(graph, next) is { } source && found.Contains(source)) found.Add(next.Id);
        return found;
    }

    /// <summary>The one input that is not a stored value (a normalizer's mean is one); null when there are several, or none.</summary>
    public static string? SourceOf(NetworkGraph graph, GraphNode node)
    {
        var sources = node.Inputs.Where(input => graph.FindNode(input) is not { Inputs.Count: 0 }).Take(2).ToArray();
        return sources.Length == 1 ? sources[0] : null;
    }

    /// <summary>Whether what the node gives depends on what the network remembers.</summary>
    public static bool ReadsMemory(NetworkGraph graph, string node)
    {
        var remembering = new HashSet<string>(StringComparer.Ordinal);
        foreach (var next in graph.Nodes)
            if (next.Layer.IsRecurrent || next.Inputs.Any(remembering.Contains)) remembering.Add(next.Id);
        return remembering.Contains(node);
    }
}
