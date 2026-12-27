using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.NN.Layers;
using GodotRL.Tensors;

namespace GodotRL.NN.Graphs;

/// <summary>
/// What one graph forward pass reads: the inputs in graph input order, and for a graph with memory nodes the
/// state [rows, StateSize] and episode starts [rows] (1 resets that row's state). With <see cref="Heads"/>, only those
/// heads and the nodes they read are computed. An input may be null: the nodes that read it, and the heads they feed,
/// are not computed (an acting pass leaves out the action a Q head reads).
/// </summary>
public readonly record struct GraphNetworkInput(LayerInputs Inputs, Tensor? State = null, Tensor? EpisodeStart = null,
                                           IReadOnlyList<Head>? Heads = null);

/// <summary>
/// The outputs of one graph forward pass, by head, and the next state. Each pass returns its own, so an output stays
/// valid while later passes run (a critic's target pass beside the pass it bootstraps). In a scope of an arena that
/// reuses tensors, a later scope reuses the object, as it reuses the tensors.
/// </summary>
public sealed class GraphOutputs
{
    readonly Head[] _heads;
    readonly Tensor?[] _values;

    internal GraphOutputs(Head[] heads)
    {
        _heads = heads;
        _values = new Tensor?[heads.Length];
    }

    public Tensor this[Head head] =>
        TryGet(head, out var value) ? value! : throw new ArgumentException($"This forward pass computed no '{head.Name}' head.", nameof(head));

    public bool TryGet(Head head, out Tensor? value)
    {
        int index = Array.IndexOf(_heads, head);
        value = index >= 0 ? _values[index] : null;
        return value is not null;
    }

    /// <summary>[rows, StateSize]; null when the graph has no memory nodes.</summary>
    public Tensor? State { get; internal set; }

    internal void Set(int output, Tensor value) => _values[output] = value;

    internal GraphOutputs Cleared()
    {
        Array.Clear(_values);
        State = null;
        return this;
    }
}

/// <summary>
/// A <see cref="NetworkGraph"/> built into modules (one child per node, keyed by node id, so weight paths
/// are <c>node_id.param</c>). Inputs in graph input order. Memory nodes (<see cref="LayerType.IsRecurrent"/>,
/// built as <c>RecurrentLayerModule</c>s) each own a slice of the state, in node order.
/// </summary>
public sealed class GraphNetwork : Module<GraphNetworkInput, GraphOutputs>
{
    readonly Module[] _modules;
    readonly int[][] _sources;
    readonly int[] _stateOffsets;
    readonly int[] _stateSizes;
    readonly RecurrentStep?[] _steps;
    readonly int[] _outputValues;
    readonly Tensor?[] _values;
    readonly Head[] _outputHeads;
    readonly Dictionary<string, int> _valueOf = new(StringComparer.Ordinal);
    readonly bool[] _all;
    readonly ScopedReuse<GraphOutputs> _outputs;
    readonly Tensor[][] _gathered;
    readonly Tensor[] _nextStates;
    readonly Tensor[] _stateParts;
    readonly Tensor?[] _unitMasks;
    IReadOnlyList<Head>? _lastHeads;
    bool[]? _lastNeeded;

    public GraphNetwork(NetworkGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        Graph = graph;
        var diagnostics = new DiagnosticList();
        var shapes = graph.Shapes(diagnostics);
        diagnostics.ThrowIfErrors();

        for (int i = 0; i < graph.Inputs.Count; i++) _valueOf[graph.Inputs[i].Id] = i;
        _modules = new Module[graph.Nodes.Count];
        _sources = new int[_modules.Length][];
        _stateOffsets = new int[_modules.Length];
        _stateSizes = new int[_modules.Length];
        _steps = new RecurrentStep?[_modules.Length];
        for (int n = 0; n < _modules.Length; n++)
        {
            var node = graph.Nodes[n];
            var inputShapes = new Shape[node.Inputs.Count];
            _sources[n] = new int[node.Inputs.Count];
            for (int i = 0; i < inputShapes.Length; i++)
            {
                inputShapes[i] = shapes[node.Inputs[i]];
                _sources[n][i] = _valueOf[node.Inputs[i]];
            }
            var module = node.Layer.Build(node.Settings, new ShapeList(inputShapes));
            AddChild(node.Id, module);
            _modules[n] = module;
            _stateOffsets[n] = StateSize;
            _stateSizes[n] = node.Layer.IsRecurrent ? node.Layer.Analyze(node.Settings, new ShapeList(inputShapes)).StateSize : 0;
            _steps[n] = node.Layer.IsRecurrent ? StepOf(module) : null;
            StateSize += _stateSizes[n];
            _valueOf[node.Id] = graph.Inputs.Count + n;
        }
        _values = new Tensor?[graph.Inputs.Count + _modules.Length];
        _outputValues = new int[graph.Outputs.Count];
        for (int o = 0; o < _outputValues.Length; o++) _outputValues[o] = _valueOf[graph.Outputs[o].Node];
        _outputHeads = new Head[graph.Outputs.Count];
        for (int o = 0; o < _outputHeads.Length; o++) _outputHeads[o] = graph.Outputs[o].Head;
        _all = new bool[_modules.Length];
        Array.Fill(_all, true);
        _outputs = new ScopedReuse<GraphOutputs>(() => new GraphOutputs(_outputHeads));
        _gathered = new Tensor[_modules.Length][];
        for (int n = 0; n < _modules.Length; n++) _gathered[n] = _sources[n].Length > 1 ? new Tensor[_sources[n].Length] : [];
        _nextStates = new Tensor[_modules.Length];
        int memoryNodes = 0;
        foreach (int size in _stateSizes)
            if (size > 0) memoryNodes++;
        _stateParts = new Tensor[memoryNodes];
        _unitMasks = new Tensor?[_modules.Length];
    }

