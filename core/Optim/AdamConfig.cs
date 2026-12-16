using System.Collections.Generic;
using GodotRL.Config;
using GodotRL.Tensors;

namespace GodotRL.Optim;

/// <summary>Adam. The generated Inspector resource is <c>RLAdamConfig</c>.</summary>
public sealed record AdamConfig : OptimizerConfig
{
    public static readonly PartTraits Traits = new("adam", "Adam");

    [Hyper(Min = 0, Max = 0.99999, Help = "Decay of the gradient's running mean; below 1.")]
    public float Beta1 { get; init; } = 0.9f;

    [Hyper(Min = 0, Max = 0.99999, Help = "Decay of the squared gradient's running mean; below 1.")]
    public float Beta2 { get; init; } = 0.999f;

    [Hyper(Min = 0, Log = true, Summary = true, Help = "Added to the square root of the second moment; keeps steps finite.")]
    public float Epsilon { get; init; } = 1e-8f;

    public override Optimizer Create(IReadOnlyList<Tensor> parameters, float learningRate) =>
        new Adam(parameters, learningRate, Beta1, Beta2, Epsilon);
}
