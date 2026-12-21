using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.NN.Graphs;
using GodotRL.NN.Layers;
using GodotRL.NN.Tracing;
using GodotRL.Observations;
using GodotRL.Policies;

namespace GodotRL.NN.Networks;

/// <summary>
/// Joins a body's streams into one graph for <see cref="NetworkTracer"/>: one stream per <see cref="Streams.Of"/>, each
/// traced once, the plugin's heads on each (<see cref="PluginHeads"/>; a head's extra inputs its stream did not read
/// join its features first, as <c>&lt;head&gt;_join</c>), or the script's own heads. Then the shapes are analyzed; a
/// problem names the line that made the node.
/// </summary>
internal sealed class StreamAssembly
{
    readonly IStreamBody _body;
    readonly PolicyContext _context;
    readonly List<GraphInput> _available;
    readonly List<GraphNode> _nodes = new();
    readonly List<GraphOutput> _outputs = new();
    readonly HashSet<string> _read = new(StringComparer.Ordinal);
    readonly Dictionary<string, StreamTrace> _streams = new(StringComparer.Ordinal);
    IReadOnlyList<PathRename> _renames = [];
    Sharing _sharing;

    StreamAssembly(IStreamBody body, PolicyContext context)
    {
        _body = body;
        _context = context;
        var spec = context.Observations;
        _available = spec.Inputs.Select(key => new GraphInput(key.Name, InputSource.Observation, key.Name, spec.ShapeOf(key))).ToList();
    }

    public static TracedNetwork Assemble(IStreamBody body, PolicyContext context) => new StreamAssembly(body, context).Assemble();

    TracedNetwork Assemble()
    {
        if (_body.DefinesHeads)
        {
            var request = OwnHeadsRequest();
            var trace = _body.TraceStream(request);
            if (trace.Heads is not null) return OwnHeads(request, trace);
        }
        _sharing = _body.Sharing;
        foreach (var head in _context.Heads)
        {
            string stream = Streams.Of(head, _sharing);
            if (!_streams.TryGetValue(stream, out var trace))
            {
                var request = Request(stream, head.ExtraInputs);
                trace = _body.TraceStream(request);
                if (trace.Heads is not null) return OwnHeads(request, trace);
                _streams.Add(stream, trace);
                AddBody(trace, [trace.Features ?? ""], stream, _ => Streams.BranchOf(stream, head));
            }
            AddHead(head, stream, trace);
        }
        return Finish();
    }

    /// <summary>
    /// A script with its own heads is traced once, as the stream <c>shared</c> with every head's extra inputs. Its
    /// nodes are trained by the branch group of the heads that read them (both groups: shared), and it shares when some
    /// node is read by both groups, else it is separate. A <c>heads()</c> that returns nothing means <c>forward()</c> and
    /// the plugin's heads, as if the script had none.
    /// </summary>
    TracedNetwork OwnHeads(StreamRequest first, StreamTrace firstTrace)
    {
        var request = OwnHeadsRequest();
        var trace = SameInputs(first, request) ? firstTrace : _body.TraceStream(request);
        if (trace.Heads is null)
            throw DiagnosticException.Of(NetworkGraph.MissingHead, "heads", "heads() returned heads in one stream and nothing in another.");
        CheckActionReach(trace);
        var branches = BranchesByReach(trace);
        _sharing = branches.ContainsValue(BranchGroup.Shared) ? Sharing.Shared : Sharing.Separate;
        var outputs = _context.Heads.Select(h => trace.Heads.GetValueOrDefault(h)).OfType<string>();
        AddBody(trace, outputs, request.Stream, id => branches.GetValueOrDefault(id, BranchGroup.Shared));
        foreach (var head in _context.Heads)
            if (trace.Heads.TryGetValue(head, out var node)) _outputs.Add(new GraphOutput(head, node));
        return Finish();
    }

