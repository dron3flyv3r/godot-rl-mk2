using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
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
    readonly Lazy<IReadOnlyDictionary<string, Shape>> _shapes;

    ModelNetwork(string path, ModelHeader header, GraphNetwork network, RecordingSource? fingerprint)
    {
        Fingerprint = fingerprint;
        Path = path;
        Header = header;
        Network = network;
        _modules = network.NamedChildren().ToDictionary(StringComparer.Ordinal);
        _shapes = new Lazy<IReadOnlyDictionary<string, Shape>>(() => header.Graph.Shapes(new DiagnosticList()));
        Layers = header.Graph.Nodes.Where(n => _modules[n.Id].Parameters().Count > 0).Select(n => new LayerRef(n)).ToArray();
        foreach (var parameter in network.Parameters()) parameter.RequiresGrad = false;
    }

    public string Path { get; }
    public ModelHeader Header { get; }

    /// <summary>What a recording made by this model says about it; null for a copy that was changed, which no recording is of.</summary>
    internal RecordingSource? Fingerprint { get; }

    /// <summary>The network itself. A forward pass uses its buffers, so only one thread at a time may run one: <see cref="Pass"/> sees to that.</summary>
    public GraphNetwork Network { get; }

    /// <summary>The nodes with trained weights, in graph order.</summary>
    public IReadOnlyList<LayerRef> Layers { get; }

    /// <summary>The layer's parameters by name, with their shapes and what they are for.</summary>
    public IReadOnlyList<LayerParameter> Weights(LayerRef layer)
    {
        ArgumentNullException.ThrowIfNull(layer);
        return _modules.TryGetValue(layer.Id, out var module)
            ? module.NamedTensors().Zip(module.NamedSpecs(), (tensor, spec) => new LayerParameter(tensor.Key, spec.Value, tensor.Value)).ToArray()
            : throw NoLayer(layer);
    }

    /// <summary>All the layer trains as one row of numbers, one parameter after the other.</summary>
    public float[] TrainedValues(LayerRef layer) => [.. Weights(layer).Where(parameter => parameter.Spec.Trainable).SelectMany(parameter => parameter.Value.ToArray())];

    /// <summary>
    /// How many units the layer has: the filters of a convolution, the units of a linear or memory layer. 0 for stored values (a learned
    /// spread), which have none to switch off.
    /// </summary>
    public int UnitsOf(LayerRef layer)
    {
        ArgumentNullException.ThrowIfNull(layer);
        var node = Header.Graph.FindNode(layer.Id) ?? throw NoLayer(layer);
        return node.Inputs.Count == 0 ? 0 : _shapes.Value[node.Id][-1];
    }

    /// <summary>The policy head's raw parameters, one row per observation row; memory starts fresh.</summary>
    public Tensor Parameters(Tensor observations) => Pass(observations).Parameters;

    /// <summary>
    /// One forward pass over rows of observations, with what every layer gave. <paramref name="memory"/> is the state each row starts from
    /// ([rows, state], see <see cref="MemoryBefore(RecordedEpisode, Recording, CancellationToken)"/>); without it memory starts fresh.
    /// </summary>
    public NetworkPass Pass(Tensor observations, Tensor? memory = null)
    {
        ArgumentNullException.ThrowIfNull(observations);
        int size = Header.Observations.TotalSize;
        if (observations.Rank != 2 || observations.SizeOf(1) != size)
            throw new ArgumentException($"The model reads rows of {size} values; got the shape {ShapeUtil.Format(observations.Shape)}.", nameof(observations));
        if (memory is not null && Network.StateSize == 0) throw new ArgumentException("The model has no memory.", nameof(memory));
        if (memory is not null && !memory.Shape.SequenceEqual([observations.SizeOf(0), Network.StateSize]))
            throw new ArgumentException($"{observations.SizeOf(0)} rows need a memory of [{observations.SizeOf(0)}, {Network.StateSize}]; got {ShapeUtil.Format(memory.Shape)}.", nameof(memory));
        lock (_pass)
        {
            var outputs = Network.Forward(new GraphNetworkInput(ModelInputs.Split(Header.Graph, observations), memory, Heads: PolicyHead));
            return new NetworkPass(outputs[Std.Heads.Policy], outputs.State, Layers.Select(layer => (layer.Id, Network.ValueOf(layer.Id))));
        }
    }

    /// <summary>What the model remembered before each step of the episode, played from its start: [steps, state]. Null for a model without memory.</summary>
    public Tensor? MemoryBefore(RecordedEpisode episode, Recording recording, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(episode);
        return MemoryBefore(episode.Steps, recording, cancellation);
    }

    /// <summary>What the model remembered before each of these steps, of any episodes: [steps, state]. Null for a model without memory.</summary>
    public Tensor? MemoryBefore(IReadOnlyList<RecordedStep> steps, Recording recording, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(recording);
        return Network.StateSize == 0 ? null : new MemoryReplay(this, recording).Before(steps, cancellation);
    }

    /// <summary>
    /// A copy in which that filter or unit is switched off: the layer gives zero there, and so do the activation and the normalization after it,
    /// also one that would make something else of a zero. This model stays as it is.
    /// </summary>
    /// <exception cref="ArgumentException">The layer has no units, or not this one.</exception>
    public ModelNetwork Without(LayerRef layer, int unit)
    {
        int units = UnitsOf(layer);
        if (units == 0) throw new ArgumentException($"'{layer.Label}' only stores values: it has no filters or units to switch off.", nameof(layer));
        if (unit < 0 || unit >= units) throw new ArgumentOutOfRangeException(nameof(unit), unit, $"'{layer.Label}' has the units 0 to {units - 1}.");
        var copy = new GraphNetwork(Header.Graph);
        copy.CopyFrom(Network);
        copy.MaskUnitsLike(Network);
        var mask = Tensor.Persistent(Network.Parameters()[0].Device, [units]);
        mask.Write([.. Enumerable.Range(0, units).Select(i => i == unit ? 0f : 1f)]);
        foreach (string node in GraphPaths.WithUnitsOf(Header.Graph, layer.Id)) copy.MaskUnits(node, mask);
        return new ModelNetwork(Path, Header, copy, fingerprint: null);
    }

    internal Module ModuleOf(string node) => _modules[node];

    static ArgumentException NoLayer(LayerRef layer) => new($"The model has no layer '{layer.Id}'.", nameof(layer));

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
        return diagnostics.HasErrors ? null : new ModelNetwork(path, model.Header, network, RecordingSource.Of(path, model));
    }
}
