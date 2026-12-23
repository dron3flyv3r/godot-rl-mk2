using System;
using System.Buffers;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using GodotRL.NN.Graphs;

namespace GodotRL.Models.Renaming;

/// <summary>
/// How a saved graph differs from a traced one, by node: paths the script has and the save lacks (<see cref="Missing"/>),
/// paths only the save has (<see cref="Extra"/>), nodes of one id whose layer or settings differ or that read other
/// nodes (beyond the missing and extra ones: <see cref="Changed"/>), and whether the graph inputs or the heads differ. Paths come from each node's info, else its id.
/// </summary>
internal sealed record GraphDifference(
    IReadOnlyList<string> Missing,
    IReadOnlyList<string> Extra,
    IReadOnlyList<string> Changed,
    bool InputsDiffer,
    bool HeadsDiffer)
{
    public static GraphDifference Of(NetworkGraph saved, NetworkGraph traced)
    {
        var savedNodes = ById(saved);
        var tracedNodes = ById(traced);
        var missing = traced.Nodes.Where(n => !savedNodes.ContainsKey(n.Id)).Select(PathOf);
        var extra = saved.Nodes.Where(n => !tracedNodes.ContainsKey(n.Id)).Select(PathOf);
        var changed = traced.Nodes.Where(n => savedNodes.TryGetValue(n.Id, out var old) && IsChanged(old, n, savedNodes, tracedNodes)).Select(PathOf);
        return new GraphDifference(Distinct(missing), Distinct(extra), Distinct(changed),
            !saved.Inputs.SequenceEqual(traced.Inputs), !SameHeads(saved, traced, id => id));
    }

    /// <summary>
    /// Saved and traced nodes pairwise, in graph order, when the two are the same network under other names: same
    /// inputs, each node the same layer and settings reading the same (paired) nodes, the same heads on paired nodes. Null
    /// when they differ otherwise, or not at all.
    /// </summary>
    public static IReadOnlyList<(GraphNode Saved, GraphNode Traced)>? Moves(NetworkGraph saved, NetworkGraph traced)
    {
        if (saved.Nodes.Count != traced.Nodes.Count || !saved.Inputs.SequenceEqual(traced.Inputs)) return null;
        var paired = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var input in saved.Inputs) paired[input.Id] = input.Id;
        string Paired(string id) => paired.TryGetValue(id, out var to) ? to : "";
        var moves = new List<(GraphNode, GraphNode)>();
        for (int i = 0; i < saved.Nodes.Count; i++)
        {
            var (a, b) = (saved.Nodes[i], traced.Nodes[i]);
            if (!Same(a, b, Paired)) return null;
            paired[a.Id] = b.Id;
            if (a.Id != b.Id) moves.Add((a, b));
        }
        return moves.Count > 0 && SameHeads(saved, traced, Paired) ? moves : null;
    }

    public static string PathOf(GraphNode node) => node.Info?.Path ?? node.Id;

    /// <summary>Another layer or settings, or another read that a missing or extra node does not explain.</summary>
    static bool IsChanged(GraphNode saved, GraphNode traced, Dictionary<string, GraphNode> savedNodes, Dictionary<string, GraphNode> tracedNodes)
    {
        if (!SameLayer(saved, traced) || saved.Inputs.Count != traced.Inputs.Count) return true;
        for (int i = 0; i < saved.Inputs.Count; i++)
        {
            var (was, now) = (saved.Inputs[i], traced.Inputs[i]);
            if (was != now && (tracedNodes.ContainsKey(was) || savedNodes.ContainsKey(now))) return true;
        }
        return false;
    }

    static bool Same(GraphNode saved, GraphNode traced, Func<string, string> paired) =>
        SameLayer(saved, traced)
        && saved.Inputs.Select(paired).SequenceEqual(traced.Inputs, StringComparer.Ordinal);

    static bool SameHeads(NetworkGraph saved, NetworkGraph traced, Func<string, string> paired) =>
        saved.Outputs.Count == traced.Outputs.Count
        && traced.Outputs.All(o => saved.FindOutput(o.Head) is { } old && paired(old.Node) == o.Node);

    /// <summary>The same layer with the same settings, whatever it reads.</summary>
    public static bool SameLayer(GraphNode saved, GraphNode traced) =>
        saved.Layer == traced.Layer && SettingsText(saved) == SettingsText(traced);

    static string SettingsText(GraphNode node)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            SettingsJson.Of(node.Settings.GetType()).Write(w, node.Settings);
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    static Dictionary<string, GraphNode> ById(NetworkGraph graph)
    {
        var nodes = new Dictionary<string, GraphNode>(StringComparer.Ordinal);
        foreach (var node in graph.Nodes) nodes.TryAdd(node.Id, node);
        return nodes;
    }

    static string[] Distinct(IEnumerable<string> paths) => paths.Distinct(StringComparer.Ordinal).ToArray();
}
