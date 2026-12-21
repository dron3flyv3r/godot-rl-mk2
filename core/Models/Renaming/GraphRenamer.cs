using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.NN.Graphs;
using GodotRL.NN.Networks;

namespace GodotRL.Models.Renaming;

/// <summary>
/// Applies module renames to a saved graph. A node with info moves when its path is a rename's old path or under it
/// (the longest such rename wins), keeping the rest of its path, and takes the id of its new path in its stream
/// (<c>NetworkGraph.IdFor(stream + "." + path)</c>). A node without info moves by its id: the old path's id in a stream,
/// or that id followed by <c>_</c>. Heads the plugin added never move.
/// </summary>
internal static class GraphRenamer
{
    public static RenamedGraph Apply(NetworkGraph saved, IReadOnlyList<PathRename> renames, IReadOnlyCollection<string> streams)
    {
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);
        var infos = new Dictionary<string, NodeInfo>(StringComparer.Ordinal);
        var used = new HashSet<PathRename>();
        foreach (var node in saved.Nodes)
        {
            if (Move(node, renames, streams) is not { } move) continue;
            used.Add(move.Rename);
            if (move.Id == node.Id) continue;
            ids[node.Id] = move.Id;
            if (move.Info is { } info) infos[node.Id] = info;
        }
        string IdOf(string id) => ids.TryGetValue(id, out var moved) ? moved : id;
        var nodes = saved.Nodes.Select(n => n with
        {
            Id = IdOf(n.Id),
            Inputs = n.Inputs.Select(IdOf).ToArray(),
            Info = infos.TryGetValue(n.Id, out var info) ? info : n.Info,
        }).ToArray();
        var outputs = saved.Outputs.Select(o => o with { Node = IdOf(o.Node) }).ToArray();
        return new RenamedGraph(new NetworkGraph(saved.Inputs, nodes, outputs), ids, renames.Where(r => !used.Contains(r)).ToArray());
    }

    /// <summary>Every stream a graph's nodes name (their info's, else their tag's).</summary>
    public static IEnumerable<string> StreamsOf(NetworkGraph graph) =>
        graph.Nodes.Select(n => n.Info?.Stream ?? n.Tag?.Stream).OfType<string>();

    static (PathRename Rename, string Id, NodeInfo? Info)? Move(GraphNode node, IReadOnlyList<PathRename> renames, IReadOnlyCollection<string> streams)
    {
        if (node.Info is { } info)
        {
            if (info.Part != GraphPart.Body) return null;
            PathRename? best = null;
            foreach (var rename in renames)
                if (IsUnder(info.Path, rename.From, '.') && (best is null || rename.From.Length > best.From.Length)) best = rename;
            if (best is null) return null;
            string path = best.To + info.Path[best.From.Length..];
            return (best, NetworkGraph.IdFor(info.Stream + "." + path), info with { Path = path });
        }
        (PathRename Rename, string Stream, string Prefix)? found = null;
        IEnumerable<string> candidates = node.Tag?.Stream is { } tagged ? [tagged] : streams;
        foreach (string stream in candidates)
            foreach (var rename in renames)
            {
                string prefix = NetworkGraph.IdFor(stream + "." + rename.From);
                if (IsUnder(node.Id, prefix, '_') && (found is null || prefix.Length > found.Value.Prefix.Length)) found = (rename, stream, prefix);
            }
        if (found is not { } move) return null;
        return (move.Rename, NetworkGraph.IdFor(move.Stream + "." + move.Rename.To) + node.Id[move.Prefix.Length..], null);
    }

    static bool IsUnder(string path, string root, char separator) =>
        path.StartsWith(root, StringComparison.Ordinal) && (path.Length == root.Length || path[root.Length] == separator);
}