    public NetworkGraph Graph { get; }
    /// <summary>The sum of the memory nodes' state sizes; 0 without any.</summary>
    public int StateSize { get; }

    /// <summary>The last forward pass's value of an input or node.</summary>
    internal Tensor? ValueOf(string id) => _valueOf.TryGetValue(id, out int index) ? _values[index] : null;

    /// <summary>
    /// From now on the node's values are multiplied with <paramref name="mask"/>, one factor for each place of the last axis; a mask it has already stays
    /// in force. Only for a network of one's own: a look at what happens without a unit.
    /// </summary>
    internal void MaskUnits(string node, Tensor mask)
    {
        int n = _valueOf[node] - Graph.Inputs.Count;
        _unitMasks[n] = _unitMasks[n] is { } before ? before * mask : mask;
    }

    internal void MaskUnitsLike(GraphNetwork other) => other._unitMasks.CopyTo(_unitMasks, 0);

    protected override GraphOutputs Compute(GraphNetworkInput inputs, in ForwardContext ctx)
    {
        if (inputs.Inputs.Count != Graph.Inputs.Count)
            throw new ArgumentException($"The graph reads {Graph.Inputs.Count} inputs; got {inputs.Inputs.Count}.", nameof(inputs));
        Array.Clear(_values);
        int rows = 1;
        for (int i = 0; i < Graph.Inputs.Count; i++)
        {
            Tensor? input = inputs.Inputs[i];
            _values[i] = input;
            if (input is not null) rows = Math.Max(rows, input.SizeOf(0));
        }
        var needed = Needed(inputs.Heads);
        var state = StateSize > 0 ? StartedState(inputs, rows) : null;
        var nextStates = StateSize > 0 ? _nextStates : null;

        for (int n = 0; n < _modules.Length; n++)
        {
            if (!needed[n] || !HasInputs(n))
            {
                if (_stateSizes[n] > 0) nextStates![n] = state!.SliceLast(_stateOffsets[n], _stateSizes[n]);
                continue;
            }
            var x = Gather(n);
            Tensor y;
            if (_steps[n] is { } step)
            {
                y = step(x, state!.SliceLast(_stateOffsets[n], _stateSizes[n]), out var next, ctx);
                nextStates![n] = next;
            }
            else y = ((TensorModule)_modules[n]).Forward(x, ctx);
            if (_unitMasks[n] is { } mask) y *= mask;
            _values[Graph.Inputs.Count + n] = ToRows(y, rows);
        }

        var outputs = _outputs.Next().Cleared();
        for (int o = 0; o < _outputValues.Length; o++)
            if (_values[_outputValues[o]] is { } value) outputs.Set(o, value);
        outputs.State = nextStates is null ? null : JoinStates(nextStates);
        return outputs;
    }

    /// <summary>Which nodes the heads read, per head list (cached by reference: head lists are static arrays).</summary>
    bool[] Needed(IReadOnlyList<Head>? heads)
    {
        if (heads is null) return _all;
        if (ReferenceEquals(heads, _lastHeads)) return _lastNeeded!;
        var needed = new bool[_modules.Length];
        var pending = new Stack<int>();
        for (int o = 0; o < _outputValues.Length; o++)
            foreach (var head in heads)
                if (Graph.Outputs[o].Head.Equals(head)) pending.Push(_outputValues[o]);
        while (pending.Count > 0)
        {
            int node = pending.Pop() - Graph.Inputs.Count;
            if (node < 0 || needed[node]) continue;
            needed[node] = true;
            foreach (int source in _sources[node]) pending.Push(source);
        }
        _lastHeads = heads;
        _lastNeeded = needed;
        return needed;
    }

    bool HasInputs(int node)
    {
        foreach (int source in _sources[node])
            if (_values[source] is null) return false;
        return true;
    }

    delegate Tensor RecurrentStep(LayerInputs x, Tensor state, out Tensor next, in ForwardContext ctx);

    /// <summary>The memory module's <c>Step</c>, bound once (its settings type is only known at run time).</summary>
    static RecurrentStep StepOf(Module module) =>
        module.GetType().GetMethod("Step")!.CreateDelegate<RecurrentStep>(module);

    LayerInputs Gather(int node)
    {
        var sources = _sources[node];
        if (sources.Length == 1) return new LayerInputs(_values[sources[0]]!);
        var parts = _gathered[node];
        for (int i = 0; i < parts.Length; i++) parts[i] = _values[sources[i]]!;
        return new LayerInputs(parts);
    }

    /// <summary>A constant's single row broadcast to the batch, so every node value is [rows, …].</summary>
    static Tensor ToRows(Tensor y, int rows)
    {
        if (y.Rank < 2 || y.SizeOf(0) == rows || y.SizeOf(0) != 1) return y;
        Span<int> shape = stackalloc int[y.Rank];
        y.Shape.CopyTo(shape);
        shape[0] = rows;
        return y.BroadcastTo(shape);
    }

    Tensor StartedState(GraphNetworkInput inputs, int rows)
    {
        var state = inputs.State ?? Tensor.Zeros(rows, StateSize);
        if (inputs.EpisodeStart is not { } start) return state;
        return state * (1f - start.Reshape(rows, 1));
    }

    Tensor JoinStates(Tensor[] nextStates)
    {
        int count = 0;
        for (int n = 0; n < nextStates.Length; n++)
            if (_stateSizes[n] > 0) _stateParts[count++] = nextStates[n];
        return count == 1 ? _stateParts[0] : Tensor.Concat(_stateParts);
    }
}
