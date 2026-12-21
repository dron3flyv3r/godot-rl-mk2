using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GodotRL.NN.Graphs;
using GodotRL.NN.Networks;

namespace GodotRL.Models.Renaming;

/// <summary>
/// A saved graph read under a network script's renames: its nodes under today's ids and paths, the map from each saved
/// node id that moved to today's, and the renames that named nothing in it (<see cref="Unused"/>).
/// </summary>
public sealed class RenamedGraph
{
    readonly IReadOnlyDictionary<string, string> _ids;

    internal RenamedGraph(NetworkGraph graph, IReadOnlyDictionary<string, string> ids, IReadOnlyList<PathRename> unused)
    {
        Graph = graph;
        _ids = ids;
        Unused = unused;
    }

    public NetworkGraph Graph { get; }
    /// <summary>The renames whose old path is in no node of the saved graph.</summary>
    public IReadOnlyList<PathRename> Unused { get; }
    /// <summary>True when some saved node has another id today.</summary>
    public bool Moved => _ids.Count > 0;

    /// <summary>The same graph, read as it was saved: nothing moved.</summary>
    internal RenamedGraph Unmoved() => new(Graph, new Dictionary<string, string>(), Unused);

    public string NodeId(string savedId) => _ids.TryGetValue(savedId, out var id) ? id : savedId;

    /// <summary>A weight path (<c>node.param</c>) under today's node id.</summary>
    public string WeightPath(string saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        int dot = saved.IndexOf('.', StringComparison.Ordinal);
        return dot < 0 ? NodeId(saved) : NodeId(saved[..dot]) + saved[dot..];
    }

    /// <summary>A saved-state key (<c>trainer/policy/network.actor_body_layers_0.weight</c>) with each part that is a moved node id renamed.</summary>
    public string StateKey(string saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (!Moved) return saved;
        var key = new StringBuilder(saved.Length + 16);
        int start = 0;
        for (int i = 0; i <= saved.Length; i++)
        {
            if (i < saved.Length && saved[i] is not ('/' or '.')) continue;
            key.Append(NodeId(saved[start..i]));
            if (i < saved.Length) key.Append(saved[i]);
            start = i + 1;
        }
        return key.ToString();
    }

    /// <summary>
    /// Another graph that holds the saved nodes (a model's, with observation fragments in front) under today's ids: each
    /// moved node takes its renamed id and info, every input and head follows, the rest stays.
    /// </summary>
    public NetworkGraph Rename(NetworkGraph saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (!Moved) return saved;
        var renamed = Graph.Nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        var nodes = saved.Nodes.Select(node =>
        {
            string id = NodeId(node.Id);
            var info = id != node.Id && renamed.TryGetValue(id, out var moved) ? moved.Info : node.Info;
            return node with { Id = id, Inputs = node.Inputs.Select(NodeId).ToArray(), Info = info };
        }).ToArray();
        return new NetworkGraph(saved.Inputs, nodes, saved.Outputs.Select(o => o with { Node = NodeId(o.Node) }).ToArray());
    }
}
