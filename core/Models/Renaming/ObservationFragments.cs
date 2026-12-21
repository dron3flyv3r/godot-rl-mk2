using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.NN.Graphs;

namespace GodotRL.Models.Renaming;

/// <summary>
/// A model's graph as its policy had it before export put the observation fragments (a normalizer) in front: the
/// fragment nodes (the ones with neither info nor tag: their constants too) left out, and each read of a fragment pointed
/// back at the graph input it transforms. Its hash is the network hash in the model's signature.
/// </summary>
internal static class ObservationFragments
{
    public static NetworkGraph Strip(NetworkGraph model)
    {
        var inputOf = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var input in model.Inputs) inputOf[input.Id] = input.Id;
        var network = new List<GraphNode>();
        foreach (var node in model.Nodes)
        {
            if (node.Info is not null || node.Tag is not null) network.Add(node);
            else if (node.Inputs.FirstOrDefault(inputOf.ContainsKey) is { } read) inputOf[node.Id] = inputOf[read];
        }
        if (network.Count == model.Nodes.Count) return model;
        string Unspliced(string id) => inputOf.TryGetValue(id, out var input) ? input : id;
        return new NetworkGraph(model.Inputs, network.Select(n => n with { Inputs = n.Inputs.Select(Unspliced).ToArray() }).ToArray(),
            model.Outputs.Select(o => o with { Node = Unspliced(o.Node) }).ToArray());
    }
}
