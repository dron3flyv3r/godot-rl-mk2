using System.Collections.Generic;
using GodotRL.Config;
using GodotRL.Tensors;

namespace GodotRL.Optim;

/// <summary>
/// The settings of one optimizer, and the code that builds it: the slot an algorithm config offers (<c>PpoConfig.Optimizer</c>)
/// holds one kind of it. A kind is a concrete record with <c>[Hyper]</c> properties for what it adds to these two, a
/// <c>Traits</c> field and a <see cref="Create"/>; the generated Inspector resource (<c>RLAdamConfig</c>) and the catalog
/// pick it up from that alone. Its state needs no code: <see cref="Optimizer"/> saves every <c>Slot</c>.
/// </summary>
public abstract record OptimizerConfig : PartConfig
{
    [Hyper(Min = 0, Max = 1, Log = true, Live = true, Summary = true, Help = "Step size. Lower is slower but steadier; a schedule may decay it to 0.")]
    public Schedule LearningRate { get; init; } = 3e-4;

    /// <summary>Clip the global gradient norm to this; null = no clipping.</summary>
    [Hyper(Min = 0, SoftMax = 10, Label = "Max grad norm", Help = "Gradient clipping (global norm).")]
    public float? MaxGradNorm { get; init; } = 0.5f;

    /// <summary>The optimizer over <paramref name="parameters"/>, stepping at <paramref name="learningRate"/> until told otherwise.</summary>
    public abstract Optimizer Create(IReadOnlyList<Tensor> parameters, float learningRate);
}
