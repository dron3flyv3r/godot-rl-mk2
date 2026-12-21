using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Diagnostics;
using GodotRL.NN.Graphs;

namespace GodotRL.NN.Networks;

/// <summary>
/// Two nodes of one id: a node id is the stream and the module path with '.' as '_', so <c>torso.layers.0</c> and a
/// field <c>torso_layers_0</c> meet, as do a body field and a head the plugin adds (<c>q_join</c>). Each clash is
/// <c>network.bad_node</c>, naming every path that made the id and its line; the exception points at the first one
/// the script wrote.
/// </summary>
internal static class NodeIdClashes
{
    public static void Check(IReadOnlyList<GraphNode> nodes)
    {
        var diagnostics = new DiagnosticList();
        NodeInfo? first = null;
        foreach (var clash in nodes.GroupBy(n => n.Id, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            var infos = clash.Select(n => n.Info).OfType<NodeInfo>().ToArray();
            first ??= infos.FirstOrDefault(i => i.Source is not null) ?? infos.FirstOrDefault();
            diagnostics.Error(NetworkGraph.BadNode, "nodes." + clash.Key,
                $"{string.Join(" and ", infos.Select(Describe))} make the same node '{clash.Key}' (a node id is the stream and the path with '.' as '_'); rename one of them.");
        }
        if (diagnostics.HasErrors) throw new NetworkTraceException(diagnostics, first?.Path ?? "", first?.Source);
    }

    static string Describe(NodeInfo info) => info.Source is { } source ? $"'{info.Path}' ({source})" : $"'{info.Path}'";
}
