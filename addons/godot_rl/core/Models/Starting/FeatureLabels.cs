using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Diagnostics;
using GodotRL.NN.Graphs;
using GodotRL.NN.Layers;
using GodotRL.Tensors;

namespace GodotRL.Models.Starting;

/// <summary>
/// What every value in a policy graph is: an observation as long as it only moved (joined, flattened, scaled by the
/// preprocessing), else the output of its layer. Two graphs whose layers are the same give equal labels to equal values, so
/// a layer that reads observations tells which of its weights belongs to which, wherever they sit.
/// </summary>
internal sealed class FeatureLabels
{
    readonly Dictionary<string, string[]> _labels = new(StringComparer.Ordinal);
    readonly HashSet<string> _moves = new(StringComparer.Ordinal);

    FeatureLabels() { }

    public string[] this[string id] => _labels[id];

    /// <summary>The labels of what node <paramref name="id"/> puts out.</summary>
    public ReadOnlySpan<string> OutputOf(string id) => _labels[id];

    /// <summary>The node hands its inputs on as they are: it needs no counterpart in the other graph.</summary>
    public bool OnlyMoves(GraphNode node) => _moves.Contains(node.Id);

    /// <summary>The labels of all of a node's inputs, one after another.</summary>
    public string[] Read(GraphNode node) => node.Inputs.SelectMany(input => _labels[input]).ToArray();

    /// <param name="graph">A policy graph whose inputs are the observation's, in order.</param>
    /// <param name="observations">The label of each value of the flat observation.</param>
    public static FeatureLabels Of(NetworkGraph graph, string[] observations)
    {
        var labels = new FeatureLabels();
        var shapes = graph.Shapes(new DiagnosticList());
        int offset = 0;
        foreach (var input in graph.Inputs)
        {
            labels._labels[input.Id] = observations.AsSpan(offset, input.Shape.Size).ToArray();
            offset += input.Shape.Size;
        }
        foreach (var node in graph.Nodes)
        {
            if (HandsOn(node, shapes)) labels._moves.Add(node.Id);
            labels._labels[node.Id] = labels.OnlyMoves(node) ? labels.Read(node)
                : node.Info is { Part: GraphPart.Preprocessing } && node.Inputs.Count > 0 ? labels._labels[node.Inputs[0]]
                : Outputs(node, shapes[node.Id].Size);
        }
        return labels;
    }

    /// <summary>A layer of the network by its module path, or a head's node by its id: the same in every stream.</summary>
    public static string KeyOf(GraphNode node) => node.Info is { Part: GraphPart.Body } info ? info.Path : node.Id;

    /// <summary>A flatten, or a join of flat values.</summary>
    static bool HandsOn(GraphNode node, IReadOnlyDictionary<string, Shape> shapes) =>
        node.Settings is FlattenSettings || node.Settings is ConcatSettings && node.Inputs.All(input => shapes[input].Rank == 1);

    static string[] Outputs(GraphNode node, int size)
    {
        var labels = new string[size];
        for (int i = 0; i < size; i++) labels[i] = $"{KeyOf(node)}[{i}]";
        return labels;
    }
}
