using System;
using GodotRL.NN.Layers;
using GodotRL.Tensors;

namespace GodotRL.NN;

/// <summary>Modules applied in order; keys <c>layers.0</c>, <c>layers.1</c>, ….</summary>
public sealed class SequentialModule : TensorModule
{
    public SequentialModule(params TensorModule[] layers) => Layers = new ModuleList<TensorModule>(layers);

    public ModuleList<TensorModule> Layers { get; }

    protected override Tensor Compute(LayerInputs x, in ForwardContext ctx)
    {
        if (Layers.Count == 0) return x[0];
        var y = Layers[0].Forward(x, ctx);
        for (int i = 1; i < Layers.Count; i++) y = Layers[i].Forward(y, ctx);
        return y;
    }

    /// <summary>Linear layers of the given widths with <paramref name="activation"/> between them, none after the last.</summary>
    public static SequentialModule Mlp(int inputs, ReadOnlySpan<int> widths, OpKind activation)
    {
        ArgumentNullException.ThrowIfNull(activation);
        var layers = new TensorModule[widths.Length];
        int features = inputs;
        for (int i = 0; i < widths.Length; i++)
        {
            layers[i] = new LinearLayer(features, widths[i], i < widths.Length - 1 ? activation : null);
            features = widths[i];
        }
        return new SequentialModule(layers);
    }
}
