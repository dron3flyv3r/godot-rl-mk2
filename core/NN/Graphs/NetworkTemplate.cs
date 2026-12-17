using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Actions;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.NN.Layers;
using GodotRL.Observations;
using GodotRL.Tensors;

namespace GodotRL.NN.Graphs;

/// <summary>
/// Which heads share a torso: all (<see cref="Shared"/>), actor apart from critics (<see cref="Separate"/>), or
/// every critic head on a torso of its own (<see cref="PerHead"/>: twin Q critics). Mirrored as
/// <c>RLTemplateNetwork.Sharing</c> when that resource lands.
/// </summary>
public enum Sharing : byte { Shared = 0, Separate = 1, PerHead = 2 }

/// <summary>
/// One observation input's encoder layers. Any layer settings work (a conv layer from outside, found by the
/// catalog); a tensor input without an encoder is flattened. The vector input feeds the join directly.
/// </summary>
public sealed record EncoderSpec(ObservationKey Input, IReadOnlyList<LayerSettings> Layers);

/// <summary>
/// Encoders, torso, memory and sharing: the simple form of a network. <see cref="Compile"/> is the one
/// template compiler. Per stream: each observation input through its <see cref="EncoderSpec"/> layers (generic
/// over <see cref="LayerSettings"/>), then a join, the torso, memory, then one output per head. A head's
/// <see cref="Head.ExtraInputs"/> (the action of a Q head) join that head's stream before its torso. A
/// head sized by the actions gets the action layout's parameter row: per branch, its computed values from a
/// linear node and its learned values (a Gaussian's log std) from a trained <c>constant</c> node, joined by
/// <c>concat</c>.
/// </summary>
public sealed record NetworkTemplate(
    IReadOnlyList<EncoderSpec> Encoders,
    IReadOnlyList<LayerSettings> Torso,
    LayerSettings? Memory,
    Sharing Sharing)
{
    public static readonly DiagnosticCode BadTemplate = new("network.bad_template", Severity.Error,
        "A network template names layer settings no layer type takes.",
        "Use settings of an installed layer type.");

    public static NetworkTemplate Mlp(int[] hidden, OpKind activation, Sharing sharing = Sharing.Separate)
    {
        ArgumentNullException.ThrowIfNull(hidden);
        return new([], hidden.Select(units => (LayerSettings)new LinearSettings(units, activation)).ToArray(), null, sharing);
    }

    public static NetworkTemplate Mlp(params int[] hidden) => Mlp(hidden, Ops.Tanh);

    public NetworkGraph Compile(ObservationSpec inputs, IReadOnlyList<Head> heads, ActionLayout actions, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(heads);
        ArgumentNullException.ThrowIfNull(actions);
        ArgumentNullException.ThrowIfNull(diagnostics);
        var compiler = new Compiler(this, inputs, actions);
        foreach (var head in heads) compiler.Add(head, StreamOf(head));
        var graph = compiler.Graph();
        graph.Analyze(heads, diagnostics);
        return graph;
    }

    /// <summary>The stream a head is computed in; a head with extra inputs always gets one of its own.</summary>
    string StreamOf(Head head) =>
        head.ExtraInputs.Count > 0 ? NodeName(head)
        : Sharing == Sharing.Shared ? "shared"
        : head.Branch != BranchGroup.Critic ? "actor"
        : Sharing == Sharing.Separate ? "critic"
        : NodeName(head);

    /// <summary>A head's node id: its name with '.' and '/' as '_' (node ids are weight path parts).</summary>
    internal static string NodeName(Head head) => head.Name.Replace('.', '_').Replace('/', '_');

    /// <summary>The template a graph was compiled from, read from its tags only; null when it is not one.</summary>
    public static NetworkTemplate? FromGraph(NetworkGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (graph.Nodes.Any(n => n.Tag is null)) return null;
        var streams = graph.Nodes.Select(n => n.Tag!.Value.Stream).Distinct().ToList();
        if (streams.Count == 0 || streams.Any(s => s is null)) return null;
        var first = streams[0]!;
        var inStream = graph.Nodes.Where(n => n.Tag!.Value.Stream == first).ToList();
        var torso = inStream.Where(n => n.Tag!.Value.Role == NodeRole.Torso).Select(n => n.Settings).ToArray();
        var memory = inStream.FirstOrDefault(n => n.Tag!.Value.Role == NodeRole.Memory)?.Settings;
        var encoders = new List<EncoderSpec>();
        foreach (var input in graph.Inputs)
        {
            var layers = inStream.Where(n => n.Tag!.Value.Role == NodeRole.Encoder && n.Id.StartsWith(first + "_" + NetworkGraph.IdFor(input.Id) + "_", StringComparison.Ordinal))
                .Select(n => n.Settings).ToArray();
            if (layers.Length > 0) encoders.Add(new EncoderSpec(ObservationKey.Tensor(input.Name, input.Shape.Dims.ToArray()), layers));
        }
        var sharing = streams.SequenceEqual(["shared"]) ? Sharing.Shared
            : streams.Contains("critic") ? Sharing.Separate
            : streams.Count > 2 || (streams.Count == 2 && !streams.Contains("actor")) ? Sharing.PerHead
            : Sharing.Separate;
        return new NetworkTemplate(encoders, torso, memory, sharing);
    }

    /// <summary>Emits nodes stream by stream, each stream once.</summary>
    sealed class Compiler(NetworkTemplate template, ObservationSpec observations, ActionLayout actions)
    {
        readonly List<GraphInput> _inputs = observations.Inputs
            .Select(key => new GraphInput(key.Name, InputSource.Observation, key.Name, InputShape(template, observations, key)))
            .ToList();
        readonly List<GraphNode> _nodes = new();
        readonly List<GraphOutput> _outputs = new();
        readonly Dictionary<string, string> _streamEnds = new(StringComparer.Ordinal);

        /// <summary>A tensor input without an encoder is read flat.</summary>
        static Shape InputShape(NetworkTemplate template, ObservationSpec observations, ObservationKey key) =>
            key == ObservationKey.Vector || template.Encoders.Any(e => e.Input.Name == key.Name)
                ? observations.ShapeOf(key) : Shape.Of(observations.ShapeOf(key).Size);

        public NetworkGraph Graph() => new(_inputs, _nodes, _outputs);

        public void Add(Head head, string stream)
        {
            if (!_streamEnds.TryGetValue(stream, out var end))
            {
                end = BuildStream(stream, head);
                _streamEnds[stream] = end;
            }
            string id = NodeName(head);
            var tag = new NodeTag(NodeRole.Head, head.Branch, stream);
            if (head.Size is { } size) _nodes.Add(Node(id, new LinearSettings(size), [end], tag));
            else AddActionHead(id, end, tag);
            _outputs.Add(new GraphOutput(head, id));
        }

        void AddActionHead(string id, string end, NodeTag tag)
        {
            var parts = new List<string>();
            foreach (var slot in actions.Slots)
            {
                var branch = actions.Spec.Branches[slot.Index];
                var source = slot.Head.ParameterSource(branch);
                string part = id + "_" + (branch.Name ?? "b" + slot.Index.ToString(System.Globalization.CultureInfo.InvariantCulture));
                if (source.Computed > 0)
                {
                    _nodes.Add(Node(part, new LinearSettings(source.Computed), [end], tag));
                    parts.Add(part);
                }
                if (source.Learned > 0)
                {
                    _nodes.Add(Node(part + "_learned", new ConstantSettings(source.Learned, Trainable: true), [], tag));
                    parts.Add(part + "_learned");
                }
            }
            _nodes.Add(Node(id, new ConcatSettings(), parts, tag));
        }

        string BuildStream(string stream, Head head)
        {
            var group = stream == "shared" ? BranchGroup.Shared : head.Branch;
            var joined = new List<string>();
            foreach (var key in observations.Inputs) joined.Add(Encode(stream, key, group));
            foreach (var extra in head.ExtraInputs) joined.Add(ExtraInput(extra));
            string end = joined[0];
            if (joined.Count > 1)
            {
                end = stream + "_join";
                _nodes.Add(Node(end, new ConcatSettings(), joined, new NodeTag(NodeRole.Join, group, stream)));
            }
            for (int i = 0; i < template.Torso.Count; i++)
                end = Emit($"{stream}_{i}", template.Torso[i], end, new NodeTag(NodeRole.Torso, group, stream));
            if (template.Memory is { } memory) end = Emit(stream + "_memory", memory, end, new NodeTag(NodeRole.Memory, group, stream));
            return end;
        }

        string Encode(string stream, ObservationKey key, BranchGroup group)
        {
            var encoder = template.Encoders.FirstOrDefault(e => e.Input.Name == key.Name);
            string end = key.Name;
            if (encoder is null) return end;
            for (int i = 0; i < encoder.Layers.Count; i++)
                end = Emit($"{stream}_{NetworkGraph.IdFor(key.Name)}_{i}", encoder.Layers[i], end, new NodeTag(NodeRole.Encoder, group, stream));
            return end;
        }

        string ExtraInput(ObservationKey key)
        {
            if (_inputs.All(i => i.Id != key.Name))
                _inputs.Add(new GraphInput(key.Name, InputSource.Observation, key.Name,
                    key == ObservationKey.Action ? Shape.Of(actions.ValueSize) : key.DeclaredShape ?? Shape.Of(1)));
            return key.Name;
        }

        string Emit(string id, LayerSettings settings, string input, NodeTag tag)
        {
            _nodes.Add(Node(id, settings, [input], tag));
            return id;
        }

        static GraphNode Node(string id, LayerSettings settings, IReadOnlyList<string> inputs, NodeTag tag) =>
            new(id, LayerFor(settings), settings, inputs, tag);

        static LayerType LayerFor(LayerSettings settings) =>
            Discovery.Catalog<LayerType>.All.FirstOrDefault(l => l.SettingsType == settings.GetType())
            ?? throw DiagnosticException.Of(BadTemplate, settings.GetType().Name, $"No layer type takes {settings.GetType().Name}.");
    }
}
