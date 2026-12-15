using System;
using GodotRL.Diagnostics;
using GodotRL.NN.Graphs;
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

/// <summary>A memory layer's kernel: reads each row's state, writes its next state. No memory layer is built in yet.</summary>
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
    internal KernelContext(GraphNode node, ShapeList inputs, DiagnosticList diagnostics)
    {
        Node = node;
        Inputs = inputs;
        Diagnostics = diagnostics;
    }

    public GraphNode Node { get; }
    public ShapeList Inputs { get; }
    public DiagnosticList Diagnostics { get; }
    public int InputSize => throw new NotImplementedException();

    /// <summary>The weights of <paramref name="parameter"/> (<c>Linear.Weight</c>), row-major as saved.</summary>
    public ReadOnlyMemory<float> Weights(NN.ParamSpec parameter) => throw new NotImplementedException();
    public bool HasWeights(NN.ParamSpec parameter) => throw new NotImplementedException();
}

/// <summary>
/// Kernels of a whole graph in node order, with one scratch buffer. Allocation-free per call. A graph with
/// memory nodes (<see cref="IRecurrentKernel"/>) has a <see cref="StateSize"/>: the caller keeps each row's state.
/// </summary>
public sealed class KernelGraph
{
    public static readonly DiagnosticCode NoKernel = new("inference.no_kernel");

    public KernelGraph(NetworkGraph graph, Func<string, ReadOnlyMemory<float>> weights, DiagnosticList diagnostics) => throw new NotImplementedException();

    public int InputSize => throw new NotImplementedException();
    /// <summary>Floats of one row's state: the sum of the memory kernels' state sizes, in node order; 0 without memory.</summary>
    public int StateSize => throw new NotImplementedException();
    public int MaxRows { get; set; } = 64;

    /// <summary>Fresh state rows (episode start).</summary>
    public void ResetState(Span<float> state, int rows) => throw new NotImplementedException();
    /// <summary>
    /// Runs every node. <paramref name="state"/> and <paramref name="nextState"/> are [rows, StateSize] (empty
    /// when it is 0). Read outputs with <see cref="Output"/>.
    /// </summary>
    public void Run(ReadOnlySpan<float> observations, ReadOnlySpan<float> state, Span<float> nextState, int rows) =>
        throw new NotImplementedException();
    public ReadOnlySpan<float> Output(Keys.Head head) => throw new NotImplementedException();
}
