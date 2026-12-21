using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.NN.Graphs;
using GodotRL.NN.Layers;
using GodotRL.NN.Networks;
using GodotRL.Tensors;

namespace GodotRL.NN.Tracing;

/// <summary>
/// Records one stream of a trace: graph inputs, then one <see cref="GraphNode"/> per layer call or operator, in call
/// order, each with its <see cref="NodeInfo"/>. Node ids are the stream and the module path with '.' as '_'
/// (<c>actor_torso_layers_0</c>), the weight path prefix. An operator recorded while a module's <c>forward</c> runs is
/// named in that module's scope (<c>torso.block.add_0</c>). Each node's output shape is found as it is recorded, so a
/// script can read <see cref="Symbol.Shape"/>; the graph analysis afterwards is the one that reports problems.
/// </summary>
public sealed class TraceRecorder
{
    internal const string FlattenName = "flatten";
    const string ConcatName = "concat";

    [ThreadStatic] static TraceRecorder? _active;

    readonly List<GraphInput> _inputs = new();
    readonly Dictionary<string, Symbol> _inputSymbols = new(StringComparer.Ordinal);
    readonly List<GraphNode> _nodes = new();
    readonly Dictionary<NetworkModule, string> _paths = new(ReferenceEqualityComparer.Instance);
    readonly HashSet<NetworkModule> _called = new(ReferenceEqualityComparer.Instance);
    readonly Stack<Scope> _scopes = new();
    readonly Dictionary<(string Scope, string Name), int> _opCounts = new();

    public TraceRecorder(string stream)
    {
        ArgumentException.ThrowIfNullOrEmpty(stream);
        Stream = stream;
        _scopes.Push(new Scope("", null));
    }

    public string Stream { get; }
    /// <summary>The graph inputs this stream read, in the order it first read them.</summary>
    public IReadOnlyList<GraphInput> Inputs => _inputs;
    public IReadOnlyList<GraphNode> Nodes => _nodes;

    /// <summary>The recorder of the trace running on this thread: what a layer with no inputs (a constant) records on.</summary>
    public static TraceRecorder Active => _active ?? throw DiagnosticException.Of(TraceCodes.NotTraced, "",
        "A layer was called while no network was traced; call layers only inside forward() or heads().");

    /// <summary>Makes this the <see cref="Active"/> recorder until the result is disposed.</summary>
    internal IDisposable Activate()
    {
        var previous = _active;
        _active = this;
        return new Restore(() => _active = previous);
    }

    /// <summary>Adopts the module paths of the traced script (<see cref="ModuleTree"/>); only these modules may record.</summary>
    internal void Adopt(ModuleTree modules)
    {
        foreach (var (module, path) in modules.Paths) _paths[module] = path;
    }

    /// <summary>A module's path in this trace; null when it is no field of the traced script.</summary>
    public string? PathOf(NetworkModule module) => _paths.GetValueOrDefault(module);

    /// <summary>A graph input (an observation key, or the action), shared by every stream that reads it.</summary>
    public Symbol Input(GraphInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (_inputSymbols.TryGetValue(input.Id, out var read))
        {
            if (!Equals(read.Shape, input.Shape))
                throw DiagnosticException.Of(NetworkGraph.BadNode, "inputs." + input.Id,
                    $"The input '{input.Id}' was read as {read.Shape} and as {input.Shape}.");
            return read;
        }
        var symbol = new Symbol(this, input.Id, input.Shape);
        _inputs.Add(input);
        _inputSymbols.Add(input.Id, symbol);
        return symbol;
    }

