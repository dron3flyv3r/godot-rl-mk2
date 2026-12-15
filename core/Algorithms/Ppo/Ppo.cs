using System;
using GodotRL.Actions;
using GodotRL.Config;
using GodotRL.Data;
using GodotRL.Keys;
using GodotRL.Tensors;
using GodotRL.Training;

namespace GodotRL.Algorithms.Ppo;

/// <summary>PPO settings. The generated Inspector resource is <c>RLPpoConfig</c>.</summary>
public sealed record PpoConfig : AlgorithmConfig
{
    [Hyper(Min = 1, SoftMax = 65536, Help = "Environment steps collected per update (all agents).")] public int StepsPerUpdate { get; init; } = 2048;
    [Hyper(Min = 1, SoftMax = 8192, Help = "Rows per minibatch.")] public int BatchSize { get; init; } = 64;
    [Hyper(Min = 1, SoftMax = 50, Help = "Passes over the rollout per update.")] public int Epochs { get; init; } = 10;
    [Hyper(Min = 0, Max = 1, Help = "Discount.")] public float Gamma { get; init; } = 0.99f;
    [Hyper(Min = 0, Max = 1, Help = "GAE lambda.")] public float Lambda { get; init; } = 0.95f;
    [Hyper(Min = 0, Max = 1, Help = "Ratio clip.")] public Schedule ClipRange { get; init; } = 0.2;
    [Hyper(Min = 0, Help = "Value loss weight.")] public float ValueCoef { get; init; } = 0.5f;
    [Hyper(Min = 0, Help = "Entropy bonus.")] public Schedule EntropyCoef { get; init; } = 0.0;
    /// <summary>Stop the update's epochs once the KL passes 1.5 × this; null = never.</summary>
    [Hyper(Min = 0, Help = "Stop the update's epochs at 1.5 × this KL.")] public float? TargetKl { get; init; }
    [Hyper(Min = 1, SoftMax = 256, Group = "Memory", Help = "Networks with memory train on chunks of this many consecutive steps of one agent.")] public int SequenceLength { get; init; } = 16;
    [Hyper(Group = "Optimizer")] public OptimizerSettings Optimizer { get; init; } = new() { LearningRate = Schedule.Linear(3e-4, 0) };

    public override ITrainer Create(TrainerContext context) => new AlgorithmTrainer(this, context);
}

/// <summary>
/// PPO-clip: GAE, shuffled minibatches, per-minibatch advantage standardization, unclipped value loss,
/// KL (k3) early stop, linear learning-rate decay by default. The constructor offers three knobs through
/// <see cref="AlgorithmSetup.Knob"/>: <see cref="ClipRange"/> over <c>ClipRange</c>,
/// <c>Std.Knobs.EntropyCoef</c> over <c>EntropyCoef</c>, and <c>Std.Knobs.LearningRate</c> (through its optimizer).
/// Its store is <c>new Rollout(spec, config.StepsPerUpdate)</c>. Two loss groups, one step: <c>Policy</c>
/// (<see cref="PpoPolicyLoss"/>, <see cref="EntropyBonus"/>) and <c>Value</c> (<see cref="ValueLoss"/>) are summed
/// into one loss for one optimizer, so a config <c>LossTerm</c> may join either group. Minibatches come from
/// <c>setup.Minibatches(BatchSize, SequenceLength)</c>, so a policy with memory trains unchanged.
/// </summary>
public sealed class Ppo : Algorithm<PpoConfig, Rollout>
{
    public static readonly AlgorithmTraits Traits = new("ppo", "PPO",
        [Std.Heads.Policy, Std.Heads.Value], [LossGroupKey.Policy, LossGroupKey.Value], ActionKinds.Both, Memory: true);

    public static readonly Knob<float> ClipRange = new("clip_range", min: 0f, max: 1f);
    public static readonly Metric ApproxKl = new("train/approx_kl", MetricGroup.Learning, label: "Approximate KL");
    public static readonly Metric ClipFraction = new("train/clip_fraction", MetricGroup.Learning, MetricFormat.Percent);
    public static readonly Metric EarlyStopEpoch = new("train/early_stop_epoch", MetricGroup.Learning, MetricFormat.Count, Reduce.Last);

    public Ppo(PpoConfig config, AlgorithmSetup setup) : base(config) => throw new NotImplementedException();

    protected override Rollout CreateStore(StoreSpec spec) => throw new NotImplementedException();
    protected override void OnTruncated(in TruncatedSteps steps) => throw new NotImplementedException();
    protected override void Prepare(StepLog log) => throw new NotImplementedException();
    protected override void Update(Rollout data, UpdateContext ctx) => throw new NotImplementedException();
}

/// <summary><c>-mean(min(r·A, clip(r, 1-ε, 1+ε)·A))</c> with standardized advantages; records KL and clip fraction.</summary>
public sealed class PpoPolicyLoss : LossTerm
{
    public override Metric Metric => Std.Metrics.PolicyLoss;
    public override Tensor Compute(LossBatch b) => throw new NotImplementedException();
}
