using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.NN.Graphs;
using GodotRL.Observations;

namespace GodotRL.Models.Starting;

/// <summary>
/// What a model did to its observations before its network, for the observation transforms of the new run to take over
/// (<see cref="Data.ObservationTransform.StartFrom"/>). A node nobody takes means the new run would see other observations.
/// </summary>
public sealed class StartScaling
{
    readonly ModelFile _model;
    readonly string[] _saved;
    readonly Dictionary<string, int> _today = new(StringComparer.Ordinal);
    readonly HashSet<string> _left;

    internal StartScaling(ModelFile model, ObservationSpec today)
    {
        _model = model;
        _saved = ObservationLabels.Of(model.Header.Observations);
        var labels = ObservationLabels.Of(today);
        for (int i = 0; i < labels.Length; i++) _today[labels[i]] = i;
        _left = model.Header.Graph.Nodes.Where(n => n.Info is { Part: GraphPart.Preprocessing }).Select(n => n.Id).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>The model's observation inputs.</summary>
    public IReadOnlyList<ObservationKey> SavedInputs => _model.Header.Observations.Inputs;
    /// <summary>Some node was taken over by no transform.</summary>
    internal bool HasLeft => _left.Count > 0;

    /// <summary>Where value <paramref name="index"/> of a model's input is in today's flat observation; null when it is gone.</summary>
    public int? TodayOf(ObservationKey savedInput, int index) =>
        _today.TryGetValue(_saved[_model.Header.Observations.OffsetOf(savedInput) + index], out int at) ? at : null;

    /// <summary>One of the model's nodes in front of its network, now this transform's; null when it has none of that id.</summary>
    public GraphNode? Take(string id) => _left.Remove(id) ? _model.Header.Graph.FindNode(id) : null;

    /// <summary><see cref="Take"/> for a constant node: its values, empty when there is none.</summary>
    public ReadOnlySpan<float> TakeValues(string id) => Take(id) is null ? [] : _model.ConstantOf(id);
}
