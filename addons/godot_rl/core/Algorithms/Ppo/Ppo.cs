using System;
using GodotRL.Config;
using GodotRL.Data;
using GodotRL.Keys;
using GodotRL.Optim;
using GodotRL.Tensors;
using GodotRL.Training;

namespace GodotRL.Algorithms.Ppo;

/// <summary>PPO settings: the shared on-policy ones, then its own. The generated Inspector resource is <c>RLPpoConfig</c>.</summary>
public sealed record PpoConfig : OnPolicyConfig
{
    [Hyper(Group = "Rollout", Min = 1, SoftMax = 8192, Help = "Rows per minibatch.")] public int BatchSize { get; init; } = 64;
    [Hyper(Group = "Rollout", Min = 1, SoftMax = 50, Summary = true, Help = "Passes over the rollout per update.")] public int Epochs { get; init; } = 10;
    [Hyper(Group = "Loss", Min = 0, Max = 1, Help = "Discount.")] public float Gamma { get; init; } = 0.99f;
    [Hyper(Group = "Loss", Min = 0, Max = 1, Help = "GAE lambda.")] public float Lambda { get; init; } = 0.95f;
    [Hyper(Group = "Loss", Min = 0, Max = 1, Help = "Ratio clip.")] public Schedule ClipRange { get; init; } = 0.2;
    [Hyper(Group = "Loss", Min = 0, Help = "Value loss weight.")] public float ValueCoef { get; init; } = 0.5f;
    [Hyper(Group = "Loss", Min = 0, Help = "Entropy bonus.")] public Schedule EntropyCoef { get; init; } = 0.0;
    /// <summary>Stop the update's epochs once the KL passes 1.5 × this; null = never.</summary>
    [Hyper(Group = "Optional", Min = 0, Help = "Stop the update's epochs at 1.5 × this KL.")] public float? TargetKl { get; init; }
    [Hyper(Min = 1, SoftMax = 256, Group = "Memory", Help = "Networks with memory train on chunks of this many consecutive steps of one agent.")] public int SequenceLength { get; init; } = 16;
    [Hyper(Group = "Optimizer", Summary = true, Help = "How the network is trained: the kind of optimizer, its learning rate and gradient clipping.")] public OptimizerConfig Optimizer { get; init; } = new AdamConfig { LearningRate = Schedule.Linear(3e-4, 0), Epsilon = 1e-5f };

    public override ITrainer Create(TrainerContext context) => new AlgorithmTrainer(this, context);
}

/// <summary>
/// PPO-clip: GAE, shuffled minibatches, per-minibatch advantage standardization, unclipped value loss,
/// KL (k3) early stop, linear learning-rate decay by default. The constructor offers three knobs through
/// <see cref="AlgorithmSetup.Knob"/>: <see cref="ClipRange"/> over <c>ClipRange</c>,
/// <c>Std.Knobs.EntropyCoef</c> over <c>EntropyCoef</c>, and <c>Std.Knobs.LearningRate</c> (through its optimizer).
/// Its store is <c>new Rollout(spec, config.StepsPerUpdate)</c>; its step floor (<see cref="IStepFloor"/>) is
/// <see cref="AdvantageHorizon.Floor"/> of its Gamma and Lambda. Two loss groups, one step: <c>Policy</c>
/// (<see cref="PpoPolicyLoss"/>, <see cref="EntropyBonus"/>) and <c>Value</c> (<see cref="ValueLoss"/>) are summed
/// into one loss for one optimizer, so a config <c>LossTerm</c> may join either group. Minibatches come from
/// <c>setup.Minibatches(BatchSize, SequenceLength)</c>, so a policy with memory trains unchanged.
/// </summary>
public sealed class Ppo : Algorithm<PpoConfig, Rollout>, IStepFloor
{
    public static readonly AlgorithmTraits Traits = new("ppo", "PPO",
        [Std.Heads.Policy, Std.Heads.Value], [LossGroupKey.Policy, LossGroupKey.Value], ActionKinds.Both, Memory: true);

    public static readonly Knob<float> ClipRange = new("clip_range", min: 0f, max: 1f);
    public static readonly Metric ApproxKl = new("train/approx_kl", MetricGroup.Learning, label: "Approximate KL");
    public static readonly Metric ClipFraction = new("train/clip_fraction", MetricGroup.Learning, MetricFormat.Percent);
    /// <summary>The epochs an update ran: <c>Epochs</c>, or fewer after a KL stop.</summary>
    public static readonly Metric EpochsRun = new("train/epochs", MetricGroup.Learning, MetricFormat.Count, Reduce.Last);

