using System;
using GodotRL.Inference;
using GodotRL.Inference.Kernels;
using GodotRL.Tensors;

namespace GodotRL.NN.Layers;

public sealed record FlattenSettings : LayerSettings;

/// <summary>Any input as one flat row of its values, in order: what a linear layer or a join reads after a convolution.</summary>
[Layer("flatten", Name = "Flatten", Category = LayerCategory.Shape, Export = LayerExport.Node)]
public sealed class FlattenLayer : LayerModule<FlattenSettings>
{
    public FlattenLayer(FlattenSettings settings, ShapeList inputs) : base(settings)
    {
        Expect(inputs, 1);
        if (!inputs[0].IsFixed) throw Problem($"Takes an input of fixed size; got {inputs[0]}.");
        Size = inputs[0].Size;
    }

    /// <summary>Values per row.</summary>
    public int Size { get; }

    protected override Tensor Compute(LayerInputs x, in ForwardContext ctx) => x[0].Reshape(x[0].SizeOf(0), Size);

    public static IInferenceKernel Kernel(FlattenSettings settings, KernelContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return CopyKernel.Create(context.InputSize);
    }
}
