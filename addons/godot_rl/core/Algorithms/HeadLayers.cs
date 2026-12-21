using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Keys;
using GodotRL.NN.Graphs;

namespace GodotRL.Algorithms;

/// <summary>
/// The layers that make a graph's heads, by each head's branch: a node the plugin added for a head, and, for each
/// output, the layers with weights found by walking back from it through weightless nodes (ops such as tanh, add or
/// concat). A layer counts only while it feeds that output alone, so a body layer that a script hands to a head, and
/// that another head also reads, stays body.
/// </summary>
internal static class HeadLayers
{
    public static IReadOnlyDictionary<string, BranchGroup> Of(NetworkGraph graph, IReadOnlySet<string> weighted)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(weighted);
        var heads = new Dictionary<string, BranchGroup>(StringComparer.Ordinal);
        foreach (var node in graph.Nodes)
            if (node.Info is { Part: GraphPart.Head } info) heads[node.Id] = info.Branch;
        var reach = OutputsReachedFrom(graph);
        for (int output = 0; output < graph.Outputs.Count; output++)
            foreach (var id in MakersOf(graph, output, reach, weighted))
                heads.TryAdd(id, graph.Outputs[output].Head.Branch);
        return heads;
    }

    static IEnumerable<string> MakersOf(NetworkGraph graph, int output, Dictionary<string, HashSet<int>> reach, IReadOnlySet<string> weighted)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var walk = new Stack<string>();
        walk.Push(graph.Outputs[output].Node);
        while (walk.Count > 0)
        {
            string id = walk.Pop();
            if (!seen.Add(id) || graph.FindNode(id) is not { } node) continue;
            if (!reach.TryGetValue(id, out var reached) || reached.Count != 1 || !reached.Contains(output)) continue;
            if (weighted.Contains(id)) yield return id;
            else foreach (var input in node.Inputs) walk.Push(input);
        }
    }

    /// <summary>For each node, the indices of the outputs it feeds, directly or through other nodes (nodes are in topological order).</summary>
    static Dictionary<string, HashSet<int>> OutputsReachedFrom(NetworkGraph graph)
    {
        var reach = graph.Nodes.ToDictionary(n => n.Id, _ => new HashSet<int>(), StringComparer.Ordinal);
        for (int output = 0; output < graph.Outputs.Count; output++)
            if (reach.TryGetValue(graph.Outputs[output].Node, out var outputs)) outputs.Add(output);
        for (int i = graph.Nodes.Count - 1; i >= 0; i--)
        {
            var node = graph.Nodes[i];
            foreach (var input in node.Inputs)
                if (reach.TryGetValue(input, out var upstream)) upstream.UnionWith(reach[node.Id]);
        }
        return reach;
    }
}
