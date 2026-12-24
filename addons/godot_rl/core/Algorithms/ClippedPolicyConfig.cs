using GodotRL.Config;
using GodotRL.Optim;
using GodotRL.Training;

namespace GodotRL.Algorithms;

/// <summary>
/// The settings of every algorithm that trains its policy with <see cref="ClippedPolicyUpdate"/>: PPO and the team
/// algorithms. Each adds how it learns values.
/// </summary>
public abstract record ClippedPolicyConfig : OnPolicyConfig
{
    [Hyper(Group = "Rollout", Min = 1, SoftMax = 8192, Help = "Rows per minibatch.")] public int BatchSize { get; init; } = 64;
    [Hyper(Group = "Rollout", Min = 1, SoftMax = 50, Summary = true, Help = "Passes over the rollout per update.")] public int Epochs { get; init; } = 10;
    [Hyper(Group = "Loss", Min = 0, Max = 1, Help = "Discount.")] public float Gamma { get; init; } = 0.99f;
    [Hyper(Group = "Loss", Min = 0, Max = 1, Help = "GAE lambda.")] public float Lambda { get; init; } = 0.95f;
    [Hyper(Group = "Loss", Min = 0, Max = 1, Help = "Ratio clip.")] public Schedule ClipRange { get; init; } = 0.2;
    [Hyper(Group = "Loss", Min = 0, Help = "Entropy bonus.")] public Schedule EntropyCoef { get; init; } = 0.0;
    /// <summary>Stop the update's epochs once the KL passes 1.5 × this; null = never.</summary>
    [Hyper(Group = "Optional", Min = 0, Help = "Stop the update's epochs at 1.5 × this KL.")] public float? TargetKl { get; init; }
    [Hyper(Group = "Optimization", Summary = true, Help = "How the network is trained: the kind of optimizer, its learning rate and gradient clipping.")] public OptimizerConfig Optimizer { get; init; } = new AdamConfig { LearningRate = Schedule.Linear(3e-4, 0), Epsilon = 1e-5f };
}