    StreamRequest OwnHeadsRequest() => Request(Streams.Shared, _context.Heads.SelectMany(h => h.ExtraInputs).ToArray());

    static bool SameInputs(StreamRequest a, StreamRequest b) =>
        a.Stream == b.Stream && a.HasAction == b.HasAction && a.Inputs.Select(i => i.Id).SequenceEqual(b.Inputs.Select(i => i.Id));

    /// <summary>Each node by the heads that read it: one group, or <see cref="BranchGroup.Shared"/> for nodes of both.</summary>
    Dictionary<string, BranchGroup> BranchesByReach(StreamTrace trace)
    {
        var branches = new Dictionary<string, BranchGroup>(StringComparer.Ordinal);
        foreach (var head in _context.Heads)
        {
            if (!trace.Heads!.TryGetValue(head, out var output)) continue;
            foreach (var id in Reach(trace, output))
                branches[id] = branches.TryGetValue(id, out var other) && other != head.Branch ? BranchGroup.Shared : head.Branch;
        }
        return branches;
    }

    /// <summary>
    /// The action is an input of the stream when any head reads it, but only a head that lists it as an extra input
    /// may depend on it: the policy acts before there is an action. A node of such a head that reads the action is
    /// <c>network.no_action</c> at its line.
    /// </summary>
    void CheckActionReach(StreamTrace trace)
    {
        string action = ObservationKey.Action.Name;
        var nodes = trace.Nodes.GroupBy(n => n.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        foreach (var head in _context.Heads)
        {
            if (head.ExtraInputs.Any(k => k.Name == action) || !trace.Heads!.TryGetValue(head, out var output)) continue;
            var reader = Reach(trace, output).Select(id => nodes.GetValueOrDefault(id)).OfType<GraphNode>()
                .FirstOrDefault(n => n.Inputs.Contains(action, StringComparer.Ordinal));
            if (reader is null && output != action) continue;
            var info = reader?.Info;
            var located = new[] { info, nodes.GetValueOrDefault(output)?.Info }.FirstOrDefault(i => i?.Source is not null) ?? info;
            throw NetworkTraceException.Of(TraceCodes.NoAction, reader is null ? "heads." + head.Name : "nodes." + reader.Id,
                $"The head '{head.Name}' reads the action{(info is null ? "" : $" through '{info.Path}'{At(info.Source)}")}, which it does not have: "
                + "it is computed before there is an action. Read the action only in the heads that take it (a Q head).",
                located?.Path ?? "", located?.Source);
        }
    }

    /// <summary>Every node id <paramref name="output"/> reads, itself included.</summary>
    static IEnumerable<string> Reach(StreamTrace trace, string output)
    {
        var inputs = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var node in trace.Nodes) inputs.TryAdd(node.Id, node.Inputs);
        var pending = new Stack<string>([output]);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (pending.Count > 0)
        {
            string id = pending.Pop();
            if (!seen.Add(id) || !inputs.TryGetValue(id, out var reads)) continue;
            yield return id;
            foreach (var read in reads) pending.Push(read);
        }
    }

    static string At(SourceLocation? source) => source is null ? "" : $" ({source})";

    StreamRequest Request(string stream, IReadOnlyList<ObservationKey> extras)
    {
        var inputs = new List<GraphInput>(_available.Count + extras.Count);
        inputs.AddRange(_available.Take(_context.Observations.Inputs.Count));
        foreach (var key in extras)
            if (inputs.All(i => i.Id != key.Name)) inputs.Add(Extra(key));
        return new StreamRequest(stream, inputs, extras.Any(k => k.Name == ObservationKey.Action.Name));
    }

    /// <summary>A head's extra input (the action, or a declared key), listed once after the observations.</summary>
    GraphInput Extra(ObservationKey key)
    {
        var input = _available.FirstOrDefault(i => i.Id == key.Name);
        if (input is not null) return input;
        input = new GraphInput(key.Name, InputSource.Observation, key.Name,
            key.Name == ObservationKey.Action.Name ? Tensors.Shape.Of(_context.Actions.ValueSize) : key.DeclaredShape ?? Tensors.Shape.Of(1));
        _available.Add(input);
        return input;
    }

