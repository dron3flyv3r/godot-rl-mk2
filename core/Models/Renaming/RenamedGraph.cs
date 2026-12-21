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
    /// <summary>The renames off the saved graph's history: neither their old nor their new path is in it, nor do they lead into a rename that is.</summary>
    public IReadOnlyList<PathRename> Unused { get; }
    /// <summary>True when some saved node has another id today.</summary>
    public bool Moved => _ids.Count > 0;

    /// <summary>The same graph, read as it was saved: nothing moved.</summary>
    internal RenamedGraph Unmoved() => new(Graph, new Dictionary<string, string>(), Unused);

    public string NodeId(string savedId) => _ids.TryGetValue(savedId, out var id) ? id : savedId;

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
}
