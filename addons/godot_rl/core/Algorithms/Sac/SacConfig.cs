using GodotRL.Config;
using GodotRL.Diagnostics;
using GodotRL.NN.Graphs;
using GodotRL.NN.Networks;
using GodotRL.Optim;
using GodotRL.Policies;
using GodotRL.Tensors;
using GodotRL.Training;

namespace GodotRL.Algorithms.Sac;

/// <summary>
/// SAC settings; defaults follow Stable-Baselines3. Observations are not normalized by default: the replay keeps them
/// as they were seen, so a normalizer moving underneath would change old steps. The generated Inspector resource is
/// <c>RLSacConfig</c>.
/// </summary>
public sealed record SacConfig : AlgorithmConfig
{
    public SacConfig() => NormalizeObservations = false;

    [Hyper(Min = 1, SoftMax = 1024, Help = "Steps in each gradient step's batch.")] public int BatchSize { get; init; } = 256;
    [Hyper(Min = 1, SoftMax = 4096, Summary = true, Help = "New steps (all agents) between updates.")] public int StepsPerUpdate { get; init; } = 64;
    [Hyper(Min = 1, SoftMax = 1024, Summary = true, Help = "Gradient steps in each update.")] public int GradientSteps { get; init; } = 64;
    [Hyper(Min = 0, Max = 1, Help = "Discount.")] public float Gamma { get; init; } = 0.99f;
    [Hyper(Min = 0, Max = 1, Help = "How fast the target critics follow the critics (Polyak averaging, per gradient step).")]
    public float Tau { get; init; } = 0.005f;
    [Hyper(Min = 0, SoftMax = 10, Log = true, Help = "The entropy temperature α at the start; it is then tuned toward the target entropy.")]
    public float InitialAlpha { get; init; } = 1f;
    /// <summary>The entropy α is tuned toward; null = −(action values), SB3's choice.</summary>
    [Hyper(SoftMax = 0, Help = "The policy entropy α is tuned toward.")] public float? TargetEntropy { get; init; }
    [Hyper(Min = 1, SoftMax = 10_000_000, Group = "Replay", Help = "Steps the replay buffer holds; the oldest are overwritten.")]
    public int Capacity { get; init; } = 1_000_000;
    [Hyper(Min = 0, SoftMax = 100_000, Group = "Replay", Help = "Steps stored before the first update; the agents act with the untrained policy meanwhile.")]
    public int WarmupSteps { get; init; } = 1000;
    [Hyper(Group = "Replay", Help = "Save the replay buffer in checkpoints, so a resumed run continues exactly (large files, written at every checkpoint: see Checkpoint Every on the Academy). Off: a resumed run refills it, without a second warm-up.")]
    public bool SaveReplay { get; init; }
    [Hyper(Group = "Actor optimizer", Summary = true, Help = "Trains the policy. Its learning rate is the live learning-rate knob.")] public OptimizerConfig ActorOptimizer { get; init; } = DefaultOptimizer;
    [Hyper(Group = "Critic optimizer", Summary = true, Help = "Trains the twin Q critics.")] public OptimizerConfig CriticOptimizer { get; init; } = DefaultOptimizer;
    [Hyper(Group = "Temperature optimizer", Summary = true, Help = "Tunes the entropy temperature α.")] public OptimizerConfig TemperatureOptimizer { get; init; } = DefaultOptimizer;

    static AdamConfig DefaultOptimizer => new() { LearningRate = 3e-4, MaxGradNorm = null, Epsilon = 1e-8f };

    /// <summary>Two layers of 256 with ReLU (SB3's); the actor and each Q critic on a torso of their own, a critic's action joined before it.</summary>
    public override PolicySource DefaultNetwork => new MlpNetwork([256, 256], Ops.Relu) { Sharing = Sharing.PerHead };

    public override ITrainer Create(TrainerContext context) => new AlgorithmTrainer(this, context);

    protected override void CheckRules(DiagnosticList diagnostics)
    {
        if (Capacity < BatchSize)
            diagnostics.Error(ConfigCodes.CrossField, nameof(Capacity), $"The buffer holds {Capacity} steps, fewer than one batch of {BatchSize}.");
        if (!(Tau > 0f))
            diagnostics.Error(ConfigCodes.OutOfRange, nameof(Tau), "Tau must be above 0: the target critics would never move.");
        if (!(InitialAlpha > 0f))
            diagnostics.Error(ConfigCodes.OutOfRange, nameof(InitialAlpha), "The initial α must be above 0 (α is learned as log α).");
    }
}
