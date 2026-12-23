using System;
using GodotRL.Data;
using GodotRL.Keys;
using GodotRL.Optim;
using GodotRL.Tensors;

namespace GodotRL.Algorithms;

/// <summary>
/// PPO's way to train a policy, shared by every algorithm on a <see cref="ClippedPolicyConfig"/>: epochs of shuffled
/// minibatches over one rollout, the clipped policy loss with an entropy bonus, and the early stop on the KL. The
/// algorithm says what one minibatch steps (<see cref="Run"/>), so it may add a value loss to the same step or train a
/// critic beside it. It offers the knobs <see cref="ClipRange"/>, <c>Std.Knobs.EntropyCoef</c> and, through its
/// optimizer, <c>Std.Knobs.LearningRate</c>.
/// </summary>
public sealed class ClippedPolicyUpdate
{
    public static readonly Knob<float> ClipRange = new("clip_range", min: 0f, max: 1f);
    public static readonly Metric ApproxKl = new("train/approx_kl", MetricGroup.Learning, label: "Approximate KL");
    public static readonly Metric ClipFraction = new("train/clip_fraction", MetricGroup.Learning, MetricFormat.Percent);
    /// <summary>The epochs an update ran: <c>Epochs</c>, or fewer after a KL stop.</summary>
    public static readonly Metric EpochsRun = new("train/epochs", MetricGroup.Learning, MetricFormat.Count, Reduce.Last);

    /// <summary>Early stop when an epoch's mean approximate KL passes this many times <c>TargetKl</c>.</summary>
    public const float KlStopFactor = 1.5f;

    readonly ClippedPolicyConfig _config;

    /// <param name="sequenceLength">The steps per chunk a policy with memory trains on.</param>
    public ClippedPolicyUpdate(ClippedPolicyConfig config, AlgorithmSetup setup, int sequenceLength = 16)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(setup);
        _config = config;
        setup.Knob(ClipRange, config.ClipRange);
        setup.Knob(Std.Knobs.EntropyCoef, config.EntropyCoef);
        Optimizer = setup.Optimizer(OptimizerSlot.Main, config.Optimizer, setup.Policy.Parameters());
        Loss = setup.LossGroup(LossGroupKey.Policy, new ClippedPolicyLoss(), new EntropyBonus());
        Minibatches = setup.Minibatches(config.BatchSize, sequenceLength);
    }

    /// <summary>Steps every weight of the policy.</summary>
    public Optimizer Optimizer { get; }
    /// <summary>The <c>Policy</c> loss group: <see cref="ClippedPolicyLoss"/> and <see cref="EntropyBonus"/>.</summary>
    public LossGroup Loss { get; }
    /// <summary>Shuffled rows, or chunks of consecutive steps for a policy with memory.</summary>
    public ISampler<ExperienceStore> Minibatches { get; }

    /// <summary>
    /// Runs <paramref name="step"/> on each minibatch, which must step <see cref="Optimizer"/> on a loss that holds
    /// <see cref="Loss"/>. A one-row minibatch is skipped when the rollout has more rows (its advantage cannot be
    /// standardized). Approximate KL <c>mean((r − 1) − log r)</c> and the clip fraction come from the ratios each step was
    /// taken with, accumulated in double.
    /// </summary>
    public void Run(ExperienceStore data, UpdateContext ctx, Action<LossBatch, UpdateContext> step)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(step);
        float clip = ctx.Value(ClipRange);
        int epochs = 0;
        while (epochs < _config.Epochs)
        {
            double epochKl = 0;
            int epochBatches = 0;
            foreach (var batch in ctx.Batches(data, Minibatches))
            {
                if (batch.Rows < 2 && data.Count >= 2) continue;
                step(batch, ctx);
                var (kl, clipped) = RatioStatistics(batch, clip);
                ctx.Record(ApproxKl, kl);
                ctx.Record(ClipFraction, clipped);
                epochKl += kl;
                epochBatches++;
            }
            epochs++;
            if (_config.TargetKl is { } target && epochBatches > 0 && epochKl / epochBatches > KlStopFactor * target)
            {
                ctx.Stop(because: ApproxKl);
                break;
            }
        }
        ctx.Record(EpochsRun, epochs);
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
/// <c>-mean(min(r·A, clip(r, 1-ε, 1+ε)·A))</c> with standardized advantages, ε the live
/// <see cref="ClippedPolicyUpdate.ClipRange"/>.
/// </summary>
public sealed class ClippedPolicyLoss : LossTerm
{
    public override Metric Metric => Std.Metrics.PolicyLoss;

    public override Tensor Compute(LossBatch b)
    {
        ArgumentNullException.ThrowIfNull(b);
        float clip = b.Value(ClippedPolicyUpdate.ClipRange);
        var ratio = b.Get(LossValues.Ratio);
        var advantages = b.Get(LossValues.StandardizedAdvantage);
        return -(ratio * advantages).Minimum(ratio.Clamp(1f - clip, 1f + clip) * advantages).Mean();
    }
}