    /// <summary>The stream's nodes in <see cref="CanonicalOrder"/> from <paramref name="outputs"/>, so the hash is the same in every language.</summary>
    void AddBody(StreamTrace trace, IEnumerable<string> outputs, string stream, Func<string, BranchGroup> branchOf)
    {
        foreach (var node in CanonicalOrder.Of(trace.Nodes, outputs))
        {
            var branch = branchOf(node.Id);
            var info = node.Info is { } traced
                ? traced with { Stream = stream, Part = GraphPart.Body, Branch = branch }
                : new NodeInfo(node.Id, stream, GraphPart.Body, branch);
            _nodes.Add(node with { Info = info });
        }
        foreach (var id in trace.InputsRead) _read.Add(id);
        if (_renames.Count == 0) _renames = trace.Renames;
    }

    void AddHead(Head head, string stream, StreamTrace trace)
    {
        string features = trace.Features
            ?? throw DiagnosticException.Of(NetworkGraph.MissingHead, stream, $"forward() returned no features in the stream '{stream}'.");
        var info = new NodeInfo("", stream, GraphPart.Head, head.Branch);
        var unread = head.ExtraInputs.Where(key => !trace.InputsRead.Contains(key.Name)).ToArray();
        if (unread.Length > 0)
        {
            string join = PluginHeads.NodeName(head) + "_join";
            AddNode(new HeadNode(join, new ConcatSettings(), [features, .. unread.Select(k => k.Name)]), info);
            foreach (var key in unread) _read.Add(key.Name);
            features = join;
        }
        var nodes = PluginHeads.For(head, features, _context.Actions);
        foreach (var node in nodes) AddNode(node, info);
        _outputs.Add(new GraphOutput(head, nodes[^1].Id));
    }

    void AddNode(HeadNode node, NodeInfo info) =>
        _nodes.Add(new GraphNode(node.Id, LayerType.Of(node.Settings), node.Settings, node.Inputs, Info: info with { Path = node.Id }));

    /// <summary>
    /// The graph: every observation input, read or not (a model's inputs are the observation, in order), then the
    /// extra inputs a stream read; the nodes, each id once; the shapes analyzed and each head of the size it needs.
    /// </summary>
    TracedNetwork Finish()
    {
        int observed = _context.Observations.Inputs.Count;
        var inputs = _available.Where((input, i) => i < observed || _read.Contains(input.Id)).ToArray();
        NodeIdClashes.Check(_nodes);
        var graph = new NetworkGraph(inputs, _nodes.ToArray(), _outputs.ToArray()) { Sharing = _sharing };
        var diagnostics = new DiagnosticList();
        graph.Analyze(_context.Heads, _context.Actions, diagnostics);
        if (diagnostics.HasErrors) throw Located(diagnostics, graph);
        return new TracedNetwork(graph, _renames, _body.Language);
    }

    /// <summary>Each problem of a node with the line that made it; the first error's module and line are the exception's.</summary>
    static NetworkTraceException Located(DiagnosticList diagnostics, NetworkGraph graph)
    {
        const string prefix = "nodes.";
        var located = new DiagnosticList();
        NodeInfo? first = null;
        foreach (var d in diagnostics.All)
        {
            string? id = d.Path.StartsWith(prefix, StringComparison.Ordinal) ? d.Path[prefix.Length..].Split('.')[0] : null;
            var info = id is null ? null : graph.FindNode(id)?.Info;
            if (d.Severity == Severity.Error && first is null && info is not null) first = info;
            located.Add(info is { Source: { } source } ? d with { Message = $"{d.Message} ({info.Path} at {source})" } : d);
        }
        return new NetworkTraceException(located, first?.Path ?? "", first?.Source);
    }
}
