using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.NN.Graphs;

namespace GodotRL.Models;

/// <summary>A model file's weights in a network that trains or is looked into (the fast path reads the file's blocks as they are).</summary>
public static class ModelWeights
{
    /// <summary>
    /// Copies the file's weights into <paramref name="network"/>, which is built from the file's graph or from some of its nodes.
    /// A parameter without weights, weights of another size, and weights no parameter takes are errors.
    /// </summary>
    public static void CopyTo(GraphNetwork network, ModelFile model, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(network);
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(diagnostics);
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (path, tensor) in network.NamedTensors())
        {
            taken.Add(path);
            if (!model.Header.Blocks.TryGetValue(path, out var block))
                diagnostics.Error(ModelFile.BadHeader, "graph.nodes." + path, "The file has no weights for this parameter.");
            else if (block.Count != tensor.Size)
                diagnostics.Error(ModelFile.BadHeader, "graph.nodes." + path, $"The file holds {block.Count} values; the parameter needs {tensor.Size}.");
            else
                tensor.Write(model.Block(block.Offset, block.Count).Span);
        }
        foreach (string path in model.Header.Blocks.Keys)
            if (!taken.Contains(path) && network.Graph.FindNode(NodeOf(path)) is not null)
                diagnostics.Error(ModelFile.BadHeader, "graph.nodes." + path, "No parameter takes these weights.");
    }

    static string NodeOf(string path) => path[..path.IndexOf('.')];
}