    /// <summary>One node of a layer the network script made, at the layer's module path. A layer records once per stream.</summary>
    public Symbol Layer(NetworkModule owner, LayerSettings settings, ReadOnlySpan<Symbol> inputs)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(settings);
        var source = (owner as NetworkLayer)?.Source;
        string path = PathOf(owner) ?? throw NotAField(owner, source);
        if (!_called.Add(owner))
            throw NetworkTraceException.Of(TraceCodes.LayerCalledTwice, path,
                $"The layer '{path}'{At(source)} was called twice in the stream '{Stream}'; make one layer per call.", path, source);
        CheckExpectedInput(owner as NetworkLayer, path, inputs);
        return Record(path, settings, inputs, source);
    }

    public Symbol Map(OpKind op, Symbol input)
    {
        ArgumentNullException.ThrowIfNull(op);
        return Map(new MapSettings(op), input);
    }

    /// <summary>One map node of <c>settings.Op</c> with its arguments (a clamp's bounds), named after the op.</summary>
    public Symbol Map(MapSettings settings, Symbol input)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(settings.Op);
        return Op(settings.Op.Id, settings, [input]);
    }

    public Symbol Binary(OpKind op, Symbol a, Symbol b)
    {
        ArgumentNullException.ThrowIfNull(op);
        return Op(op.Id, new BinarySettings(op), [a, b]);
    }

    public Symbol Concat(ReadOnlySpan<Symbol> parts) => Op(ConcatName, new ConcatSettings(), parts);

    /// <summary>An operator's node, named <c>name_k</c> in the scope of the module whose <c>forward</c> runs (k counts the name there).</summary>
    internal Symbol Op(string name, LayerSettings settings, ReadOnlySpan<Symbol> inputs)
    {
        var scope = _scopes.Peek();
        int k = _opCounts.GetValueOrDefault((scope.Path, name));
        _opCounts[(scope.Path, name)] = k + 1;
        string local = name + "_" + k.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return Record(scope.Path.Length == 0 ? local : scope.Path + "." + local, settings, inputs, scope.Source);
    }

    /// <summary>
    /// The scope a module's <c>forward</c> runs in, until the result is disposed: operators recorded meanwhile are
    /// named under its path and get <paramref name="source"/> (the line that called it).
    /// </summary>
    public IDisposable Calling(NetworkModule module, SourceLocation? source = null)
    {
        ArgumentNullException.ThrowIfNull(module);
        string path = PathOf(module) ?? throw NotAField(module, source);
        _scopes.Push(new Scope(path, source));
        return new Restore(() => _scopes.Pop());
    }

    Symbol Record(string path, LayerSettings settings, ReadOnlySpan<Symbol> inputs, SourceLocation? source)
    {
        var layer = LayerType.Of(settings);
        var ids = new string[inputs.Length];
        var shapes = new Shape?[inputs.Length];
        for (int i = 0; i < inputs.Length; i++)
        {
            var input = Own(inputs[i], path);
            ids[i] = input.Node;
            shapes[i] = input.Shape;
        }
        string id = NetworkGraph.IdFor(Stream + "." + path);
        var info = new NodeInfo(path, Stream, GraphPart.Body, BranchGroup.Shared, source);
        _nodes.Add(new GraphNode(id, layer, settings, ids, Info: info));
        return new Symbol(this, id, OutputShape(layer, settings, shapes));
    }

    /// <summary>The node's output shape on the shape device; null when an input's is unknown or the layer rejects them.</summary>
    static Shape? OutputShape(LayerType layer, LayerSettings settings, Shape?[] inputs)
    {
        var known = new Shape[inputs.Length];
        for (int i = 0; i < inputs.Length; i++)
        {
            if (inputs[i] is not { } shape) return null;
            known[i] = shape;
        }
        return layer.Analyze(settings, new ShapeList(known)).Output;
    }

    void CheckExpectedInput(NetworkLayer? layer, string path, ReadOnlySpan<Symbol> inputs)
    {
        if (layer?.ExpectedInput is not { } expected || inputs.Length == 0 || inputs[0]?.Shape is not { } actual) return;
        if (!expected.Equals(actual))
            throw NetworkTraceException.Of(LayerCodes.BadInput, Stream + "." + path,
                $"The layer '{path}'{At(layer.Source)} expects the input {expected}; it got {actual}.", path, layer.Source);
    }

    Symbol Own(Symbol? symbol, string path)
    {
        if (symbol is null) throw new ArgumentNullException(nameof(symbol), $"A null input reached '{path}'.");
        if (!ReferenceEquals(symbol.Recorder, this))
            throw DiagnosticException.Of(TraceCodes.NotTraced, path,
                $"'{path}' read '{symbol.Node}', a value of another trace (stream '{symbol.Recorder.Stream}'); keep values inside one forward().");
        return symbol;
    }

    /// <summary>The symbol a script returned, checked to be of this trace.</summary>
    internal Symbol Own(Symbol? symbol) => Own(symbol, "forward()");

    static DiagnosticException NotAField(NetworkModule module, SourceLocation? source) =>
        NetworkTraceException.Of(TraceCodes.NotTraced, module.GetType().Name,
            $"A {module.GetType().Name}{At(source)} was called but is no field of the network (or of its modules); make it in _build() and keep it in a field.",
            "", source);

    static string At(SourceLocation? source) => source is null ? "" : $" ({source})";

    internal static DiagnosticException DataBranch(Symbol value) => DiagnosticException.Of(TraceCodes.DataBranch, value.Node,
        $"The value of '{value.Node}' was used as a condition; a network is traced before it has values.");

    readonly record struct Scope(string Path, SourceLocation? Source);

    sealed class Restore(Action restore) : IDisposable
    {
        Action? _restore = restore;

        public void Dispose()
        {
            _restore?.Invoke();
            _restore = null;
        }
    }
}
