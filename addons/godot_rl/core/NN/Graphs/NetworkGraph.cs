using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GodotRL.Actions;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Keys;
using GodotRL.Models;
using GodotRL.NN.Layers;
using GodotRL.Tensors;

namespace GodotRL.NN.Graphs;

/// <summary>One input of a graph: what it reads and its per-sample shape. An observation input's id is its key's name.</summary>
public sealed record GraphInput(string Id, InputSource Source, string Name, Shape Shape);

/// <summary>
/// One layer node: id (the weight path prefix), layer type, settings and input node ids. <see cref="Info"/> (module path,
/// stream, part, branch, source) comes from the tracer and is not part of the network hash.
/// </summary>
public sealed record GraphNode(string Id, LayerType Layer, LayerSettings Settings, IReadOnlyList<string> Inputs, NodeInfo? Info = null);

/// <summary>Which node provides a head.</summary>
public sealed record GraphOutput(Head Head, string Node);

/// <summary>
/// A network as data: inputs, layer nodes in topological order, outputs by head. Its canonical JSON is the
/// stored form, the <c>graph</c> section of a .rlmodel, and the source of the network hash.
/// </summary>
public sealed class NetworkGraph
{
    public static readonly DiagnosticCode MissingHead = new("network.missing_head", Severity.Error,
        "The network has no node for a head the algorithm needs (such as the policy or value).",
        "Give every head the algorithm needs from heads() (RLStd.RLHeads / Std.Heads name them), or leave heads() out so the plugin adds them.");
    public static readonly DiagnosticCode HeadSize = new("network.head_size", Severity.Error,
        "A head of the network gives another number of values per row than the algorithm needs (a policy head: one per action parameter; a value head: one).",
        "Make the layer that gives the head as wide as the message says.");
    public static readonly DiagnosticCode BadNode = new("network.bad_node", Severity.Error,
        "A network graph names an input or node twice, or reads an observation that does not exist.",
        "Give every node and input its own name, and read only observations the agent writes.");
    [GdCatalogConstant("GRAPH_VERSION")]
    public const int GraphVersion = 2;

    /// <summary>
    /// A node id built from any name, a path key's for one (<c>eyes/patch</c> → <c>eyes_patch</c>): a node id is a part
    /// name, so the separators of part paths ('/' and '.') become '_'. Two names that meet are two nodes of one id, which
    /// the graph check reports.
    /// </summary>
    public static string IdFor(string name) => name.Replace('/', '_').Replace('.', '_');

    public NetworkGraph(IReadOnlyList<GraphInput> inputs, IReadOnlyList<GraphNode> nodes, IReadOnlyList<GraphOutput> outputs)
    {
        Inputs = inputs;
        Nodes = nodes;
        Outputs = outputs;
    }

    public IReadOnlyList<GraphInput> Inputs { get; }
    public IReadOnlyList<GraphNode> Nodes { get; }
    public IReadOnlyList<GraphOutput> Outputs { get; }
    /// <summary>
    /// How the traced network's streams share weights (a script's own heads are one shared stream); null for a graph made
    /// by hand. Kept by every graph made from this one (export, renames), so a model's actor-only graph still says it.
    /// Written as <c>"sharing"</c> with the node info, and like it not part of the hash.
    /// </summary>
    public Sharing? Sharing { get; init; }

    public GraphOutput? FindOutput(Head head)
    {
        foreach (var output in Outputs)
            if (output.Head.Equals(head)) return output;
        return null;
    }

    public GraphNode? FindNode(string id)
    {
        foreach (var node in Nodes)
            if (node.Id == id) return node;
        return null;
    }

    /// <summary>Shapes and parameter counts per node; every declared head present, one row of its size (<see cref="Head.Size"/>, else the actions' parameters).</summary>
    public void Analyze(IReadOnlyList<Head> heads, ActionLayout actions, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(heads);
        ArgumentNullException.ThrowIfNull(actions);
        var shapes = Shapes(diagnostics);
        foreach (var head in heads)
        {
            if (FindOutput(head) is not { } output)
            {
                diagnostics.Error(MissingHead, "outputs", $"No node provides the head '{head.Name}'.");
                continue;
            }
            int size = head.Size ?? actions.ParameterSize;
            if (shapes.TryGetValue(output.Node, out var shape) && (shape.Rank != 1 || shape[0] != size))
                diagnostics.Error(HeadSize, "nodes." + output.Node,
                    $"The head '{head.Name}' gives {shape} per row; the algorithm needs [{size}].");
        }
    }

    /// <summary>
    /// The per-row output shape of every input and node by id, in graph order; a node whose inputs are unknown or
    /// whose layer rejects them is reported (<c>network.bad_node</c> or the layer's code) and left out.
    /// </summary>
    public IReadOnlyDictionary<string, Shape> Shapes(DiagnosticList diagnostics) => Walk(diagnostics).Shapes;

    /// <summary>
    /// What each node's layer says about it (output shape, parameter count, state size, summary) by node id, in graph
    /// order; the same walk and problems as the shapes. The editor's network view reads it.
    /// </summary>
    public IReadOnlyDictionary<string, LayerReport> Reports(DiagnosticList diagnostics) => Walk(diagnostics).Reports;

