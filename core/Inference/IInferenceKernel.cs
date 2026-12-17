using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using GodotRL.Diagnostics;
using GodotRL.NN.Graphs;
using GodotRL.NN.Layers;
using GodotRL.Tensors;

namespace GodotRL.Inference;

/// <summary>
/// The allocation-free inference fast path of one graph node: reads its inputs' rows, writes its output rows.
/// Built once per model by the layer's static <c>Kernel(settings, context)</c>.
/// </summary>
public interface IInferenceKernel
{
    int OutputSize { get; }
    void Run(ReadOnlySpan<float> input, Span<float> output, int rows);
}

/// <summary>A node with inputs from more than one node.</summary>
public interface IMultiInputKernel : IInferenceKernel
{
    void Run(ReadOnlySpan<int> inputOffsets, ReadOnlySpan<float> scratch, Span<float> output, int rows);
}

/// <summary>A memory layer's kernel: reads each row's state, writes its next state (the built-in ones: LSTM, GRU).</summary>
public interface IRecurrentKernel : IInferenceKernel
{
    int StateSize { get; }
    /// <summary>Fills a fresh state (episode start).</summary>
    void Reset(Span<float> state);
    /// <summary><paramref name="state"/> and <paramref name="nextState"/> are [rows, StateSize].</summary>
    void Run(ReadOnlySpan<float> input, ReadOnlySpan<float> state, Span<float> nextState, Span<float> output, int rows);
}

/// <summary>What a layer's kernel factory gets: input sizes, the node's weights by parameter, diagnostics.</summary>
public sealed class KernelContext
{
    readonly Func<string, ReadOnlyMemory<float>> _weights;

    internal KernelContext(GraphNode node, ShapeList inputs, DiagnosticList diagnostics, Func<string, ReadOnlyMemory<float>> weights)
    {
        Node = node;
        Inputs = inputs;
        Diagnostics = diagnostics;
        _weights = weights;
    }

    public static readonly DiagnosticCode BadWeights = new("inference.bad_weights", Severity.Error,
        "A model file has no weights, or the wrong number of weights, for one of its layers.",
        "Export the model again from its run.");

    public GraphNode Node { get; }
    public ShapeList Inputs { get; }
    public DiagnosticList Diagnostics { get; }
    /// <summary>Values per row of the first input.</summary>
    public int InputSize => Inputs.Count > 0 ? Inputs[0].Size : 0;

    /// <summary>The weights of <paramref name="parameter"/> (<c>Linear.Weight</c>), row-major as saved.</summary>
    public ReadOnlyMemory<float> Weights(NN.ParamSpec parameter)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        var values = _weights(Node.Id + "." + parameter.Name);
        if (values.IsEmpty) Diagnostics.Error(BadWeights, Node.Id + "." + parameter.Name, "The model has no weights for this parameter.");
        return values;
    }

    /// <summary>The weights of <paramref name="parameter"/>, which must hold exactly <paramref name="count"/> values.</summary>
    public ReadOnlyMemory<float> Weights(NN.ParamSpec parameter, int count)
    {
        var values = Weights(parameter);
        if (values.IsEmpty) return new float[count];
        if (values.Length == count) return values;
        Diagnostics.Error(BadWeights, Node.Id + "." + parameter.Name, $"Holds {values.Length} values; the node needs {count}.");
        return new float[count];
    }

    public bool HasWeights(NN.ParamSpec parameter) => !_weights(Node.Id + "." + (parameter ?? throw new ArgumentNullException(nameof(parameter))).Name).IsEmpty;
}

/// <summary>
/// Kernels of a whole graph in node order, with one scratch buffer. Allocation-free per call. A graph with
/// memory nodes (<see cref="IRecurrentKernel"/>) has a <see cref="StateSize"/>: the caller keeps each row's state.
/// Observation inputs are read from each row in graph input order.
/// </summary>
public sealed class KernelGraph
{
    public static readonly DiagnosticCode NoKernel = new("inference.no_kernel", Severity.Error,
        "The model uses a layer or operation this runtime cannot run.",
        "Play the model in the .NET build, or train it with layers the GDScript runtime supports (the export warns about them).");

