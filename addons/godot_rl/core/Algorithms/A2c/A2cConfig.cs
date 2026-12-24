using GodotRL.Config;
using GodotRL.Optim;
using GodotRL.Training;

namespace GodotRL.Algorithms.A2c;

/// <summary>
/// A2C settings: the shared on-policy ones (80 steps per update, one gradient step on all of them), then its own. The
/// generated Inspector resource is <c>RLA2cConfig</c>. Defaults follow Stable-Baselines3's A2C (n-step returns, one
/// gradient step per short rollout), with Adam instead of RMSprop.
/// </summary>
public sealed record A2cConfig : OnPolicyConfig
{
    public const int DefaultStepsPerUpdate = 80;

    public A2cConfig() => StepsPerUpdate = DefaultStepsPerUpdate;

    [Hyper(Min = 0, Max = 1, Help = "Discount.")] public float Gamma { get; init; } = 0.99f;
    [Hyper(Min = 0, Max = 1, Help = "GAE lambda; 1 gives n-step returns.")] public float Lambda { get; init; } = 1f;
    [Hyper(Min = 0, Help = "Value loss weight.")] public float ValueCoef { get; init; } = 0.5f;
    [Hyper(Min = 0, Help = "Entropy bonus.")] public Schedule EntropyCoef { get; init; } = 0.0;
    [Hyper(Help = "Standardize the rollout's advantages before the policy loss.")] public bool NormalizeAdvantages { get; init; }
    [Hyper(Min = 1, SoftMax = 256, Group = "Memory", Help = "Networks with memory train on chunks of this many consecutive steps of one agent.")]
    public int SequenceLength { get; init; } = 16;
    [Hyper(Group = "Optimization", Summary = true, Help = "How the network is trained: the kind of optimizer, its learning rate and gradient clipping.")] public OptimizerConfig Optimizer { get; init; } = new AdamConfig { LearningRate = 7e-4, Epsilon = 1e-5f };

    public override ITrainer Create(TrainerContext context) => new AlgorithmTrainer(this, context);
}
