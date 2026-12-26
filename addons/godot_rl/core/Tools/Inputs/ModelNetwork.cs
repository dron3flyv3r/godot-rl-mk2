using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.Models;
using GodotRL.NN;
using GodotRL.NN.Graphs;
using GodotRL.Tensors;

namespace GodotRL.Tools;

/// <summary>
/// A model file as a network that can be looked into: its layers, weights, forward pass and (through the tape) gradients.
/// Tools share it, so its weights record no gradients: give the observations <see cref="Tensor.RequiresGrad"/> instead. A tool that
/// wants the weights' gradients, or other weights, takes a copy of its own with <see cref="Load"/>.
/// </summary>
public sealed class ModelNetwork
{
    static readonly IReadOnlyList<Head> PolicyHead = [Std.Heads.Policy];

    readonly object _pass = new();
    readonly Dictionary<string, Module> _modules;

    ModelNetwork(string path, ModelHeader header, GraphNetwork network)
    {
        Path = path;
        Header = header;
        Network = network;
        _modules = network.NamedChildren().ToDictionary(StringComparer.Ordinal);
        Layers = header.Graph.Nodes.Where(n => _modules[n.Id].Parameters().Count > 0).Select(n => new LayerRef(n)).ToArray();
        foreach (var parameter in network.Parameters()) parameter.RequiresGrad = false;
    }

    public string Path { get; }
    public ModelHeader Header { get; }

    /// <summary>The network itself. A forward pass uses its buffers, so only one thread at a time may run one: <see cref="Parameters"/> sees to that.</summary>
    public GraphNetwork Network { get; }

    /// <summary>The nodes with trained weights, in graph order.</summary>
    public IReadOnlyList<LayerRef> Layers { get; }

    /// <summary>The layer's parameters by name, with their shapes and what they are for.</summary>
    public IReadOnlyList<LayerParameter> Weights(LayerRef layer)
    {
        ArgumentNullException.ThrowIfNull(layer);
        return _modules.TryGetValue(layer.Id, out var module)
            ? module.NamedTensors().Zip(module.NamedSpecs(), (tensor, spec) => new LayerParameter(tensor.Key, spec.Value, tensor.Value)).ToArray()
            : throw new ArgumentException($"The model has no layer '{layer.Id}'.", nameof(layer));
    }

    /// <summary>All the layer trains as one row of numbers, one parameter after the other.</summary>
    public float[] TrainedValues(LayerRef layer) => [.. Weights(layer).Where(parameter => parameter.Spec.Trainable).SelectMany(parameter => parameter.Value.ToArray())];

    /// <summary>The policy head's raw parameters, one row per observation row; memory starts fresh.</summary>
    public Tensor Parameters(Tensor observations)
    {
        ArgumentNullException.ThrowIfNull(observations);
        int size = Header.Observations.TotalSize;
        if (observations.Rank != 2 || observations.SizeOf(1) != size)
            throw new ArgumentException($"The model reads rows of {size} values; got the shape {ShapeUtil.Format(observations.Shape)}.", nameof(observations));
        lock (_pass)
            return Network.Forward(new GraphNetworkInput(ModelInputs.Split(Header.Graph, observations), Heads: PolicyHead))[Std.Heads.Policy];
    }

    /// <summary>Reads and builds; throws a <see cref="DiagnosticException"/> (also written to <paramref name="diagnostics"/>) when it cannot.</summary>
    public static ModelNetwork Load(string path, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        var found = new DiagnosticList();
        var network = ModelFile.Read(path, found) is { } model ? Build(path, model, found) : null;
        diagnostics.AddRange(found);
        return network ?? throw new DiagnosticException(found);
    }

    static ModelNetwork? Build(string path, ModelFile model, DiagnosticList diagnostics)
    {
        ModelInputs.Check(model.Header, diagnostics);
        model.Header.Graph.Analyze(PolicyHead, model.Header.Actions.Layout, diagnostics);
        if (diagnostics.HasErrors) return null;
        var network = new GraphNetwork(model.Header.Graph);
        ModelWeights.CopyTo(network, model, diagnostics);
        return diagnostics.HasErrors ? null : new ModelNetwork(path, model.Header, network);
    }
}
