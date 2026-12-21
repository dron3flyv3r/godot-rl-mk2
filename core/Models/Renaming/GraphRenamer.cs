using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.NN.Graphs;
using GodotRL.NN.Networks;

namespace GodotRL.Models.Renaming;

/// <summary>
/// Applies module renames to a saved graph. A body node moves when its path is a rename's old path or under it (the
/// longest such rename wins), keeping the rest of its path, and takes the id of its new path in its stream
/// (<c>NetworkGraph.IdFor(stream + "." + path)</c>). Renames are a history, so a moved path moves on while another
/// rename names it, until it is a path of today's network or would come back to a path it had. Heads the plugin added
/// never move, and neither does a node without info: its id alone cannot say where one module's name ends.
/// </summary>
internal static class GraphRenamer
{
    /// <summary>The saved graph under <paramref name="renames"/>; <paramref name="today"/> holds the module paths of today's nodes.</summary>
    public static RenamedGraph Apply(NetworkGraph saved, IReadOnlyList<PathRename> renames, IReadOnlySet<string> today)
    {
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);
        var infos = new Dictionary<string, NodeInfo>(StringComparer.Ordinal);
        var used = new HashSet<PathRename>();
        foreach (var node in saved.Nodes)
        {
            if (node.Info is not { Part: GraphPart.Body } info) continue;
            string path = Moved(info.Path, renames, today, used);
            if (path == info.Path) continue;
            string id = NetworkGraph.IdFor(info.Stream + "." + path);
            infos[node.Id] = info with { Path = path };
            if (id != node.Id) ids[node.Id] = id;
        }
        string IdOf(string id) => ids.TryGetValue(id, out var moved) ? moved : id;
        var nodes = saved.Nodes.Select(n => n with
        {
            Id = IdOf(n.Id),
            Inputs = n.Inputs.Select(IdOf).ToArray(),
            Info = infos.TryGetValue(n.Id, out var info) ? info : n.Info,
        }).ToArray();
        var outputs = saved.Outputs.Select(o => o with { Node = IdOf(o.Node) }).ToArray();
        return new RenamedGraph(new NetworkGraph(saved.Inputs, nodes, outputs) { Sharing = saved.Sharing }, ids, renames.Where(r => !used.Contains(r)).ToArray());
    }

    /// <summary>Today's module paths of a graph's body nodes.</summary>
    public static IReadOnlySet<string> PathsOf(NetworkGraph graph) =>
        graph.Nodes.Select(n => n.Info).Where(i => i is { Part: GraphPart.Body }).Select(i => i!.Path).ToHashSet(StringComparer.Ordinal);

    static string Moved(string saved, IReadOnlyList<PathRename> renames, IReadOnlySet<string> today, HashSet<PathRename> used)
    {
        string path = saved;
        var had = new HashSet<string>(StringComparer.Ordinal) { saved };
        while (Longest(path, renames) is { } rename)
        {
            used.Add(rename);
            string next = rename.To + path[rename.From.Length..];
            if (!had.Add(next)) break;
            path = next;
            if (today.Contains(path)) break;
        }
        return path;
    }

    static PathRename? Longest(string path, IReadOnlyList<PathRename> renames)
    {
        PathRename? best = null;
        foreach (var rename in renames)
            if (IsUnder(path, rename.From) && (best is null || rename.From.Length > best.From.Length)) best = rename;
        return best;
    }

    static bool IsUnder(string path, string root) =>
        path.StartsWith(root, StringComparison.Ordinal) && (path.Length == root.Length || path[root.Length] == '.');
}