    /// <summary>Early stop when an epoch's mean approximate KL passes this many times <c>TargetKl</c>.</summary>
    public const float KlStopFactor = 1.5f;

    readonly GaeAdvantages _gae;
    readonly Optimizer _optimizer;
    readonly LossGroup _policyLoss;
    readonly LossGroup _valueLoss;
    readonly ISampler<ExperienceStore> _minibatches;

    public Ppo(PpoConfig config, AlgorithmSetup setup) : base(config)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(setup);
        _gae = new GaeAdvantages(setup, config.Gamma, config.Lambda);
        setup.Knob(ClipRange, config.ClipRange);
        setup.Knob(Std.Knobs.EntropyCoef, config.EntropyCoef);
        _optimizer = setup.Optimizer(OptimizerSlot.Main, config.Optimizer, setup.Policy.Parameters());
        _policyLoss = setup.LossGroup(LossGroupKey.Policy, new PpoPolicyLoss(), new EntropyBonus());
        _valueLoss = setup.LossGroup(LossGroupKey.Value, new ValueLoss(config.ValueCoef));
        _minibatches = setup.Minibatches(config.BatchSize, config.SequenceLength);
    }

    /// <summary>About three advantage look-aheads per agent (<see cref="AdvantageHorizon.Floor"/>): 51 at γ 0.99, λ 0.95.</summary>
    public int MinStepsPerAgent => AdvantageHorizon.Floor(Config.Gamma, Config.Lambda);

    protected override Rollout CreateStore(StoreSpec spec) => new(spec, Config.StepsPerUpdate);
    protected override void OnTruncated(in TruncatedSteps steps) => _gae.OnTruncated(steps);
    protected override void Prepare(StepLog log) => _gae.Prepare(log);

    /// <summary>
    /// Epochs of minibatches, one joint step each; a one-row minibatch is skipped when the rollout has more rows
    /// (its advantage cannot be standardized). Approximate KL <c>mean((r − 1) − log r)</c> and the clip fraction
    /// come from the ratios each step was taken with, accumulated in double.
    /// </summary>
    protected override void Update(Rollout data, UpdateContext ctx)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(ctx);
        float clip = ctx.Value(ClipRange);
        int epochs = 0;
        while (epochs < Config.Epochs)
        {
            double epochKl = 0;
            int epochBatches = 0;
            foreach (var batch in ctx.Batches(data, _minibatches))
            {
                if (batch.Rows < 2 && data.Count >= 2) continue;
                ctx.Step(_policyLoss.Sum(batch, ctx) + _valueLoss.Sum(batch, ctx), _optimizer);
                var (kl, clipped) = RatioStatistics(batch, clip);
                ctx.Record(ApproxKl, kl);
                ctx.Record(ClipFraction, clipped);
                epochKl += kl;
                epochBatches++;
            }
            epochs++;
            if (Config.TargetKl is { } target && epochBatches > 0 && epochKl / epochBatches > KlStopFactor * target)
            {
                ctx.Stop(because: ApproxKl);
                break;
            }
        }
        ctx.Record(EpochsRun, epochs);
        ctx.Record(Std.Metrics.ExplainedVariance, _gae.ExplainedVariance(data.Steps));
    }

    internal static (float Kl, float ClipFraction) RatioStatistics(LossBatch batch, float clip)
    {
        var ratio = batch.Get(LossValues.Ratio).Read();
        var logRatio = batch.Get(LossValues.LogRatio).Read();
        double kl = 0, clipped = 0;
        for (int i = 0; i < batch.Rows; i++)
        {
            kl += (ratio[i] - 1f) - logRatio[i];
            if (Math.Abs(ratio[i] - 1f) > clip) clipped++;
        }
        return ((float)(kl / batch.Rows), (float)(clipped / batch.Rows));
    }
}

/// <summary>
/// <c>-mean(min(r·A, clip(r, 1-ε, 1+ε)·A))</c> with standardized advantages, ε the live <see cref="Ppo.ClipRange"/>.
/// PPO records the approximate KL and the clip fraction of the same ratios.
/// </summary>
public sealed class PpoPolicyLoss : LossTerm
{
    public override Metric Metric => Std.Metrics.PolicyLoss;

    public override Tensor Compute(LossBatch b)
    {
        ArgumentNullException.ThrowIfNull(b);
        float clip = b.Value(Ppo.ClipRange);
        var ratio = b.Get(LossValues.Ratio);
        var advantages = b.Get(LossValues.StandardizedAdvantage);
        return -(ratio * advantages).Minimum(ratio.Clamp(1f - clip, 1f + clip) * advantages).Mean();
    }
}
