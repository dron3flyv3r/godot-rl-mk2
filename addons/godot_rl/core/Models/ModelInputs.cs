using System;
using System.Linq;
using GodotRL.Diagnostics;
using GodotRL.Inference;
using GodotRL.NN.Graphs;
using GodotRL.NN.Layers;
using GodotRL.Tensors;

namespace GodotRL.Models;

/// <summary>A model's graph inputs against its observation: one row holds the inputs' values one after the other, in graph input order.</summary>
internal static class ModelInputs
{
    public static void Check(ModelHeader header, DiagnosticList diagnostics)
    {
        var inputs = header.Graph.Inputs;
        if (!header.Observations.Inputs.Select(i => i.Name).SequenceEqual(inputs.Select(i => i.Name), StringComparer.Ordinal))
            diagnostics.Error(Policy.Mismatch, "graph.inputs", "The graph inputs are not the observation inputs in order.");
        int size = inputs.Sum(i => i.Shape.Size);
        if (size != header.Observations.TotalSize)
            diagnostics.Error(Policy.Mismatch, "graph.inputs", $"The graph reads {size} values per row; the observation has {header.Observations.TotalSize}.");
    }

    /// <summary>Observation rows as the inputs of a network built from <paramref name="graph"/>.</summary>
    public static LayerInputs Split(NetworkGraph graph, Tensor observations)
    {
        if (graph.Inputs.Count == 1) return new LayerInputs(observations);
        var inputs = new Tensor[graph.Inputs.Count];
        int offset = 0;
        for (int i = 0; i < inputs.Length; i++)
        {
            int size = graph.Inputs[i].Shape.Size;
            inputs[i] = observations.SliceLast(offset, size);
            offset += size;
        }
        return new LayerInputs(inputs);
    }
}