    (Dictionary<string, Shape> Shapes, Dictionary<string, LayerReport> Reports) Walk(DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        var shapes = new Dictionary<string, Shape>(StringComparer.Ordinal);
        var reports = new Dictionary<string, LayerReport>(StringComparer.Ordinal);
        foreach (var input in Inputs)
            if (!shapes.TryAdd(input.Id, input.Shape))
                diagnostics.Error(BadNode, "inputs." + input.Id, $"Two inputs or nodes are named '{input.Id}'.");
        foreach (var node in Nodes)
        {
            string path = "nodes." + node.Id;
            if (shapes.ContainsKey(node.Id))
            {
                diagnostics.Error(BadNode, path, $"Two inputs or nodes are named '{node.Id}'.");
                continue;
            }
            var inputs = new Shape[node.Inputs.Count];
            bool known = true;
            for (int i = 0; i < inputs.Length; i++)
            {
                if (shapes.TryGetValue(node.Inputs[i], out var shape)) inputs[i] = shape;
                else
                {
                    diagnostics.Error(BadNode, path, $"The input '{node.Inputs[i]}' is not an earlier node or graph input.");
                    known = false;
                }
            }
            if (!known) continue;
            var report = node.Layer.Analyze(node.Settings, new ShapeList(inputs));
            diagnostics.Under(path).AddRange(report.Diagnostics);
            reports[node.Id] = report;
            if (report.Output is { } output) shapes[node.Id] = output;
        }
        foreach (var output in Outputs)
            if (!shapes.ContainsKey(output.Node))
                diagnostics.Error(BadNode, "outputs." + output.Head.Name, $"No node is named '{output.Node}'.");
        return (shapes, reports);
    }