    delegate IInferenceKernel KernelFactory(LayerSettings settings, KernelContext context);
    static readonly ConcurrentDictionary<LayerType, KernelFactory?> Factories = new();

    sealed class Step
    {
        public required IInferenceKernel Kernel;
        public required int[] Sources;
        public int[] InputOffsets = [];
        public int Output;
        public int StateOffset;
        public float[] State = [];
        public float[] NextState = [];
    }

    readonly NetworkGraph _graph;
    readonly int[] _inputWidths;
    readonly int[] _widths;
    readonly int[] _offsets;
    readonly Step[] _steps;
    readonly Dictionary<Keys.Head, int> _outputs = new();
    float[] _scratch = [];
    int _rows;
    int _maxRows;

    public KernelGraph(NetworkGraph graph, Func<string, ReadOnlyMemory<float>> weights, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(weights);
        ArgumentNullException.ThrowIfNull(diagnostics);
        _graph = graph;
        var shapes = graph.Shapes(diagnostics);
        var valueOf = new Dictionary<string, int>(StringComparer.Ordinal);
        _inputWidths = new int[graph.Inputs.Count];
        _widths = new int[graph.Inputs.Count + graph.Nodes.Count];
        for (int i = 0; i < graph.Inputs.Count; i++)
        {
            valueOf[graph.Inputs[i].Id] = i;
            _inputWidths[i] = _widths[i] = graph.Inputs[i].Shape.Size;
            InputSize += _inputWidths[i];
        }
        var steps = new List<Step>();
        for (int n = 0; n < graph.Nodes.Count; n++)
        {
            var node = graph.Nodes[n];
            if (!shapes.ContainsKey(node.Id)) continue;
            var inputs = new Shape[node.Inputs.Count];
            var sources = new int[inputs.Length];
            for (int i = 0; i < inputs.Length; i++)
            {
                inputs[i] = shapes[node.Inputs[i]];
                sources[i] = valueOf[node.Inputs[i]];
            }
            var factory = Factories.GetOrAdd(node.Layer, FactoryOf);
            if (factory is null)
            {
                diagnostics.Error(NoKernel, "graph.nodes." + node.Id, $"The layer '{node.Layer.Id}' has no inference kernel.");
                continue;
            }
            var context = new KernelContext(node, new ShapeList(inputs), diagnostics.Under("graph.nodes"), weights);
            var kernel = factory(node.Settings, context);
            int value = graph.Inputs.Count + n;
            valueOf[node.Id] = value;
            _widths[value] = kernel.OutputSize;
            var step = new Step { Kernel = kernel, Sources = sources, Output = value };
            if (kernel is IRecurrentKernel recurrent)
            {
                step.StateOffset = StateSize;
                StateSize += recurrent.StateSize;
            }
            steps.Add(step);
        }
        _steps = steps.ToArray();
        foreach (var output in graph.Outputs)
            if (valueOf.TryGetValue(output.Node, out int value)) _outputs[output.Head] = value;
        _offsets = new int[_widths.Length];
        MaxRows = 64;
    }

    /// <summary>The layer module's <c>public static IInferenceKernel Kernel(TSettings, KernelContext)</c>, bound once per layer type.</summary>
    static KernelFactory? FactoryOf(LayerType layer)
    {
        if (layer is not ModuleLayerType module) return null;
        var method = module.ModuleType.GetMethod("Kernel", BindingFlags.Public | BindingFlags.Static, [layer.SettingsType, typeof(KernelContext)]);
        if (method is null || !typeof(IInferenceKernel).IsAssignableFrom(method.ReturnType)) return null;
        var bind = typeof(KernelGraph).GetMethod(nameof(Bind), BindingFlags.NonPublic | BindingFlags.Static)!;
        return (KernelFactory)bind.MakeGenericMethod(layer.SettingsType).Invoke(null, [method])!;
    }

    static KernelFactory Bind<TSettings>(MethodInfo method) where TSettings : LayerSettings
    {
        var create = method.CreateDelegate<Func<TSettings, KernelContext, IInferenceKernel>>();
        return (settings, context) => create((TSettings)settings, context);
    }

    /// <summary>Floats of one observation row: the graph inputs' sizes in order.</summary>
    public int InputSize { get; }
    /// <summary>Floats of one row's state: the sum of the memory kernels' state sizes, in node order; 0 without memory.</summary>
    public int StateSize { get; }

