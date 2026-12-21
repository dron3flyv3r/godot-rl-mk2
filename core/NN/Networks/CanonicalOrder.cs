using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.NN.Graphs;

namespace GodotRL.NN.Networks;

/// <summary>
/// A stream's nodes in an order that depends on the graph alone, not on the order a script happened to record them
/// (GDScript evaluates a call's arguments before its receiver, so a chained <c>set_head</c> records the last head
/// first): depth first from the outputs in the order given, each node after the nodes it reads, in the order it reads
/// them. Nodes no output reads keep their recorded order, after the rest; so does a second node of an id, which
/// <see cref="NodeIdClashes"/> then reports.
/// </summary>
internal static class CanonicalOrder
{
    public static IReadOnlyList<GraphNode> Of(IReadOnlyList<GraphNode> recorded, IEnumerable<string> outputs)
    {
        var byId = new Dictionary<string, GraphNode>(StringComparer.Ordinal);
        foreach (var node in recorded) byId.TryAdd(node.Id, node);
        var ordered = new List<GraphNode>(recorded.Count);
        var placed = new HashSet<string>(StringComparer.Ordinal);
        foreach (string output in outputs) Place(output, byId, placed, ordered);
        ordered.AddRange(recorded.Where(n => !ReferenceEquals(byId[n.Id], n) || placed.Add(n.Id)));
        return ordered;
    }

    static void Place(string root, Dictionary<string, GraphNode> byId, HashSet<string> placed, List<GraphNode> ordered)
    {
        var pending = new Stack<(string Id, bool InputsPlaced)>();
        pending.Push((root, false));
        var entered = new HashSet<string>(StringComparer.Ordinal);
        while (pending.Count > 0)
        {
            var (id, inputsPlaced) = pending.Pop();
            if (placed.Contains(id) || !byId.TryGetValue(id, out var node)) continue;
            if (inputsPlaced)
            {
                placed.Add(id);
                ordered.Add(node);
                continue;
            }
            if (!entered.Add(id)) continue;
            pending.Push((id, true));
            for (int i = node.Inputs.Count - 1; i >= 0; i--) pending.Push((node.Inputs[i], false));
        }
    }
}
