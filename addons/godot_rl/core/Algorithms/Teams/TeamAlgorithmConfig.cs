using GodotRL.Config;
using GodotRL.Optim;

namespace GodotRL.Algorithms.Teams;

/// <summary>The settings the team algorithms share: a clipped policy update, and a critic of its own that sees the whole team.</summary>
public abstract record TeamAlgorithmConfig : ClippedPolicyConfig
{
    [Hyper(Group = "Team critic", Min = 1, SoftMax = 1024, Help = "The width of the network that judges the team. It is used in training only, never in the shipped model.")]
    public int CriticUnits { get; init; } = 128;
    [Hyper(Group = "Team critic", Summary = true, Help = "How the team critic is trained.")]
    public OptimizerConfig CriticOptimizer { get; init; } = new AdamConfig { LearningRate = Schedule.Linear(5e-4, 0), Epsilon = 1e-5f };
}
