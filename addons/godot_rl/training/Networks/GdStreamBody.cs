using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using GodotRL.Bridge;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.NN.Graphs;
using GodotRL.NN.Networks;
using GodotRL.Tensors;
using TraceKeys = GodotRL.Bridge.RLContract.Network.Keys;

namespace GodotRL.Networks;

/// <summary>
/// A GDScript network (<c>RLNetwork</c>) as a stream body: each stream is one call of the network contract's trace
/// (<see cref="RLContract.Network.Trace"/>), whose answer's nodes are read by the same node reader model files use.
/// A script that reports an error, stops with a script error or answers something else fails the trace, naming the
/// script, the module path and the line.
/// </summary>
internal sealed class GdStreamBody(Resource network) : IStreamBody
{
    public static readonly DiagnosticCode TraceFailed = new("network.trace_failed", Severity.Error,
        "A GDScript network script stopped with a script error while it was traced, or answered something that is not a trace.",
        "Read the script error in the Output panel (it names the line), fix the network script, and start again.");

    public NetworkLanguage Language => NetworkLanguage.GdScript;

    public Resource Network { get; } = network ?? throw new ArgumentNullException(nameof(network));

    public Sharing Sharing
    {
        get
        {
            var value = Network.Get(RLContract.Network.Sharing);
            if (value.VariantType == Variant.Type.Int && Enum.IsDefined((Sharing)value.AsInt32())) return (Sharing)value.AsInt32();
            throw DiagnosticException.Of(TraceFailed, ScriptPath, $"The network's '{RLContract.Network.Sharing}' is {value}, not one of RLNetwork.RLSharing.");
        }
    }

    /// <summary>
    /// The network's script overrides <c>_heads()</c>: a script lists the methods of its bases too, so it defines heads
    /// when it lists more of them than the <c>RLNetwork</c> base it extends.
    /// </summary>
    public bool DefinesHeads => _definesHeads ??= HeadsIn(Network.GetScript().As<Script>()) > HeadsIn(BaseOf(Network.GetScript().As<Script>()));

    bool? _definesHeads;

    public StreamTrace TraceStream(StreamRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var answer = Network.Call(RLContract.Network.Trace, RequestOf(request));
        if (answer.VariantType != Variant.Type.Dictionary)
            throw DiagnosticException.Of(TraceFailed, ScriptPath, $"Tracing the '{request.Stream}' stream gave no answer (a script error stopped it).");
        var data = answer.AsGodotDictionary();
        if (data.TryGetValue(TraceKeys.Error, out var error)) throw Failure(error);
        var trace = Read(data);
        CheckExpectedInputs(request, trace.Nodes, data);
        return trace;
    }

    /// <summary>The answer as a stream's trace; a part the reader cannot read fails naming the script.</summary>
    StreamTrace Read(Godot.Collections.Dictionary data)
    {
        try
        {
            return new StreamTrace(
                Array(data, TraceKeys.Nodes).Select(node => NetworkGraph.ReadNode(JsonOf(node))).ToArray(),
                Array(data, TraceKeys.InputsRead).Select(id => id.AsString()).ToArray(),
                Text(data, TraceKeys.Features),
                HeadsOf(data),
                Array(data, TraceKeys.Renames).Select(RenameOf).ToArray());
        }
        catch (DiagnosticException e)
        {
            var located = new DiagnosticList();
            foreach (var problem in e.Diagnostics.All)
                located.Add(problem with { Path = ScriptPath + ": " + problem.Path });
            throw new DiagnosticException(located);
        }
    }

    /// <summary>
    /// Each layer made with an expected input (<c>RLLayer.expected_input</c>) gets that shape, or the trace fails with
    /// <c>layer.bad_input</c> at the layer's line, as a C# layer's <see cref="NetworkLayer.ExpectedInput"/> does. GDScript
    /// records no shapes, so they are worked out here, node by node, as the C# recorder does while it records.
    /// </summary>
    void CheckExpectedInputs(StreamRequest request, IReadOnlyList<NN.Graphs.GraphNode> nodes, Godot.Collections.Dictionary data)
    {
        if (!data.TryGetValue(TraceKeys.ExpectedInputs, out var given) || given.VariantType == Variant.Type.Nil) return;
        if (given.VariantType != Variant.Type.Dictionary) throw Malformed(TraceKeys.ExpectedInputs, "a Dictionary of node ids to shapes");
        var expected = given.AsGodotDictionary();
        if (expected.Count == 0) return;
        var shapes = request.Inputs.ToDictionary(input => input.Id, input => input.Shape, StringComparer.Ordinal);
        foreach (var node in nodes)
        {
            var inputs = new Shape[node.Inputs.Count];
            bool known = true;
            for (int i = 0; i < inputs.Length; i++) known &= shapes.TryGetValue(node.Inputs[i], out inputs[i]!);
            if (!known) continue;
            if (expected.TryGetValue(node.Id, out var wanted) && inputs.Length > 0
                && Shape.Of(wanted.AsInt32Array()) is var want && !want.Equals(inputs[0]))
            {
                string path = node.Info?.Path ?? node.Id;
                var source = node.Info?.Source;
                throw NetworkTraceException.Of(NN.Layers.LayerCodes.BadInput, request.Stream + "." + path,
                    $"The layer '{path}'{(source is null ? "" : $" ({source})")} expects the input {want}; it got {inputs[0]}.", path, source);
            }
            if (node.Layer.Analyze(node.Settings, new ShapeList(inputs)).Output is { } output) shapes[node.Id] = output;
        }
    }

