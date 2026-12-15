using System;
using GodotRL.NN.Layers;
using GodotRL.Tensors;

namespace GodotRL.NN;

/// <summary>Modules applied in order; keys <c>layers.0</c>, <c>layers.1</c>, ….</summary>
public sealed class Sequential : TensorModule
{
    public Sequential(params TensorModule[] layers) => Layers = new ModuleList<TensorModule>(layers);

    public ModuleList<TensorModule> Layers { get; }

    protected override Tensor Compute(LayerInputs x, in ForwardContext ctx) => throw new NotImplementedException();

    /// <summary>Linear layers of the given widths with <paramref name="activation"/> between them, none after the last.</summary>
    public static Sequential Mlp(int inputs, ReadOnlySpan<int> widths, OpKind activation) => throw new NotImplementedException();
}
