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

/// <summary>Seam for memory layers: a kernel with per-agent state. Not in the core.</summary>
public interface IRecurrentKernel : IInferenceKernel
{
    int StateSize { get; }
    void Reset(Span<float> state);
}

/// <summary>What a layer's kernel factory gets: input sizes, the node's weights by parameter name, diagnostics.</summary>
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

    /// <summary>The weights of parameter <paramref name="name"/>, row-major as saved.</summary>
    public ReadOnlyMemory<float> Weights(string name) => throw new NotImplementedException();
    public bool HasWeights(string name) => throw new NotImplementedException();
}

/// <summary>Kernels of a whole graph in node order, with one scratch buffer. Allocation-free per call.</summary>
public sealed class KernelGraph
{
    public static readonly DiagnosticCode NoKernel = new("inference.no_kernel");

    public KernelGraph(NetworkGraph graph, Func<string, ReadOnlyMemory<float>> weights, DiagnosticList diagnostics) => throw new NotImplementedException();

    public int InputSize => throw new NotImplementedException();
    public int MaxRows { get; set; } = 64;

    /// <summary>Runs every node; returns the output slice of <paramref name="head"/>.</summary>
    public void Run(ReadOnlySpan<float> observations, int rows) => throw new NotImplementedException();
    public ReadOnlySpan<float> Output(Keys.Head head) => throw new NotImplementedException();
}