    static int HeadsIn(Script? script) =>
        script?.GetScriptMethodList().Count(method => method["name"].AsStringName() == RLContract.Network.Heads) ?? 0;

    static Script? BaseOf(Script? script)
    {
        for (; script is not null; script = script.GetBaseScript())
            if (script.ResourcePath == RLContract.Network.Base) return script;
        return null;
    }

    /// <summary>Where the script lives: its file, else the network resource's.</summary>
    string ScriptPath => RunnableScripts.ScriptPath(Network.GetScript().As<Script>()) is { Length: > 0 } script ? script : Network.ResourcePath;

    static Godot.Collections.Dictionary RequestOf(StreamRequest request)
    {
        var inputs = new Godot.Collections.Array();
        foreach (var input in request.Inputs)
            inputs.Add(new Godot.Collections.Dictionary { [TraceKeys.Id] = input.Id, [TraceKeys.Shape] = input.Shape.ToArray() });
        return new Godot.Collections.Dictionary
        {
            [TraceKeys.Stream] = request.Stream,
            [TraceKeys.HasAction] = request.HasAction,
            [TraceKeys.Inputs] = inputs,
        };
    }

    /// <summary>The script's own error: its code, at its file and line, naming the module path.</summary>
    DiagnosticException Failure(Variant error)
    {
        if (error.VariantType != Variant.Type.Dictionary) return DiagnosticException.Of(TraceFailed, ScriptPath, $"The trace failed: {error}.");
        var data = error.AsGodotDictionary();
        string file = Text(data, TraceKeys.File) is { Length: > 0 } f ? f : ScriptPath;
        int line = data.TryGetValue(TraceKeys.Line, out var given) && given.VariantType == Variant.Type.Int ? given.AsInt32() : 0;
        var source = new SourceLocation(file, line);
        string module = Text(data, TraceKeys.Path) ?? "";
        string message = Text(data, TraceKeys.Message) ?? "The network script failed while it was traced.";
        var code = Text(data, TraceKeys.Code) is { Length: > 0 } name ? DiagnosticCode.Named(name) : TraceFailed;
        return NetworkTraceException.Of(code, line > 0 ? source.ToString() : file, module.Length > 0 ? $"{module}: {message}" : message, module,
            line > 0 ? source : null);
    }

    IReadOnlyDictionary<Head, string>? HeadsOf(Godot.Collections.Dictionary data)
    {
        if (!data.TryGetValue(TraceKeys.Heads, out var heads) || heads.VariantType == Variant.Type.Nil) return null;
        if (heads.VariantType != Variant.Type.Dictionary) throw Malformed(TraceKeys.Heads, "a Dictionary of head names to node ids");
        return heads.AsGodotDictionary().ToDictionary(
            pair => NetworkGraph.HeadNamed(pair.Key.AsString(), TraceKeys.Heads),
            pair => pair.Value.AsString());
    }

    PathRename RenameOf(Variant rename) =>
        rename.VariantType == Variant.Type.Dictionary && rename.AsGodotDictionary() is var data
        && Text(data, TraceKeys.From) is { Length: > 0 } from && Text(data, TraceKeys.To) is { Length: > 0 } to
            ? new PathRename(from, to)
            : throw Malformed(TraceKeys.Renames, "a list of {from, to} paths");

    Godot.Collections.Array Array(Godot.Collections.Dictionary data, string key) =>
        !data.TryGetValue(key, out var value) || value.VariantType == Variant.Type.Nil ? []
        : value.VariantType == Variant.Type.Array ? value.AsGodotArray()
        : throw Malformed(key, "a list");

    static string? Text(Godot.Collections.Dictionary data, string key) =>
        data.TryGetValue(key, out var value) && value.VariantType is Variant.Type.String or Variant.Type.StringName ? value.AsString() : null;

    DiagnosticException Malformed(string key, string expected) =>
        DiagnosticException.Of(TraceFailed, ScriptPath, $"The trace's '{key}' is not {expected}.");

    static JsonElement JsonOf(Variant node)
    {
        using var json = JsonDocument.Parse(Json.Stringify(node));
        return json.RootElement.Clone();
    }
}
