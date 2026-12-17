using System;
using GodotRL.Diagnostics;
using GodotRL.Tensors;

namespace GodotRL.NN.Layers;

/// <summary>A layer written as a module; constructor <c>(TSettings settings, ShapeList inputs)</c>.</summary>
public abstract class LayerModule<TSettings>(TSettings settings) : TensorModule where TSettings : LayerSettings
{
    public static readonly DiagnosticCode BadInput = new("layer.bad_input", Severity.Error,
        "A network layer got inputs of a shape it does not take.",
        "Check the network: the layer's input must have the shape it expects (the message says which).");

    public TSettings Settings { get; } = settings;

    /// <summary>The size of a rank-1 input; <c>layer.bad_input</c> otherwise.</summary>
    protected static int Flat(Shape input)
    {
        ArgumentNullException.ThrowIfNull(input);
        return input.Rank == 1 && input.IsFixed ? input[0] : throw Problem($"Takes a flat input; got {input}.");
    }

    /// <summary><c>layer.bad_input</c> unless there are exactly <paramref name="count"/> inputs.</summary>
    protected static void Expect(ShapeList inputs, int count)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (inputs.Count != count) throw Problem($"Takes {count} input(s); got {inputs.Count}.");
    }
    protected static DiagnosticException Problem(string message) => DiagnosticException.Of(BadInput, "", message);
}

/// <summary>A memory layer written as a module (the built-in ones: <see cref="Lstm"/>, <see cref="Gru"/>).</summary>
public abstract class RecurrentLayerModule<TSettings>(TSettings settings) : Module where TSettings : LayerSettings
{
    public TSettings Settings { get; } = settings;
    public abstract int StateSize { get; }

    public Tensor Step(LayerInputs x, Tensor state, out Tensor next, in ForwardContext ctx = default) =>
        ComputeStep(x, state, out next, ctx);

    protected abstract Tensor ComputeStep(LayerInputs x, Tensor state, out Tensor next, in ForwardContext ctx);
}