    /// <summary>Rows one run can take without growing the scratch buffer.</summary>
    public int MaxRows
    {
        get => _maxRows;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _maxRows = value;
            int at = 0;
            for (int v = 0; v < _widths.Length; v++)
            {
                _offsets[v] = at;
                at += _widths[v] * value;
            }
            _scratch = new float[at];
            foreach (var step in _steps)
            {
                step.InputOffsets = Array.ConvertAll(step.Sources, s => _offsets[s]);
                if (step.Kernel is IRecurrentKernel recurrent)
                {
                    step.State = new float[recurrent.StateSize * value];
                    step.NextState = new float[recurrent.StateSize * value];
                }
            }
        }
    }

    /// <summary>Fresh state rows (episode start).</summary>
    public void ResetState(Span<float> state, int rows)
    {
        foreach (var step in _steps)
            if (step.Kernel is IRecurrentKernel recurrent)
                for (int r = 0; r < rows; r++)
                    recurrent.Reset(state.Slice(r * StateSize + step.StateOffset, recurrent.StateSize));
    }

    /// <summary>
    /// Runs every node. <paramref name="state"/> and <paramref name="nextState"/> are [rows, StateSize] (empty
    /// when it is 0). Read outputs with <see cref="Output"/>.
    /// </summary>
    public void Run(ReadOnlySpan<float> observations, ReadOnlySpan<float> state, Span<float> nextState, int rows)
    {
        if (observations.Length < rows * InputSize)
            throw new ArgumentException($"Expected {rows * InputSize} observation values ({rows} rows of {InputSize}); got {observations.Length}.", nameof(observations));
        if (rows > _maxRows) MaxRows = rows;
        _rows = rows;
        GatherInputs(observations, rows);
        foreach (var step in _steps) Run(step, state, nextState, rows);
    }

    void GatherInputs(ReadOnlySpan<float> observations, int rows)
    {
        int column = 0;
        for (int i = 0; i < _inputWidths.Length; i++)
        {
            int width = _inputWidths[i];
            var into = _scratch.AsSpan(_offsets[i], rows * width);
            for (int r = 0; r < rows; r++) observations.Slice(r * InputSize + column, width).CopyTo(into.Slice(r * width, width));
            column += width;
        }
    }

    void Run(Step step, ReadOnlySpan<float> state, Span<float> nextState, int rows)
    {
        var output = _scratch.AsSpan(_offsets[step.Output], rows * _widths[step.Output]);
        var sources = step.Sources;
        if (step.Kernel is IRecurrentKernel recurrent)
        {
            int size = recurrent.StateSize;
            for (int r = 0; r < rows; r++) state.Slice(r * StateSize + step.StateOffset, size).CopyTo(step.State.AsSpan(r * size, size));
            recurrent.Run(InputOf(sources[0], rows), step.State.AsSpan(0, rows * size), step.NextState.AsSpan(0, rows * size), output, rows);
            for (int r = 0; r < rows; r++) step.NextState.AsSpan(r * size, size).CopyTo(nextState.Slice(r * StateSize + step.StateOffset, size));
        }
        else if (sources.Length > 1 && step.Kernel is IMultiInputKernel multi) multi.Run(step.InputOffsets, _scratch, output, rows);
        else step.Kernel.Run(sources.Length == 0 ? [] : InputOf(sources[0], rows), output, rows);
    }

    ReadOnlySpan<float> InputOf(int value, int rows) => _scratch.AsSpan(_offsets[value], rows * _widths[value]);

    /// <summary>The head's rows from the last <see cref="Run"/>.</summary>
    public ReadOnlySpan<float> Output(Keys.Head head) =>
        _outputs.TryGetValue(head, out int value) ? InputOf(value, _rows)
        : throw new ArgumentException($"The graph has no '{head?.Name}' head.", nameof(head));

    /// <summary>Values per row of a head's output.</summary>
    public int OutputSize(Keys.Head head) =>
        _outputs.TryGetValue(head, out int value) ? _widths[value]
        : throw new ArgumentException($"The graph has no '{head?.Name}' head.", nameof(head));

    public NetworkGraph Graph => _graph;
}