    /// <summary>Hash of the canonical JSON without node info: the network part of a policy signature.</summary>
    public string Hash()
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(Canonical(withInfo: false)));
        return Convert.ToHexStringLower(hash.AsSpan(0, 16));
    }

    public string Summary()
    {
        var sb = new StringBuilder();
        foreach (var input in Inputs) sb.Append(input.Id).Append(": ").Append(input.Name).Append(' ').Append(input.Shape).Append('\n');
        foreach (var node in Nodes)
            sb.Append(node.Id).Append(": ").Append(node.Layer.Id).Append(" (").Append(node.Layer.Summary(node.Settings))
              .Append(") <- ").Append(string.Join(", ", node.Inputs)).Append('\n');
        foreach (var output in Outputs) sb.Append(output.Head.Name).Append(" = ").Append(output.Node).Append('\n');
        return sb.ToString();
    }

    string Canonical(bool withInfo)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream)) Write(w, null, withInfo);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Canonical JSON. <paramref name="weights"/>, when given, writes each parameter's block reference.</summary>
    public void WriteJson(Utf8JsonWriter w, IReadOnlyDictionary<string, (int Offset, int Count)>? weights = null) =>
        Write(w, weights, withInfo: true);

    void Write(Utf8JsonWriter w, IReadOnlyDictionary<string, (int Offset, int Count)>? weights, bool withInfo)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.WriteStartObject();
        w.WriteNumber("graph_version", GraphVersion);
        if (withInfo && Sharing is { } sharing) w.WriteString("sharing", Module.SnakeCase(sharing.ToString()));
        w.WriteStartArray("inputs");
        foreach (var input in Inputs)
        {
            w.WriteStartObject();
            w.WriteString("id", input.Id);
            w.WriteString("source", Module.SnakeCase(input.Source.ToString()));
            w.WriteString("name", input.Name);
            w.WriteStartArray("shape");
            foreach (int d in input.Shape.ToArray()) w.WriteNumberValue(d);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteStartArray("nodes");
        foreach (var node in Nodes) WriteNode(w, node, weights, withInfo);
        w.WriteEndArray();
        w.WriteStartArray("outputs");
        foreach (var output in Outputs)
        {
            w.WriteStartObject();
            w.WriteString("head", output.Head.Name);
            w.WriteString("node", output.Node);
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteEndObject();
    }

    static void WriteNode(Utf8JsonWriter w, GraphNode node, IReadOnlyDictionary<string, (int Offset, int Count)>? weights, bool withInfo)
    {
        w.WriteStartObject();
        w.WriteString("id", node.Id);
        w.WriteString("op", node.Layer.Id);
        SettingsJson.Of(node.Settings.GetType()).Write(w, node.Settings);
        if (node.Inputs.Count > 0)
        {
            w.WriteStartArray("inputs");
            foreach (var input in node.Inputs) w.WriteStringValue(input);
            w.WriteEndArray();
        }
        if (withInfo && node.Info is { } info) WriteInfo(w, info);
        if (weights is not null)
        {
            string prefix = node.Id + ".";
            bool any = false;
            foreach (var (path, block) in weights.Where(p => p.Key.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(p => p.Value.Offset))
            {
                if (!any) w.WriteStartObject("weights");
                any = true;
                w.WriteStartObject(path[prefix.Length..]);
                w.WriteNumber("offset", block.Offset);
                w.WriteNumber("count", block.Count);
                w.WriteEndObject();
            }
            if (any) w.WriteEndObject();
        }
        w.WriteEndObject();
    }

    static void WriteInfo(Utf8JsonWriter w, NodeInfo info)
    {
        w.WriteStartObject("info");
        w.WriteString("path", info.Path);
        w.WriteString("stream", info.Stream);
        w.WriteString("part", Module.SnakeCase(info.Part.ToString()));
        w.WriteString("branch", Module.SnakeCase(info.Branch.ToString()));
        if (info.Source is { } source)
        {
            w.WriteString("file", source.File);
            w.WriteNumber("line", source.Line);
        }
        w.WriteEndObject();
    }

    static NodeInfo ReadInfo(HeaderJson info)
    {
        var source = info.Has("file") ? new SourceLocation(info.Text("file"), info.Whole("line")) : null;
        return new NodeInfo(info.Text("path"), info.Text("stream"), EnumNamed<GraphPart>(info.Text("part"), info.Path),
            EnumNamed<BranchGroup>(info.Text("branch"), info.Path), source);
    }

    /// <summary>File boundary: layer ids resolve through the layer catalog here.</summary>
    public static NetworkGraph ReadJson(JsonElement json, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        try
        {
            return Read(HeaderJson.Object(json, "graph"), null);
        }
        catch (DiagnosticException e)
        {
            diagnostics.AddRange(e.Diagnostics);
            return new NetworkGraph([], [], []);
        }
    }

    /// <summary>The graph and, per weight path (<c>node.param</c>), its block in the file.</summary>
    internal static NetworkGraph Read(HeaderJson data, Dictionary<string, (int Offset, int Count)>? blocks)
    {
        int version = data.Whole("graph_version");
        if (version != GraphVersion) throw HeaderJson.Bad("graph.graph_version", $"Graph version {version}; this build reads {GraphVersion}.");
        var inputs = data.Objects("inputs").Select(ReadInput).ToArray();
        var nodes = data.Objects("nodes").Select(n => ReadNode(n, blocks)).ToArray();
        var outputs = data.Objects("outputs").Select(o => new GraphOutput(HeadNamed(o.Text("head"), o.Path), o.Text("node"))).ToArray();
        return new NetworkGraph(inputs, nodes, outputs)
        {
            Sharing = data.Has("sharing") ? EnumNamed<Sharing>(data.Text("sharing"), data.Path + ".sharing") : null,
        };
    }

    /// <summary>
    /// One node's canonical JSON (with its <c>info</c>), as <see cref="WriteJson"/> writes it inside <c>nodes</c> and a
    /// network recorder in another language writes it; throws a <see cref="DiagnosticException"/> for a node it cannot read.
    /// </summary>
    public static GraphNode ReadNode(JsonElement node) => ReadNode(HeaderJson.Object(node, "graph.nodes"), null);

    static GraphInput ReadInput(HeaderJson input)
    {
        string source = input.Text("source");
        var kind = Enum.GetValues<InputSource>().Cast<InputSource?>().FirstOrDefault(s => Module.SnakeCase(s.ToString()!) == source)
                   ?? throw HeaderJson.Bad(input.Path + ".source", $"'{source}' is not an input source.");
        return new GraphInput(input.Text("id"), kind, input.Text("name"), Shape.Of(input.Wholes("shape")));
    }

    static GraphNode ReadNode(HeaderJson node, Dictionary<string, (int Offset, int Count)>? blocks)
    {
        string id = node.Text("id");
        string path = "graph.nodes." + id;
        string op = node.Text("op");
        if (!Catalog<LayerType>.TryGet(op, out var layer)) throw DiagnosticException.Of(BadNode, path, $"No layer type is named '{op}'.");
        var settings = (LayerSettings)SettingsJson.Of(layer.SettingsType).Read(node.Element, path);
        var inputs = node.Strings("inputs", required: false);
        var info = node.Has("info") ? ReadInfo(node.Child("info")) : null;
        if (blocks is not null && node.Has("weights"))
            foreach (var (parameter, block) in node.Child("weights").Properties())
            {
                var b = HeaderJson.Object(block, path + ".weights." + parameter);
                blocks[id + "." + parameter] = (b.Whole("offset"), b.Whole("count"));
            }
        return new GraphNode(id, layer, settings, inputs, info);
    }

    static T EnumNamed<T>(string text, string path) where T : struct, Enum
    {
        foreach (var value in Enum.GetValues<T>())
            if (Module.SnakeCase(value.ToString()) == text) return value;
        throw HeaderJson.Bad(path, $"'{text}' is not a {typeof(T).Name}.");
    }

    /// <summary>The head a file names: the exported policy head directly, any other through the key index; else a <c>model.bad_header</c> exception at <paramref name="path"/>.</summary>
    public static Head HeadNamed(string name, string path) =>
        name == Std.Heads.Policy.Name ? Std.Heads.Policy
        : KeyIndex.Find<Head>(name) ?? throw HeaderJson.Bad(path + ".head", $"No head is named '{name}'.");
}
